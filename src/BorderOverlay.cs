using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RatStatBorders
{
    /// <summary>
    /// 每两秒重新比较一次所有存活老鼠（公母分开），并在每只“某项最优”的老鼠图标周围画边框。
    /// 按钮锚定在店铺墙壁在屏幕上的位置，循环切换 单只最优 / 全部并列最高 / 关闭。
    /// </summary>
    public sealed class BorderOverlay : MonoBehaviour
    {
        private enum BorderMode
        {
            Single = 0,
            AllTies = 1,
            Off = 2,
        }

        private const float ScanInterval = 2.0f;    // 重新比较的间隔
        private const float PlaceInterval = 0.15f;  // 跟随图标位置刷新的间隔
        private const float Thickness = 3f;         // 边框粗细（屏幕像素）

        private sealed class BorderSet
        {
            internal GameItemElement Element;
            internal readonly List<int> StatIndexes = new List<int>();
            internal readonly List<TreeNodeRender> Nodes = new List<TreeNodeRender>();
        }

        private ModLog _log;
        private readonly List<BorderSet> _sets = new List<BorderSet>();
        private readonly HashSet<string> _warned = new HashSet<string>();
        private readonly Vector3[] _corners = new Vector3[4];

        private float _scanTimer;
        private float _placeTimer;
        private bool _dirty = true;
        private BorderMode _mode = BorderMode.Single;

        private GameObject _buttonRoot;
        private RectTransform _buttonRect;
        private Image _buttonImage;
        private Text _buttonText;

        internal void Initialize(ModLog log)
        {
            _log = log;
        }

        private void Update()
        {
            EnsureButton();
            bool inStore = InStore();
            UpdateButton(inStore);

            if (!inStore)
            {
                if (_sets.Count > 0) DestroyAll();
                _dirty = true;
                return;
            }

            if (_mode == BorderMode.Off) return;

            float dt = Time.unscaledDeltaTime;
            _scanTimer += dt;
            _placeTimer += dt;

            if (_dirty || _scanTimer >= ScanInterval)
            {
                _scanTimer = 0f;
                _dirty = false;
                try { Rescan(); }
                catch (Exception ex) { Warn("rescan", ex); }
            }

            if (_placeTimer >= PlaceInterval)
            {
                _placeTimer = 0f;
                try { RepositionAll(); }
                catch (Exception ex) { Warn("reposition", ex); }
            }
        }

        // ---------- 墙壁按钮（uGUI，画在所有界面之上） ----------

        private void EnsureButton()
        {
            if (_buttonRoot != null) return;

            try
            {
                _buttonRoot = new GameObject("RatStatBorders_UI");
                _buttonRoot.layer = 5; // UI
                DontDestroyOnLoad(_buttonRoot);

                Canvas canvas = _buttonRoot.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 32000; // 盖在游戏界面上面
                _buttonRoot.AddComponent<GraphicRaycaster>();

                GameObject buttonGo = new GameObject("Button");
                buttonGo.layer = 5;
                _buttonRect = buttonGo.AddComponent<RectTransform>();
                _buttonRect.SetParent(_buttonRoot.transform, false);
                _buttonRect.anchorMin = _buttonRect.anchorMax = new Vector2(0f, 0f);
                _buttonRect.pivot = new Vector2(0f, 0.5f);
                _buttonRect.sizeDelta = new Vector2(150f, 38f);

                _buttonImage = buttonGo.AddComponent<Image>();
                _buttonImage.color = ModeColor(_mode);
                _buttonImage.raycastTarget = true;

                WallButtonClick click = buttonGo.AddComponent<WallButtonClick>();
                click.OnClick = OnButtonClick;

                GameObject textGo = new GameObject("Label");
                textGo.layer = 5;
                RectTransform textRect = textGo.AddComponent<RectTransform>();
                textRect.SetParent(_buttonRect, false);
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = Vector2.zero;
                textRect.offsetMax = Vector2.zero;

                _buttonText = textGo.AddComponent<Text>();
                _buttonText.font = LoadFont();
                _buttonText.fontSize = 22;
                _buttonText.alignment = TextAnchor.MiddleCenter;
                _buttonText.color = new Color(0.05f, 0.05f, 0.05f);
                _buttonText.raycastTarget = false;
                _buttonText.text = ModeLabel(_mode);

                _buttonRoot.SetActive(false);
            }
            catch (Exception ex)
            {
                Warn("button", ex);
                _buttonRoot = null;
            }
        }

        private void UpdateButton(bool inStore)
        {
            if (_buttonRoot == null) return;

            if (_buttonRoot.activeSelf != inStore)
                _buttonRoot.SetActive(inStore);
            if (!inStore) return;

            Rect wall = WallScreenRect();
            _buttonRect.anchoredPosition = new Vector2(
                wall.x + wall.width * 0.08f,
                wall.y + wall.height * 0.78f);
        }

        private void OnButtonClick()
        {
            ToggleMode();
        }

        private void RefreshButton()
        {
            if (_buttonImage != null) _buttonImage.color = ModeColor(_mode);
            if (_buttonText != null) _buttonText.text = ModeLabel(_mode);
        }

        private static Font LoadFont()
        {
            try
            {
                Font font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                if (font != null) return font;
            }
            catch { }

            try { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch { return null; }
        }

        private void OnDestroy()
        {
            DestroyAll();
            if (_buttonRoot != null)
            {
                try { Destroy(_buttonRoot); }
                catch { }
                _buttonRoot = null;
            }
        }

        /// <summary>店铺墙壁在屏幕上的矩形；取不到墙壁时退回游戏可视区域。</summary>
        private static Rect WallScreenRect()
        {
            float left = 0f, bottom = 0f, right = Screen.width, top = Screen.height;

            try
            {
                int x = LetterboxManager.GameAreaX;
                int y = LetterboxManager.GameAreaY;
                int w = LetterboxManager.GameAreaWidth;
                int h = LetterboxManager.GameAreaHeight;
                if (w > 0 && h > 0)
                {
                    left = x;
                    bottom = y;
                    right = x + w;
                    top = y + h;
                }
            }
            catch { }

            SpriteRenderer wall = GetWall();
            Camera camera = GetCamera();
            if (wall != null && camera != null)
            {
                try
                {
                    Bounds bounds = wall.bounds;
                    Vector3[] points =
                    {
                        camera.WorldToScreenPoint(new Vector3(bounds.min.x, bounds.min.y, bounds.center.z)),
                        camera.WorldToScreenPoint(new Vector3(bounds.min.x, bounds.max.y, bounds.center.z)),
                        camera.WorldToScreenPoint(new Vector3(bounds.max.x, bounds.min.y, bounds.center.z)),
                        camera.WorldToScreenPoint(new Vector3(bounds.max.x, bounds.max.y, bounds.center.z)),
                    };

                    if (points[0].z > 0f && points[1].z > 0f && points[2].z > 0f && points[3].z > 0f)
                    {
                        float minX = Mathf.Min(Mathf.Min(points[0].x, points[1].x), Mathf.Min(points[2].x, points[3].x));
                        float maxX = Mathf.Max(Mathf.Max(points[0].x, points[1].x), Mathf.Max(points[2].x, points[3].x));
                        float minY = Mathf.Min(Mathf.Min(points[0].y, points[1].y), Mathf.Min(points[2].y, points[3].y));
                        float maxY = Mathf.Max(Mathf.Max(points[0].y, points[1].y), Mathf.Max(points[2].y, points[3].y));

                        left = Mathf.Max(left, minX);
                        right = Mathf.Min(right, maxX);
                        bottom = Mathf.Max(bottom, minY);
                        top = Mathf.Min(top, maxY);
                    }
                }
                catch { }
            }

            if (!Finite(left) || !Finite(bottom) || !Finite(right) || !Finite(top) ||
                right <= left || top <= bottom || Screen.width <= 0 || Screen.height <= 0)
                return new Rect(0f, 0f, Screen.width, Screen.height);

            return new Rect(left, bottom, right - left, top - bottom);
        }

        private static bool Finite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool InStore()
        {
            // 只要进入了存档（EmporiumEntry 存在）就显示按钮；墙壁取不到时退回可视区域
            try { return EmporiumEntry.Instance != null; }
            catch { return false; }
        }

        private static SpriteRenderer GetWall()
        {
            try
            {
                StoreUIManager manager = StoreUIManager.Instance;
                return manager != null ? manager.wallRenderer : null;
            }
            catch { return null; }
        }

        private static Camera GetCamera()
        {
            Camera camera = Camera.main;
            if (camera != null) return camera;

            try
            {
                Camera[] cameras = Camera.allCameras;
                if (cameras != null && cameras.Length > 0) return cameras[0];
            }
            catch { }

            return null;
        }

        private void ToggleMode()
        {
            if (_mode == BorderMode.Single) _mode = BorderMode.AllTies;
            else if (_mode == BorderMode.AllTies) _mode = BorderMode.Off;
            else _mode = BorderMode.Single;

            RefreshButton();

            if (_mode == BorderMode.Off)
            {
                _dirty = false;
                DestroyAll();
            }
            else
            {
                _dirty = true;
            }
        }

        private static string ModeLabel(BorderMode mode)
        {
            if (mode == BorderMode.Off) return "OFF";
            return mode == BorderMode.AllTies ? "ALL" : "BEST";
        }

        private static Color ModeColor(BorderMode mode)
        {
            if (mode == BorderMode.Off) return new Color(0.75f, 0.75f, 0.75f);
            if (mode == BorderMode.AllTies) return new Color(0.98f, 0.82f, 0.20f);
            return new Color(0.25f, 0.85f, 0.40f);
        }

        // ---------- 比较 ----------

        private void Rescan()
        {
            EmporiumEntry emporium = null;
            try { emporium = EmporiumEntry.Instance; }
            catch { emporium = null; }

            if (emporium == null)
            {
                DestroyAll();
                return;
            }

            List<GameItem> owned = null;
            try { owned = emporium.GetAllOwnedItems(); }
            catch { owned = null; }

            if (owned == null)
            {
                DestroyAll();
                return;
            }

            List<RatRecord> rats = Ranking.Collect(owned);
            Ranking.Rank(rats, _mode == BorderMode.AllTies);

            // 1. 撤掉已经不再需要的边框
            for (int i = _sets.Count - 1; i >= 0; i--)
            {
                BorderSet set = _sets[i];
                if (!Alive(set))
                {
                    _sets.RemoveAt(i);
                    continue;
                }

                RatRecord rat = FindRat(rats, set.Element);
                if (rat == null || rat.BestStats.Count == 0 || !SameStats(set, rat.BestStats))
                {
                    DestroySet(set);
                    _sets.RemoveAt(i);
                }
            }

            // 2. 给当前可见的最优个体补边框
            for (int i = 0; i < rats.Count; i++)
            {
                RatRecord rat = rats[i];
                if (rat.Element == null || rat.BestStats.Count == 0) continue;
                if (FindSet(rat.Element) != null) continue;
                if (!IsVisible(rat.Element)) continue;

                _sets.Add(CreateSet(rat.Element, rat.BestStats));
            }

            RepositionAll();
        }

        private static RatRecord FindRat(List<RatRecord> rats, GameItemElement element)
        {
            if (element == null) return null;
            for (int i = 0; i < rats.Count; i++)
                if (ReferenceEquals(rats[i].Element, element)) return rats[i];
            return null;
        }

        private BorderSet FindSet(GameItemElement element)
        {
            for (int i = 0; i < _sets.Count; i++)
                if (ReferenceEquals(_sets[i].Element, element)) return _sets[i];
            return null;
        }

        private static bool SameStats(BorderSet set, List<int> stats)
        {
            if (set.StatIndexes.Count != stats.Count) return false;
            for (int i = 0; i < stats.Count; i++)
                if (set.StatIndexes[i] != stats[i]) return false;
            return true;
        }

        // ---------- 边框节点 ----------

        private static bool IsVisible(GameItemElement element)
        {
            try
            {
                if (element == null || element.rectTransform == null) return false;
                if (!element.rectTransform.gameObject.activeInHierarchy) return false;
                if (element.handler == null || element.handler.rectTransform == null) return false;

                TreeNodeRender sprite = element.background != null ? element.background : element.middle;
                if (sprite == null || sprite.rectTransform == null) return false;
                if (!sprite.rectTransform.gameObject.activeInHierarchy) return false;

                var image = sprite.image;
                if (image == null || !image.enabled || image.color.a <= 0.01f) return false;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool Alive(BorderSet set)
        {
            if (set == null || set.Element == null) return false;
            if (set.Nodes.Count != set.StatIndexes.Count * 2 + 2) return false;
            for (int i = 0; i < set.Nodes.Count; i++)
                if (set.Nodes[i] == null) return false;
            return true;
        }

        private BorderSet CreateSet(GameItemElement element, List<int> stats)
        {
            var set = new BorderSet { Element = element };
            set.StatIndexes.AddRange(stats);

            // 每条颜色两个侧边；最上/最下的颜色各补一条横边
            for (int i = 0; i < stats.Count; i++)
            {
                Color color = Stats.All[stats[i]].Color;
                set.Nodes.Add(NewBar(element, color));
                set.Nodes.Add(NewBar(element, color));
            }
            set.Nodes.Add(NewBar(element, Stats.All[stats[0]].Color));
            set.Nodes.Add(NewBar(element, Stats.All[stats[stats.Count - 1]].Color));

            Position(set);
            return set;
        }

        private static TreeNodeRender NewBar(GameItemElement element, Color color)
        {
            TreeNodeRender node = TreeNodeRender.Instantiate().SetParent(element.handler);
            try
            {
                RectTransform rt = node.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.localScale = Vector3.one;
                rt.SetAsLastSibling();

                var image = node.image;
                if (image != null)
                {
                    image.sprite = null;
                    image.color = color;
                    image.raycastTarget = false;
                    image.enabled = true;
                }
            }
            catch { }

            try { node.gameObject.SetActive(true); }
            catch { }

            return node;
        }

        private void RepositionAll()
        {
            for (int i = _sets.Count - 1; i >= 0; i--)
            {
                BorderSet set = _sets[i];
                if (!Alive(set))
                {
                    DestroySet(set);
                    _sets.RemoveAt(i);
                    continue;
                }

                if (!IsVisible(set.Element)) continue;
                Position(set);
            }
        }

        private void Position(BorderSet set)
        {
            GameItemElement element = set.Element;
            if (element == null || element.handler == null) return;

            TreeNodeRender sprite = element.background != null ? element.background : element.middle;
            if (sprite == null || sprite.rectTransform == null) return;

            RectTransform spriteRect = sprite.rectTransform;
            spriteRect.GetWorldCorners(_corners);

            float minX = _corners[0].x, maxX = _corners[0].x;
            float minY = _corners[0].y, maxY = _corners[0].y;
            for (int i = 1; i < 4; i++)
            {
                if (_corners[i].x < minX) minX = _corners[i].x;
                if (_corners[i].x > maxX) maxX = _corners[i].x;
                if (_corners[i].y < minY) minY = _corners[i].y;
                if (_corners[i].y > maxY) maxY = _corners[i].y;
            }

            float width = maxX - minX;
            float height = maxY - minY;
            if (width < 1f || height < 1f) return;

            RectTransform handler = element.handler.rectTransform;
            if (handler == null) return;
            Vector3 scale = handler.lossyScale;
            float sx = Mathf.Abs(scale.x) < 0.001f ? 1f : Mathf.Abs(scale.x);
            float sy = Mathf.Abs(scale.y) < 0.001f ? 1f : Mathf.Abs(scale.y);

            float t = Thickness;
            float z = spriteRect.position.z;
            // 画在图标外接框内侧，避免被容器/窗口的遮罩裁掉
            float x0 = minX;
            float x1 = maxX;
            float y0 = minY;
            float y1 = maxY;

            int count = set.StatIndexes.Count;
            for (int i = 0; i < count; i++)
            {
                float bandY0 = y0 + (y1 - y0) * i / count;
                float bandY1 = y0 + (y1 - y0) * (i + 1) / count;
                float centerY = (bandY0 + bandY1) * 0.5f;
                float bandHeight = bandY1 - bandY0;

                SetRect(set.Nodes[i * 2], t, bandHeight, x0 + t * 0.5f, centerY, z, sx, sy);
                SetRect(set.Nodes[i * 2 + 1], t, bandHeight, x1 - t * 0.5f, centerY, z, sx, sy);
            }

            SetRect(set.Nodes[count * 2], x1 - x0, t, (x0 + x1) * 0.5f, y1 - t * 0.5f, z, sx, sy);
            SetRect(set.Nodes[count * 2 + 1], x1 - x0, t, (x0 + x1) * 0.5f, y0 + t * 0.5f, z, sx, sy);
        }

        private static void SetRect(TreeNodeRender node, float width, float height,
                                   float centerX, float centerY, float z, float sx, float sy)
        {
            if (node == null || node.rectTransform == null) return;

            RectTransform rt = node.rectTransform;
            rt.localScale = new Vector3(1f / sx, 1f / sy, 1f);
            rt.sizeDelta = new Vector2(width, height);
            rt.position = new Vector3(centerX, centerY, z);
        }

        // ---------- 清理 ----------

        private void DestroyAll()
        {
            for (int i = 0; i < _sets.Count; i++)
                DestroySet(_sets[i]);
            _sets.Clear();
        }

        private static void DestroySet(BorderSet set)
        {
            if (set == null) return;
            for (int i = 0; i < set.Nodes.Count; i++)
            {
                TreeNodeRender node = set.Nodes[i];
                if (node == null) continue;
                try { Destroy(node.gameObject); }
                catch { }
            }
            set.Nodes.Clear();
        }

        private void Warn(string where, Exception ex)
        {
            string key = where + ":" + ex.GetType().Name;
            if (!_warned.Add(key)) return;
            try
            {
                if (_log != null)
                    _log.Warning(where + ": " + ex.GetType().Name + ": " + ex.Message);
            }
            catch { }
        }
    }

    /// <summary>只负责接 uGUI 的点击事件，避免依赖 Button/UnityEvent 的具体实现。</summary>
    internal sealed class WallButtonClick : MonoBehaviour, IPointerClickHandler
    {
        internal Action OnClick;

        public void OnPointerClick(PointerEventData eventData)
        {
            Action callback = OnClick;
            if (callback == null) return;
            try { callback(); }
            catch { }
        }
    }
}

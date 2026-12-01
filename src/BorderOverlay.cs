using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RatStatBorders
{
    /// <summary>
    /// 每两秒重新比较一次所有存活老鼠（公母分开），并在每只“某项最优”的老鼠图标周围画边框。
    /// 边框是挂在物品图标根节点下的 TreeNodeRender 节点，随图标一起移动/销毁。
    /// 店铺墙壁上有一个可点击按钮，循环切换 单只最优 / 全部并列最高 / 关闭。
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

        private const float ButtonHeightFraction = 0.05f; // 按钮高度占墙壁高度的比例
        private const float ButtonAspect = 4.0f;          // 按钮宽高比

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

        private GameObject _buttonGo;
        private GameObject _buttonBgGo;
        private TextMesh _buttonText;
        private Bounds _buttonBounds;

        internal void Initialize(ModLog log)
        {
            _log = log;
        }

        private void Update()
        {
            EnsureButton();

            if (!PlaceButton())
            {
                if (_sets.Count > 0) DestroyAll();
                _dirty = true;
                return;
            }

            HandleClick();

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

        private void OnDestroy()
        {
            DestroyAll();
            if (_buttonGo != null)
            {
                try { Destroy(_buttonGo); }
                catch { }
                _buttonGo = null;
            }
        }

        // ---------- 墙壁按钮 ----------

        private void EnsureButton()
        {
            if (_buttonGo != null) return;

            try
            {
                _buttonGo = new GameObject("RatStatBorders_WallButton");
                _buttonGo.transform.SetParent(transform, false);

                _buttonBgGo = new GameObject("Background");
                _buttonBgGo.transform.SetParent(_buttonGo.transform, false);
                SpriteRenderer renderer = _buttonBgGo.AddComponent<SpriteRenderer>();
                renderer.sprite = CreateWhiteSprite();
                renderer.color = ModeColor(_mode);

                GameObject textGo = new GameObject("Label");
                textGo.transform.SetParent(_buttonGo.transform, false);
                textGo.AddComponent<MeshRenderer>();
                _buttonText = textGo.AddComponent<TextMesh>();
                _buttonText.font = LoadFont();
                _buttonText.fontSize = 0;
                _buttonText.characterSize = 1f;
                _buttonText.anchor = TextAnchor.MiddleCenter;
                _buttonText.alignment = TextAlignment.Center;
                _buttonText.color = new Color(0.05f, 0.05f, 0.05f);
                _buttonText.text = ModeLabel(_mode);

                _buttonGo.SetActive(false);
            }
            catch (Exception ex)
            {
                Warn("button", ex);
                _buttonGo = null;
            }
        }

        /// <summary>把按钮放到店铺墙壁上；墙壁不存在时隐藏并返回 false。</summary>
        private bool PlaceButton()
        {
            if (_buttonGo == null) return false;

            StoreUIManager manager = null;
            try { manager = StoreUIManager.Instance; }
            catch { manager = null; }

            SpriteRenderer wall = manager != null ? manager.wallRenderer : null;
            if (wall == null || !wall.gameObject.activeInHierarchy)
            {
                if (_buttonGo.activeSelf) _buttonGo.SetActive(false);
                return false;
            }

            Bounds bounds = wall.bounds;
            if (bounds.size.x <= 0f || bounds.size.y <= 0f) return false;

            if (!_buttonGo.activeSelf) _buttonGo.SetActive(true);

            float height = Mathf.Max(bounds.size.y * ButtonHeightFraction, 0.05f);
            float width = height * ButtonAspect;

            Camera camera = GetCamera();
            Vector3 anchor;
            if (camera != null)
            {
                float depth = Mathf.Abs(camera.transform.position.z - bounds.center.z);
                int areaX = 0, areaY = 0, areaWidth = 0, areaHeight = 0;
                try
                {
                    areaX = LetterboxManager.GameAreaX;
                    areaY = LetterboxManager.GameAreaY;
                    areaWidth = LetterboxManager.GameAreaWidth;
                    areaHeight = LetterboxManager.GameAreaHeight;
                }
                catch { }

                Vector3 world;
                if (areaWidth > 0 && areaHeight > 0)
                {
                    world = camera.ScreenToWorldPoint(new Vector3(
                        areaX + areaWidth * 0.07f,
                        areaY + areaHeight * 0.78f,
                        depth));
                }
                else
                {
                    world = camera.ViewportToWorldPoint(new Vector3(0.07f, 0.78f, depth));
                }

                float x = Mathf.Clamp(world.x,
                    bounds.min.x + bounds.size.x * 0.03f,
                    bounds.max.x - bounds.size.x * 0.03f);
                float y = Mathf.Clamp(world.y,
                    bounds.min.y + bounds.size.y * 0.05f,
                    bounds.max.y - bounds.size.y * 0.05f);
                anchor = new Vector3(x, y, bounds.center.z);
            }
            else
            {
                anchor = new Vector3(
                    bounds.min.x + bounds.size.x * 0.10f,
                    bounds.max.y - bounds.size.y * 0.20f,
                    bounds.center.z);
            }

            _buttonGo.transform.position = anchor;
            _buttonGo.transform.localScale = Vector3.one;

            // 跟墙壁同层，确保墙壁所在的摄像机也能看到按钮
            int layer = wall.gameObject.layer;
            _buttonGo.layer = layer;
            if (_buttonBgGo != null) _buttonBgGo.layer = layer;
            if (_buttonText != null) _buttonText.gameObject.layer = layer;

            if (_buttonBgGo != null)
                _buttonBgGo.transform.localScale = new Vector3(width, height, 1f);

            if (_buttonText != null)
            {
                float textScale = height * 0.42f;
                _buttonText.transform.localScale = new Vector3(textScale, textScale, 1f);
                _buttonText.transform.localPosition = Vector3.zero;
            }

            _buttonBounds = new Bounds(anchor, new Vector3(width, height, 0.2f));

            if (_buttonBgGo != null)
            {
                SpriteRenderer renderer = _buttonBgGo.GetComponent<SpriteRenderer>();
                if (renderer != null)
                {
                    renderer.sortingLayerID = wall.sortingLayerID;
                    renderer.sortingOrder = wall.sortingOrder + 20;
                }
            }

            if (_buttonText != null)
            {
                MeshRenderer renderer = _buttonText.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.sortingLayerID = wall.sortingLayerID;
                    renderer.sortingOrder = wall.sortingOrder + 21;
                }
            }

            return true;
        }

        private void HandleClick()
        {
            if (!Input.GetMouseButtonDown(0)) return;

            try
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                    return;
            }
            catch { }

            Camera camera = GetCamera();
            if (camera == null) return;

            Vector3 mouse = Input.mousePosition;
            float depth = Mathf.Abs(camera.transform.position.z - _buttonBounds.center.z);
            Vector3 world = camera.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, depth));
            Vector3 point = new Vector3(world.x, world.y, _buttonBounds.center.z);
            if (!_buttonBounds.Contains(point)) return;

            ToggleMode();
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

            ApplyModeVisual();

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

        private void ApplyModeVisual()
        {
            if (_buttonBgGo != null)
            {
                SpriteRenderer renderer = _buttonBgGo.GetComponent<SpriteRenderer>();
                if (renderer != null) renderer.color = ModeColor(_mode);
            }

            if (_buttonText != null)
                _buttonText.text = ModeLabel(_mode);
        }

        private static string ModeLabel(BorderMode mode)
        {
            if (mode == BorderMode.Off) return "OFF";
            return mode == BorderMode.AllTies ? "ALL" : "BEST";
        }

        private static Color ModeColor(BorderMode mode)
        {
            if (mode == BorderMode.Off) return new Color(0.65f, 0.65f, 0.65f);
            if (mode == BorderMode.AllTies) return new Color(0.98f, 0.82f, 0.20f);
            return new Color(0.25f, 0.80f, 0.35f);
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

        private static Sprite CreateWhiteSprite()
        {
            Texture2D texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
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
}

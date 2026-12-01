using System;
using System.Collections.Generic;
using UnityEngine;

namespace RatStatBorders
{
    /// <summary>
    /// 每两秒重新比较一次所有存活老鼠（公母分开），并在每只“某项最优”的老鼠图标周围画边框。
    /// 开关和“并列最高全部显示”放在游戏设置（ModConfig）里，不再放屏幕按钮。
    /// </summary>
    public sealed class BorderOverlay : MonoBehaviour
    {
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

        internal void Initialize(ModLog log)
        {
            _log = log;
            if (Settings.Enabled != null) Settings.Enabled.OnChanged += OnSettingChanged;
            if (Settings.ShowAllTies != null) Settings.ShowAllTies.OnChanged += OnSettingChanged;
        }

        private void OnSettingChanged(bool value)
        {
            if (!Settings.IsEnabled)
            {
                _dirty = false;
                DestroyAll();
            }
            else
            {
                _dirty = true;
            }
        }

        private void Update()
        {
            if (!InStore())
            {
                if (_sets.Count > 0) DestroyAll();
                _dirty = true;
                return;
            }

            if (!Settings.IsEnabled)
            {
                if (_sets.Count > 0) DestroyAll();
                return;
            }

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
            if (Settings.Enabled != null) Settings.Enabled.OnChanged -= OnSettingChanged;
            if (Settings.ShowAllTies != null) Settings.ShowAllTies.OnChanged -= OnSettingChanged;
            DestroyAll();
        }

        private static bool InStore()
        {
            try { return EmporiumEntry.Instance != null; }
            catch { return false; }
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
            Ranking.Rank(rats, Settings.ShowAllTiesEnabled);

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

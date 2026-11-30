using System.Collections.Generic;

namespace RatStatBorders
{
    /// <summary>一只参与比较的老鼠。Element 是它在界面上的图标，可能为 null（不在当前界面）。</summary>
    internal sealed class RatRecord
    {
        internal GameItem Item;
        internal GameItemElement Element;
        internal int UniqueId;
        internal readonly float?[] Values = new float?[Stats.All.Length];
        internal readonly List<int> BestStats = new List<int>();
    }

    internal static class Ranking
    {
        /// <summary>从全库物品里挑出存活老鼠，并读取六项表达值。</summary>
        internal static List<RatRecord> Collect(List<GameItem> owned)
        {
            var rats = new List<RatRecord>();
            if (owned == null) return rats;

            for (int i = 0; i < owned.Count; i++)
            {
                GameItem item = owned[i];
                if (!Tags.IsLiveAnimal(item)) continue;

                var rat = new RatRecord
                {
                    Item = item,
                    Element = item as GameItemElement,
                };

                int readable = 0;
                for (int s = 0; s < Stats.All.Length; s++)
                {
                    float? value = Tags.Expressed(item, Stats.All[s].TraitId);
                    rat.Values[s] = value;
                    if (value.HasValue) readable++;
                }

                if (readable == 0) continue;

                try { rat.UniqueId = item.uniqueId; }
                catch { rat.UniqueId = 0; }

                rats.Add(rat);
            }

            return rats;
        }

        /// <summary>为每项数值选出唯一的最优个体，把项号记进 BestStats。</summary>
        internal static void Rank(List<RatRecord> rats)
        {
            if (rats == null || rats.Count == 0) return;

            for (int s = 0; s < Stats.All.Length; s++)
            {
                RatRecord best = null;
                for (int i = 0; i < rats.Count; i++)
                {
                    RatRecord candidate = rats[i];
                    if (!candidate.Values[s].HasValue) continue;
                    if (best == null || Better(s, candidate, best) > 0)
                        best = candidate;
                }

                if (best != null) best.BestStats.Add(s);
            }
        }

        /// <summary>
        /// 先比目标数值；相同则按固定顺序继续比其余五项；六项全同再用唯一 ID 兜底，
        /// 保证每项数值只有一只老鼠拿到边框。
        /// </summary>
        private static int Better(int primary, RatRecord a, RatRecord b)
        {
            int result = Compare(primary, a, b);
            if (result != 0) return result;

            for (int s = 0; s < Stats.All.Length; s++)
            {
                if (s == primary) continue;
                result = Compare(s, a, b);
                if (result != 0) return result;
            }

            if (a.UniqueId == b.UniqueId) return 0;
            return a.UniqueId < b.UniqueId ? 1 : -1;
        }

        /// <summary>返回正数表示 a 更好。缺项视为不参与比较。</summary>
        private static int Compare(int statIndex, RatRecord a, RatRecord b)
        {
            float? left = a.Values[statIndex];
            float? right = b.Values[statIndex];
            if (!left.HasValue || !right.HasValue) return 0;

            float x = left.Value;
            float y = right.Value;
            return Stats.All[statIndex].HigherIsBetter ? x.CompareTo(y) : y.CompareTo(x);
        }
    }
}

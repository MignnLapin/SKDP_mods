using System;
using System.Collections.Generic;

namespace RatStatBorders
{
    internal enum RatSex
    {
        Male = 0,
        Female = 1,
    }

    /// <summary>一只参与比较的老鼠。Element 是它在界面上的图标，可能为 null（不在当前界面）。</summary>
    internal sealed class RatRecord
    {
        internal GameItem Item;
        internal GameItemElement Element;
        internal int UniqueId;
        internal RatSex Sex;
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

                RatSex? sex = Tags.Sex(item);
                if (!sex.HasValue) continue;

                var rat = new RatRecord
                {
                    Item = item,
                    Element = item as GameItemElement,
                    Sex = sex.Value,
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

        /// <summary>
        /// 为每项数值、每个性别选出最优个体，把项号记进 BestStats。
        /// allTies=false 时每项每个性别只选一只（并列用其余数值/ID 决出）；
        /// allTies=true 时把该项达到最高值的所有个体都标出来。
        /// </summary>
        internal static void Rank(List<RatRecord> rats, bool allTies)
        {
            if (rats == null || rats.Count == 0) return;

            const int sexCount = 2;
            var best = new RatRecord[Stats.All.Length, sexCount];
            var bestValue = new float[Stats.All.Length, sexCount];
            var hasBest = new bool[Stats.All.Length, sexCount];

            for (int s = 0; s < Stats.All.Length; s++)
            {
                for (int i = 0; i < rats.Count; i++)
                {
                    RatRecord candidate = rats[i];
                    if (!candidate.Values[s].HasValue) continue;

                    int sex = (int)candidate.Sex;
                    if (allTies)
                    {
                        UpdateTopValue(s, sex, candidate.Values[s].Value, bestValue, hasBest);
                        continue;
                    }

                    RatRecord incumbent = best[s, sex];
                    if (incumbent == null || Better(s, candidate, incumbent) > 0)
                        best[s, sex] = candidate;
                }

                if (!allTies) continue;

                for (int sex = 0; sex < sexCount; sex++)
                {
                    if (!hasBest[s, sex]) continue;
                    for (int i = 0; i < rats.Count; i++)
                    {
                        RatRecord candidate = rats[i];
                        if ((int)candidate.Sex != sex || !candidate.Values[s].HasValue) continue;
                        if (NearlyEqual(candidate.Values[s].Value, bestValue[s, sex]))
                            candidate.BestStats.Add(s);
                    }
                }
            }

            if (allTies) return;

            for (int s = 0; s < Stats.All.Length; s++)
                for (int sex = 0; sex < sexCount; sex++)
                    if (best[s, sex] != null)
                        best[s, sex].BestStats.Add(s);
        }

        private static void UpdateTopValue(int statIndex, int sex, float value,
                                           float[,] bestValue, bool[,] hasBest)
        {
            if (!hasBest[statIndex, sex])
            {
                bestValue[statIndex, sex] = value;
                hasBest[statIndex, sex] = true;
                return;
            }

            bool higher = Stats.All[statIndex].HigherIsBetter;
            float current = bestValue[statIndex, sex];
            if (higher ? value > current : value < current)
                bestValue[statIndex, sex] = value;
        }

        private static bool NearlyEqual(float a, float b)
        {
            float scale = Math.Max(1f, Math.Max(Math.Abs(a), Math.Abs(b)));
            return Math.Abs(a - b) <= 0.0001f * scale;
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

using UnityEngine;

namespace RatStatBorders
{
    /// <summary>一项参与比较的性状。</summary>
    internal sealed class StatDef
    {
        internal readonly string Label;
        internal readonly string TraitId;
        internal readonly bool HigherIsBetter;
        internal readonly Color Color;

        internal StatDef(string label, string traitId, bool higherIsBetter, Color color)
        {
            Label = label;
            TraitId = traitId;
            HigherIsBetter = higherIsBetter;
            Color = color;
        }
    }

    internal static class Stats
    {
        /// <summary>
        /// 顺序即 README 中列出的顺序，也是同一只老鼠多项最优时边框从上到下的分段顺序。
        /// </summary>
        internal static readonly StatDef[] All =
        {
            new StatDef("生长速度", HusbandryHelper.ANIMAL_GROWTH_RATE_TAG, true,
                new Color(1.00f, 0.55f, 0.10f)),   // 橙
            new StatDef("预期产仔数", HusbandryHelper.ANIMAL_LITTER_SIZE_TAG, true,
                new Color(1.00f, 0.90f, 0.15f)),   // 黄
            new StatDef("免疫力", HusbandryHelper.ANIMAL_IMMUNITY_TAG, true,
                new Color(0.20f, 0.85f, 0.25f)),   // 绿
            new StatDef("饥饿速度", HusbandryHelper.ANIMAL_HUNGER_RATE_TAG, false,
                new Color(0.20f, 0.85f, 0.90f)),   // 青
            new StatDef("寿命", HusbandryHelper.ANIMAL_LONGEVITY_TAG, true,
                new Color(0.30f, 0.55f, 1.00f)),   // 蓝
            new StatDef("最大健康值", HusbandryHelper.ANIMAL_MAX_HEALTH_TAG, true,
                new Color(0.65f, 0.35f, 0.95f)),   // 紫
        };
    }
}

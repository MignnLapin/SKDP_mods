using System;

namespace RatStatBorders
{
    /// <summary>
    /// 对 GameItem 标签的只读访问。所有读取都直接查标签字典，
    /// 不调用 GetTagReadonly（缺键时它会给物品补一个 disabled 标签）。
    /// </summary>
    internal static class Tags
    {
        /// <summary>活着的老鼠：带动物标签，且没有死亡标签。</summary>
        internal static bool IsLiveAnimal(GameItem item)
        {
            return item != null
                && Enabled(item, HusbandryHelper.ANIMAL_ITEM_TAG)
                && !Enabled(item, HusbandryHelper.ANIMAL_IS_DEAD_TAG);
        }

        internal static bool Enabled(GameItem item, string key)
        {
            if (item == null || string.IsNullOrEmpty(key)) return false;
            try
            {
                TagState tag;
                if (item.modifiedState == null || item.modifiedState.dict == null) return false;
                if (!item.modifiedState.dict.TryGetValue(key, out tag) || tag == null) return false;
                return tag.valueEnabled;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>读取老鼠性别（ANIMAL_SEXE_TAG 的字符串值），读不到返回 null。</summary>
        internal static RatSex? Sex(GameItem item)
        {
            if (item == null) return null;
            try
            {
                if (item.modifiedState == null || item.modifiedState.dict == null) return null;

                TagState tag;
                if (!item.modifiedState.dict.TryGetValue(HusbandryHelper.ANIMAL_SEXE_TAG, out tag) || tag == null)
                    return null;

                string sex = tag.GetString();
                if (sex == HusbandryHelper.MALE) return RatSex.Male;
                if (sex == HusbandryHelper.FEMALE) return RatSex.Female;
                return null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 该老鼠某项性状当前显示的表达值（tooltip 里的数值）。
        /// 缺项、读不到、或游戏返回 0（表示性状未初始化）时返回 null，
        /// 调用方会把它排除出该项的比较。
        /// </summary>
        internal static float? Expressed(GameItem item, string traitId)
        {
            if (item == null || string.IsNullOrEmpty(traitId)) return null;

            // GetExpressedValue 在缺少等位基因时会返回 0 并打警告，提前挡掉避免刷日志
            if (!Enabled(item, traitId + GeneticHelper.ALLELE_A_SUFFIX)) return null;

            try
            {
                float value = GeneticHelper.GetExpressedValue(item, traitId);
                if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f) return null;
                return value;
            }
            catch
            {
                return null;
            }
        }
    }
}

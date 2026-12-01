using System;

namespace RatStatBorders
{
    /// <summary>游戏官方 ModConfig 设置项（游戏 Mod 管理界面的设置窗口里显示）。</summary>
    internal static class Settings
    {
        private const string Section = "老鼠数值边框";

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> ShowAllTies;

        internal static bool IsEnabled
        {
            get { return Enabled == null || Enabled.Value; }
        }

        internal static bool ShowAllTiesEnabled
        {
            get { return ShowAllTies != null && ShowAllTies.Value; }
        }

        internal static void Init(string modId, ModLog log)
        {
            try
            {
                ModConfig config = ModConfig.For(modId);

                Enabled = config.Define(
                    "enabled",
                    true,
                    Section,
                    () => "启用最优边框",
                    () => "公母分开比较六项数值，在每项最优的老鼠图标周围画彩色边框。");

                ShowAllTies = config.Define(
                    "showAllTies",
                    false,
                    Section,
                    () => "并列最高全部显示",
                    () => "某项数值有多个并列最高时全部标出；关闭时只标一只（按其余数值取舍）。");
            }
            catch (Exception ex)
            {
                if (log != null)
                    log.Warning("settings: " + ex.GetType().Name + ": " + ex.Message);
            }
        }
    }
}

using System;
using UnityEngine;

namespace RatStatBorders
{
    /// <summary>
    /// 设置项注册到游戏正式的“选项”界面（游戏设置一栏），中文标签；
    /// 值用 PlayerPrefs 保存，不在模组设置窗口里显示。
    /// </summary>
    internal static class Settings
    {
        private const string KeyEnabled = "rat_stat_borders.enabled";
        private const string KeyAllTies = "rat_stat_borders.allTies";

        private static bool _enabled = true;
        private static bool _showAllTies;

        internal static bool IsEnabled
        {
            get { return _enabled; }
        }

        internal static bool ShowAllTiesEnabled
        {
            get { return _showAllTies; }
        }

        /// <summary>设置改变时通知边框刷新。</summary>
        internal static event Action Changed;

        internal static void Init(string modId, ModLog log)
        {
            try
            {
                _enabled = PlayerPrefs.GetInt(KeyEnabled, 1) != 0;
                _showAllTies = PlayerPrefs.GetInt(KeyAllTies, 0) != 0;

                ModHelper.AddGameOptionToggle(
                    modId,
                    "gameplay",
                    "enabled",
                    () => "启用最优边框",
                    () => _enabled,
                    SetEnabled,
                    () => "公母分开比较六项数值，在每项最优的老鼠图标周围画彩色边框。");

                ModHelper.AddGameOptionToggle(
                    modId,
                    "gameplay",
                    "showAllTies",
                    () => "并列最高全部显示",
                    () => _showAllTies,
                    SetShowAllTies,
                    () => "某项数值有多个并列最高时全部标出；关闭时只标一只（按其余数值取舍）。");
            }
            catch (Exception ex)
            {
                if (log != null)
                    log.Warning("settings: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static void SetEnabled(bool value)
        {
            _enabled = value;
            PlayerPrefs.SetInt(KeyEnabled, value ? 1 : 0);
            PlayerPrefs.Save();
            RaiseChanged();
        }

        private static void SetShowAllTies(bool value)
        {
            _showAllTies = value;
            PlayerPrefs.SetInt(KeyAllTies, value ? 1 : 0);
            PlayerPrefs.Save();
            RaiseChanged();
        }

        private static void RaiseChanged()
        {
            try
            {
                Action handler = Changed;
                if (handler != null) handler();
            }
            catch { }
        }
    }
}

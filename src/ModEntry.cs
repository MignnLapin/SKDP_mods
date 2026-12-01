using System;
using UnityEngine;

namespace RatStatBorders
{
    /// <summary>
    /// 鼠鼠最优数值边框：比较所有存活老鼠的六项数值，
    /// 在每项最优的个体周围画对应颜色的边框。
    /// </summary>
    public sealed class ModEntry : IMod
    {
        private ModLog _log;
        private GameObject _overlayGo;

        public void Init(ModManifest manifest)
        {
            _log = new ModLog(manifest);
            Settings.Init(manifest.ID, _log);
        }

        public void OnEnable()
        {
            try
            {
                _overlayGo = new GameObject("RatStatBorders_Overlay");
                UnityEngine.Object.DontDestroyOnLoad(_overlayGo);

                BorderOverlay overlay = _overlayGo.AddComponent<BorderOverlay>();
                overlay.Initialize(_log);

                _log.Log("Rat stat borders enabled.");
            }
            catch (Exception ex)
            {
                _log.Error("Failed to start: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        public void OnDisable()
        {
            if (_overlayGo != null)
            {
                UnityEngine.Object.Destroy(_overlayGo);
                _overlayGo = null;
            }
        }
    }
}

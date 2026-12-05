using Unity.Netcode;
using UnityEngine;

namespace Christmas.Core
{
    public static class GameClock
    {
        public static double Now
        {
            get
            {
                if (AdaptiveQuality.CaptureMode) return Time.timeAsDouble;
                var manager = NetworkManager.Singleton;
                return manager != null && manager.IsListening ? manager.ServerTime.Time : Time.timeAsDouble;
            }
        }
    }
}

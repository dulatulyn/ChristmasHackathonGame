using Christmas.Core;
using Christmas.Heroes;
using UnityEngine;

namespace Christmas.GameMode
{
    public static class SpawnLocator
    {
        public static bool Pick(Team team, HeroAvatar self, out Vector3 position, out Quaternion rotation)
        {
            if (MatchManager.IsDeathmatch && PickScattered(self, out position, out rotation)) return true;
            var point = TeamSpawnPoint.Pick(team);
            if (point == null)
            {
                position = Vector3.up * 2f;
                rotation = Quaternion.identity;
                return false;
            }
            position = TeamSpawnPoint.Jitter(point.position);
            rotation = point.rotation;
            return true;
        }

        static bool PickScattered(HeroAvatar self, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            var points = GiftSpawnPoint.All;
            if (points.Count == 0) return false;
            float bestScore = float.MinValue;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                var candidate = points[Random.Range(0, points.Count)].transform.position;
                float nearest = float.MaxValue;
                foreach (var other in HeroAvatar.All)
                {
                    if (other == self || !other.Health.IsAlive) continue;
                    nearest = Mathf.Min(nearest, (other.transform.position - candidate).sqrMagnitude);
                }
                float score = nearest + Random.value * 20f;
                if (score <= bestScore) continue;
                bestScore = score;
                position = candidate + Vector3.up * 0.2f;
            }
            Vector3 toCenter = -position;
            toCenter.y = 0f;
            rotation = toCenter.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCenter) : Quaternion.identity;
            return true;
        }
    }
}

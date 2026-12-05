using Christmas.Heroes;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.GameMode
{
    public partial class MatchManager
    {
        public const float IntroDuration = 7f;
        const float HorseFirstDelay = 15f;
        const float HorseRespawnDelay = 30f;
        const float HorseRelocateAfter = 30f;
        const float HorseRideTime = 20f;
        const float HorseMountRange = 3.2f;

        public readonly NetworkVariable<bool> HorseActive = new();
        public readonly NetworkVariable<Vector3> HorsePosition = new();
        public readonly NetworkVariable<float> HorseYaw = new();
        public readonly NetworkVariable<ulong> HorseRider = new(ulong.MaxValue);
        public readonly NetworkVariable<double> HorseRideEnds = new();

        double nextHorseAt = -1;
        double horseSpawnedAt;

        void TickHorse(double now)
        {
            if (nextHorseAt < 0) nextHorseAt = now + HorseFirstDelay;

            if (!HorseActive.Value)
            {
                if (now >= nextHorseAt && Phase.Value != MatchPhase.MatchOver && PlaceHorse()) horseSpawnedAt = now;
                return;
            }

            if (HorseRider.Value == ulong.MaxValue)
            {
                if (now - horseSpawnedAt > HorseRelocateAfter && PlaceHorse()) horseSpawnedAt = now;
                return;
            }

            var rider = Combat.Health.FindAvatar(HorseRider.Value);
            if (rider == null || !rider.IsSpawned || !rider.Health.IsAlive || now >= HorseRideEnds.Value || Phase.Value == MatchPhase.MatchOver)
            {
                EndRide(now);
                return;
            }
            HorsePosition.Value = rider.transform.position;
            HorseYaw.Value = rider.transform.eulerAngles.y;
        }

        bool PlaceHorse()
        {
            var points = GiftSpawnPoint.All;
            if (points.Count == 0) return false;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector3 basePoint = points[Random.Range(0, points.Count)].transform.position;
                Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(1.5f, 3.5f);
                Vector3 probe = basePoint + new Vector3(offset.x, 3f, offset.y);
                if (!Physics.Raycast(probe, Vector3.down, out var hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.8f) continue;
                if (Physics.CheckCapsule(hit.point + Vector3.up * 0.5f, hit.point + Vector3.up * 1.4f, 0.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                HorsePosition.Value = hit.point;
                HorseYaw.Value = Random.Range(0f, 360f);
                HorseRider.Value = ulong.MaxValue;
                HorseActive.Value = true;
                return true;
            }
            return false;
        }

        void EndRide(double now)
        {
            HorseRider.Value = ulong.MaxValue;
            HorseActive.Value = false;
            nextHorseAt = now + HorseRespawnDelay;
        }

        [Rpc(SendTo.Server)]
        public void RequestRideRpc(ulong avatarId)
        {
            if (!HorseActive.Value || HorseRider.Value != ulong.MaxValue) return;
            var avatar = Combat.Health.FindAvatar(avatarId);
            if (avatar == null || !avatar.Health.IsAlive) return;
            Vector3 offset = avatar.transform.position - HorsePosition.Value;
            if (offset.sqrMagnitude > HorseMountRange * HorseMountRange * 1.5f) return;
            HorseRider.Value = avatarId;
            HorseRideEnds.Value = Now + HorseRideTime;
        }

        [Rpc(SendTo.Server)]
        public void RequestDismountRpc(ulong avatarId)
        {
            if (HorseRider.Value == avatarId) EndRide(Now);
        }

        public bool CanMount(HeroAvatar avatar)
        {
            if (avatar == null || !HorseActive.Value || HorseRider.Value != ulong.MaxValue || !avatar.Health.IsAlive) return false;
            return (avatar.transform.position - HorsePosition.Value).sqrMagnitude < HorseMountRange * HorseMountRange;
        }
    }
}

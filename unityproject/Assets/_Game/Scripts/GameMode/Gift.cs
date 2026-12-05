using System.Collections.Generic;
using Christmas.Combat;
using Christmas.Core;
using Christmas.Heroes;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.GameMode
{
    public enum GiftState : byte
    {
        Free,
        Carried,
        InZone,
    }

    public class Gift : NetworkBehaviour
    {
        static readonly Color[] Palette =
        {
            new(0.9f, 0.2f, 0.25f),
            new(0.2f, 0.65f, 0.35f),
            new(0.25f, 0.5f, 0.95f),
            new(0.95f, 0.75f, 0.2f),
            new(0.7f, 0.35f, 0.85f),
        };

        public static readonly List<Gift> All = new();

        [SerializeField] Renderer boxRenderer;

        public readonly NetworkVariable<GiftState> State = new();
        public readonly NetworkVariable<Vector3> RestPosition = new();
        public readonly NetworkVariable<ulong> CarrierId = new(ulong.MaxValue);
        public readonly NetworkVariable<Team> ZoneTeam = new();
        public readonly NetworkVariable<int> Slot = new();

        public Vector3 HomePosition { get; set; }
        public double DroppedAt { get; set; }

        HeroAvatar cachedCarrier;
        ulong cachedCarrierId = ulong.MaxValue;

        public HeroAvatar Carrier
        {
            get
            {
                if (cachedCarrierId != CarrierId.Value)
                {
                    cachedCarrierId = CarrierId.Value;
                    cachedCarrier = Health.FindAvatar(CarrierId.Value);
                }
                return cachedCarrier;
            }
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) RestPosition.Value = Ground(HomePosition);
            All.Add(this);
            if (boxRenderer != null) CombatFx.Tint(boxRenderer, Palette[(int)(NetworkObjectId % (ulong)Palette.Length)]);
            transform.position = RestPosition.Value;
        }

        public override void OnNetworkDespawn() => All.Remove(this);

        void LateUpdate()
        {
            if (!IsSpawned) return;
            switch (State.Value)
            {
                case GiftState.Free:
                    transform.position = RestPosition.Value + Vector3.up * 0.3f;
                    transform.Rotate(0f, 25f * Time.deltaTime, 0f, Space.World);
                    break;
                case GiftState.Carried:
                    var carrier = Carrier;
                    if (carrier != null)
                    {
                        transform.position = carrier.transform.position + Vector3.up * (2.2f + Slot.Value * 0.65f);
                        transform.rotation = carrier.transform.rotation;
                    }
                    break;
                case GiftState.InZone:
                    transform.position = RestPosition.Value;
                    break;
            }
        }

        static readonly RaycastHit[] GroundHits = new RaycastHit[8];

        static Vector3 Ground(Vector3 position)
        {
            int count = Physics.RaycastNonAlloc(position + Vector3.up * 1.2f, Vector3.down, GroundHits, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 result = position;
            for (int i = 0; i < count; i++)
            {
                var hit = GroundHits[i];
                if (hit.collider.GetComponentInParent<HeroAvatar>() != null || hit.collider.GetComponentInParent<Gift>() != null) continue;
                if (hit.distance < best)
                {
                    best = hit.distance;
                    result = hit.point;
                }
            }
            return result;
        }

        public static int CountCarriedBy(HeroAvatar avatar)
        {
            if (avatar == null) return 0;
            int count = 0;
            ulong id = avatar.NetworkObjectId;
            foreach (var gift in All)
            {
                if (gift.State.Value == GiftState.Carried && gift.CarrierId.Value == id) count++;
            }
            return count;
        }

        public static int CountInZone(Team team)
        {
            int count = 0;
            foreach (var gift in All)
            {
                if (gift.State.Value == GiftState.InZone && gift.ZoneTeam.Value == team) count++;
            }
            return count;
        }

        public void ServerSetFree(Vector3 position, bool dropped, double now)
        {
            State.Value = GiftState.Free;
            CarrierId.Value = ulong.MaxValue;
            ZoneTeam.Value = Team.None;
            RestPosition.Value = Ground(position);
            DroppedAt = dropped ? now : 0;
        }

        public void ServerSetCarried(HeroAvatar carrier, int slot)
        {
            State.Value = GiftState.Carried;
            CarrierId.Value = carrier.NetworkObjectId;
            ZoneTeam.Value = Team.None;
            Slot.Value = slot;
            DroppedAt = 0;
        }

        public void ServerSetInZone(Team team, Vector3 position)
        {
            State.Value = GiftState.InZone;
            CarrierId.Value = ulong.MaxValue;
            ZoneTeam.Value = team;
            RestPosition.Value = position;
            DroppedAt = 0;
        }
    }
}

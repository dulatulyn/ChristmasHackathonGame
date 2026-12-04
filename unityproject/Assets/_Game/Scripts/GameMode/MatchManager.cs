using System;
using System.Collections.Generic;
using Christmas.Core;
using Christmas.Heroes;
using Christmas.Net;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.GameMode
{
    public enum MatchPhase : byte
    {
        Warmup,
        Countdown,
        Playing,
        RoundOver,
        MatchOver,
    }

    public class MatchManager : NetworkBehaviour
    {
        const float PickupRadius = 1.7f;
        const float WarmupMinimum = 8f;
        const float MatchOverDuration = 12f;

        [SerializeField] GameRules rules;
        [SerializeField] Gift giftPrefab;

        public static MatchManager Instance { get; private set; }
        public static event Action<Team> RoundEnded;

        public readonly NetworkVariable<MatchPhase> Phase = new();
        public readonly NetworkVariable<double> PhaseEndsAt = new();
        public readonly NetworkVariable<int> Round = new();
        public readonly NetworkVariable<int> RedRounds = new();
        public readonly NetworkVariable<int> BlueRounds = new();
        public readonly NetworkVariable<int> RedGifts = new();
        public readonly NetworkVariable<int> BlueGifts = new();
        public readonly NetworkVariable<Team> LastWinner = new();
        public readonly NetworkVariable<bool> Overtime = new();
        public readonly NetworkVariable<bool> WaitingForPlayers = new(true);
        public readonly NetworkVariable<bool> BotsEnabled = new(true);
        public readonly NetworkVariable<Unity.Collections.FixedString64Bytes> LobbyOwner = new();

        readonly Dictionary<HeroAvatar, float> stealProgress = new();
        double warmupStartedAt;

        public GameRules Rules => rules;
        public double Now => NetworkManager != null && NetworkManager.IsListening ? NetworkManager.ServerTime.Time : Time.timeAsDouble;
        public float PhaseRemaining => Mathf.Max(0f, (float)(PhaseEndsAt.Value - Now));

        public static bool MovementLocked => Instance != null && Instance.Phase.Value == MatchPhase.Countdown;
        public static bool CombatLocked => Instance != null && Instance.Phase.Value is MatchPhase.Countdown or MatchPhase.RoundOver or MatchPhase.MatchOver;

        public float StealProgressFor(HeroAvatar avatar) =>
            stealProgress.TryGetValue(avatar, out float progress) && rules.stealTime > 0f ? progress / rules.stealTime : 0f;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (!IsServer) return;
            SpawnGifts();
            EnterWarmup();
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
        }

        void SpawnGifts()
        {
            var points = GiftSpawnPoint.All;
            int count = Mathf.Min(rules.giftsOnMap, points.Count);
            for (int i = 0; i < count; i++)
            {
                Vector3 home = points[i].transform.position;
                var gift = Instantiate(giftPrefab, home, Quaternion.identity);
                gift.HomePosition = home;
                gift.NetworkObject.Spawn(true);
            }
        }

        [Rpc(SendTo.Server)]
        public void SetBotsRpc(bool enabled, RpcParams rpcParams = default)
        {
            BotsEnabled.Value = enabled;
            if (enabled) return;
            foreach (var session in PlayerSession.All)
            {
                if (session != null && session.OwnerClientId == rpcParams.Receive.SenderClientId && !session.IsBot.Value)
                {
                    if (LobbyOwner.Value.Length == 0) LobbyOwner.Value = session.Nickname.Value.ToString();
                    break;
                }
            }
        }

        void ResetLobbyIfEmpty()
        {
            if (BotsEnabled.Value && LobbyOwner.Value.Length == 0) return;
            foreach (var session in PlayerSession.All)
                if (session != null && !session.IsBot.Value) return;
            BotsEnabled.Value = true;
            LobbyOwner.Value = default;
        }

        void Update()
        {
            if (!IsServer || !IsSpawned) return;
            ResetLobbyIfEmpty();
            double now = Now;

            switch (Phase.Value)
            {
                case MatchPhase.Warmup:
                    TickGifts(now);
                    int players = CountActivePlayers();
                    bool bothTeams = HasPlayers(Team.Red) && HasPlayers(Team.Blue);
                    WaitingForPlayers.Value = players == 0;
                    if (players > 0 && now - warmupStartedAt > WarmupMinimum && (bothTeams || now - warmupStartedAt > 20f))
                        StartMatch();
                    break;

                case MatchPhase.Countdown:
                    if (now >= PhaseEndsAt.Value) SetPhase(MatchPhase.Playing, rules.roundDuration);
                    break;

                case MatchPhase.Playing:
                    TickGifts(now);
                    if (Overtime.Value)
                    {
                        if (RedGifts.Value != BlueGifts.Value) EndRound(RedGifts.Value > BlueGifts.Value ? Team.Red : Team.Blue);
                        else if (now >= PhaseEndsAt.Value) EndRound(Team.None);
                    }
                    else if (now >= PhaseEndsAt.Value)
                    {
                        if (RedGifts.Value == BlueGifts.Value && rules.overtimeDuration > 0f)
                        {
                            Overtime.Value = true;
                            PhaseEndsAt.Value = now + rules.overtimeDuration;
                        }
                        else
                        {
                            EndRound(RedGifts.Value == BlueGifts.Value ? Team.None : RedGifts.Value > BlueGifts.Value ? Team.Red : Team.Blue);
                        }
                    }
                    break;

                case MatchPhase.RoundOver:
                    if (now < PhaseEndsAt.Value) break;
                    if (RedRounds.Value >= rules.roundsToWin || BlueRounds.Value >= rules.roundsToWin) SetPhase(MatchPhase.MatchOver, MatchOverDuration);
                    else StartRound();
                    break;

                case MatchPhase.MatchOver:
                    if (now >= PhaseEndsAt.Value) StartMatch();
                    break;
            }
        }

        public void ServerForceStart()
        {
            if (IsServer && Phase.Value == MatchPhase.Warmup) StartMatch();
        }

        void EnterWarmup()
        {
            warmupStartedAt = Now;
            SetPhase(MatchPhase.Warmup, 0f);
        }

        void StartMatch()
        {
            RedRounds.Value = 0;
            BlueRounds.Value = 0;
            Round.Value = 0;
            LastWinner.Value = Team.None;
            foreach (var session in PlayerSession.All)
            {
                session.Kills.Value = 0;
                session.Deaths.Value = 0;
                session.GiftsDelivered.Value = 0;
            }
            StartRound();
        }

        void StartRound()
        {
            Round.Value++;
            Overtime.Value = false;
            stealProgress.Clear();
            ResetGifts();
            ResetHeroes();
            SetPhase(MatchPhase.Countdown, rules.preRoundCountdown);
        }

        void EndRound(Team winner)
        {
            LastWinner.Value = winner;
            if (winner == Team.Red) RedRounds.Value++;
            else if (winner == Team.Blue) BlueRounds.Value++;
            SetPhase(MatchPhase.RoundOver, rules.postRoundDelay);
            RoundEnded?.Invoke(winner);
        }

        void SetPhase(MatchPhase phase, float duration)
        {
            Phase.Value = phase;
            PhaseEndsAt.Value = Now + duration;
        }

        void ResetGifts()
        {
            foreach (var gift in Gift.All) gift.ServerSetFree(gift.HomePosition, false, Now);
            RecountZones();
        }

        void ResetHeroes()
        {
            foreach (var avatar in HeroAvatar.All)
            {
                var point = TeamSpawnPoint.Pick(avatar.Team.Value);
                if (point == null) continue;
                avatar.Status.ServerClear();
                avatar.Abilities.ServerEndState();
                avatar.Abilities.ServerResetCooldowns();
                avatar.ServerTeleport(TeamSpawnPoint.Jitter(point.position), point.rotation);
                avatar.Health.ServerRevive();
            }
        }

        void TickGifts(double now)
        {
            foreach (var gift in Gift.All)
            {
                switch (gift.State.Value)
                {
                    case GiftState.Free:
                        if (gift.DroppedAt > 0 && now - gift.DroppedAt > rules.droppedGiftResetTime)
                        {
                            gift.ServerSetFree(gift.HomePosition, false, now);
                            break;
                        }
                        TryPickup(gift);
                        break;

                    case GiftState.Carried:
                        var carrier = gift.Carrier;
                        if (carrier == null || !carrier.IsSpawned || !carrier.Health.IsAlive)
                        {
                            Vector3 dropAt = carrier != null ? GroundPoint(carrier.transform.position) : gift.HomePosition;
                            gift.ServerSetFree(dropAt + UnityEngine.Random.insideUnitSphere.WithY(0f) * 0.8f, true, now);
                            break;
                        }
                        var zone = GiftZone.For(carrier.Team.Value);
                        if (zone != null && zone.Contains(carrier.transform.position))
                        {
                            gift.ServerSetInZone(carrier.Team.Value, zone.SlotPosition(Gift.CountInZone(carrier.Team.Value)));
                            if (carrier.TryGetSession(out var session)) session.GiftsDelivered.Value++;
                        }
                        break;
                }
            }

            TickSteals();
            RecountZones();
        }

        void TryPickup(Gift gift)
        {
            foreach (var avatar in HeroAvatar.All)
            {
                if (!avatar.Health.IsAlive || avatar.Definition == null) continue;
                int carried = Gift.CountCarriedBy(avatar);
                if (carried >= avatar.Definition.giftCapacity) continue;
                Vector3 offset = avatar.transform.position - gift.RestPosition.Value;
                if (Mathf.Abs(offset.y) > 2.2f) continue;
                offset.y = 0f;
                if (offset.sqrMagnitude > PickupRadius * PickupRadius) continue;
                gift.ServerSetCarried(avatar, carried);
                return;
            }
        }

        void TickSteals()
        {
            if (!rules.canStealFromEnemyZone) return;
            foreach (var avatar in HeroAvatar.All)
            {
                var enemyZone = GiftZone.For(avatar.Team.Value.Opponent());
                bool stealing = avatar.Health.IsAlive && avatar.Definition != null && enemyZone != null
                    && enemyZone.Contains(avatar.transform.position)
                    && Gift.CountInZone(enemyZone.team) > 0
                    && Gift.CountCarriedBy(avatar) < avatar.Definition.giftCapacity;

                if (!stealing)
                {
                    stealProgress.Remove(avatar);
                    continue;
                }

                stealProgress.TryGetValue(avatar, out float progress);
                progress += Time.deltaTime;
                if (progress >= rules.stealTime)
                {
                    progress = 0f;
                    var gift = Gift.All.FindLast(g => g.State.Value == GiftState.InZone && g.ZoneTeam.Value == enemyZone.team);
                    if (gift != null) gift.ServerSetCarried(avatar, Gift.CountCarriedBy(avatar));
                }
                stealProgress[avatar] = progress;
            }
        }

        void RecountZones()
        {
            int red = Gift.CountInZone(Team.Red);
            int blue = Gift.CountInZone(Team.Blue);
            if (RedGifts.Value != red) RedGifts.Value = red;
            if (BlueGifts.Value != blue) BlueGifts.Value = blue;
        }

        static int CountActivePlayers()
        {
            int count = 0;
            foreach (var avatar in HeroAvatar.All)
            {
                if (!avatar.IsBot.Value) count++;
            }
            return count;
        }

        static bool HasPlayers(Team team) => HeroAvatar.All.Exists(a => a.Team.Value == team);

        static Vector3 GroundPoint(Vector3 position)
        {
            return Physics.Raycast(position + Vector3.up, Vector3.down, out var hit, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.point
                : position;
        }
    }

    static class VectorExtensions
    {
        public static Vector3 WithY(this Vector3 v, float y) => new(v.x, y, v.z);
    }
}

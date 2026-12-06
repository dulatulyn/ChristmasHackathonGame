using System;
using System.Collections.Generic;
using Christmas.Combat;
using Christmas.Core;
using Christmas.Heroes;
using Christmas.Net;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.GameMode
{
    public enum GameModeKind : byte
    {
        Gifts,
        Deathmatch,
        Snowball,
    }

    public enum MatchPhase : byte
    {
        Warmup,
        Countdown,
        Playing,
        RoundOver,
        MatchOver,
    }

    public partial class MatchManager : NetworkBehaviour
    {
        const float PickupRadius = 1.7f;
        const float WarmupMinimum = 8f;
        const float QuickWarmupMinimum = 4f;
        const float QuickRoundDuration = 75f;
        const float QuickDeathmatchDuration = 120f;
        const int QuickKillTarget = 10;
        const float MatchOverDuration = 15f;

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
        public readonly NetworkVariable<GameModeKind> Mode = new();
        public readonly NetworkVariable<Unity.Collections.FixedString64Bytes> RoomName = new();
        public readonly NetworkVariable<Team> MatchWinner = new();
        public readonly NetworkVariable<Unity.Collections.FixedString64Bytes> MatchWinnerName = new();
        public readonly NetworkVariable<int> RedTotal = new();
        public readonly NetworkVariable<int> BlueTotal = new();
        public readonly NetworkVariable<int> MatchNumber = new();
        public readonly NetworkVariable<bool> Quick = new();

        public static GameModeKind PendingMode { get; set; } = GameModeKind.Gifts;
        public static bool PendingBots { get; set; } = true;
        public static bool PendingQuick { get; set; }
        public static bool IsDeathmatch => Instance != null && Instance.Mode.Value == GameModeKind.Deathmatch;
        public int MaxRounds => Quick.Value || Mode.Value == GameModeKind.Snowball ? 1 : Mathf.Max(1, rules.roundsToWin * 2 - 1);
        public int RoundsToWin => Quick.Value || Mode.Value == GameModeKind.Snowball ? 1 : rules.roundsToWin;
        public float RoundDuration => Quick.Value ? QuickRoundDuration : rules.roundDuration;
        public float DeathmatchDuration => Quick.Value ? QuickDeathmatchDuration : rules.deathmatchDuration;
        public int KillTarget => Quick.Value ? QuickKillTarget : rules.deathmatchKillTarget;
        float OvertimeDuration => 0f;

        readonly Dictionary<HeroAvatar, float> stealProgress = new();
        double warmupStartedAt;

        public GameRules Rules => rules;
        public double Now => Core.GameClock.Now;
        public float PhaseRemaining => Mathf.Max(0f, (float)(PhaseEndsAt.Value - Now));

        public static bool MovementLocked => Instance != null && Instance.Phase.Value == MatchPhase.Countdown;
        public static bool CombatLocked => Instance != null && Instance.Phase.Value is MatchPhase.Countdown or MatchPhase.RoundOver or MatchPhase.MatchOver;

        public float StealProgressFor(HeroAvatar avatar) =>
            stealProgress.TryGetValue(avatar, out float progress) && rules.stealTime > 0f ? progress / rules.stealTime : 0f;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (!IsServer) return;
            ConfigureRoom();
            if (Mode.Value == GameModeKind.Gifts) SpawnGifts();
            if (Mode.Value == GameModeKind.Snowball) ServerResetSnowballs();
            CombatUtil.ServerImpact += OnServerImpact;
            EnterWarmup();
        }

        public override void OnNetworkDespawn()
        {
            CombatUtil.ServerImpact -= OnServerImpact;
            if (Instance == this) Instance = null;
        }

        void ConfigureRoom()
        {
            if (Net.NetworkLauncher.IsDedicatedServer)
            {
                string mode = CommandLine.Get("-mode", "gifts");
                Mode.Value = mode == "dm" ? GameModeKind.Deathmatch : mode == "snow" ? GameModeKind.Snowball : GameModeKind.Gifts;
                string bots = CommandLine.Get("-bots");
                if (!string.IsNullOrEmpty(bots)) BotsEnabled.Value = bots != "0";
                if (CommandLine.Has("-nobots")) BotsEnabled.Value = false;
                RoomName.Value = new Unity.Collections.FixedString64Bytes(Truncate(CommandLine.Get("-name", ""), 40));
                LobbyOwner.Value = new Unity.Collections.FixedString64Bytes(Truncate(CommandLine.Get("-owner", ""), 30));
                Quick.Value = CommandLine.Get("-quick", "0") == "1";
            }
            else
            {
                Mode.Value = PendingMode;
                BotsEnabled.Value = PendingBots;
                Quick.Value = PendingQuick;
            }
        }

        static string Truncate(string value, int length)
        {
            value ??= "";
            return value.Length > length ? value[..length] : value;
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

        void Update()
        {
            if (!IsServer || !IsSpawned) return;
            double now = Now;
            if (Mode.Value == GameModeKind.Snowball) TickSnowball(now);
            else TickHorse(now);
            if (Phase.Value != MatchPhase.Warmup && Phase.Value != MatchPhase.MatchOver && CountActivePlayers() == 0)
            {
                EnterWarmup();
                return;
            }

            switch (Phase.Value)
            {
                case MatchPhase.Warmup:
                    if (Mode.Value == GameModeKind.Gifts) TickGifts(now);
                    int players = CountActivePlayers();
                    bool bothTeams = Mode.Value != GameModeKind.Gifts ? HeroAvatar.All.Count > 1 : HasPlayers(Team.Red) && HasPlayers(Team.Blue);
                    WaitingForPlayers.Value = players == 0;
                    if (players > 0 && now - warmupStartedAt > (Quick.Value ? QuickWarmupMinimum : WarmupMinimum) && (bothTeams || now - warmupStartedAt > 20f))
                        StartMatch();
                    break;

                case MatchPhase.Countdown:
                    if (now >= PhaseEndsAt.Value) SetPhase(MatchPhase.Playing, Mode.Value == GameModeKind.Deathmatch ? DeathmatchDuration : Mode.Value == GameModeKind.Snowball ? SnowballDuration : RoundDuration);
                    break;

                case MatchPhase.Playing when Mode.Value == GameModeKind.Snowball:
                    if (now >= PhaseEndsAt.Value) EndSnowball();
                    break;

                case MatchPhase.Playing when Mode.Value == GameModeKind.Deathmatch:
                    if (now >= PhaseEndsAt.Value || TopKills(out _) >= KillTarget) EndDeathmatch();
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
                        if (RedGifts.Value == BlueGifts.Value && OvertimeDuration > 0f)
                        {
                            Overtime.Value = true;
                            PhaseEndsAt.Value = now + OvertimeDuration;
                        }
                        else
                        {
                            EndRound(RedGifts.Value == BlueGifts.Value ? Team.None : RedGifts.Value > BlueGifts.Value ? Team.Red : Team.Blue);
                        }
                    }
                    break;

                case MatchPhase.RoundOver:
                    if (now < PhaseEndsAt.Value) break;
                    if (RedRounds.Value >= RoundsToWin || BlueRounds.Value >= RoundsToWin || Round.Value >= MaxRounds) EndMatch();
                    else StartRound();
                    break;

                case MatchPhase.MatchOver:
                    if (now >= PhaseEndsAt.Value) EnterWarmup();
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
            Overtime.Value = false;
            SetPhase(MatchPhase.Warmup, 0f);
        }

        void EndMatch()
        {
            Team winner = RedRounds.Value > BlueRounds.Value ? Team.Red
                : BlueRounds.Value > RedRounds.Value ? Team.Blue
                : RedTotal.Value > BlueTotal.Value ? Team.Red
                : BlueTotal.Value > RedTotal.Value ? Team.Blue
                : Team.None;
            MatchWinner.Value = winner;
            MatchWinnerName.Value = default;
            SetPhase(MatchPhase.MatchOver, MatchOverDuration);
        }

        void EndDeathmatch()
        {
            TopKills(out var best);
            MatchWinner.Value = Team.None;
            MatchWinnerName.Value = new Unity.Collections.FixedString64Bytes(best != null ? Truncate(best.DisplayName, 30) : "");
            SetPhase(MatchPhase.MatchOver, MatchOverDuration);
        }

        static int TopKills(out PlayerSession best)
        {
            best = null;
            int top = -1;
            foreach (var session in PlayerSession.All)
            {
                if (session == null || !session.HasHero.Value) continue;
                if (session.Kills.Value > top || (session.Kills.Value == top && best != null && session.Deaths.Value < best.Deaths.Value))
                {
                    top = session.Kills.Value;
                    best = session;
                }
            }
            return Mathf.Max(0, top);
        }

        void StartMatch()
        {
            RedRounds.Value = 0;
            BlueRounds.Value = 0;
            RedTotal.Value = 0;
            BlueTotal.Value = 0;
            Round.Value = 0;
            MatchNumber.Value++;
            MatchWinner.Value = Team.None;
            MatchWinnerName.Value = default;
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
            if (Mode.Value == GameModeKind.Snowball) ServerResetSnowballs();
            bool intro = Round.Value == 1 && Mode.Value != GameModeKind.Deathmatch;
            SetPhase(MatchPhase.Countdown, rules.preRoundCountdown + (intro ? IntroDuration : 0f));
        }

        void EndRound(Team winner)
        {
            LastWinner.Value = winner;
            RedTotal.Value += RedGifts.Value;
            BlueTotal.Value += BlueGifts.Value;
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
                if (!SpawnLocator.Pick(avatar.Team.Value, avatar, out var position, out var rotation)) continue;
                avatar.Status.ServerClear();
                avatar.Abilities.ServerEndState();
                avatar.Abilities.ServerResetCooldowns();
                avatar.ServerTeleport(position, rotation);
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

using System;
using System.Collections.Generic;
using Christmas.Core;
using Christmas.Heroes;
using Unity.Collections;
using Unity.Netcode;

namespace Christmas.Net
{
    public class PlayerSession : NetworkBehaviour
    {
        public static readonly List<PlayerSession> All = new();
        public static PlayerSession Local { get; private set; }
        public static event Action<PlayerSession> Added;
        public static event Action<PlayerSession> Removed;
        public static event Action<PlayerSession> HeroRequested;
        public event Action<HeroId> HeroRejected;

        public readonly NetworkVariable<FixedString32Bytes> Nickname = new();
        public readonly NetworkVariable<Team> Team = new();
        public readonly NetworkVariable<HeroId> Hero = new();
        public readonly NetworkVariable<bool> HasHero = new();
        public readonly NetworkVariable<bool> IsBot = new();
        public readonly NetworkVariable<int> Kills = new();
        public readonly NetworkVariable<int> Deaths = new();
        public readonly NetworkVariable<int> GiftsDelivered = new();

        public event Action Changed;

        public bool IsLocalHuman => IsOwner && !IsBot.Value;
        public string DisplayName => Nickname.Value.ToString();

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            Nickname.OnValueChanged += OnAnyChanged;
            Team.OnValueChanged += OnAnyChanged;
            Hero.OnValueChanged += OnAnyChanged;
            HasHero.OnValueChanged += OnAnyChanged;

            if (IsServer) ApplyPendingBot();
            if (IsServer && Team.Value == Core.Team.None) Team.Value = PickBalancedTeam(this);
            if (IsLocalHuman)
            {
                Local = this;
                SubmitNicknameRpc(LocalProfile.Nickname);
            }

            Added?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            Nickname.OnValueChanged -= OnAnyChanged;
            Team.OnValueChanged -= OnAnyChanged;
            Hero.OnValueChanged -= OnAnyChanged;
            HasHero.OnValueChanged -= OnAnyChanged;
            if (Local == this) Local = null;
            Removed?.Invoke(this);
        }

        (string nickname, Team team, HeroId hero)? pendingBot;

        public void ServerSetupBot(string nickname, Team team, HeroId hero) => pendingBot = (nickname, team, hero);

        void ApplyPendingBot()
        {
            if (pendingBot is not { } bot) return;
            IsBot.Value = true;
            Nickname.Value = new FixedString32Bytes(bot.nickname);
            Team.Value = bot.team;
            Hero.Value = bot.hero;
            HasHero.Value = true;
            pendingBot = null;
        }

        [Rpc(SendTo.Server)]
        void SubmitNicknameRpc(FixedString32Bytes nickname)
        {
            Nickname.Value = new FixedString32Bytes(LocalProfile.Sanitize(nickname.ToString()));
        }

        [Rpc(SendTo.Server)]
        public void RequestHeroRpc(HeroId hero)
        {
            if (!IsHeroAllowed(hero, Team.Value))
            {
                HeroRejectedRpc(hero);
                return;
            }
            var holder = HolderOf(hero, Team.Value, this);
            if (holder != null)
            {
                if (!holder.IsBot.Value)
                {
                    HeroRejectedRpc(hero);
                    return;
                }
                Hero.Value = hero;
                holder.ServerReassignBotHero();
            }
            Hero.Value = hero;
            HasHero.Value = true;
            HeroRequested?.Invoke(this);
        }

        [Rpc(SendTo.Owner)]
        void HeroRejectedRpc(HeroId hero) => HeroRejected?.Invoke(hero);

        [Rpc(SendTo.Server)]
        public void RequestTeamRpc(Team team)
        {
            if (team == Team.Value || team == Core.Team.None) return;
            if (CountTeam(team, this) >= CountTeam(Team.Value, this) + 1) return;
            Team.Value = team;
            if (!HasHero.Value) return;
            var holder = HolderOf(Hero.Value, team, this);
            if (IsHeroAllowed(Hero.Value, team) && (holder == null || holder.IsBot.Value))
            {
                if (holder != null) holder.ServerReassignBotHero();
                HeroRequested?.Invoke(this);
                return;
            }
            HasHero.Value = false;
            if (GameMode.AvatarSpawner.Instance != null) GameMode.AvatarSpawner.Instance.Despawn(this);
        }

        public void ServerReassignBotHero()
        {
            if (!IsServer || !IsBot.Value) return;
            if (!TryPickFreeHero(Team.Value, this, out var hero)) return;
            Hero.Value = hero;
            HeroRequested?.Invoke(this);
        }

        public static bool IsHeroAllowed(HeroId hero, Team team)
        {
            if (GameMode.MatchManager.IsDeathmatch || GameMode.MatchManager.IsSnowball) return true;
            if (hero == HeroId.MouseKing && team == Core.Team.Blue) return false;
            if (hero == HeroId.Nutcracker && team == Core.Team.Red) return false;
            return true;
        }

        public static PlayerSession HolderOf(HeroId hero, Team team, PlayerSession except)
        {
            if (GameMode.MatchManager.IsDeathmatch) return null;
            foreach (var session in All)
            {
                if (session != null && session != except && session.HasHero.Value && session.Team.Value == team && session.Hero.Value == hero) return session;
            }
            return null;
        }

        public static bool TryPickFreeHero(Team team, PlayerSession except, out HeroId hero)
        {
            var options = new List<HeroId>();
            foreach (HeroId candidate in Enum.GetValues(typeof(HeroId)))
            {
                if (IsHeroAllowed(candidate, team) && HolderOf(candidate, team, except) == null) options.Add(candidate);
            }
            hero = options.Count > 0 ? options[UnityEngine.Random.Range(0, options.Count)] : HeroId.Snowman;
            return options.Count > 0;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        public void VoiceToServerRpc(byte[] data)
        {
            if (data == null || data.Length == 0 || data.Length > 2048) return;
            var targets = new List<ulong>();
            bool everyone = GameMode.MatchManager.IsDeathmatch;
            foreach (var session in All)
            {
                if (session == null || session == this || session.IsBot.Value) continue;
                if (!everyone && session.Team.Value != Team.Value) continue;
                if (session.OwnerClientId == NetworkManager.ServerClientId && !NetworkManager.IsHost) continue;
                targets.Add(session.OwnerClientId);
            }
            if (targets.Count == 0) return;
            VoiceToClientsRpc(OwnerClientId, data, RpcTarget.Group(targets, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable)]
        void VoiceToClientsRpc(ulong speaker, byte[] data, RpcParams rpcParams = default) => VoiceChat.Receive(speaker, data);

        void OnAnyChanged<T>(T previous, T current) => Changed?.Invoke();

        static Team PickBalancedTeam(PlayerSession joining)
        {
            if (GameMode.MatchManager.IsSnowball)
            {
                var best = Core.Team.Red;
                int fewest = int.MaxValue;
                foreach (var candidate in TeamExtensions.SnowTeams)
                {
                    int humans = 0;
                    foreach (var session in All)
                        if (session != joining && !session.IsBot.Value && session.Team.Value == candidate) humans++;
                    if (humans >= fewest) continue;
                    fewest = humans;
                    best = candidate;
                }
                return best;
            }
            int red = CountTeam(Core.Team.Red, joining);
            int blue = CountTeam(Core.Team.Blue, joining);
            return blue < red ? Core.Team.Blue : Core.Team.Red;
        }

        static int CountTeam(Team team, PlayerSession except)
        {
            int count = 0;
            foreach (var session in All)
            {
                if (session != except && session.Team.Value == team) count++;
            }
            return count;
        }
    }
}

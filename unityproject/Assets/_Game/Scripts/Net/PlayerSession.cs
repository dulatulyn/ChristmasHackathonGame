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
            Hero.Value = hero;
            HasHero.Value = true;
            HeroRequested?.Invoke(this);
        }

        [Rpc(SendTo.Server)]
        public void RequestTeamRpc(Team team)
        {
            if (team == Team.Value || team == Core.Team.None) return;
            if (CountTeam(team, this) >= CountTeam(Team.Value, this) + 1) return;
            Team.Value = team;
            if (HasHero.Value) HeroRequested?.Invoke(this);
        }

        void OnAnyChanged<T>(T previous, T current) => Changed?.Invoke();

        static Team PickBalancedTeam(PlayerSession joining)
        {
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

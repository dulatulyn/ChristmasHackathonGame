using System.Collections.Generic;
using System.Linq;
using Christmas.Core;
using Christmas.GameMode;
using Christmas.Heroes;
using Christmas.Net;
using Unity.AI.Navigation;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.Bots
{
    public class BotManager : MonoBehaviour
    {
        static readonly string[] Names =
        {
            "Буран", "Метель", "Пряник", "Сосулька", "Снежок", "Аяз", "Мандарин", "Хлопушка", "Шишка", "Ақша",
        };

        [SerializeField] GameRules rules;
        [SerializeField] NavMeshSurface navMesh;

        readonly List<PlayerSession> bots = new();
        float nextBalance;
        bool navMeshBuilt;

        public static BotManager Instance { get; private set; }
        public bool Enabled { get; set; } = true;

        void Awake()
        {
            Instance = this;
            if (CommandLine.Has("-nobots")) Enabled = false;
        }

        void Update()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer || !manager.IsListening) return;

            if (!navMeshBuilt && navMesh != null)
            {
                navMesh.BuildNavMesh();
                navMeshBuilt = true;
            }

            if (Time.time < nextBalance) return;
            nextBalance = Time.time + 1.5f;
            bots.RemoveAll(b => b == null || !b.IsSpawned);

            bool roomAllowsBots = MatchManager.Instance == null || !MatchManager.Instance.IsSpawned || MatchManager.Instance.BotsEnabled.Value;
            bool fill = Enabled && roomAllowsBots && (rules == null || rules.fillEmptySlotsWithBots) && HasHumanPlayer();
            int perTeam = rules != null ? rules.playersPerTeam : 3;
            foreach (var team in new[] { Team.Red, Team.Blue })
            {
                int humans = PlayerSession.All.Count(s => !s.IsBot.Value && s.Team.Value == team && s.HasHero.Value);
                int wanted = fill ? Mathf.Max(0, perTeam - humans) : 0;
                var teamBots = bots.Where(b => b.Team.Value == team).ToList();

                for (int i = teamBots.Count; i < wanted; i++) SpawnBot(team);
                for (int i = wanted; i < teamBots.Count; i++) RemoveBot(teamBots[i]);
            }
        }

        static bool HasHumanPlayer() => PlayerSession.All.Any(s => !s.IsBot.Value && s.HasHero.Value);

        void SpawnBot(Team team)
        {
            var manager = NetworkManager.Singleton;
            var prefab = manager.NetworkConfig.PlayerPrefab;
            if (prefab == null || AvatarSpawner.Instance == null) return;

            var taken = PlayerSession.All.Where(s => s.Team.Value == team && s.HasHero.Value).Select(s => s.Hero.Value).ToHashSet();
            var options = System.Enum.GetValues(typeof(HeroId)).Cast<HeroId>().Where(h => !taken.Contains(h)).ToList();
            if (options.Count == 0) options = System.Enum.GetValues(typeof(HeroId)).Cast<HeroId>().ToList();
            var hero = options[Random.Range(0, options.Count)];

            string name = $"Бот {Names[Random.Range(0, Names.Length)]}";
            var go = Instantiate(prefab);
            var session = go.GetComponent<PlayerSession>();
            session.ServerSetupBot(name, team, hero);
            session.NetworkObject.Spawn(true);
            AvatarSpawner.Instance.Spawn(session);
            bots.Add(session);
        }

        void RemoveBot(PlayerSession bot)
        {
            if (AvatarSpawner.Instance != null) AvatarSpawner.Instance.Despawn(bot);
            if (bot.IsSpawned) bot.NetworkObject.Despawn(true);
            bots.Remove(bot);
        }
    }
}

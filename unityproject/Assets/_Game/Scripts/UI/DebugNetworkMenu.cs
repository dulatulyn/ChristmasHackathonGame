using Christmas.Core;
using Christmas.Heroes;
using Christmas.Net;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.UI
{
    public class DebugNetworkMenu : MonoBehaviour
    {
        [SerializeField] HeroRoster roster;

        string nickname;
        string address = string.Empty;
        string status = string.Empty;
        bool open = true;
        Vector2 scroll;

        string autoHero;
        bool closeOnSpawn;

        void Start()
        {
            nickname = LocalProfile.Nickname;
            string nickParam = ServerEndpoint.GetPageParam("nick");
            if (!string.IsNullOrEmpty(nickParam)) SaveNicknameValue(nickParam);
            autoHero = ServerEndpoint.GetPageParam("hero");
            if (!string.IsNullOrEmpty(ServerEndpoint.GetPageParam("join")) && NetworkLauncher.Instance != null && !NetworkLauncher.IsDedicatedServer)
                NetworkLauncher.Instance.StartClient();
            var manager = NetworkManager.Singleton;
            if (manager != null)
            {
                manager.OnClientDisconnectCallback += OnClientDisconnect;
                manager.OnTransportFailure += () => status = "Ошибка транспорта";
            }
        }

        void OnClientDisconnect(ulong clientId)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || manager.IsServer) return;
            status = string.IsNullOrEmpty(manager.DisconnectReason) ? "Отключено от сервера" : manager.DisconnectReason;
        }

        void Update()
        {
            if (!string.IsNullOrEmpty(autoHero) && PlayerSession.Local != null && System.Enum.TryParse(autoHero, true, out HeroId hero))
            {
                PlayerSession.Local.RequestHeroRpc(hero);
                autoHero = null;
                closeOnSpawn = true;
            }
            if (closeOnSpawn && HeroAvatar.Local != null)
            {
                closeOnSpawn = false;
                open = false;
            }

            bool inGame = HeroAvatar.Local != null;
            if (inGame && GameInput.MenuPressed) open = !open;
            if (!inGame) open = true;
            GameInput.GameplayBlocked = open;
        }

        void OnGUI()
        {
            GameFonts.ApplyToGui();
            if (!open)
            {
                GUI.Label(new Rect(12, 8, 400, 24), "Esc — меню");
                return;
            }

            var manager = NetworkManager.Singleton;
            var launcher = NetworkLauncher.Instance;
            float scale = Mathf.Max(1f, Screen.height / 820f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUILayout.BeginArea(new Rect(16, 16, 380, Screen.height / scale - 32), GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);

            if (manager == null || launcher == null)
            {
                GUILayout.Label("NetworkManager не найден");
            }
            else if (!manager.IsListening)
            {
                DrawConnect(launcher);
            }
            else
            {
                DrawSession(manager, launcher);
            }

            if (!string.IsNullOrEmpty(status)) GUILayout.Label(status);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawConnect(NetworkLauncher launcher)
        {
            GUILayout.Label("Новогодний шутер — тестовое меню");
            GUILayout.Label("Ник");
            nickname = GUILayout.TextField(nickname, LocalProfile.MaxNicknameLength);
            GUILayout.Label("Сервер host:port (пусто — по умолчанию)");
            address = GUILayout.TextField(address);

            if (GUILayout.Button("Подключиться", GUILayout.Height(32)))
            {
                SaveNickname();
                status = launcher.StartClient(address) ? string.Empty : "Не удалось начать подключение";
            }
            if (GUILayout.Button("Играть с ботами", GUILayout.Height(40)))
            {
                SaveNickname();
                status = launcher.StartHost() ? string.Empty : "Не удалось запустить хост";
            }
            if (GUILayout.Button("Только сервер"))
            {
                status = launcher.StartServer() ? string.Empty : "Не удалось запустить сервер";
            }
        }

        void DrawSession(NetworkManager manager, NetworkLauncher launcher)
        {
            string mode = manager.IsHost ? "Хост" : manager.IsServer ? "Сервер" : "Клиент";
            GUILayout.Label($"{mode} · {launcher.LastEndpoint}");
            if (manager.IsServer) GUILayout.Label($"Подключено: {manager.ConnectedClientsIds.Count}");

            var session = PlayerSession.Local;
            if (session == null)
            {
                if (manager.IsClient) GUILayout.Label("Подключение...");
            }
            else
            {
                GUILayout.Label($"Команда: {session.Team.Value.DisplayName()}");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Team.Red.DisplayName())) session.RequestTeamRpc(Team.Red);
                if (GUILayout.Button(Team.Blue.DisplayName())) session.RequestTeamRpc(Team.Blue);
                GUILayout.EndHorizontal();

                GUILayout.Label("Выбор героя");
                foreach (var hero in roster.heroes)
                {
                    if (hero == null) continue;
                    string label = $"{hero.displayName.ru} · {hero.role} · HP {hero.maxHealth} · DPS {hero.primary.DamagePerSecond:0}";
                    if (GUILayout.Button(label, GUILayout.Height(28)))
                    {
                        session.RequestHeroRpc(hero.id);
                        closeOnSpawn = true;
                    }
                }

                GUILayout.Space(8);
                GUILayout.Label("Игроки");
                foreach (var other in PlayerSession.All)
                {
                    string hero = other.HasHero.Value ? roster.Get(other.Hero.Value)?.displayName.ru : "выбирает";
                    GUILayout.Label($"{other.Team.Value.DisplayName()} · {other.DisplayName} · {hero}");
                }
            }

            var match = GameMode.MatchManager.Instance;
            if (manager.IsServer && match != null && match.Phase.Value == GameMode.MatchPhase.Warmup && GUILayout.Button("Начать матч", GUILayout.Height(30)))
                match.ServerForceStart();
            if (HeroAvatar.Local != null && GUILayout.Button("Вернуться в игру", GUILayout.Height(30))) open = false;
            if (GUILayout.Button("Отключиться")) launcher.Stop();
        }

        void SaveNickname() => SaveNicknameValue(nickname);

        void SaveNicknameValue(string value)
        {
            LocalProfile.Nickname = value;
            nickname = LocalProfile.Nickname;
        }
    }
}

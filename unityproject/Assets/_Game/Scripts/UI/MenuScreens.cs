using System;
using System.Collections.Generic;
using Christmas.Bots;
using Christmas.Core;
using Christmas.Heroes;
using Christmas.Net;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace Christmas.UI
{
    public class MenuScreens : MonoBehaviour
    {
        enum Screen
        {
            None,
            Main,
            Connecting,
            Server,
            Rooms,
            HeroSelect,
            Pause,
            Results,
            CreateLobby,
        }

        class HeroCard
        {
            public HeroDefinition Definition;
            public RectTransform Root;
            public Image Border;
            public RawImage Portrait;
            public Text Name;
            public Text Role;
            public Text Lock;
            public CanvasGroup Group;
        }

        class RoomRow
        {
            public RectTransform Root;
            public Text Name;
            public Text Info;
            public Text Players;
            public Button Join;
            public CanvasGroup Group;
            public RoomEntry Entry;
        }

        [SerializeField] HeroRoster roster;

        readonly List<(Text label, string key)> localized = new();
        readonly List<HeroCard> cards = new();
        readonly Dictionary<Screen, RectTransform> screens = new();

        RectTransform root;
        InputField nickname;
        readonly List<RoomRow> roomRows = new();
        Text roomsStatus;
        Text roomsEmpty;
        bool browsingRooms;
        bool pendingQuickPlay;
        int pendingRoom = -1;
        float nextRoomRefresh;
        bool leaving;
        Text botsToggleLabel;
        Text sensitivityLabel;
        Text volumeLabel;
        Text musicLabel;
        Text resultsTitle;
        Text resultsScore;
        Text resultsTable;
        Text resultsFooter;
        int dismissedMatch = -1;
        bool creatingLobby;
        InputField lobbyName;
        int lobbyMode;
        static readonly string[] LobbyModes = { "snow", "gifts", "dm" };
        static readonly string[] LobbyModeLabels = { "mode_snow", "mode_gifts", "mode_dm" };
        bool lobbyBots = true;
        bool lobbyQuick;
        Text lobbyQuickLabel;
        Text quickLabel;
        Text resultsWish;
        Text lobbyModeLabel;
        Text lobbyBotsLabel;
        Text lobbyStatus;
        Text heroStatus;
        bool heroHooked;
        Text status;
        Text serverInfo;
        Text detailName;
        Text detailTagline;
        Text detailStats;
        readonly Image[] detailIcons = new Image[3];
        readonly Text[] detailAbilities = new Text[3];
        Image redTeamButton;
        Image blueTeamButton;
        GameHud hud;

        Screen current = Screen.None;
        bool paused;
        bool choosingHero;
        float waitSpawnUntil;
        HeroId selected;
        string autoHero;
        float orbitAngle;

        void Start()
        {
            hud = FindAnyObjectByType<GameHud>();
            Build();
            Localization.Changed += OnLanguageChanged;
            RefreshTexts();

            var manager = NetworkManager.Singleton;
            if (manager != null) manager.OnClientDisconnectCallback += OnClientDisconnect;

            string nick = ServerEndpoint.GetPageParam("nick");
            if (!string.IsNullOrEmpty(nick)) SetNickname(nick);
            autoHero = ServerEndpoint.GetPageParam("hero");
            if (NetworkLauncher.IsDedicatedServer) return;

            var directory = NetworkLauncher.Instance != null ? RoomDirectory.Ensure(NetworkLauncher.Instance.Settings) : null;
            if (directory != null) directory.Updated += OnRoomsUpdated;
            string server = ServerEndpoint.GetPageParam("server");
            string roomParam = ServerEndpoint.GetPageParam("room");
            if (!string.IsNullOrEmpty(server)) NetworkLauncher.Instance?.StartClient(server);
            else if (!string.IsNullOrEmpty(roomParam) && int.TryParse(roomParam, out int room)) { pendingRoom = room; directory?.Refresh(); }
            else if (!string.IsNullOrEmpty(ServerEndpoint.GetPageParam("join"))) QuickPlay();
            else directory?.Refresh();
        }

        void OnDestroy()
        {
            Localization.Changed -= OnLanguageChanged;
            if (RoomDirectory.Instance != null) RoomDirectory.Instance.Updated -= OnRoomsUpdated;
            var manager = NetworkManager.Singleton;
            if (manager != null) manager.OnClientDisconnectCallback -= OnClientDisconnect;
        }

        void OnClientDisconnect(ulong clientId)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || manager.IsServer || status == null) return;
            if (leaving)
            {
                leaving = false;
                status.text = "";
                return;
            }
            string reason = manager.DisconnectReason;
            bool readable = !string.IsNullOrEmpty(reason) && !reason.Contains("[");
            status.text = reason == "full" ? UiText.Get("server_full") : readable ? reason : UiText.Get(manager.IsConnectedClient ? "connection_lost" : "failed");
        }

        void Build()
        {
            var canvasGo = new GameObject("MenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.6f;
            root = (RectTransform)canvasGo.transform;

            screens[Screen.Main] = BuildMain();
            screens[Screen.Connecting] = BuildConnecting();
            screens[Screen.Server] = BuildServer();
            screens[Screen.Rooms] = BuildRooms();
            screens[Screen.HeroSelect] = BuildHeroSelect();
            screens[Screen.Pause] = BuildPause();
            screens[Screen.Results] = BuildResults();
            screens[Screen.CreateLobby] = BuildCreateLobby();
            foreach (var screen in screens.Values) screen.gameObject.SetActive(false);
        }

        Text Localized(Text label, string key)
        {
            localized.Add((label, key));
            return label;
        }

        void OnLanguageChanged(Language language) => RefreshTexts();

        void RefreshTexts()
        {
            foreach (var (label, key) in localized)
            {
                if (label != null) label.text = UiText.Get(key);
            }
            if (nickname != null) ((Text)nickname.placeholder).text = UiText.Get("nickname");
            foreach (var card in cards) FillCard(card);
            ShowDetails();
            RefreshRoomRows();
        }

        RectTransform BuildMain()
        {
            var screen = UiKit.Stretch("Main", root);
            var logo = UiKit.Rect("Logo", screen, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1200f, 230f));
            var title = UiKit.Label(logo, "Title", UiText.GameTitle, 128, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(1200f, 150f), true, 0f);
            var outline = title.gameObject.AddComponent<Outline>();
            outline.effectColor = UiKit.Berry;
            outline.effectDistance = new Vector2(6f, -6f);
            var shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.1f, 0.02f, 0.15f, 0.7f);
            shadow.effectDistance = new Vector2(10f, -12f);
            UiKit.Image(logo, "FlakeL", UiKit.Snowflake, Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-540f, -70f), new Vector2(80f, 80f));
            UiKit.Image(logo, "FlakeR", UiKit.Snowflake, Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(540f, -70f), new Vector2(80f, 80f));
            var subtitlePlate = UiKit.Panel(logo, "Subtitle", UiKit.Berry, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(760f, 64f));
            Localized(UiKit.Label(subtitlePlate, "Text", "", 26, UiKit.Cream, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(740f, 50f), true, 0f), "subtitle");

            var card = UiKit.Panel(screen, "Card", UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(560f, 560f), true, UiKit.Berry, 6f);
            nickname = UiKit.Input(card, "Nickname", LocalProfile.Nickname, "", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(460f, 58f));
            nickname.characterLimit = LocalProfile.MaxNicknameLength;
            nickname.onEndEdit.AddListener(SetNickname);

            Localized(UiKit.Button(card, "PlayOnline", "", UiKit.Berry, UiKit.Gold, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(460f, 82f), QuickPlay, 30).GetComponentInChildren<Text>(), "play_online");
            Localized(UiKit.Button(card, "Servers", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -228f), new Vector2(460f, 64f), OpenRooms, 24).GetComponentInChildren<Text>(), "servers");
            Localized(UiKit.Button(card, "PlayBots", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -310f), new Vector2(460f, 64f), PlayWithBots, 24).GetComponentInChildren<Text>(), "play_bots");
            quickLabel = UiKit.Button(card, "Quick", "", new Color(0.36f, 0.34f, 0.42f), UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -384f), new Vector2(460f, 52f), ToggleQuick, 20).GetComponentInChildren<Text>();
            if (Application.isEditor)
                Localized(UiKit.Button(screen, "Host", "", new Color(0.36f, 0.34f, 0.42f), UiKit.Cream, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 30f), new Vector2(240f, 48f), HostGame, 18).GetComponentInChildren<Text>(), "host");
            status = UiKit.Label(card, "Status", "", 18, UiKit.Berry, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -454f), new Vector2(500f, 26f), false, 0f);

            Localized(UiKit.Label(card, "LangLabel", "", 16, new Color(0.3f, 0.28f, 0.32f), TextAnchor.MiddleLeft, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-170f, 44f), new Vector2(120f, 30f), true, 0f), "language");
            string[] langs = { "RU", "ҚАЗ", "EN" };
            for (int i = 0; i < 3; i++)
            {
                var language = (Language)i;
                UiKit.Button(card, $"Lang{i}", langs[i], i == 1 ? UiKit.PineDeep : UiKit.Berry, UiKit.Cream, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-30f + i * 96f, 44f), new Vector2(86f, 44f), () => Localization.Current = language, 18);
            }

            Localized(UiKit.Label(screen, "Credits", "", 16, UiKit.Cream, TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(800f, 30f), false, 1.5f), "credits");
            return screen;
        }

        RectTransform BuildConnecting()
        {
            var screen = UiKit.Stretch("Connecting", root);
            var card = UiKit.Panel(screen, "Card", UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 200f), true, UiKit.Berry, 6f);
            Localized(UiKit.Label(card, "Text", "", 32, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(480f, 50f), true, 0f), "connecting");
            Localized(UiKit.Button(card, "Back", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -44f), new Vector2(240f, 56f), Leave, 20).GetComponentInChildren<Text>(), "back");
            return screen;
        }

        RectTransform BuildServer()
        {
            var screen = UiKit.Stretch("Server", root);
            var card = UiKit.Panel(screen, "Card", UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 240f), true, UiKit.PineDeep, 6f);
            Localized(UiKit.Label(card, "Title", "", 30, UiKit.PineDeep, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(500f, 44f), true, 0f), "server_running");
            serverInfo = UiKit.Label(card, "Info", "", 22, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(500f, 40f), false, 0f);
            Localized(UiKit.Button(card, "Stop", "", UiKit.Berry, UiKit.Gold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -66f), new Vector2(260f, 60f), Leave, 22).GetComponentInChildren<Text>(), "stop");
            return screen;
        }

        RectTransform BuildRooms()
        {
            var screen = UiKit.Stretch("Rooms", root);
            var titlePlate = UiKit.Panel(screen, "Title", UiKit.Berry, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(700f, 84f));
            Localized(UiKit.Label(titlePlate, "Text", "", 38, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(680f, 70f), true, 0f), "servers_title");

            var card = UiKit.Panel(screen, "Card", UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(1000f, 680f), true, UiKit.Berry, 6f);
            for (int i = 0; i < 6; i++)
            {
                var row = new RoomRow();
                row.Root = UiKit.Panel(card, $"Row{i}", new Color(1f, 0.99f, 0.96f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -32f - i * 86f), new Vector2(920f, 78f), false, UiKit.PineDeep, 3f);
                row.Group = row.Root.gameObject.AddComponent<CanvasGroup>();
                row.Name = UiKit.Label(row.Root, "Name", "", 22, UiKit.Ink, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 13f), new Vector2(540f, 32f), true, 0f);
                row.Info = UiKit.Label(row.Root, "Info", "", 17, new Color(0.35f, 0.32f, 0.38f), TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, -17f), new Vector2(560f, 26f), false, 0f);
                row.Players = UiKit.Label(row.Root, "Players", "", 30, UiKit.PineDeep, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-206f, 0f), new Vector2(150f, 50f), true, 0f);
                var captured = row;
                row.Join = UiKit.Button(row.Root, "Join", "", UiKit.Berry, UiKit.Gold, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(170f, 54f), () => JoinRoom(captured.Entry), 22);
                Localized(row.Join.GetComponentInChildren<Text>(), "join_room");
                row.Root.gameObject.SetActive(false);
                roomRows.Add(row);
            }
            roomsEmpty = UiKit.Label(card, "Empty", "", 24, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(860f, 140f), false, 0f);
            roomsStatus = UiKit.Label(card, "Status", "", 18, UiKit.Berry, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(860f, 28f), false, 0f);
            Localized(UiKit.Button(card, "Refresh", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-330f, 52f), new Vector2(240f, 62f), RefreshRooms, 22).GetComponentInChildren<Text>(), "refresh");
            Localized(UiKit.Button(card, "CreateLobby", "", UiKit.Berry, UiKit.Gold, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 52f), new Vector2(330f, 62f), CreateLobby, 22).GetComponentInChildren<Text>(), "create_lobby");
            Localized(UiKit.Button(card, "Back", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(330f, 52f), new Vector2(240f, 62f), CloseRooms, 22).GetComponentInChildren<Text>(), "back");
            return screen;
        }

        RectTransform BuildHeroSelect()
        {
            var screen = UiKit.Stretch("HeroSelect", root);
            var titlePlate = UiKit.Panel(screen, "Title", UiKit.Berry, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(560f, 84f));
            Localized(UiKit.Label(titlePlate, "Text", "", 40, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(540f, 70f), true, 0f), "choose_hero");

            redTeamButton = UiKit.Button(screen, "Red", "", Team.Red.ToColor(), Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -50f), new Vector2(290f, 60f), () => RequestTeam(Team.Red), 20).transform.Find("Border").GetComponent<Image>();
            Localized(redTeamButton.transform.parent.GetComponentInChildren<Text>(), "red");
            blueTeamButton = UiKit.Button(screen, "Blue", "", Team.Blue.ToColor(), Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(345f, -50f), new Vector2(290f, 60f), () => RequestTeam(Team.Blue), 20).transform.Find("Border").GetComponent<Image>();
            Localized(blueTeamButton.transform.parent.GetComponentInChildren<Text>(), "blue");

            var detail = UiKit.Panel(screen, "Detail", UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 100f), new Vector2(1100f, 380f), true, UiKit.PineDeep, 6f);
            detailName = UiKit.Label(detail, "Name", "", 44, UiKit.Berry, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -36f), new Vector2(520f, 56f), true, 0f);
            detailTagline = UiKit.Label(detail, "Tagline", "", 20, UiKit.Ink, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -98f), new Vector2(480f, 60f), false, 0f);
            detailTagline.horizontalOverflow = HorizontalWrapMode.Wrap;
            detailStats = UiKit.Label(detail, "Stats", "", 19, new Color(0.2f, 0.18f, 0.24f), TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -168f), new Vector2(480f, 180f), false, 0f);
            detailStats.lineSpacing = 1.25f;
            string[] keys = { "E", "F", "Q" };
            for (int i = 0; i < 3; i++)
            {
                float y = -40f - i * 108f;
                UiKit.Image(detail, $"IconBack{i}", UiKit.Circle, i == 2 ? UiKit.Gold : UiKit.PineDeep, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(60f, y), new Vector2(76f, 76f));
                detailIcons[i] = UiKit.Image(detail, $"Icon{i}", null, Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(60f, y - 12f), new Vector2(52f, 52f));
                detailIcons[i].preserveAspect = true;
                var tag = UiKit.Panel(detail, $"Key{i}", UiKit.Berry, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(84f, y - 64f), new Vector2(34f, 26f), false, UiKit.Gold, 2f);
                UiKit.Label(tag, "Key", keys[i], 14, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 22f), true, 0f);
                detailAbilities[i] = UiKit.Label(detail, $"Ability{i}", "", 17, UiKit.Ink, TextAnchor.UpperLeft, new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(112f, y - 4f), new Vector2(420f, 100f), false, 0f);
                detailAbilities[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                detailAbilities[i].supportRichText = true;
            }

            var row = UiKit.Rect("Cards", screen, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1400f, 250f));
            int index = 0;
            foreach (var definition in roster.heroes)
            {
                if (definition == null) continue;
                cards.Add(BuildCard(row, definition, index++));
            }

            heroStatus = UiKit.Label(screen, "HeroStatus", "", 20, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 412f), new Vector2(1000f, 30f), true, 2f);
            var fight = UiKit.Button(screen, "Fight", "", UiKit.Berry, UiKit.Gold, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 40f), new Vector2(340f, 92f), Fight, 36);
            Localized(fight.GetComponentInChildren<Text>(), "fight");
            Localized(UiKit.Button(screen, "Back", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(60f, 40f), new Vector2(220f, 64f), BackFromHeroSelect, 22).GetComponentInChildren<Text>(), "back");
            return screen;
        }

        HeroCard BuildCard(RectTransform row, HeroDefinition definition, int index)
        {
            var card = new HeroCard { Definition = definition };
            float x = -575f + index * 230f;
            card.Root = UiKit.Panel(row, $"Card{index}", UiKit.Cream, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 0f), new Vector2(210f, 250f), true, UiKit.PineDeep, 6f);
            card.Border = card.Root.Find("Border").GetComponent<Image>();
            var body = card.Root.Find("Body").GetComponent<Image>();
            body.raycastTarget = true;
            var button = card.Root.gameObject.AddComponent<Button>();
            button.targetGraphic = body;
            button.onClick.AddListener(() => Select(definition.id));
            card.Root.gameObject.AddComponent<ButtonBounce>();

            UiKit.Image(card.Root, "PortraitBack", UiKit.Circle, definition.color, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(150f, 150f));
            var mask = UiKit.Rect("Mask", card.Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(138f, 138f));
            mask.gameObject.AddComponent<Image>().sprite = UiKit.Circle;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            mask.GetComponent<Image>().color = UiKit.PineDark;
            card.Portrait = UiKit.Rect("Portrait", mask, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(138f, 138f)).gameObject.AddComponent<RawImage>();
            card.Portrait.raycastTarget = false;
            card.Name = UiKit.Label(card.Root, "Name", "", 19, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(190f, 28f), true, 0f);
            card.Name.horizontalOverflow = HorizontalWrapMode.Wrap;
            card.Name.resizeTextForBestFit = true;
            card.Name.resizeTextMinSize = 11;
            card.Name.resizeTextMaxSize = 19;
            card.Role = UiKit.Label(card.Root, "Role", "", 14, UiKit.Berry, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(200f, 22f), true, 0f);
            card.Group = card.Root.gameObject.AddComponent<CanvasGroup>();
            var lockPlate = UiKit.Panel(card.Root, "LockPlate", UiKit.Berry, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -96f), new Vector2(180f, 34f), false, UiKit.Gold, 2f);
            card.Lock = UiKit.Label(lockPlate, "Lock", "", 15, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(172f, 30f), true, 0f);
            lockPlate.gameObject.SetActive(false);
            FillCard(card);
            return card;
        }

        void FillCard(HeroCard card)
        {
            card.Name.text = card.Definition.displayName.ToString().ToUpperInvariant();
            card.Role.text = UiText.Get($"role_{card.Definition.role}");
        }

        RectTransform BuildPause()
        {
            var screen = UiKit.Stretch("Pause", root);
            var card = UiKit.Panel(screen, "Card", UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 760f), true, UiKit.Berry, 6f);
            Localized(UiKit.Label(card, "Title", "", 38, UiKit.Berry, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(480f, 56f), true, 0f), "pause");
            var volumeRow = UiKit.Rect("Volume", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -508f), new Vector2(400f, 62f));
            volumeLabel = UiKit.Label(volumeRow, "Label", "", 20, UiKit.Ink, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(260f, 50f), false, 0f);
            UiKit.Button(volumeRow, "Minus", "−", UiKit.Berry, UiKit.Gold, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-68f, 0f), new Vector2(58f, 54f), () => ChangeVolume(-0.1f), 30);
            UiKit.Button(volumeRow, "Plus", "+", UiKit.Berry, UiKit.Gold, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(58f, 54f), () => ChangeVolume(0.1f), 30);
            musicLabel = UiKit.Button(card, "Music", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -586f), new Vector2(400f, 62f), ToggleMusic, 22).GetComponentInChildren<Text>();
            botsToggleLabel = UiKit.Button(card, "Bots", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -352f), new Vector2(400f, 62f), ToggleBots, 22).GetComponentInChildren<Text>();
            var sensitivityRow = UiKit.Rect("Sensitivity", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -430f), new Vector2(400f, 62f));
            sensitivityLabel = UiKit.Label(sensitivityRow, "Label", "", 20, UiKit.Ink, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(260f, 50f), false, 0f);
            UiKit.Button(sensitivityRow, "Minus", "−", UiKit.Berry, UiKit.Gold, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-68f, 0f), new Vector2(58f, 54f), () => ChangeSensitivity(-0.01f), 30);
            UiKit.Button(sensitivityRow, "Plus", "+", UiKit.Berry, UiKit.Gold, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(58f, 54f), () => ChangeSensitivity(0.01f), 30);
            Localized(UiKit.Button(card, "Resume", "", UiKit.Berry, UiKit.Gold, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(400f, 70f), () => paused = false, 26).GetComponentInChildren<Text>(), "resume");
            Localized(UiKit.Button(card, "Hero", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -196f), new Vector2(400f, 62f), OpenHeroSelect, 22).GetComponentInChildren<Text>(), "change_hero");
            Localized(UiKit.Button(card, "Team", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -274f), new Vector2(400f, 62f), SwitchTeam, 22).GetComponentInChildren<Text>(), "change_team");
            Localized(UiKit.Button(card, "Leave", "", new Color(0.35f, 0.32f, 0.4f), UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -668f), new Vector2(400f, 62f), Leave, 22).GetComponentInChildren<Text>(), "leave");
            return screen;
        }

        RectTransform BuildResults()
        {
            var screen = UiKit.Stretch("Results", root);
            var card = UiKit.Panel(screen, "Card", UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1000f, 700f), true, UiKit.Berry, 6f);
            var header = UiKit.Panel(card, "Header", UiKit.Berry, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(760f, 90f), true, UiKit.Gold, 4f);
            resultsTitle = UiKit.Label(header, "Title", "", 46, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(730f, 76f), true, 0f);
            resultsScore = UiKit.Label(card, "Score", "", 26, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(920f, 40f), true, 0f);
            resultsWish = UiKit.Label(card, "Wish", "", 22, UiKit.Berry, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(920f, 36f), true, 0f);
            resultsTable = UiKit.Label(card, "Table", "", 21, UiKit.Ink, TextAnchor.UpperLeft, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -168f), new Vector2(880f, 380f), false, 0f);
            resultsTable.supportRichText = true;
            resultsTable.lineSpacing = 1.15f;
            resultsFooter = UiKit.Label(card, "Footer", "", 19, new Color(0.35f, 0.3f, 0.38f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(900f, 30f), false, 0f);
            Localized(UiKit.Button(card, "Again", "", UiKit.Berry, UiKit.Gold, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-170f, 60f), new Vector2(300f, 72f), DismissResults, 26).GetComponentInChildren<Text>(), "play_again");
            Localized(UiKit.Button(card, "Menu", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(170f, 60f), new Vector2(300f, 72f), Leave, 26).GetComponentInChildren<Text>(), "to_menu");
            return screen;
        }

        void DismissResults()
        {
            var match = GameMode.MatchManager.Instance;
            if (match != null) dismissedMatch = match.MatchNumber.Value;
        }

        void UpdateResults()
        {
            var match = GameMode.MatchManager.Instance;
            var local = PlayerSession.Local;
            if (match == null || local == null) return;
            bool dm = GameMode.MatchManager.IsDeathmatch;
            bool snow = GameMode.MatchManager.IsSnowball;
            var sessions = new List<PlayerSession>(PlayerSession.All);
            sessions.RemoveAll(x => x == null || !x.HasHero.Value);
            if (dm) sessions.Sort((a, b) => b.Kills.Value != a.Kills.Value ? b.Kills.Value.CompareTo(a.Kills.Value) : a.Deaths.Value.CompareTo(b.Deaths.Value));
            else sessions.Sort((a, b) => a.Team.Value != b.Team.Value ? a.Team.Value.CompareTo(b.Team.Value) : (b.Kills.Value + b.GiftsDelivered.Value * 2).CompareTo(a.Kills.Value + a.GiftsDelivered.Value * 2));

            if (dm)
            {
                string winner = match.MatchWinnerName.Value.ToString();
                resultsTitle.text = winner == local.DisplayName ? UiText.Get("you_won") : UiText.Format("dm_winner", string.IsNullOrEmpty(winner) ? "?" : winner.ToUpperInvariant());
                resultsScore.text = UiText.Get("dm_title");
                resultsWish.text = UiText.Get("wish_dm");
            }
            else if (snow)
            {
                var won = match.MatchWinner.Value;
                resultsTitle.text = won == Team.None ? UiText.Get("draw") : won == local.Team.Value ? UiText.Get("you_won") : UiText.Get("you_lost");
                resultsWish.text = won == Team.None ? UiText.Get("wish_draw") : UiText.Format("wish_snow", won.DisplayName());
                var balls = match.Balls.Value;
                var line = new System.Text.StringBuilder();
                for (int i = 0; i < GameMode.MatchManager.BallCount; i++)
                {
                    var team = TeamExtensions.SnowTeams[i];
                    if (i > 0) line.Append("   ");
                    line.Append($"<color=#{ColorUtility.ToHtmlStringRGB(Color.Lerp(team.ToColor(), Color.black, 0.15f))}>{team.DisplayName()} {UiText.Format("ball_size", (balls.Radius(i) * 2f).ToString("0.0"))}</color>");
                }
                resultsScore.text = line.ToString();
                resultsScore.supportRichText = true;
            }
            else
            {
                var won = match.MatchWinner.Value;
                resultsTitle.text = won == Team.None ? UiText.Get("draw") : won == local.Team.Value ? UiText.Get("you_won") : UiText.Get("you_lost");
                resultsWish.text = won == Team.None ? UiText.Get("wish_draw") : UiText.Format("wish_granted", UiText.Get(won == Team.Red ? "wish_red" : "wish_blue"));
                resultsScore.text = $"<color=#{ColorUtility.ToHtmlStringRGB(Team.Red.ToColor())}>{Team.Red.DisplayName()}</color>  {match.RedRounds.Value} : {match.BlueRounds.Value}  <color=#{ColorUtility.ToHtmlStringRGB(Team.Blue.ToColor())}>{Team.Blue.DisplayName()}</color>";
                resultsScore.supportRichText = true;
            }

            PlayerSession mvp = null;
            int best = -1;
            var sb = new System.Text.StringBuilder();
            sb.Append($"<b>{UiText.Get("col_player"),-18}</b>\t{UiText.Get("col_hero")}\t{UiText.Get("col_kills")} / {UiText.Get("col_deaths")}");
            if (!dm && !snow) sb.Append($" / {UiText.Get("col_gifts")}");
            sb.AppendLine();
            foreach (var session in sessions)
            {
                int score = session.Kills.Value * 2 + session.GiftsDelivered.Value * 3 - session.Deaths.Value;
                if (score > best)
                {
                    best = score;
                    mvp = session;
                }
                string hero = roster != null && roster.TryGet(session.Hero.Value, out var def) ? def.displayName.ToString() : "—";
                string color = ColorUtility.ToHtmlStringRGB(dm ? UiKit.Ink : Color.Lerp(session.Team.Value.ToColor(), Color.black, 0.25f));
                string name = session.DisplayName + (session.IsBot.Value ? UiText.Get("bot_tag") : "");
                if (session == local) name = $"<b>{name}</b>";
                sb.Append($"<color=#{color}>{name}</color>\t{hero}\t{session.Kills.Value} / {session.Deaths.Value}");
                if (!dm && !snow) sb.Append($" / {session.GiftsDelivered.Value}");
                sb.AppendLine();
            }
            resultsTable.text = sb.ToString().Replace("\t", "   ·   ");
            int seconds = Mathf.CeilToInt(match.PhaseRemaining);
            string footer = UiText.Format("next_match", seconds + 8);
            if (mvp != null) footer = UiText.Format("mvp", mvp.DisplayName) + "   ·   " + footer;
            resultsFooter.text = footer;
        }

        RectTransform BuildCreateLobby()
        {
            var screen = UiKit.Stretch("CreateLobby", root);
            var card = UiKit.Panel(screen, "Card", UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(620f, 610f), true, UiKit.Berry, 6f);
            var header = UiKit.Panel(card, "Header", UiKit.Berry, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(460f, 76f), true, UiKit.Gold, 4f);
            Localized(UiKit.Label(header, "Title", "", 34, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(440f, 64f), true, 0f), "create_title");
            Localized(UiKit.Label(card, "NameLabel", "", 18, new Color(0.3f, 0.28f, 0.32f), TextAnchor.MiddleLeft, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -78f), new Vector2(500f, 26f), true, 0f), "lobby_name");
            lobbyName = UiKit.Input(card, "Name", "", "", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(500f, 58f));
            lobbyName.characterLimit = 28;
            Localized(UiKit.Label(card, "ModeLabel", "", 18, new Color(0.3f, 0.28f, 0.32f), TextAnchor.MiddleLeft, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -180f), new Vector2(500f, 26f), true, 0f), "mode");
            lobbyModeLabel = UiKit.Button(card, "Mode", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -198f), new Vector2(500f, 62f), () => { lobbyMode = (lobbyMode + 1) % LobbyModes.Length; UpdateLobbyLabels(); }, 22).GetComponentInChildren<Text>();
            lobbyBotsLabel = UiKit.Button(card, "Bots", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -276f), new Vector2(500f, 62f), () => { lobbyBots = !lobbyBots; UpdateLobbyLabels(); }, 22).GetComponentInChildren<Text>();
            lobbyQuickLabel = UiKit.Button(card, "Quick", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -354f), new Vector2(500f, 62f), () => { lobbyQuick = !lobbyQuick; UpdateLobbyLabels(); }, 22).GetComponentInChildren<Text>();
            lobbyStatus = UiKit.Label(card, "Status", "", 18, UiKit.Berry, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 118f), new Vector2(560f, 28f), false, 0f);
            Localized(UiKit.Button(card, "Create", "", UiKit.Berry, UiKit.Gold, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-130f, 62f), new Vector2(230f, 66f), SubmitLobby, 24).GetComponentInChildren<Text>(), "create");
            Localized(UiKit.Button(card, "Cancel", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(130f, 62f), new Vector2(230f, 66f), () => creatingLobby = false, 24).GetComponentInChildren<Text>(), "cancel");
            return screen;
        }

        void UpdateLobbyLabels()
        {
            if (lobbyModeLabel != null) lobbyModeLabel.text = $"{UiText.Get("mode")}: {UiText.Get(LobbyModeLabels[lobbyMode])}";
            if (lobbyBotsLabel != null) lobbyBotsLabel.text = UiText.Get(lobbyBots ? "bots_on" : "bots_off");
            if (lobbyQuickLabel != null) lobbyQuickLabel.text = UiText.Get(lobbyQuick ? "match_quick" : "match_normal");
        }

        void SubmitLobby()
        {
            var directory = RoomDirectory.Instance;
            if (directory == null || directory.Creating) return;
            string name = lobbyName != null ? lobbyName.text.Trim() : "";
            if (string.IsNullOrEmpty(name)) name = UiText.Format("default_lobby", LocalProfile.Nickname);
            lobbyStatus.text = UiText.Get("creating");
            directory.Create(name, LobbyModes[lobbyMode], lobbyBots, lobbyQuick, LocalProfile.Nickname, OnLobbyCreated);
        }

        void OnLobbyCreated(RoomEntry room, string error)
        {
            if (room == null)
            {
                if (lobbyStatus != null) lobbyStatus.text = UiText.Get(error ?? "create_failed");
                if (status != null && !creatingLobby) status.text = UiText.Get(error ?? "create_failed");
                return;
            }
            creatingLobby = false;
            if (lobbyStatus != null) lobbyStatus.text = "";
            JoinRoom(room);
        }

        void HookHeroRejection()
        {
            var session = PlayerSession.Local;
            if (session == null)
            {
                heroHooked = false;
                return;
            }
            if (heroHooked) return;
            heroHooked = true;
            session.HeroRejected += hero =>
            {
                choosingHero = true;
                if (heroStatus != null) heroStatus.text = UiText.Get("hero_rejected");
            };
        }

        void ChangeVolume(float delta)
        {
            Audio.GameAudio.Volume = Mathf.Round((Audio.GameAudio.Volume + delta) * 10f) / 10f;
            UpdatePauseSettings();
        }

        void ToggleMusic()
        {
            Audio.GameAudio.MusicOn = !Audio.GameAudio.MusicOn;
            UpdatePauseSettings();
        }

        void Update()
        {
            if (root == null) return;
            var target = ResolveScreen();
            if (target != current)
            {
                foreach (var pair in screens) pair.Value.gameObject.SetActive(pair.Key == target);
                if (target == Screen.HeroSelect) OnHeroSelectOpened();
                current = target;
            }

            GameInput.GameplayBlocked = current != Screen.None || EmoteWheel.IsOpen;
            if (hud != null) hud.SetVisible(current is Screen.None or Screen.Pause && !MatchIntro.Playing);

            if (quickLabel != null) quickLabel.text = UiText.Get(QuickPref ? "match_quick" : "match_normal");
            if (HeroAvatar.AutopilotMenus) DriveAutopilot();
            if (current == Screen.Server) UpdateServerInfo();
            if (current == Screen.Pause) UpdatePauseSettings();
            if (current == Screen.Results) UpdateResults();
            HookHeroRejection();
            if (current == Screen.Rooms && Time.unscaledTime >= nextRoomRefresh)
            {
                nextRoomRefresh = Time.unscaledTime + 4f;
                RoomDirectory.Instance?.Refresh();
            }
            if (current == Screen.HeroSelect) UpdateTeamButtons();
            ApplyAutoHero();
        }

        Screen ResolveScreen()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening)
            {
                paused = false;
                choosingHero = false;
                return creatingLobby ? Screen.CreateLobby : browsingRooms ? Screen.Rooms : Screen.Main;
            }
            if (manager.IsServer && !manager.IsClient) return Screen.Server;
            if (PlayerSession.Local == null) return Screen.Connecting;

            bool inGame = HeroAvatar.Local != null;
            if (Time.time < waitSpawnUntil && !inGame) return Screen.None;

            if (inGame && GameInput.MenuPressed)
            {
                if (choosingHero) choosingHero = false;
                else paused = !paused;
            }

            var match = GameMode.MatchManager.Instance;
            if (match != null && match.IsSpawned && match.Phase.Value == GameMode.MatchPhase.MatchOver && dismissedMatch != match.MatchNumber.Value && PlayerSession.Local.HasHero.Value)
                return Screen.Results;
            if (!inGame || choosingHero) return Screen.HeroSelect;
            return paused ? Screen.Pause : Screen.None;
        }

        void LateUpdate()
        {
            if (current is not (Screen.Main or Screen.Connecting or Screen.Server or Screen.Rooms)) return;
            var cam = ThirdPersonCamera.Instance;
            if (cam == null || cam.Target != null) return;
            orbitAngle += Time.deltaTime * 4f;
            float rad = orbitAngle * Mathf.Deg2Rad;
            cam.transform.position = new Vector3(Mathf.Sin(rad) * 52f, 24f, Mathf.Cos(rad) * 52f);
            cam.transform.LookAt(new Vector3(0f, 3f, 0f));
        }

        void OnHeroSelectOpened()
        {
            var session = PlayerSession.Local;
            selected = session != null && session.HasHero.Value ? session.Hero.Value : selected;
            foreach (var card in cards)
            {
                card.Portrait.texture = PortraitStudio.Get(card.Definition);
                card.Portrait.color = card.Portrait.texture != null ? Color.white : card.Definition.color;
            }
            Select(selected);
        }

        void Select(HeroId hero)
        {
            selected = hero;
            foreach (var card in cards)
            {
                bool on = card.Definition.id == hero;
                card.Border.color = on ? UiKit.Gold : UiKit.PineDeep;
                card.Root.localScale = on ? Vector3.one * 1.06f : Vector3.one;
            }
            ShowDetails();
        }

        void ShowDetails()
        {
            if (detailName == null || roster == null || !roster.TryGet(selected, out var definition)) return;
            detailName.text = definition.displayName.ToString().ToUpperInvariant();
            detailTagline.text = definition.tagline.ToString();
            var weapon = definition.primary;
            detailStats.text =
                $"{UiText.Get("health")}: <b>{definition.maxHealth:0}</b>\n" +
                $"{UiText.Get("speed")}: <b>{definition.moveSpeed:0.0}</b>\n" +
                $"{UiText.Get("weapon")}: <b>{weapon.name}</b> · {weapon.DamagePerSecond:0} {UiText.Get("dps")}\n" +
                $"{UiText.Get("gifts")}: <b>{definition.giftCapacity}</b>";
            detailStats.supportRichText = true;
            for (int i = 0; i < 3; i++)
            {
                var ability = definition.GetAbility((AbilitySlot)i);
                detailAbilities[i].text = $"<b>{ability.name}</b>\n{ability.description}";
                var icon = UiKit.Icon(GameHud.AbilityIconName(definition.id, i));
                detailIcons[i].sprite = icon;
                detailIcons[i].enabled = icon != null;
            }
        }

        void UpdateTeamButtons()
        {
            var session = PlayerSession.Local;
            if (session == null) return;
            bool dm = GameMode.MatchManager.IsDeathmatch || GameMode.MatchManager.IsSnowball;
            redTeamButton.transform.parent.gameObject.SetActive(!dm);
            blueTeamButton.transform.parent.gameObject.SetActive(!dm);
            redTeamButton.color = session.Team.Value == Team.Red ? UiKit.Gold : UiKit.Cream;
            blueTeamButton.color = session.Team.Value == Team.Blue ? UiKit.Gold : UiKit.Cream;
            foreach (var card in cards)
            {
                var back = card.Root.Find("Body").GetComponent<Image>();
                back.color = card.Definition.id == selected ? new Color(1f, 0.97f, 0.86f) : UiKit.Cream;
                bool allowed = PlayerSession.IsHeroAllowed(card.Definition.id, session.Team.Value);
                var holder = PlayerSession.HolderOf(card.Definition.id, session.Team.Value, session);
                bool taken = holder != null && !holder.IsBot.Value;
                card.Group.alpha = allowed && !taken ? 1f : 0.55f;
                card.Lock.transform.parent.gameObject.SetActive(!allowed || taken);
                if (!allowed || taken) card.Lock.text = UiText.Get(!allowed ? "hero_wrong_team" : "hero_taken");
            }
        }

        void UpdateServerInfo()
        {
            var manager = NetworkManager.Singleton;
            serverInfo.text = $"{UiText.Get("players")}: {manager.ConnectedClientsIds.Count} · {NetworkLauncher.Instance?.LastEndpoint}";
        }

        void ApplyAutoHero()
        {
            if (string.IsNullOrEmpty(autoHero) || PlayerSession.Local == null) return;
            if (Enum.TryParse(autoHero, true, out HeroId hero))
            {
                selected = hero;
                Fight();
            }
            autoHero = null;
        }

        void SetNickname(string value)
        {
            LocalProfile.Nickname = value;
            if (nickname != null) nickname.SetTextWithoutNotify(LocalProfile.Nickname);
        }

        void PlayWithBots()
        {
            SetNickname(nickname.text);
            browsingRooms = false;
            if (BotManager.Instance != null) BotManager.Instance.Enabled = true;
            GameMode.MatchManager.PendingQuick = QuickPref;
            GameMode.MatchManager.PendingMode = GameMode.GameModeKind.Snowball;
            status.text = NetworkLauncher.Instance.StartOffline() ? "" : UiText.Get("failed");
        }

        void QuickPlay()
        {
            if (nickname != null) SetNickname(nickname.text);
            var directory = RoomDirectory.Instance;
            if (directory == null) return;
            pendingQuickPlay = true;
            status.text = UiText.Get("searching");
            directory.Refresh();
        }

        void OpenRooms()
        {
            SetNickname(nickname.text);
            browsingRooms = true;
            roomsStatus.text = "";
            nextRoomRefresh = 0f;
            RefreshRoomRows();
        }

        void CloseRooms()
        {
            browsingRooms = false;
        }

        void RefreshRooms()
        {
            roomsStatus.text = UiText.Get("searching");
            nextRoomRefresh = Time.unscaledTime + 4f;
            RoomDirectory.Instance?.Refresh();
        }

        void OnRoomsUpdated()
        {
            var directory = RoomDirectory.Instance;
            if (roomsStatus != null) roomsStatus.text = "";
            RefreshRoomRows();
            if (directory == null) return;

            if (pendingRoom >= 0)
            {
                var room = directory.Find(pendingRoom);
                pendingRoom = -1;
                if (room != null && room.Joinable) { JoinRoom(room); return; }
                browsingRooms = true;
            }
            if (!pendingQuickPlay) return;
            pendingQuickPlay = false;
            var best = directory.PickBest();
            if (best != null) JoinRoom(best);
            else
            {
                status.text = UiText.Get("creating");
                directory.Create(UiText.Format("default_lobby", LocalProfile.Nickname), "snow", true, QuickPref, LocalProfile.Nickname, OnLobbyCreated);
            }
        }

        void CreateLobby()
        {
            if (nickname != null) SetNickname(nickname.text);
            creatingLobby = true;
            if (lobbyName != null) lobbyName.text = UiText.Format("default_lobby", LocalProfile.Nickname);
            if (lobbyStatus != null) lobbyStatus.text = "";
            lobbyQuick = QuickPref;
            UpdateLobbyLabels();
        }

        static bool QuickPref
        {
            get => PlayerPrefs.GetInt("quick_match", 0) == 1;
            set
            {
                PlayerPrefs.SetInt("quick_match", value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        void ToggleQuick() => QuickPref = !QuickPref;

        float autopilotNext = 2.5f;

        void DriveAutopilot()
        {
            if (Time.unscaledTime < autopilotNext) return;
            autopilotNext = Time.unscaledTime + 1f;
            if (current == Screen.Main)
            {
                QuickPref = true;
                if ((Application.absoluteURL ?? "").Contains("online=1")) QuickPlay();
                else PlayWithBots();
                autopilotNext = Time.unscaledTime + 20f;
                return;
            }
            if (current != Screen.HeroSelect) return;
            var session = PlayerSession.Local;
            if (session == null) return;
            var order = new List<HeroId> { HeroId.SnowMaiden, HeroId.Snowman, HeroId.DedMoroz, HeroId.ChristmasTree, HeroId.Nutcracker, HeroId.MouseKing };
            if (System.Enum.TryParse(HeroAvatar.AutopilotHero, true, out HeroId wanted)) order.Insert(0, wanted);
            foreach (var hero in order)
            {
                var holder = PlayerSession.HolderOf(hero, session.Team.Value, session);
                if (!PlayerSession.IsHeroAllowed(hero, session.Team.Value) || (holder != null && !holder.IsBot.Value)) continue;
                Select(hero);
                Fight();
                return;
            }
        }

        void ToggleBots()
        {
            var match = GameMode.MatchManager.Instance;
            if (match != null && match.IsSpawned) match.SetBotsRpc(!match.BotsEnabled.Value);
        }

        void ChangeSensitivity(float delta)
        {
            ThirdPersonCamera.Sensitivity = Mathf.Round((ThirdPersonCamera.Sensitivity + delta) * 100f) / 100f;
            UpdatePauseSettings();
        }

        void UpdatePauseSettings()
        {
            var match = GameMode.MatchManager.Instance;
            bool botsOn = match == null || !match.IsSpawned || match.BotsEnabled.Value;
            if (botsToggleLabel != null) botsToggleLabel.text = UiText.Get(botsOn ? "bots_on" : "bots_off");
            if (sensitivityLabel != null) sensitivityLabel.text = $"{UiText.Get("sensitivity")}: {Mathf.RoundToInt(ThirdPersonCamera.Sensitivity * 100f)}";
            if (volumeLabel != null) volumeLabel.text = $"{UiText.Get("sound")}: {Mathf.RoundToInt(Audio.GameAudio.Volume * 100f)}%";
            if (musicLabel != null) musicLabel.text = $"{UiText.Get("music")}: {UiText.Get(Audio.GameAudio.MusicOn ? "on" : "off")}";
        }

        void JoinRoom(RoomEntry room)
        {
            if (room == null || !room.Joinable) return;
            if (nickname != null) SetNickname(nickname.text);
            if (BotManager.Instance != null) BotManager.Instance.Enabled = true;
            bool started = NetworkLauncher.Instance.StartClient(room);
            browsingRooms = false;
            status.text = started ? "" : UiText.Get("failed");
        }

        void RefreshRoomRows()
        {
            if (roomRows.Count == 0) return;
            var rooms = RoomDirectory.Instance != null ? RoomDirectory.Instance.Rooms : new List<RoomEntry>();
            int shown = 0;
            for (int i = 0; i < roomRows.Count; i++)
            {
                var row = roomRows[i];
                var entry = i < rooms.Count ? rooms[i] : null;
                row.Entry = entry;
                row.Root.gameObject.SetActive(entry != null);
                if (entry == null) continue;
                shown++;
                row.Name.text = entry.Local ? UiText.Get("room_local") : !string.IsNullOrEmpty(entry.Status?.name) ? entry.Status.name : UiText.Format("default_lobby", entry.Status?.owner ?? "?");
                row.Info.text = RoomInfo(entry);
                row.Players.text = entry.Local || entry.Status == null ? "—" : $"{entry.Status.humans}/{entry.Status.max}";
                row.Join.interactable = entry.Joinable;
                row.Group.alpha = entry.Joinable ? 1f : 0.55f;
            }
            bool loaded = RoomDirectory.Instance != null && RoomDirectory.Instance.Loaded;
            roomsEmpty.text = shown == 0 ? UiText.Get(loaded ? "no_rooms" : "searching") : "";
        }

        static string RoomInfo(RoomEntry entry)
        {
            if (entry.Local) return UiText.Get("room_local_info");
            if (!entry.Online || entry.Status == null) return UiText.Get("room_offline");
            string info = entry.Status.phase switch
            {
                "Playing" or "Countdown" or "RoundOver" => string.Format(UiText.Get("room_round"), Mathf.Max(1, entry.Status.round), entry.Status.red, entry.Status.blue),
                "MatchOver" => UiText.Get("room_match_over"),
                _ => UiText.Get("room_waiting"),
            };
            if (entry.Full) info += " · " + UiText.Get("room_full");
            else if (entry.Status.bots > 0) info += " · " + string.Format(UiText.Get("room_bots"), entry.Status.bots);
            else if (entry.Status.noBots) info += " · " + UiText.Get("bots_off");
            info = UiText.Get(entry.Mode == "dm" ? "room_mode_dm" : entry.Mode == "snow" ? "room_mode_snow" : "room_mode_gifts") + (entry.Quick ? " · " + UiText.Get("room_quick") : "") + " · " + info;
            if (!string.IsNullOrEmpty(entry.Status.owner)) info += " · " + UiText.Format("room_owner", entry.Status.owner);
            return info;
        }

        void HostGame()
        {
            SetNickname(nickname.text);
            browsingRooms = false;
            if (BotManager.Instance != null) BotManager.Instance.Enabled = false;
            GameMode.MatchManager.PendingQuick = QuickPref;
            GameMode.MatchManager.PendingMode = GameMode.GameModeKind.Snowball;
            status.text = NetworkLauncher.Instance.StartHost() ? "" : UiText.Get("failed");
        }

        void Fight()
        {
            var session = PlayerSession.Local;
            if (session == null) return;
            var holder = PlayerSession.HolderOf(selected, session.Team.Value, session);
            if (!PlayerSession.IsHeroAllowed(selected, session.Team.Value) || (holder != null && !holder.IsBot.Value))
            {
                if (heroStatus != null) heroStatus.text = UiText.Get("hero_rejected");
                return;
            }
            if (heroStatus != null) heroStatus.text = "";
            session.RequestHeroRpc(selected);
            choosingHero = false;
            paused = false;
            waitSpawnUntil = Time.time + 2.5f;
        }

        void RequestTeam(Team team)
        {
            var session = PlayerSession.Local;
            if (session != null) session.RequestTeamRpc(team);
        }

        void SwitchTeam()
        {
            var session = PlayerSession.Local;
            if (session == null) return;
            session.RequestTeamRpc(session.Team.Value.Opponent());
            paused = false;
        }

        void OpenHeroSelect()
        {
            choosingHero = true;
            paused = false;
        }

        void BackFromHeroSelect()
        {
            if (HeroAvatar.Local != null) choosingHero = false;
            else Leave();
        }

        void Leave()
        {
            leaving = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
            if (status != null) status.text = "";
            paused = false;
            choosingHero = false;
            NetworkLauncher.Instance?.Stop();
        }
    }
}

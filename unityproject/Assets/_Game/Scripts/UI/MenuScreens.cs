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
        }

        class HeroCard
        {
            public HeroDefinition Definition;
            public RectTransform Root;
            public Image Border;
            public RawImage Portrait;
            public Text Name;
            public Text Role;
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
        bool pendingLobby;
        Text botsToggleLabel;
        Text sensitivityLabel;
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
            status.text = readable ? reason : UiText.Get(manager.IsConnectedClient ? "connection_lost" : "failed");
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
            if (Application.isEditor)
                Localized(UiKit.Button(card, "Host", "", new Color(0.36f, 0.34f, 0.42f), UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -384f), new Vector2(360f, 48f), HostGame, 18).GetComponentInChildren<Text>(), "host");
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
            for (int i = 0; i < 5; i++)
            {
                var row = new RoomRow();
                row.Root = UiKit.Panel(card, $"Row{i}", new Color(1f, 0.99f, 0.96f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f - i * 104f), new Vector2(920f, 90f), false, UiKit.PineDeep, 3f);
                row.Group = row.Root.gameObject.AddComponent<CanvasGroup>();
                row.Name = UiKit.Label(row.Root, "Name", "", 24, UiKit.Ink, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 15f), new Vector2(540f, 36f), true, 0f);
                row.Info = UiKit.Label(row.Root, "Info", "", 18, new Color(0.35f, 0.32f, 0.38f), TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, -19f), new Vector2(560f, 28f), false, 0f);
                row.Players = UiKit.Label(row.Root, "Players", "", 30, UiKit.PineDeep, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-206f, 0f), new Vector2(150f, 50f), true, 0f);
                var captured = row;
                row.Join = UiKit.Button(row.Root, "Join", "", UiKit.Berry, UiKit.Gold, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(170f, 60f), () => JoinRoom(captured.Entry), 22);
                Localized(row.Join.GetComponentInChildren<Text>(), "join_room");
                row.Root.gameObject.SetActive(false);
                roomRows.Add(row);
            }
            roomsEmpty = UiKit.Label(card, "Empty", "", 24, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(860f, 140f), false, 0f);
            roomsStatus = UiKit.Label(card, "Status", "", 18, UiKit.Berry, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 104f), new Vector2(860f, 28f), false, 0f);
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

            redTeamButton = UiKit.Button(screen, "Red", "", Team.Red.ToColor(), Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -50f), new Vector2(220f, 60f), () => RequestTeam(Team.Red), 22).transform.Find("Border").GetComponent<Image>();
            Localized(redTeamButton.transform.parent.GetComponentInChildren<Text>(), "red");
            blueTeamButton = UiKit.Button(screen, "Blue", "", Team.Blue.ToColor(), Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(300f, -50f), new Vector2(220f, 60f), () => RequestTeam(Team.Blue), 22).transform.Find("Border").GetComponent<Image>();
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
            var card = UiKit.Panel(screen, "Card", UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 620f), true, UiKit.Berry, 6f);
            Localized(UiKit.Label(card, "Title", "", 38, UiKit.Berry, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(480f, 56f), true, 0f), "pause");
            botsToggleLabel = UiKit.Button(card, "Bots", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -352f), new Vector2(400f, 62f), ToggleBots, 22).GetComponentInChildren<Text>();
            var sensitivityRow = UiKit.Rect("Sensitivity", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -430f), new Vector2(400f, 62f));
            sensitivityLabel = UiKit.Label(sensitivityRow, "Label", "", 20, UiKit.Ink, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(260f, 50f), false, 0f);
            UiKit.Button(sensitivityRow, "Minus", "−", UiKit.Berry, UiKit.Gold, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-68f, 0f), new Vector2(58f, 54f), () => ChangeSensitivity(-0.01f), 30);
            UiKit.Button(sensitivityRow, "Plus", "+", UiKit.Berry, UiKit.Gold, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(58f, 54f), () => ChangeSensitivity(0.01f), 30);
            Localized(UiKit.Button(card, "Resume", "", UiKit.Berry, UiKit.Gold, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(400f, 70f), () => paused = false, 26).GetComponentInChildren<Text>(), "resume");
            Localized(UiKit.Button(card, "Hero", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -196f), new Vector2(400f, 62f), OpenHeroSelect, 22).GetComponentInChildren<Text>(), "change_hero");
            Localized(UiKit.Button(card, "Team", "", UiKit.PineDeep, UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -274f), new Vector2(400f, 62f), SwitchTeam, 22).GetComponentInChildren<Text>(), "change_team");
            Localized(UiKit.Button(card, "Leave", "", new Color(0.35f, 0.32f, 0.4f), UiKit.Cream, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -512f), new Vector2(400f, 62f), Leave, 22).GetComponentInChildren<Text>(), "leave");
            return screen;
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

            GameInput.GameplayBlocked = current != Screen.None;
            if (hud != null) hud.SetVisible(current is Screen.None or Screen.Pause);

            if (current == Screen.Server) UpdateServerInfo();
            if (current == Screen.Pause) UpdatePauseSettings();
            ApplyPendingLobby();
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
                return browsingRooms ? Screen.Rooms : Screen.Main;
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
            redTeamButton.color = session.Team.Value == Team.Red ? UiKit.Gold : UiKit.Cream;
            blueTeamButton.color = session.Team.Value == Team.Blue ? UiKit.Gold : UiKit.Cream;
            foreach (var card in cards)
            {
                var back = card.Root.Find("Body").GetComponent<Image>();
                back.color = card.Definition.id == selected ? new Color(1f, 0.97f, 0.86f) : UiKit.Cream;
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
            else status.text = UiText.Get("no_servers");
        }

        void CreateLobby()
        {
            var room = RoomDirectory.Instance != null ? RoomDirectory.Instance.PickEmpty() : null;
            if (room == null)
            {
                roomsStatus.text = UiText.Get("no_free_rooms");
                RefreshRooms();
                return;
            }
            pendingLobby = true;
            JoinRoom(room);
        }

        void ApplyPendingLobby()
        {
            if (!pendingLobby) return;
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening)
            {
                if (current == Screen.Main || current == Screen.Rooms) pendingLobby = false;
                return;
            }
            var match = GameMode.MatchManager.Instance;
            if (match == null || !match.IsSpawned || PlayerSession.Local == null) return;
            match.SetBotsRpc(false);
            pendingLobby = false;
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
                row.Name.text = entry.Local ? UiText.Get("room_local") : UiText.Get($"room_name_{entry.Index}");
                row.Info.text = RoomInfo(entry);
                row.Players.text = entry.Local || entry.Status == null ? "—" : $"{entry.Status.humans}/{entry.Status.max}";
                row.Join.interactable = entry.Joinable;
                row.Group.alpha = entry.Joinable ? 1f : 0.55f;
            }
            bool loaded = RoomDirectory.Instance != null && RoomDirectory.Instance.Loaded;
            roomsEmpty.text = shown == 0 ? UiText.Get(loaded ? "no_servers" : "searching") : "";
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
            if (entry.Status.noBots) info = string.Format(UiText.Get("room_lobby"), string.IsNullOrEmpty(entry.Status.lobby) ? "?" : entry.Status.lobby) + " · " + info;
            return info;
        }

        void HostGame()
        {
            SetNickname(nickname.text);
            browsingRooms = false;
            if (BotManager.Instance != null) BotManager.Instance.Enabled = false;
            status.text = NetworkLauncher.Instance.StartHost() ? "" : UiText.Get("failed");
        }

        void Fight()
        {
            var session = PlayerSession.Local;
            if (session == null) return;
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

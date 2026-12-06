using System.Collections.Generic;
using Christmas.Combat;
using Christmas.Core;
using Christmas.GameMode;
using Christmas.Heroes;
using Christmas.Net;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace Christmas.UI
{
    public class GameHud : MonoBehaviour
    {
        class TeamSlot
        {
            public RawImage Portrait;
            public Image Frame;
            public Image HealthFill;
            public Image DeadShade;
            public Text Label;
        }

        class AbilityUi
        {
            public Image Body;
            public Image Icon;
            public Image Cooldown;
            public Image Ring;
            public Text Key;
            public Text Timer;
            public Text Fallback;
        }

        class FeedEntry
        {
            public RectTransform Rect;
            public float Time;
        }

        class Floater
        {
            public Text Label;
            public Vector3 World;
            public float Time;
        }

        static readonly string[,] AbilityIcons =
        {
            { "nut_snap", "nut_mortar", "nut_barrage" },
            { "mouse_bite", "mouse_snowball", "mouse_horde" },
            { "maiden_grenade", "maiden_rope", "maiden_sniper" },
            { "moroz_icewave", "moroz_bomb", "moroz_sleigh" },
            { "tree_heal", "tree_flash", "tree_laser" },
            { "snowman_burst", "snowman_drift", "snowman_ball" },
        };

        [SerializeField] HeroRoster roster;

        RectTransform root;
        Text redScore;
        RectTransform redBox;
        RectTransform blueBox;
        Text blueScore;
        Text clock;
        Text roundLabel;
        readonly List<Image> redPips = new();
        readonly List<Image> bluePips = new();
        readonly TeamSlot[] redSlots = new TeamSlot[3];
        readonly TeamSlot[] blueSlots = new TeamSlot[3];
        Image[] garland;

        RectTransform healthCard;
        RawImage heroPortrait;
        Image healthFill;
        Text healthText;
        Text healthMax;
        Text heroName;
        Text statusText;

        RectTransform crosshair;
        Image ammoArc;
        Text ammoSmall;
        Image hitMarker;

        readonly AbilityUi[] abilities = new AbilityUi[3];
        readonly List<Image> dashPips = new();

        Text weaponName;
        Text ammoBig;
        Text ammoMax;

        RectTransform feedRoot;
        readonly List<FeedEntry> feed = new();

        CanvasGroup banner;
        Text bannerTitle;
        Text bannerSub;

        RectTransform objective;
        Text objectiveText;
        Image stealFill;

        CanvasGroup hint;
        CanvasGroup scope;
        Nameplates nameplates;
        Text prompt;
        Text voiceIndicator;
        Text hintBody;
        float lastHealthValue;
        float regenUntil;
        CanvasGroup death;
        Text deathTimer;
        Text spectateLabel;

        CanvasGroup scoreboard;
        Text scoreboardRed;
        Text scoreboardBlue;

        readonly List<Floater> floaters = new();
        float hitUntil;
        bool killMarker;
        int killStreak;
        int streakRound = -1;
        RectTransform killBanner;
        CanvasGroup killBannerGroup;
        Image killEmblem;
        Image killRing;
        readonly List<Image> killPips = new();
        Text killTitle;
        Text killVictim;
        float killBannerTime = -10f;
        float hurtUntil;
        Image hurtVignette;
        int spectateIndex;
        HeroId? builtFor;

        public static string AbilityIconName(HeroId hero, int slot) => AbilityIcons[(int)hero, slot];

        public void SetVisible(bool visible)
        {
            if (root != null && root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (nameplates != null) nameplates.SetVisible(visible);
        }

        void OnEnable()
        {
            Health.AnyDamaged += OnAnyDamaged;
            Health.AnyKilled += OnAnyKilled;
        }

        void OnDisable()
        {
            Health.AnyDamaged -= OnAnyDamaged;
            Health.AnyKilled -= OnAnyKilled;
        }

        void Start() => Build();

        void Build()
        {
            var canvasGo = new GameObject("HudCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.6f;
            root = (RectTransform)canvasGo.transform;

            hurtVignette = UiKit.Image(root, "Hurt", null, new Color(0.8f, 0.05f, 0.1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000f, 3000f));

            BuildTop();
            BuildHealth();
            BuildCrosshair();
            BuildAbilities();
            BuildWeapon();
            BuildFeed();
            BuildBanner();
            BuildObjective();
            BuildHint();
            BuildDeath();
            BuildScoreboard();
            BuildScope();
            BuildKillBanner();
            nameplates = gameObject.AddComponent<Nameplates>();
            Subtitles.Attach(root);
            gameObject.AddComponent<Minimap>().Build(root);
            gameObject.AddComponent<SnowballHud>().Build(root);
            gameObject.AddComponent<TouchControls>().Build(root);
            gameObject.AddComponent<EmoteWheel>().Build(root);
            gameObject.AddComponent<MatchIntro>();
            prompt = UiKit.Label(root, "Prompt", "", 24, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 330f), new Vector2(700f, 34f), true, 2.5f);
            voiceIndicator = UiKit.Label(root, "Voice", "", 20, new Color(0.6f, 1f, 0.65f), TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(46f, 196f), new Vector2(360f, 30f), true, 2f);
        }

        void BuildKillBanner()
        {
            killBanner = UiKit.Rect("KillBanner", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(420f, 190f));
            killBannerGroup = killBanner.gameObject.AddComponent<CanvasGroup>();
            killRing = UiKit.Image(killBanner, "Ring", UiKit.Ring, UiKit.Gold, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -54f), new Vector2(104f, 104f));
            UiKit.Image(killBanner, "Disc", UiKit.Circle, new Color(0.16f, 0.5f, 0.86f, 0.95f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -54f), new Vector2(86f, 86f));
            var frozen = UiKit.Icon("frozen");
            killEmblem = UiKit.Image(killBanner, "Emblem", frozen != null ? frozen : UiKit.Snowflake, Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -54f), new Vector2(54f, 54f));
            killEmblem.preserveAspect = true;
            for (int i = 0; i < 5; i++)
            {
                float angle = Mathf.Lerp(-60f, 60f, i / 4f) * Mathf.Deg2Rad;
                var pip = UiKit.Image(killBanner, $"Pip{i}", UiKit.Snowflake, UiKit.Gold, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(Mathf.Sin(angle) * 66f, -54f + Mathf.Cos(angle) * 66f), new Vector2(22f, 22f));
                killPips.Add(pip);
            }
            killTitle = UiKit.Label(killBanner, "Title", "", 30, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(420f, 40f), true, 3f);
            killVictim = UiKit.Label(killBanner, "Victim", "", 18, UiKit.Cream, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(420f, 26f), false, 1.5f);
            killBannerGroup.alpha = 0f;
        }

        void ShowKillBanner(int streak, HeroAvatar victim)
        {
            killBannerTime = Time.time;
            killTitle.text = UiText.Get($"kill_{streak}");
            killTitle.color = streak >= 3 ? UiKit.Gold : Color.white;
            killVictim.text = NameOf(victim);
            for (int i = 0; i < killPips.Count; i++) killPips[i].gameObject.SetActive(i < streak);
            var sfx = streak switch
            {
                1 => Audio.Sfx.Kill1,
                2 => Audio.Sfx.Kill2,
                3 => Audio.Sfx.Kill3,
                4 => Audio.Sfx.Kill4,
                _ => Audio.Sfx.Kill5,
            };
            Audio.GameAudio.PlayUi(sfx, 0.95f);
        }

        void UpdateKillBanner(HeroAvatar local)
        {
            var match = MatchManager.Instance;
            int round = match != null ? match.Round.Value * 1000 + match.MatchNumber.Value : -1;
            if (round != streakRound || (local != null && local.Health.IsDead.Value))
            {
                streakRound = round;
                killStreak = 0;
            }
            float age = Time.time - killBannerTime;
            killBannerGroup.alpha = age < 1.8f ? 1f : Mathf.Clamp01(1f - (age - 1.8f) / 0.4f);
            float punch = Mathf.Clamp01(age / 0.18f);
            float scale = Mathf.Lerp(1.9f, 1f, 1f - (1f - punch) * (1f - punch));
            killRing.rectTransform.localScale = Vector3.one * (scale + Mathf.Max(0f, 0.5f - age) * 0.6f);
            killRing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, age * 90f);
            killEmblem.rectTransform.localScale = Vector3.one * scale;
            killTitle.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, punch);
        }

        void BuildScope()
        {
            scope = UiKit.Rect("Scope", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000f, 3000f)).gameObject.AddComponent<CanvasGroup>();
            var ring = UiKit.Image(scope.transform, "Ring", UiKit.Ring, new Color(0.02f, 0.03f, 0.06f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500f, 1500f));
            ring.rectTransform.SetAsFirstSibling();
            float[] sides = { -1f, 1f };
            foreach (float side in sides)
            {
                UiKit.Image(scope.transform, "Side", null, new Color(0.02f, 0.03f, 0.06f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(side * 1350f, 0f), new Vector2(1200f, 3000f));
                UiKit.Image(scope.transform, "Cap", null, new Color(0.02f, 0.03f, 0.06f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, side * 1350f), new Vector2(3000f, 1200f));
            }
            UiKit.Image(scope.transform, "LineH", null, new Color(0f, 0f, 0f, 0.8f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240f, 2f));
            UiKit.Image(scope.transform, "LineV", null, new Color(0f, 0f, 0f, 0.8f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 1240f));
            UiKit.Image(scope.transform, "Dot", UiKit.Circle, new Color(1f, 0.25f, 0.25f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
            scope.alpha = 0f;
            scope.transform.SetSiblingIndex(1);
        }

        void BuildTop()
        {
            var top = UiKit.Rect("Top", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(560f, 92f));
            UiKit.Panel(top, "Plate", UiKit.Berry, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 92f));

            redBox = UiKit.Panel(top, "RedBox", UiKit.Candy, new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-156f, 4f), new Vector2(92f, 76f), true, UiKit.Cream);
            redScore = UiKit.Label(redBox, "Score", "0", 50, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(90f, 70f), true, 3f);
            blueBox = UiKit.Panel(top, "BlueBox", new Color(0.14f, 0.38f, 0.9f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(156f, 4f), new Vector2(92f, 76f), true, UiKit.Cream);
            blueScore = UiKit.Label(blueBox, "Score", "0", 50, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(90f, 70f), true, 3f);

            clock = UiKit.Label(top, "Clock", "5:00", 38, UiKit.Cream, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(200f, 44f), true, 2f);
            roundLabel = UiKit.Label(top, "Round", "", 17, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(240f, 24f), false, 1f);

            for (int i = 0; i < 3; i++)
            {
                redPips.Add(UiKit.Image(top, $"RedPip{i}", UiKit.Snowflake, new Color(1f, 1f, 1f, 0.25f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-118f + i * 0f - i * 22f, -36f), new Vector2(18f, 18f)));
                bluePips.Add(UiKit.Image(top, $"BluePip{i}", UiKit.Snowflake, new Color(1f, 1f, 1f, 0.25f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(118f + i * 22f, -36f), new Vector2(18f, 18f)));
            }

            garland = new Image[13];
            Color[] bulbs = { UiKit.Candy, UiKit.Gold, UiKit.Pine, UiKit.Ice };
            for (int i = 0; i < garland.Length; i++)
            {
                float x = -132f + i * 22f;
                float y = -48f - Mathf.Sin(i / (float)(garland.Length - 1) * Mathf.PI) * 8f;
                garland[i] = UiKit.Image(top, $"Bulb{i}", UiKit.Circle, bulbs[i % bulbs.Length], new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(9f, 12f));
            }

            for (int i = 0; i < 3; i++)
            {
                redSlots[i] = BuildSlot(top, new Vector2(-292f - i * 68f, 8f), Team.Red);
                blueSlots[i] = BuildSlot(top, new Vector2(292f + i * 68f, 8f), Team.Blue);
            }
        }

        TeamSlot BuildSlot(Transform parent, Vector2 position, Team team)
        {
            var slot = new TeamSlot();
            var holder = UiKit.Rect("Slot", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(62f, 80f));
            slot.Frame = UiKit.Image(holder, "Frame", UiKit.Circle, team.ToColor(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(58f, 58f));
            UiKit.Image(holder, "Back", UiKit.Circle, UiKit.PineDark, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(52f, 52f));
            var portraitRect = UiKit.Rect("Portrait", holder, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(52f, 52f));
            portraitRect.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            portraitRect.gameObject.AddComponent<Image>().sprite = UiKit.Circle;
            var raw = UiKit.Rect("Image", portraitRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f)).gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            slot.Portrait = raw;
            slot.DeadShade = UiKit.Image(holder, "Dead", UiKit.Circle, new Color(0f, 0f, 0f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(52f, 52f));
            slot.Label = UiKit.Label(holder, "Label", "", 20, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -29f), new Vector2(52f, 30f), true, 2f);
            UiKit.Image(holder, "HealthBack", UiKit.Rounded, UiKit.Cream, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(50f, 9f), true);
            slot.HealthFill = UiKit.Fill(UiKit.Image(holder, "Health", UiKit.Rounded, team.ToColor(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 7f), new Vector2(46f, 6f)), Image.FillMethod.Horizontal, 0);
            return slot;
        }

        void BuildHealth()
        {
            healthCard = UiKit.Rect("HealthCard", root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(46f, 40f), new Vector2(360f, 150f));
            healthCard.localRotation = Quaternion.Euler(0f, 0f, 6f);
            UiKit.Image(healthCard, "Shadow", UiKit.Rounded, new Color(0f, 0f, 0f, 0.35f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(6f, -6f), new Vector2(360f, 150f), true);
            UiKit.Image(healthCard, "Stripe", UiKit.CandyStripe, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, 150f));
            UiKit.Image(healthCard, "Card", UiKit.Rounded, UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(344f, 134f), true);

            var portraitFrame = UiKit.Image(healthCard, "PortraitFrame", UiKit.Circle, UiKit.Pine, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(66f, 8f), new Vector2(104f, 104f));
            var mask = UiKit.Rect("PortraitMask", portraitFrame.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(94f, 94f));
            mask.gameObject.AddComponent<Image>().sprite = UiKit.Circle;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            mask.GetComponent<Image>().color = UiKit.PineDark;
            heroPortrait = UiKit.Rect("Portrait", mask, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(94f, 94f)).gameObject.AddComponent<RawImage>();
            heroPortrait.raycastTarget = false;

            heroName = UiKit.Label(healthCard, "Name", "", 22, UiKit.Ink, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f, -14f), new Vector2(220f, 28f), true, 0f);
            healthText = UiKit.Label(healthCard, "Health", "0", 62, UiKit.Candy, TextAnchor.LowerLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(124f, 4f), new Vector2(150f, 70f), true, 0f);
            healthMax = UiKit.Label(healthCard, "Max", "/ 0", 22, new Color(0.35f, 0.3f, 0.35f), TextAnchor.LowerLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(236f, -4f), new Vector2(110f, 40f), true, 0f);

            UiKit.Image(healthCard, "BarBack", UiKit.Rounded, new Color(0.1f, 0.08f, 0.12f, 0.85f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(124f, 20f), new Vector2(208f, 18f), true);
            healthFill = UiKit.Fill(UiKit.Image(healthCard, "Bar", UiKit.CandyStripe, Color.white, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(127f, 23f), new Vector2(202f, 12f)), Image.FillMethod.Horizontal, 0);
            statusText = UiKit.Label(healthCard, "Status", "", 16, UiKit.Pine, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, -26f), new Vector2(320f, 22f), false, 1f);
        }

        void BuildCrosshair()
        {
            crosshair = UiKit.Rect("Crosshair", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 120f));
            UiKit.Image(crosshair, "Dot", UiKit.Circle, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5f, 5f));
            for (int i = 0; i < 4; i++)
            {
                var tick = UiKit.Image(crosshair, $"Tick{i}", UiKit.Rounded, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Quaternion.Euler(0, 0, i * 90f) * new Vector3(0f, 13f, 0f), new Vector2(3f, 9f));
                tick.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 90f);
                tick.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.6f);
            }
            UiKit.Image(crosshair, "AmmoBack", UiKit.Ring, new Color(1f, 1f, 1f, 0.18f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74f, 74f));
            ammoArc = UiKit.Fill(UiKit.Image(crosshair, "AmmoArc", UiKit.Ring, new Color(1f, 1f, 1f, 0.85f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74f, 74f)), Image.FillMethod.Radial360, (int)Image.Origin360.Bottom);
            ammoSmall = UiKit.Label(crosshair, "Ammo", "", 16, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -54f), new Vector2(120f, 22f), true, 1.5f);
            hitMarker = UiKit.Image(crosshair, "Hit", UiKit.Snowflake, new Color(1f, 0.35f, 0.35f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
        }

        void BuildAbilities()
        {
            var bar = UiKit.Rect("Abilities", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(420f, 130f));
            string[] keys = { "E", "F", "Q" };
            for (int i = 0; i < 3; i++)
            {
                bool ult = i == 2;
                float size = ult ? 104f : 86f;
                var ui = new AbilityUi();
                var holder = UiKit.Rect($"Ability{i}", bar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-110f + i * 110f + (ult ? 8f : 0f), 22f), new Vector2(size, size));
                UiKit.Image(holder, "Shadow", UiKit.Circle, new Color(0.05f, 0.02f, 0.1f, 0.45f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(3f, -4f), new Vector2(size, size));
                UiKit.Image(holder, "Border", UiKit.Circle, UiKit.Berry, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size + 4f, size + 4f));
                ui.Ring = UiKit.Fill(UiKit.Image(holder, "Ring", UiKit.Ring, UiKit.Gold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size + 10f, size + 10f)), Image.FillMethod.Radial360, (int)Image.Origin360.Top);
                ui.Body = UiKit.Image(holder, "Body", UiKit.Circle, UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
                ui.Icon = UiKit.Image(holder, "Icon", null, UiKit.Ink, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.62f, size * 0.62f));
                ui.Icon.preserveAspect = true;
                ui.Fallback = UiKit.Label(holder, "Letter", "", (int)(size * 0.38f), UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), true, 0f);
                ui.Cooldown = UiKit.Fill(UiKit.Image(holder, "Cooldown", UiKit.Circle, UiKit.Frost, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size)), Image.FillMethod.Radial360, (int)Image.Origin360.Top, false);
                ui.Timer = UiKit.Label(holder, "Timer", "", (int)(size * 0.34f), Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), true, 2.5f);
                var keyTag = UiKit.Panel(holder, "KeyTag", UiKit.PineDeep, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(38f, 28f), false, UiKit.Gold, 2f);
                ui.Key = UiKit.Label(keyTag, "Key", keys[i], 16, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 24f), true, 0f);
                abilities[i] = ui;
            }

            var dash = UiKit.Panel(root, "Stamina", UiKit.PineDeep, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-290f, 36f), new Vector2(150f, 62f));
            for (int i = 0; i < 3; i++)
            {
                UiKit.Image(dash, $"PipBack{i}", UiKit.Circle, UiKit.PineDark, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-42f + i * 42f, 2f), new Vector2(36f, 36f));
                dashPips.Add(UiKit.Image(dash, $"Pip{i}", UiKit.Snowflake, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-42f + i * 42f, 2f), new Vector2(30f, 30f)));
            }
            var tag = UiKit.Panel(dash, "KeyTag", UiKit.Berry, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(70f, 24f), false, UiKit.Gold, 2f);
            UiKit.Label(tag, "Key", "SHIFT", 13, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(66f, 22f), true, 0f);
        }

        void BuildWeapon()
        {
            var panel = UiKit.Rect("Weapon", root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-46f, 40f), new Vector2(320f, 120f));
            panel.localRotation = Quaternion.Euler(0f, 0f, -5f);
            UiKit.Image(panel, "Shadow", UiKit.Rounded, new Color(0.05f, 0.02f, 0.1f, 0.45f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(6f, -6f), new Vector2(320f, 120f), true);
            UiKit.Image(panel, "Stripe", UiKit.CandyStripe, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 120f));
            UiKit.Image(panel, "Card", UiKit.Rounded, UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(304f, 104f), true);
            UiKit.SnowCap(panel, 320f, 77);
            weaponName = UiKit.Label(panel, "Name", "", 18, UiKit.PineDeep, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -16f), new Vector2(270f, 26f), true, 0f);
            ammoBig = UiKit.Label(panel, "Ammo", "", 56, UiKit.Candy, TextAnchor.LowerRight, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-100f, 10f), new Vector2(170f, 66f), true, 0f);
            ammoMax = UiKit.Label(panel, "Max", "", 22, new Color(0.35f, 0.3f, 0.35f), TextAnchor.LowerLeft, new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(-94f, 16f), new Vector2(80f, 40f), true, 0f);
            LocalizedLabel.Bind(UiKit.Label(panel, "ReloadKey", "", 14, new Color(0.3f, 0.28f, 0.32f), TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 16f), new Vector2(150f, 20f), false, 0f), "reload_hint");
        }

        void BuildFeed()
        {
            feedRoot = UiKit.Rect("Feed", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(560f, 320f));
        }

        void BuildBanner()
        {
            var rect = UiKit.Rect("Banner", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(900f, 140f));
            banner = rect.gameObject.AddComponent<CanvasGroup>();
            UiKit.Panel(rect, "Ribbon", UiKit.Berry, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 100f));
            UiKit.Image(rect, "FlakeL", UiKit.Snowflake, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-350f, 0f), new Vector2(56f, 56f));
            UiKit.Image(rect, "FlakeR", UiKit.Snowflake, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(350f, 0f), new Vector2(56f, 56f));
            bannerTitle = UiKit.Label(rect, "Title", "", 44, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(660f, 60f), true, 3f);
            bannerSub = UiKit.Label(rect, "Sub", "", 18, UiKit.Cream, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -28f), new Vector2(660f, 24f), false, 1f);
            banner.alpha = 0f;
        }

        void BuildObjective()
        {
            objective = UiKit.Rect("Objective", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 196f), new Vector2(560f, 64f));
            UiKit.Panel(objective, "Back", UiKit.PineDeep, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 52f), false);
            var gift = UiKit.Icon("gift");
            UiKit.Image(objective, "Icon", gift != null ? gift : UiKit.Snowflake, UiKit.Gold, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30f, 0f), new Vector2(30f, 30f)).preserveAspect = true;
            objectiveText = UiKit.Label(objective, "Text", "", 19, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(14f, 0f), new Vector2(500f, 30f), false, 1f);
            UiKit.Image(objective, "StealBack", UiKit.Rounded, UiKit.PineDark, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(400f, 10f), true);
            stealFill = UiKit.Fill(UiKit.Image(objective, "Steal", UiKit.CandyStripe, Color.white, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(396f, 6f)), Image.FillMethod.Horizontal, 0);
            objective.gameObject.SetActive(false);
        }

        void BuildHint()
        {
            var rect = UiKit.Panel(root, "Hint", UiKit.Cream, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 40f), new Vector2(400f, 376f), true, UiKit.PineDeep, 5f);
            hint = rect.gameObject.AddComponent<CanvasGroup>();
            UiKit.Image(rect, "Header", UiKit.Rounded, UiKit.PineDeep, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(370f, 40f), true);
            LocalizedLabel.Bind(UiKit.Label(rect, "Title", "", 22, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(360f, 36f), true, 0f), "how_to_play");
            hintBody = UiKit.Label(rect, "Body", "", 16, UiKit.Ink, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -64f), new Vector2(350f, 296f), false, 0f);
            hintBody.lineSpacing = 1.05f;
        }

        void BuildDeath()
        {
            var rect = UiKit.Panel(root, "Death", new Color(0.8f, 0.9f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 140f), new Vector2(560f, 150f), true, new Color(0.3f, 0.5f, 0.85f), 5f);
            death = rect.gameObject.AddComponent<CanvasGroup>();
            LocalizedLabel.Bind(UiKit.Label(rect, "Title", "", 26, new Color(0.15f, 0.3f, 0.65f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 34f), new Vector2(500f, 34f), true, 0f), "you_froze");
            deathTimer = UiKit.Label(rect, "Timer", "", 36, UiKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(520f, 50f), true, 0f);
            spectateLabel = UiKit.Label(rect, "Spectate", "", 15, new Color(0.2f, 0.25f, 0.35f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -44f), new Vector2(520f, 22f), false, 0f);
            death.alpha = 0f;
        }

        void BuildScoreboard()
        {
            var rect = UiKit.Panel(root, "Scoreboard", UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(960f, 470f), true, UiKit.Berry, 6f);
            scoreboard = rect.gameObject.AddComponent<CanvasGroup>();
            UiKit.Image(rect, "Header", UiKit.Rounded, UiKit.Berry, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(920f, 52f), true);
            LocalizedLabel.Bind(UiKit.Label(rect, "Title", "", 28, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(900f, 48f), true, 0f), "scoreboard");
            string[] heads = { "col_player", "col_hero", "col_kills", "col_deaths", "col_gifts" };
            for (int c = 0; c < heads.Length; c++)
                LocalizedLabel.Bind(UiKit.Label(rect, $"Head{c}", "", 15, new Color(0.35f, 0.3f, 0.35f), c < 2 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ColumnX[c], -88f), new Vector2(ColumnWidth[c], 24f), true, 0f), heads[c]);

            BuildTeamRows(rect, Team.Red, -118f, scoreRowsRed);
            BuildTeamRows(rect, Team.Blue, -278f, scoreRowsBlue);
            scoreboardRect = rect;
            greenGroup = UiKit.Rect("GreenGroup", rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            greenGroup.anchorMin = Vector2.zero;
            greenGroup.anchorMax = Vector2.one;
            greenGroup.sizeDelta = Vector2.zero;
            BuildTeamRows(greenGroup, Team.Green, -438f, scoreRowsGreen);
            greenGroup.gameObject.SetActive(false);
            scoreboard.alpha = 0f;
        }

        static readonly float[] ColumnX = { 46f, 330f, 560f, 680f, 800f };
        static readonly float[] ColumnWidth = { 270f, 220f, 110f, 110f, 110f };
        readonly Text[,] scoreRowsRed = new Text[3, 5];
        readonly Text[,] scoreRowsBlue = new Text[3, 5];
        readonly Text[,] scoreRowsGreen = new Text[3, 5];
        RectTransform scoreboardRect;
        RectTransform greenGroup;

        void BuildTeamRows(RectTransform rect, Team team, float y, Text[,] cells)
        {
            UiKit.Image(rect, $"{team}Bar", UiKit.Rounded, team.ToColor(), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(30f, y), new Vector2(900f, 34f), true);
            LocalizedLabel.Bind(UiKit.Label(rect, $"{team}Name", "", 18, Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(46f, y), new Vector2(420f, 30f), true, 1f), team == Team.Red ? "red" : team == Team.Blue ? "blue" : "green");
            for (int r = 0; r < 3; r++)
            {
                float rowY = y - 40f - r * 36f;
                if (r % 2 == 0) UiKit.Image(rect, $"{team}Row{r}", UiKit.Rounded, new Color(0.9f, 0.86f, 0.78f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(30f, rowY), new Vector2(900f, 32f), true);
                for (int c = 0; c < 5; c++)
                    cells[r, c] = UiKit.Label(rect, $"{team}Cell{r}{c}", "", 19, UiKit.Ink, c < 2 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ColumnX[c], rowY), new Vector2(ColumnWidth[c], 30f), c == 0, 0f);
            }
        }

        void Update()
        {
            if (root == null) return;
            var local = HeroAvatar.Local;
            UpdateSpectate(local);
            UpdateTop();
            UpdateBanner();
            UpdateHint();
            UpdateFeed();
            UpdateFloaters();
            UpdateScoreboard();
            UpdateKillBanner(local);

            bool alive = local != null && local.Definition != null && local.Health.IsAlive;
            SetActive(healthCard, local != null && local.Definition != null);
            SetActive(crosshair, alive && (ThirdPersonCamera.Instance == null || !ThirdPersonCamera.Instance.EmoteView));
            SetActive(abilities[0].Body.transform.parent.parent, alive);
            SetActive(weaponName.transform.parent, alive);
            SetActive(dashPips[0].transform.parent, alive);

            hurtVignette.color = new Color(0.8f, 0.05f, 0.1f, Mathf.Clamp01((hurtUntil - Time.time) * 0.6f));
            if (local == null || local.Definition == null)
            {
                death.alpha = 0f;
                objective.gameObject.SetActive(false);
                return;
            }

            if (builtFor != local.Hero.Value) ApplyHero(local);
            prompt.text = local.Health.IsAlive ? GameMode.HorseSystem.Prompt() ?? "" : "";
            voiceIndicator.text = Net.VoiceChat.Status();
            UpdateHealth(local);
            UpdateCrosshair(local);
            UpdateAbilities(local);
            UpdateWeapon(local);
            UpdateObjective(local);
            UpdateDeath(local);
        }

        void ApplyHero(HeroAvatar local)
        {
            builtFor = local.Hero.Value;
            heroPortrait.texture = PortraitStudio.Get(local.Definition);
            heroPortrait.color = heroPortrait.texture != null ? Color.white : local.Definition.color;
            heroName.text = local.Definition.displayName.ToString().ToUpperInvariant();
            for (int i = 0; i < 3; i++)
            {
                var sprite = UiKit.Icon(AbilityIcons[(int)local.Hero.Value, i]);
                abilities[i].Icon.sprite = sprite;
                abilities[i].Icon.enabled = sprite != null;
                string name = local.Definition.GetAbility((AbilitySlot)i).name.ToString();
                abilities[i].Fallback.text = sprite == null && name.Length > 0 ? name.Substring(0, 1) : "";
            }
        }

        void UpdateTop()
        {
            var match = MatchManager.Instance;
            if (match == null)
            {
                clock.text = "--:--";
                return;
            }

            bool snow = MatchManager.IsSnowball;
            if (redBox.gameObject.activeSelf == snow)
            {
                redBox.gameObject.SetActive(!snow);
                blueBox.gameObject.SetActive(!snow);
            }
            if (MatchManager.IsDeathmatch)
            {
                var me = PlayerSession.Local;
                int best = 0;
                foreach (var session in PlayerSession.All)
                    if (session != null && session.Kills.Value > best) best = session.Kills.Value;
                redScore.text = me != null ? me.Kills.Value.ToString() : "0";
                blueScore.text = best.ToString();
            }
            else
            {
                redScore.text = match.RedGifts.Value.ToString();
                blueScore.text = match.BlueGifts.Value.ToString();
            }
            int seconds = Mathf.CeilToInt(match.PhaseRemaining);
            clock.text = match.Phase.Value == MatchPhase.Warmup ? "--:--" : $"{seconds / 60}:{seconds % 60:00}";
            clock.color = match.Overtime.Value ? UiKit.Candy : UiKit.Cream;
            roundLabel.text = match.Phase.Value switch
            {
                MatchPhase.Warmup => UiText.Get("warmup"),
                MatchPhase.Countdown => UiText.Format("round_ready", match.Round.Value),
                MatchPhase.Playing when MatchManager.IsDeathmatch => "DM",
                MatchPhase.Playing => match.Overtime.Value ? UiText.Get("overtime") : UiText.Format("round_n", match.Round.Value),
                MatchPhase.RoundOver => UiText.Get("round_over"),
                _ => UiText.Get("match_over"),
            };

            int toWin = match.RoundsToWin;
            for (int i = 0; i < redPips.Count; i++)
            {
                redPips[i].gameObject.SetActive(i < toWin && !snow);
                bluePips[i].gameObject.SetActive(i < toWin && !snow);
                redPips[i].color = i < match.RedRounds.Value ? UiKit.Gold : new Color(1f, 1f, 1f, 0.22f);
                bluePips[i].color = i < match.BlueRounds.Value ? UiKit.Gold : new Color(1f, 1f, 1f, 0.22f);
            }

            for (int i = 0; i < garland.Length; i++)
            {
                var c = garland[i].color;
                c.a = 0.55f + 0.45f * Mathf.Sin(Time.time * 3f + i * 1.3f);
                garland[i].color = c;
            }

            FillSlots(redSlots, snow ? Team.None : Team.Red);
            FillSlots(blueSlots, snow ? Team.None : Team.Blue);
        }

        void FillSlots(TeamSlot[] slots, Team team)
        {
            int index = 0;
            foreach (var avatar in HeroAvatar.All)
            {
                if (avatar.Team.Value != team || index >= slots.Length) continue;
                var slot = slots[index++];
                slot.Frame.transform.parent.gameObject.SetActive(true);
                var texture = PortraitStudio.Get(avatar.Definition);
                slot.Portrait.texture = texture;
                slot.Portrait.color = texture != null ? Color.white : (avatar.Definition != null ? avatar.Definition.color : Color.gray);
                slot.HealthFill.fillAmount = avatar.Health.Fraction;
                bool dead = avatar.Health.IsDead.Value;
                slot.DeadShade.color = new Color(0f, 0f, 0f, dead ? 0.65f : 0f);
                if (dead)
                {
                    double remaining = avatar.Health.RespawnAt.Value - ServerNow();
                    slot.Label.text = Mathf.Max(0, Mathf.CeilToInt((float)remaining)).ToString();
                }
                else
                {
                    slot.Label.text = "";
                }
                slot.Frame.color = avatar == HeroAvatar.Local ? UiKit.Gold : team.ToColor();
            }
            for (; index < slots.Length; index++) slots[index].Frame.transform.parent.gameObject.SetActive(false);
        }

        void UpdateHealth(HeroAvatar local)
        {
            var health = local.Health;
            healthText.text = Mathf.CeilToInt(health.Current.Value).ToString();
            healthMax.text = $"/ {Mathf.CeilToInt(health.Max)}";
            healthFill.fillAmount = Mathf.Lerp(healthFill.fillAmount, health.Fraction, 1f - Mathf.Exp(-14f * Time.deltaTime));
            healthText.color = health.Fraction < 0.3f ? Color.Lerp(UiKit.Candy, Color.white, Mathf.PingPong(Time.time * 3f, 1f) * 0.4f) : UiKit.Candy;

            string status = "";
            if (local.Status.Stunned.Value) status += UiText.Get("stunned") + "   ";
            if (local.Status.MoveMultiplier.Value < 0.99f) status += UiText.Get("slowed") + "   ";
            if (local.Status.Poisoned.Value) status += UiText.Get("poisoned") + "   ";
            if (health.Current.Value > lastHealthValue + 0.1f && health.Current.Value < health.Max) regenUntil = Time.time + 0.7f;
            lastHealthValue = health.Current.Value;
            if (Time.time < regenUntil) status += UiText.Get("regen") + "   ";
            statusText.text = status;
        }

        void UpdateCrosshair(HeroAvatar local)
        {
            var weapon = local.Weapon;
            var stats = weapon.CurrentStats;
            bool sniper = local.Abilities.State.Value == HeroState.Sniper;
            bool scoped = sniper && GameInput.AimHeld;
            scope.alpha = Mathf.MoveTowards(scope.alpha, scoped ? 1f : 0f, Time.deltaTime * 8f);
            crosshair.localScale = Vector3.one * (scoped ? 0.6f : sniper ? 1.3f : 1f);
            if (stats == null) return;

            if (sniper)
            {
                ammoArc.fillAmount = local.Abilities.StateCharges.Value / Mathf.Max(1f, local.Definition.ultimate.count);
                ammoSmall.text = $"{local.Abilities.StateCharges.Value}";
            }
            else if (stats.HasInfiniteAmmo)
            {
                ammoArc.fillAmount = 1f;
                ammoSmall.text = "∞";
            }
            else if (weapon.Reloading)
            {
                ammoArc.fillAmount = weapon.ReloadProgress;
                ammoSmall.text = "...";
            }
            else
            {
                ammoArc.fillAmount = stats.magazineSize > 0 ? weapon.Ammo / (float)stats.magazineSize : 1f;
                ammoSmall.text = $"{weapon.Ammo} / {stats.magazineSize}";
            }
            ammoArc.color = weapon.Reloading ? UiKit.Gold : weapon.Ammo <= Mathf.Max(1, stats.magazineSize / 4) && !stats.HasInfiniteAmmo ? UiKit.Candy : new Color(1f, 1f, 1f, 0.85f);

            float hit = Mathf.Clamp01((hitUntil - Time.time) / 0.22f);
            hitMarker.color = killMarker ? new Color(1f, 0.15f, 0.15f, hit) : new Color(1f, 1f, 1f, hit);
            hitMarker.rectTransform.localScale = Vector3.one * ((killMarker ? 1.5f : 1f) + (1f - hit) * 0.5f);
            hitMarker.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (1f - hit) * 30f);
        }

        void UpdateAbilities(HeroAvatar local)
        {
            var abil = local.Abilities;
            for (int i = 0; i < 3; i++)
            {
                var slot = (AbilitySlot)i;
                var ui = abilities[i];
                bool ult = slot == AbilitySlot.Ultimate;
                float fraction = abil.CooldownFraction(slot);
                bool active = ult && abil.InState;
                bool ready = ult ? abil.UltReady : fraction <= 0f;

                ui.Cooldown.fillAmount = active ? 0f : fraction;
                ui.Timer.text = active ? $"{abil.StateRemaining:0.0}"
                    : ult ? (ready ? "" : $"{Mathf.CeilToInt(abil.UltSecondsLeft)}")
                    : (ready ? "" : $"{abil.CooldownRemaining(slot):0}");
                ui.Ring.fillAmount = ult ? abil.UltFraction : ready ? 1f : 1f - fraction;
                ui.Ring.color = ult && ready ? Color.Lerp(UiKit.Gold, Color.white, Mathf.PingPong(Time.time * 2f, 1f)) : ready ? UiKit.Gold : new Color(1f, 1f, 1f, 0.35f);
                ui.Body.color = active ? UiKit.Ice : ready ? UiKit.Cream : new Color(0.75f, 0.74f, 0.72f);
                float pulse = ult && ready ? 1f + Mathf.Sin(Time.time * 5f) * 0.04f : 1f;
                ui.Body.transform.parent.localScale = Vector3.one * pulse;
            }

            float charges = local.Motor.Stamina;
            for (int i = 0; i < dashPips.Count; i++)
            {
                bool visible = i < local.Motor.MaxStamina;
                dashPips[i].gameObject.SetActive(visible);
                float fill = Mathf.Clamp01(charges - i);
                dashPips[i].color = fill >= 1f ? UiKit.Ice : new Color(1f, 1f, 1f, 0.15f + fill * 0.35f);
                dashPips[i].rectTransform.localScale = Vector3.one * (fill >= 1f ? 1f : 0.75f + fill * 0.2f);
            }
        }

        void UpdateWeapon(HeroAvatar local)
        {
            var stats = local.Weapon.CurrentStats;
            if (stats == null) return;
            weaponName.text = stats.name.ToString().ToUpperInvariant();
            if (local.Abilities.State.Value == HeroState.Sniper)
            {
                ammoBig.text = local.Abilities.StateCharges.Value.ToString();
                ammoMax.text = $"/ {local.Definition.ultimate.count}";
            }
            else if (stats.HasInfiniteAmmo)
            {
                ammoBig.text = "∞";
                ammoMax.text = "";
            }
            else
            {
                ammoBig.text = local.Weapon.Reloading ? "··" : local.Weapon.Ammo.ToString();
                ammoMax.text = $"/ {stats.magazineSize}";
            }
        }

        void UpdateObjective(HeroAvatar local)
        {
            int carried = Gift.CountCarriedBy(local);
            var enemyZone = GiftZone.For(local.Team.Value.Opponent());
            bool stealing = enemyZone != null && local.Health.IsAlive && enemyZone.Contains(local.transform.position) && Gift.CountInZone(enemyZone.team) > 0
                && carried < local.Definition.giftCapacity;

            bool show = carried > 0 || stealing;
            objective.gameObject.SetActive(show);
            if (!show) return;

            if (stealing)
            {
                objectiveText.text = UiText.Get("stealing");
                var match = MatchManager.Instance;
                stealProgressTimer += Time.deltaTime;
                float steal = match != null && match.Rules.stealTime > 0f ? Mathf.Repeat(stealProgressTimer, match.Rules.stealTime) / match.Rules.stealTime : 0f;
                stealFill.fillAmount = steal;
            }
            else
            {
                stealProgressTimer = 0f;
                objectiveText.text = UiText.Format("carrying", carried, local.Definition.giftCapacity);
                stealFill.fillAmount = 0f;
            }
        }

        float stealProgressTimer;

        void UpdateDeath(HeroAvatar local)
        {
            bool dead = local.Health.IsDead.Value;
            death.alpha = Mathf.MoveTowards(death.alpha, dead ? 1f : 0f, Time.deltaTime * 4f);
            if (!dead) return;
            double remaining = local.Health.RespawnAt.Value - ServerNow();
            deathTimer.text = UiText.Format("respawn_in", Mathf.Max(0, Mathf.CeilToInt((float)remaining)));
            var cam = ThirdPersonCamera.Instance;
            var watched = cam != null && cam.Target != null ? cam.Target.GetComponent<HeroAvatar>() : null;
            spectateLabel.text = watched != null && watched != local ? UiText.Format("spectating", NameOf(watched)) : "";
        }

        void UpdateSpectate(HeroAvatar local)
        {
            var cam = ThirdPersonCamera.Instance;
            if (local == null || cam == null) return;
            if (local.Health.IsDead.Value)
            {
                var allies = HeroAvatar.All.FindAll(a => a != local && a.Team.Value == local.Team.Value && a.Health.IsAlive);
                if (GameInput.PointerPressed) spectateIndex++;
                cam.Target = allies.Count > 0 ? allies[spectateIndex % allies.Count].transform : local.transform;
            }
            else if (cam.Target != local.transform)
            {
                cam.SnapBehind(local.transform);
            }
        }

        void UpdateBanner()
        {
            var match = MatchManager.Instance;
            string title = null;
            string sub = null;
            if (match != null)
            {
                int seconds = Mathf.CeilToInt(match.PhaseRemaining);
                switch (match.Phase.Value)
                {
                    case MatchPhase.Countdown:
                        title = seconds > 0 ? seconds.ToString() : UiText.Get("go");
                        sub = MatchManager.IsDeathmatch ? UiText.Format("dm_sub", match.KillTarget) : MatchManager.IsSnowball ? UiText.Get("snow_sub") : UiText.Format("round_sub", match.Round.Value, match.MaxRounds);
                        break;
                    case MatchPhase.RoundOver:
                        title = match.LastWinner.Value == Team.None ? UiText.Get("draw") : UiText.Format("round_won", match.LastWinner.Value.DisplayName().ToUpperInvariant());
                        sub = UiText.Format("rounds_score", match.RedRounds.Value, match.BlueRounds.Value);
                        break;
                    case MatchPhase.MatchOver:
                        title = null;
                        break;
                    case MatchPhase.Warmup:
                        title = MatchManager.IsDeathmatch ? UiText.Get("dm_title") : MatchManager.IsSnowball ? UiText.Get("snow_title") : UiText.Get("warmup");
                        sub = UiText.Get("warmup_sub");
                        break;
                }
            }

            if (GameInput.ScoreboardHeld) title = null;
            banner.alpha = Mathf.MoveTowards(banner.alpha, title != null ? 1f : 0f, Time.deltaTime * 6f);
            if (title != null)
            {
                bannerTitle.text = title;
                bannerSub.text = sub;
            }
        }

        void UpdateHint()
        {
            var match = MatchManager.Instance;
            bool show = match == null || match.Phase.Value is MatchPhase.Warmup or MatchPhase.Countdown
                || (match.Phase.Value == MatchPhase.Playing && match.Round.Value == 1 && (MatchManager.IsSnowball ? match.SnowballDuration : match.RoundDuration) - match.PhaseRemaining < 25f);
            hint.alpha = Mathf.MoveTowards(hint.alpha, show ? 1f : 0f, Time.deltaTime * 2f);
            if (hint.alpha > 0f) hintBody.text = MatchManager.IsDeathmatch ? UiText.Format("hint_body_dm", match != null ? match.KillTarget : 20) : MatchManager.IsSnowball ? UiText.Get("hint_body_snow") : UiText.Get("hint_body");
        }

        void UpdateScoreboard()
        {
            bool show = GameInput.ScoreboardHeld;
            scoreboard.alpha = Mathf.MoveTowards(scoreboard.alpha, show ? 1f : 0f, Time.deltaTime * 10f);
            if (!show) return;
            bool snow = MatchManager.IsSnowball;
            if (greenGroup.gameObject.activeSelf != snow)
            {
                greenGroup.gameObject.SetActive(snow);
                scoreboardRect.sizeDelta = new Vector2(960f, snow ? 620f : 470f);
            }
            FillTeamRows(Team.Red, scoreRowsRed);
            FillTeamRows(Team.Blue, scoreRowsBlue);
            if (snow) FillTeamRows(Team.Green, scoreRowsGreen);
        }

        void FillTeamRows(Team team, Text[,] cells)
        {
            int row = 0;
            foreach (var session in PlayerSession.All)
            {
                if (session.Team.Value != team || row >= 3) continue;
                string hero = session.HasHero.Value && roster != null && roster.TryGet(session.Hero.Value, out var def) ? def.displayName.ToString() : "—";
                cells[row, 0].text = session.DisplayName + (session.IsBot.Value ? UiText.Get("bot_tag") : "");
                cells[row, 0].color = session == PlayerSession.Local ? UiKit.Berry : UiKit.Ink;
                cells[row, 1].text = hero;
                cells[row, 2].text = session.Kills.Value.ToString();
                cells[row, 3].text = session.Deaths.Value.ToString();
                cells[row, 4].text = session.GiftsDelivered.Value.ToString();
                row++;
            }
            for (; row < 3; row++)
                for (int c = 0; c < 5; c++) cells[row, c].text = "";
        }

        void OnAnyDamaged(Health target, float amount, Vector3 point, ulong attackerId)
        {
            var local = HeroAvatar.Local;
            if (local == null || root == null) return;
            if (attackerId == local.NetworkObjectId && target.Avatar != local)
            {
                hitUntil = Time.time + 0.22f;
                killMarker = false;
                SpawnFloater(point, amount);
                Audio.GameAudio.PlayUi(Audio.Sfx.HitMarker, 0.55f);
            }
            if (target.Avatar == local) hurtUntil = Time.time + 0.45f;
        }

        void SpawnFloater(Vector3 world, float amount)
        {
            bool big = amount >= 60f;
            var label = UiKit.Label(root, "Damage", Mathf.RoundToInt(amount).ToString(), big ? 52 : 38, big ? UiKit.Gold : new Color(1f, 0.95f, 0.85f), TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180f, 64f), true, 3f);
            floaters.Add(new Floater { Label = label, World = world + Random.insideUnitSphere * 0.3f, Time = Time.time });
        }

        void UpdateFloaters()
        {
            var cam = Camera.main;
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                var f = floaters[i];
                float age = Time.time - f.Time;
                if (age > 0.9f || cam == null)
                {
                    Destroy(f.Label.gameObject);
                    floaters.RemoveAt(i);
                    continue;
                }
                Vector3 screen = cam.WorldToScreenPoint(f.World + Vector3.up * (0.6f + age * 1.4f));
                if (screen.z < 0f)
                {
                    f.Label.enabled = false;
                    continue;
                }
                f.Label.enabled = true;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var local);
                var rect = f.Label.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = local;
                var color = f.Label.color;
                color.a = 1f - Mathf.Clamp01((age - 0.5f) / 0.4f);
                f.Label.color = color;
                rect.localScale = Vector3.one * (1f + Mathf.Max(0f, 0.2f - age) * 4f);
            }
        }

        void OnAnyKilled(HeroAvatar killer, HeroAvatar victim)
        {
            var me = HeroAvatar.Local;
            if (me != null && killer == me && victim != me)
            {
                hitUntil = Time.time + 0.35f;
                killMarker = true;
                killStreak = Mathf.Min(killStreak + 1, 5);
                ShowKillBanner(killStreak, victim);
                var voice = me.GetComponent<Audio.HeroAudio>();
                if (voice != null) voice.SayKill();
            }
            if (feedRoot == null) return;
            bool dm = MatchManager.IsDeathmatch;
            bool involved = me != null && (killer == me || victim == me);
            Color killerColor = killer != null && !dm ? killer.Team.Value.ToColor() : new Color(0.25f, 0.27f, 0.36f);
            Color victimColor = victim != null && !dm ? victim.Team.Value.ToColor() : new Color(0.25f, 0.27f, 0.36f);
            var entry = UiKit.Rect("Entry", feedRoot, new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(560f, 48f));
            UiKit.Image(entry, "Border", UiKit.Rounded, involved ? UiKit.Gold : new Color(0f, 0f, 0f, 0.55f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(560f, 48f), true);
            UiKit.Image(entry, "KillerBack", UiKit.Rounded, Darken(killerColor), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-283f, 0f), new Vector2(273f, 42f), true);
            UiKit.Image(entry, "VictimBack", UiKit.Rounded, Darken(victimColor), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-3f, 0f), new Vector2(240f, 42f), true);
            UiKit.Image(entry, "IconBack", UiKit.Circle, new Color(0.16f, 0.5f, 0.86f, 0.95f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-263f, 0f), new Vector2(40f, 40f));
            bool suicide = killer == null || killer == victim;
            if (!suicide)
                UiKit.Label(entry, "Killer", NameOf(killer), 20, Color.white, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-292f, 0f), new Vector2(250f, 38f), true, 1.5f);
            var frozen = UiKit.Icon("frozen");
            UiKit.Image(entry, "Icon", frozen != null ? frozen : UiKit.Snowflake, Color.white, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-263f, 0f), new Vector2(26f, 26f)).preserveAspect = true;
            UiKit.Label(entry, "Victim", NameOf(victim), 20, Color.white, TextAnchor.MiddleLeft, new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-236f, 0f), new Vector2(226f, 38f), true, 1.5f);
            feed.Insert(0, new FeedEntry { Rect = entry, Time = Time.time });
            while (feed.Count > 5)
            {
                Destroy(feed[^1].Rect.gameObject);
                feed.RemoveAt(feed.Count - 1);
            }
        }

        void UpdateFeed()
        {
            for (int i = feed.Count - 1; i >= 0; i--)
            {
                float age = Time.time - feed[i].Time;
                if (age > 7f)
                {
                    Destroy(feed[i].Rect.gameObject);
                    feed.RemoveAt(i);
                    continue;
                }
                var rect = feed[i].Rect;
                rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, new Vector2(0f, -i * 54f), 1f - Mathf.Exp(-12f * Time.deltaTime));
            }
        }

        static Color Darken(Color c) => Color.Lerp(c, Color.black, 0.25f);

        static string NameOf(HeroAvatar avatar)
        {
            if (avatar == null) return "?";
            string hero = avatar.Definition != null ? avatar.Definition.displayName.ToString() : "";
            return avatar.TryGetSession(out var session) ? $"{session.DisplayName} · {hero}" : hero;
        }

        static double ServerNow() => GameClock.Now;

        static void SetActive(Transform target, bool active)
        {
            if (target != null && target.gameObject.activeSelf != active) target.gameObject.SetActive(active);
        }
    }
}

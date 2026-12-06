using System.Collections.Generic;
using Christmas.Core;
using Christmas.GameMode;
using Christmas.Heroes;
using UnityEngine;
using UnityEngine.UI;

namespace Christmas.UI
{
    public class SnowballHud : MonoBehaviour
    {
        class Pill
        {
            public RectTransform Root;
            public Image Border;
            public Image Crown;
            public Text Name;
            public Text Size;
        }

        const float RadarSize = 230f;

        RectTransform root;
        readonly Pill[] pills = new Pill[MatchManager.BallCount];
        RectTransform radar;
        RectTransform radarMap;
        Image lake;
        readonly List<Image> fires = new();
        readonly Image[] balls = new Image[MatchManager.BallCount];
        readonly List<Image> mates = new();
        RectTransform self;
        Text prompt;
        Text wall;

        public void Build(RectTransform hudRoot)
        {
            root = UiKit.Rect("Snowball", hudRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.sizeDelta = Vector2.zero;

            for (int i = 0; i < pills.Length; i++)
            {
                var team = TeamExtensions.SnowTeams[i];
                var pill = new Pill();
                pill.Root = UiKit.Rect($"Pill{i}", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2((i - 1) * 250f, -116f), new Vector2(236f, 50f));
                pill.Border = UiKit.Image(pill.Root, "Border", UiKit.Rounded, UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(236f, 50f), true);
                UiKit.Image(pill.Root, "Back", UiKit.Rounded, Color.Lerp(team.ToColor(), Color.black, 0.25f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(228f, 42f), true);
                UiKit.Image(pill.Root, "Ball", UiKit.Circle, Color.white, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(26f, 0f), new Vector2(30f, 30f));
                pill.Name = UiKit.Label(pill.Root, "Name", "", 15, Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(48f, 0f), new Vector2(110f, 40f), true, 1f);
                pill.Size = UiKit.Label(pill.Root, "Size", "", 24, Color.white, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(80f, 40f), true, 2f);
                var crown = UiKit.Icon("crown");
                pill.Crown = UiKit.Image(pill.Root, "Crown", crown != null ? crown : UiKit.Snowflake, UiKit.Gold, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(30f, 30f));
                pill.Crown.preserveAspect = true;
                pills[i] = pill;
            }

            var frame = UiKit.Image(root, "RadarFrame", UiKit.Circle, UiKit.Gold, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(RadarSize + 12f, RadarSize + 12f));
            radar = frame.rectTransform;
            radarMap = UiKit.Image(radar, "Snow", UiKit.Circle, new Color(0.9f, 0.94f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(RadarSize, RadarSize)).rectTransform;
            lake = UiKit.Image(radarMap, "Lake", UiKit.Circle, new Color(0.55f, 0.78f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            for (int i = 0; i < balls.Length; i++)
                balls[i] = UiKit.Image(radarMap, $"Ball{i}", UiKit.Circle, TeamExtensions.SnowTeams[i].ToColor(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 14f));
            self = UiKit.Image(radarMap, "Self", UiKit.Rounded, Color.black, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 16f)).rectTransform;

            prompt = UiKit.Label(root, "Prompt", "", 22, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(900f, 32f), true, 2.5f);
            wall = UiKit.Label(root, "Wall", "", 18, UiKit.Cream, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(46f, 232f), new Vector2(380f, 28f), true, 2f);
            root.gameObject.SetActive(false);
        }

        void Update()
        {
            if (root == null) return;
            var match = MatchManager.Instance;
            var local = HeroAvatar.Local;
            bool show = match != null && match.IsSpawned && MatchManager.IsSnowball && local != null && !MatchIntro.Playing;
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) return;

            var snapshot = match.Balls.Value;
            int leader = 0;
            for (int i = 1; i < pills.Length; i++)
                if (snapshot.Radius(i) > snapshot.Radius(leader)) leader = i;
            for (int i = 0; i < pills.Length; i++)
            {
                var team = TeamExtensions.SnowTeams[i];
                var pill = pills[i];
                pill.Name.text = team.DisplayName();
                pill.Size.text = UiText.Format("ball_size", (snapshot.Radius(i) * 2f).ToString("0.0"));
                pill.Border.color = local.Team.Value == team ? UiKit.Gold : new Color(1f, 1f, 1f, 0.5f);
                pill.Crown.enabled = i == leader && snapshot.Radius(i) > MatchManager.BallStartRadius + 0.05f;
                pill.Root.localScale = Vector3.one * (local.Team.Value == team ? 1.06f : 1f);
            }

            UpdateRadar(match, local, snapshot);
            UpdatePrompts(match, local, snapshot);
        }

        void UpdateRadar(MatchManager match, HeroAvatar local, SnowballSnapshot snapshot)
        {
            var field = SnowField.Instance;
            if (field == null) return;
            float scale = RadarSize * 0.5f / field.radius;
            lake.rectTransform.sizeDelta = Vector2.one * field.lakeRadius * 2f * scale;
            while (fires.Count < field.bonfires.Length)
                fires.Add(UiKit.Image(radarMap, "Fire", UiKit.Circle, new Color(1f, 0.55f, 0.15f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f)));
            for (int i = 0; i < field.bonfires.Length; i++)
                if (field.bonfires[i] != null) fires[i].rectTransform.anchoredPosition = Point(field, field.bonfires[i].position, scale);
            for (int i = 0; i < balls.Length; i++)
            {
                balls[i].rectTransform.anchoredPosition = Point(field, snapshot.Position(i), scale);
                balls[i].rectTransform.sizeDelta = Vector2.one * Mathf.Max(10f, snapshot.Radius(i) * 2f * scale * 1.6f);
            }
            int mate = 0;
            foreach (var avatar in HeroAvatar.All)
            {
                if (avatar == null || avatar == local || avatar.Team.Value != local.Team.Value || !avatar.Health.IsAlive) continue;
                if (mate >= mates.Count) mates.Add(UiKit.Image(radarMap, "Mate", UiKit.Circle, Color.Lerp(local.Team.Value.ToColor(), Color.white, 0.3f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9f, 9f)));
                mates[mate].gameObject.SetActive(true);
                mates[mate++].rectTransform.anchoredPosition = Point(field, avatar.transform.position, scale);
            }
            for (int i = mate; i < mates.Count; i++) mates[i].gameObject.SetActive(false);
            self.anchoredPosition = Point(field, local.transform.position, scale);
            var cam = ThirdPersonCamera.Instance;
            float yaw = cam != null ? cam.Yaw : local.transform.eulerAngles.y;
            self.localRotation = Quaternion.Euler(0f, 0f, -yaw);
            self.SetAsLastSibling();
        }

        static Vector2 Point(SnowField field, Vector3 world, float scale)
        {
            Vector3 local = world - field.Center;
            return new Vector2(local.x, local.z) * scale;
        }

        void UpdatePrompts(MatchManager match, HeroAvatar local, SnowballSnapshot snapshot)
        {
            int own = local.Team.Value.SnowIndex();
            string text = "";
            if (local.Health.IsAlive && own >= 0 && match.Phase.Value is MatchPhase.Playing or MatchPhase.Warmup)
            {
                int pushing = SnowballControls.PushingBall;
                if (pushing == own) text = match.PushersOf(own) >= 2 ? UiText.Get("snow_push_team") : UiText.Get("snow_pushing");
                else if (pushing >= 0) text = UiText.Get("snow_push_enemy");
                else
                {
                    Vector3 offset = snapshot.Position(own) - local.transform.position;
                    offset.y = 0f;
                    if (offset.magnitude < snapshot.Radius(own) + 4f) text = UiText.Get("snow_push_hint");
                    else if (offset.magnitude > 25f) text = UiText.Get("snow_find_ball");
                }
            }
            prompt.text = text;

            match.CanBuildWall(local, out float remaining);
            wall.text = remaining > 0f ? UiText.Format("snow_wall_wait", Mathf.CeilToInt(remaining)) : UiText.Get("snow_wall_ready");
            wall.color = remaining > 0f ? new Color(1f, 1f, 1f, 0.55f) : UiKit.Gold;
        }
    }
}

using System.Collections.Generic;
using Christmas.Core;
using Christmas.GameMode;
using Christmas.Heroes;
using UnityEngine;
using UnityEngine.UI;

namespace Christmas.UI
{
    public class MatchIntro : MonoBehaviour
    {
        struct Shot
        {
            public Vector3 FromPosition;
            public Vector3 ToPosition;
            public Vector3 FromLook;
            public Vector3 ToLook;
        }

        public static bool Playing { get; private set; }
        public static float NarrationUntil { get; private set; }

        RectTransform root;
        CanvasGroup group;
        RectTransform topBar;
        RectTransform bottomBar;
        Text teamTitle;
        Text teamSub;
        Text roster;
        Text caption;
        int shownForMatch = -1;
        float startTime;
        float duration;
        Team first;
        Team second;
        Shot firstShot;
        Shot secondShot;
        Team showingTeam = Team.None;

        void Start()
        {
            var canvasGo = new GameObject("IntroCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.6f;
            root = (RectTransform)canvasGo.transform;
            group = canvasGo.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            topBar = UiKit.Image(root, "Top", null, Color.black, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(4000f, 130f)).rectTransform;
            bottomBar = UiKit.Image(root, "Bottom", null, Color.black, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000f, 170f)).rectTransform;
            teamTitle = UiKit.Label(root, "Team", "", 64, Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(90f, 60f), new Vector2(1100f, 80f), true, 4f);
            teamSub = UiKit.Label(root, "Sub", "", 24, UiKit.Gold, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(94f, 128f), new Vector2(1250f, 32f), true, 2f);
            caption = UiKit.Label(topBar, "Caption", "", 32, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(1700f, 70f), true, 2f);
            roster = UiKit.Label(root, "Roster", "", 26, UiKit.Cream, TextAnchor.MiddleRight, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-90f, 30f), new Vector2(900f, 130f), false, 2f);
            roster.supportRichText = true;
        }

        void Update()
        {
            var match = MatchManager.Instance;
            var local = HeroAvatar.Local;
            var cam = ThirdPersonCamera.Instance;
            if (root == null || cam == null) return;

            if (!Playing && match != null && match.IsSpawned && local != null && !MatchManager.IsDeathmatch
                && match.Phase.Value == MatchPhase.Countdown && match.Round.Value == 1 && shownForMatch != match.MatchNumber.Value
                && match.PhaseRemaining > MatchManager.IntroDuration * 0.6f)
            {
                Begin(match, local);
            }

            if (!Playing) return;
            float t = Time.time - startTime;
            if (t >= duration || local == null || match == null || match.Phase.Value != MatchPhase.Countdown)
            {
                End(cam, local);
                return;
            }

            float half = duration * 0.5f;
            bool firstHalf = t < half;
            var shot = firstHalf ? firstShot : secondShot;
            float k = Mathf.SmoothStep(0f, 1f, (firstHalf ? t : t - half) / half);
            cam.transform.position = Vector3.Lerp(shot.FromPosition, shot.ToPosition, k);
            cam.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(shot.FromLook, shot.ToLook, k) - cam.transform.position);
            cam.Camera.fieldOfView = Mathf.Lerp(cam.Camera.fieldOfView, 52f, 1f - Mathf.Exp(-4f * Time.deltaTime));

            var team = firstHalf ? first : second;
            if (team != showingTeam)
            {
                showingTeam = team;
                Fill(team, local);
            }

            float fadeIn = Mathf.Clamp01(t / 0.35f);
            float fadeOut = Mathf.Clamp01((duration - t) / 0.4f);
            group.alpha = Mathf.Min(fadeIn, fadeOut);
            float swap = firstHalf ? Mathf.Clamp01((half - t) / 0.25f) : Mathf.Clamp01((t - half) / 0.25f);
            teamTitle.color = new Color(teamTitle.color.r, teamTitle.color.g, teamTitle.color.b, swap);
            teamSub.color = new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, swap);
            roster.color = new Color(1f, 1f, 1f, swap);
        }

        void Begin(MatchManager match, HeroAvatar local)
        {
            shownForMatch = match.MatchNumber.Value;
            first = local.Team.Value == Team.None ? Team.Red : local.Team.Value;
            second = MatchManager.IsSnowball ? Team.None : first.Opponent();
            firstShot = BuildShot(first, 1f);
            secondShot = MatchManager.IsSnowball ? AerialShot() : BuildShot(second, -1f);
            duration = Mathf.Min(MatchManager.IntroDuration, match.PhaseRemaining - 1.5f);
            startTime = Time.time;
            showingTeam = Team.None;
            Playing = true;
            ThirdPersonCamera.Instance.Cinematic = true;
            Audio.GameAudio.PlayUi(Audio.Sfx.RoundStart, 0.5f);
            caption.text = UiText.Get(MatchManager.IsSnowball ? "snow_contest" : "contest");
            float narration = Audio.GameAudio.PlayVoice(MatchManager.IsSnowball ? "narrator_snow_contest" : "narrator_contest", null, 1f);
            NarrationUntil = Time.time + Mathf.Max(0f, narration);
        }

        void End(ThirdPersonCamera cam, HeroAvatar local)
        {
            Playing = false;
            group.alpha = 0f;
            cam.Cinematic = false;
            if (local != null) cam.SnapBehind(local.transform);
        }

        static Shot AerialShot()
        {
            var field = SnowField.Instance;
            Vector3 center = field != null ? field.Center : Vector3.zero;
            return new Shot
            {
                FromPosition = center + new Vector3(-34f, 24f, -30f),
                ToPosition = center + new Vector3(22f, 19f, -34f),
                FromLook = center + new Vector3(-6f, 0f, 4f),
                ToLook = center,
            };
        }

        Shot BuildShot(Team team, float sweep)
        {
            var members = new List<HeroAvatar>();
            foreach (var avatar in HeroAvatar.All)
                if (avatar != null && avatar.Team.Value == team) members.Add(avatar);

            Vector3 center = Vector3.zero;
            Vector3 forward = Vector3.forward;
            if (members.Count > 0)
            {
                foreach (var member in members) center += member.transform.position;
                center /= members.Count;
            }
            else
            {
                var point = TeamSpawnPoint.Pick(team);
                if (point != null) center = point.position;
            }
            var spawn = TeamSpawnPoint.Pick(team);
            if (spawn != null) forward = spawn.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = -center.normalized;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 look = center + Vector3.up * 1.15f;
            return new Shot
            {
                FromPosition = center + forward * 9.5f + right * (-7f * sweep) + Vector3.up * 2.5f,
                ToPosition = center + forward * 4.4f + right * (2.2f * sweep) + Vector3.up * 1.45f,
                FromLook = look + forward * 1.5f,
                ToLook = look,
            };
        }

        void Fill(Team team, HeroAvatar local)
        {
            if (MatchManager.IsSnowball)
            {
                FillSnow(team, local);
                return;
            }
            bool ours = team == local.Team.Value;
            teamTitle.text = team.DisplayName().ToUpperInvariant();
            teamTitle.color = Color.Lerp(team.ToColor(), Color.white, 0.25f);
            teamSub.text = UiText.Get(ours ? "intro_your_team" : "intro_enemy_team") + "   ·   " + UiText.Format("wish_label", UiText.Get(team == Team.Red ? "wish_red" : "wish_blue"));
            var sb = new System.Text.StringBuilder();
            foreach (var avatar in HeroAvatar.All)
            {
                if (avatar == null || avatar.Team.Value != team || avatar.Definition == null) continue;
                string nick = avatar.TryGetSession(out var session) ? session.DisplayName : "";
                string hero = avatar.Definition.displayName.ToString();
                string color = ColorUtility.ToHtmlStringRGB(Color.Lerp(avatar.Definition.color, Color.white, 0.3f));
                sb.AppendLine($"<b>{nick}</b>  ·  <color=#{color}>{hero}</color>");
            }
            roster.text = sb.ToString().TrimEnd();
        }

        void FillSnow(Team team, HeroAvatar local)
        {
            var sb = new System.Text.StringBuilder();
            if (team == Team.None)
            {
                teamTitle.text = UiText.Get("snow_title");
                teamTitle.color = Color.white;
                var match = MatchManager.Instance;
                int seconds = match != null ? Mathf.RoundToInt(match.SnowballDuration) : 180;
                teamSub.text = UiText.Format("snow_intro_sub", $"{seconds / 60}:{seconds % 60:00}");
                foreach (var squad in TeamExtensions.SnowTeams)
                {
                    string color = ColorUtility.ToHtmlStringRGB(Color.Lerp(squad.ToColor(), Color.white, 0.25f));
                    var heroes = new System.Collections.Generic.List<string>();
                    foreach (var avatar in HeroAvatar.All)
                        if (avatar != null && avatar.Team.Value == squad && avatar.Definition != null) heroes.Add(avatar.Definition.displayName.ToString());
                    sb.AppendLine($"<color=#{color}><b>{squad.DisplayName()}</b></color>  ·  {string.Join(", ", heroes)}");
                }
            }
            else
            {
                teamTitle.text = team.DisplayName().ToUpperInvariant();
                teamTitle.color = Color.Lerp(team.ToColor(), Color.white, 0.25f);
                teamSub.text = UiText.Get("intro_your_team");
                foreach (var avatar in HeroAvatar.All)
                {
                    if (avatar == null || avatar.Team.Value != team || avatar.Definition == null) continue;
                    string nick = avatar.TryGetSession(out var session) ? session.DisplayName : "";
                    sb.AppendLine($"<b>{nick}</b>  ·  {avatar.Definition.displayName}");
                }
            }
            roster.text = sb.ToString().TrimEnd();
        }
    }
}
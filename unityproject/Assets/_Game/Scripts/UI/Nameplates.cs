using System.Collections.Generic;
using Christmas.Core;
using Christmas.Heroes;
using UnityEngine;
using UnityEngine.UI;

namespace Christmas.UI
{
    public class Nameplates : MonoBehaviour
    {
        class Plate
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Text Name;
            public Image Fill;
            public Image Back;
            public Image Voice;
            public float Visible;
            public float NextCheck;
            public bool InSight;
        }

        const float AllyRange = 90f;
        const float EnemyRange = 55f;

        static readonly Color AllyColor = new(0.45f, 0.95f, 0.55f);
        static readonly Color EnemyColor = new(1f, 0.35f, 0.35f);

        public static readonly HashSet<ulong> Talking = new();

        RectTransform root;
        readonly Dictionary<HeroAvatar, Plate> plates = new();
        readonly List<HeroAvatar> stale = new();

        void Start()
        {
            var canvasGo = new GameObject("NameplateCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.6f;
            root = (RectTransform)canvasGo.transform;
        }

        public void SetVisible(bool visible)
        {
            if (root != null && root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
        }

        Plate Build(HeroAvatar avatar)
        {
            var plate = new Plate();
            plate.Root = UiKit.Rect("Plate", root, Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(160f, 44f));
            plate.Group = plate.Root.gameObject.AddComponent<CanvasGroup>();
            plate.Group.alpha = 0f;
            plate.Name = UiKit.Label(plate.Root, "Name", "", 18, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(160f, 24f), true, 1.5f);
            plate.Back = UiKit.Image(plate.Root, "Back", UiKit.Rounded, new Color(0.05f, 0.04f, 0.08f, 0.8f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(96f, 11f), true);
            plate.Fill = UiKit.Fill(UiKit.Image(plate.Root, "Fill", UiKit.Rounded, AllyColor, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(90f, 7f)), Image.FillMethod.Horizontal, 0);
            plate.Voice = UiKit.Image(plate.Root, "Voice", UiKit.Circle, new Color(1f, 1f, 1f, 0.9f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-6f, 4f), new Vector2(14f, 14f));
            plate.Voice.enabled = false;
            return plate;
        }

        void LateUpdate()
        {
            if (root == null) return;
            var cam = ThirdPersonCamera.Instance != null ? ThirdPersonCamera.Instance.Camera : Camera.main;
            var local = HeroAvatar.Local;

            foreach (var pair in plates)
            {
                if (pair.Key == null || !pair.Key.IsSpawned) stale.Add(pair.Key);
            }
            foreach (var dead in stale)
            {
                if (plates.TryGetValue(dead, out var plate) && plate.Root != null) Destroy(plate.Root.gameObject);
                plates.Remove(dead);
            }
            stale.Clear();

            foreach (var avatar in HeroAvatar.All)
            {
                if (avatar == null || avatar == local) continue;
                if (!plates.TryGetValue(avatar, out var plate))
                {
                    plate = Build(avatar);
                    plates[avatar] = plate;
                }
                Place(avatar, plate, cam, local);
            }
        }

        void Place(HeroAvatar avatar, Plate plate, Camera cam, HeroAvatar local)
        {
            bool alive = avatar.Health.IsAlive && avatar.Definition != null;
            bool enemy = local == null || local.IsEnemyOf(avatar);
            float target = 0f;
            Vector3 head = avatar.transform.position + Vector3.up * (avatar.Abilities.State.Value == HeroState.GiantBall ? 4.2f : 2.35f);

            if (alive && cam != null)
            {
                Vector3 toHead = head - cam.transform.position;
                float distance = toHead.magnitude;
                Vector3 screen = cam.WorldToScreenPoint(head);
                bool inFront = screen.z > 0.2f;
                if (inFront && distance < (enemy ? EnemyRange : AllyRange))
                {
                    if (Time.time >= plate.NextCheck)
                    {
                        plate.NextCheck = Time.time + 0.12f;
                        plate.InSight = !Physics.Raycast(cam.transform.position, toHead / distance, out var hit, distance - 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                            || hit.collider.GetComponentInParent<HeroAvatar>() != null;
                    }
                    target = plate.InSight ? 1f : enemy ? 0f : 0.45f;
                    if (target > 0f)
                    {
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var point);
                        plate.Root.anchoredPosition = point + root.rect.size * 0.5f;
                        plate.Root.localScale = Vector3.one * Mathf.Clamp(14f / Mathf.Max(1f, distance), 0.6f, 1.1f);
                    }
                }
            }

            plate.Visible = Mathf.MoveTowards(plate.Visible, target, Time.deltaTime * 6f);
            plate.Group.alpha = plate.Visible;
            if (plate.Visible <= 0f) return;

            string name = avatar.TryGetSession(out var session) ? session.DisplayName : avatar.Definition.displayName.ToString();
            if (plate.Name.text != name) plate.Name.text = name;
            Color color = enemy ? EnemyColor : avatar.Team.Value == Team.Red ? new Color(1f, 0.7f, 0.7f) : new Color(0.7f, 0.85f, 1f);
            plate.Name.color = enemy ? EnemyColor : Color.white;
            plate.Fill.color = enemy ? EnemyColor : AllyColor;
            plate.Fill.fillAmount = avatar.Health.Fraction;
            plate.Back.color = new Color(color.r * 0.15f, color.g * 0.15f, color.b * 0.15f, 0.85f);
            bool talking = Talking.Contains(avatar.OwnerClientId) && !avatar.IsBot.Value;
            plate.Voice.enabled = talking;
            if (talking) plate.Voice.color = new Color(1f, 1f, 1f, 0.6f + 0.4f * Mathf.Sin(Time.time * 12f));
        }
    }
}

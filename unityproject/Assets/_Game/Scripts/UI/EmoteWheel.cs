using System.Collections.Generic;
using Christmas.Core;
using Christmas.Emotes;
using Christmas.Heroes;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Christmas.UI
{
    public class EmoteWheel : MonoBehaviour
    {
        class Sector
        {
            public Image Body;
            public Image Icon;
            public RectTransform Holder;
        }

        const int PerPage = 8;
        const float Outer = 520f;
        const float Inner = 250f;

        static readonly Color SectorColor = new(0.1f, 0.1f, 0.13f, 0.86f);
        static readonly Color HoverColor = new(0.16f, 0.45f, 0.95f, 0.95f);
        static readonly Color EmptyColor = new(0.1f, 0.1f, 0.13f, 0.45f);

        public static bool IsOpen { get; private set; }

        RectTransform root;
        CanvasGroup group;
        readonly List<Sector> sectors = new();
        Text title;
        Text pageLabel;
        int page;
        int hovered = -1;
        bool built;

        public void Build(RectTransform parent)
        {
            root = UiKit.Rect("EmoteWheel", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Outer + 40f, Outer + 40f));
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            for (int i = 0; i < PerPage; i++)
            {
                var sector = new Sector();
                sector.Holder = UiKit.Rect($"Sector{i}", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Outer, Outer));
                sector.Holder.localRotation = Quaternion.Euler(0f, 0f, -i * 360f / PerPage);
                sector.Body = UiKit.Fill(UiKit.Image(sector.Holder, "Body", UiKit.ThickRing, SectorColor, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Outer, Outer)), Image.FillMethod.Radial360, (int)Image.Origin360.Top, true);
                sector.Body.fillAmount = 1f / PerPage - 0.008f;
                sectors.Add(sector);

                float mid = (i + 0.5f) / PerPage * Mathf.PI * 2f;
                float radius = Outer * 0.5f * 0.73f;
                var icon = UiKit.Image(root, $"Icon{i}", null, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(Mathf.Sin(mid) * radius, Mathf.Cos(mid) * radius), new Vector2(96f, 96f));
                icon.preserveAspect = true;
                sector.Icon = icon;
            }

            UiKit.Image(root, "Hub", UiKit.Circle, new Color(0.05f, 0.05f, 0.08f, 0.7f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Outer * 0.44f, Outer * 0.44f));
            title = UiKit.Label(root, "Title", "", 26, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(Inner - 40f, 70f), true, 2f);
            pageLabel = UiKit.Label(root, "Page", "", 16, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(Inner - 40f, 26f), true, 1f);
            group.alpha = 0f;
            built = true;
        }

        int Count => EmoteLibrary.Instance != null ? EmoteLibrary.Instance.emotes.Length : 0;
        int Pages => Mathf.Max(1, (Count + PerPage - 1) / PerPage);

        void Update()
        {
            if (!built) return;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            var local = HeroAvatar.Local;
            bool canOpen = local != null && local.Health.IsAlive && !GameInput.GameplayBlocked;

            if (!IsOpen && canOpen && keyboard != null && keyboard.bKey.wasPressedThisFrame)
            {
                IsOpen = true;
                hovered = -1;
                ThirdPersonCamera.UnlockCursor();
                if (mouse != null) mouse.WarpCursorPosition(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            }
            if (!IsOpen)
            {
                group.alpha = Mathf.MoveTowards(group.alpha, 0f, Time.unscaledDeltaTime * 12f);
                return;
            }

            if (local == null || keyboard == null || keyboard.escapeKey.wasPressedThisFrame)
            {
                Close(-1);
                return;
            }

            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.1f) page = (page + Pages - 1) % Pages;
                if (scroll < -0.1f) page = (page + 1) % Pages;
                Vector2 offset = mouse.position.ReadValue() - new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                float scale = Screen.height / 1080f;
                hovered = -1;
                if (offset.magnitude > Inner * 0.32f * scale)
                {
                    float angle = Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg;
                    if (angle < 0f) angle += 360f;
                    int slot = Mathf.FloorToInt(angle / (360f / PerPage)) % PerPage;
                    if (page * PerPage + slot < Count) hovered = slot;
                }
                if (mouse.leftButton.wasPressedThisFrame && hovered >= 0)
                {
                    Close(page * PerPage + hovered);
                    return;
                }
            }

            if (keyboard.bKey.wasReleasedThisFrame)
            {
                Close(hovered >= 0 ? page * PerPage + hovered : -1);
                return;
            }

            group.alpha = Mathf.MoveTowards(group.alpha, 1f, Time.unscaledDeltaTime * 12f);
            var library = EmoteLibrary.Instance;
            for (int i = 0; i < PerPage; i++)
            {
                int index = page * PerPage + i;
                bool exists = library != null && index < library.emotes.Length;
                var sector = sectors[i];
                sector.Body.color = !exists ? EmptyColor : i == hovered ? HoverColor : SectorColor;
                sector.Holder.localScale = Vector3.one * (i == hovered ? 1.03f : 1f);
                var sprite = exists ? UiKit.Icon("emote_" + library.emotes[index].key) : null;
                sector.Icon.sprite = sprite;
                sector.Icon.enabled = sprite != null;
                sector.Icon.color = i == hovered ? Color.white : new Color(0.85f, 0.87f, 0.92f);
            }
            title.text = hovered >= 0 && library != null ? library.emotes[page * PerPage + hovered].name.ToString().ToUpperInvariant() : UiText.Get("emote_hint");
            pageLabel.text = Pages > 1 ? $"{page + 1} / {Pages}" : "";
        }

        void Close(int index)
        {
            IsOpen = false;
            hovered = -1;
            if (index >= 0)
            {
                var local = HeroAvatar.Local;
                var emotes = local != null ? local.GetComponent<HeroEmotes>() : null;
                if (emotes != null) emotes.Request(index);
            }
            if (HeroAvatar.Local != null) ThirdPersonCamera.LockCursor();
        }
    }
}

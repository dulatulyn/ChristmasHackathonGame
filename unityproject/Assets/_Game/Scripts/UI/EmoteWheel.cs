using System.Collections.Generic;
using Christmas.Core;
using Christmas.Emotes;
using Christmas.Heroes;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Christmas.UI
{
    public class EmoteWheel : MonoBehaviour
    {
        class Slot
        {
            public Image Body;
            public Text Label;
            public int Index;
        }

        public static bool IsOpen { get; private set; }

        RectTransform panel;
        CanvasGroup group;
        readonly List<Slot> slots = new();
        int hovered = -1;
        bool built;

        public void Build(RectTransform root)
        {
            var library = EmoteLibrary.Instance;
            if (library == null) return;
            panel = UiKit.Panel(root, "Emotes", UiKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 600f), true, UiKit.Berry, 6f);
            group = panel.gameObject.AddComponent<CanvasGroup>();
            var header = UiKit.Panel(panel, "Header", UiKit.Berry, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(520f, 64f), true, UiKit.Gold, 3f);
            LocalizedLabel.Bind(UiKit.Label(header, "Title", "", 24, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 56f), true, 0f), "emote_hint");
            int columns = 5;
            for (int i = 0; i < library.emotes.Length; i++)
            {
                int row = i / columns;
                int column = i % columns;
                var position = new Vector2(-380f + column * 190f, 190f - 60f - row * 92f);
                var holder = UiKit.Panel(panel, $"Emote{i}", UiKit.PineDeep, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(176f, 78f), false, UiKit.Gold, 3f);
                var body = holder.Find("Body").GetComponent<Image>();
                body.raycastTarget = true;
                int captured = i;
                var trigger = holder.gameObject.AddComponent<EventTrigger>();
                AddTrigger(trigger, EventTriggerType.PointerEnter, () => hovered = captured);
                AddTrigger(trigger, EventTriggerType.PointerExit, () => { if (hovered == captured) hovered = -1; });
                AddTrigger(trigger, EventTriggerType.PointerClick, () => Choose(captured));
                var label = UiKit.Label(holder, "Label", "", 20, UiKit.Cream, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(164f, 66f), true, 0f);
                slots.Add(new Slot { Body = body, Label = label, Index = i });
            }
            group.alpha = 0f;
            group.blocksRaycasts = false;
            built = true;
        }

        static void AddTrigger(EventTrigger trigger, EventTriggerType type, System.Action action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        void Choose(int index)
        {
            var local = HeroAvatar.Local;
            if (local != null)
            {
                var emotes = local.GetComponent<HeroEmotes>();
                if (emotes != null) emotes.Request(index);
            }
            Close();
        }

        void Close()
        {
            IsOpen = false;
            hovered = -1;
            if (HeroAvatar.Local != null) ThirdPersonCamera.LockCursor();
        }

        void Update()
        {
            if (!built) return;
            var keyboard = Keyboard.current;
            var local = HeroAvatar.Local;
            bool canOpen = local != null && local.Health.IsAlive && !GameInput.GameplayBlocked;
            if (!IsOpen && canOpen && keyboard != null && keyboard.bKey.wasPressedThisFrame) IsOpen = true;
            if (IsOpen && (local == null || keyboard == null || keyboard.escapeKey.wasPressedThisFrame)) Close();
            if (IsOpen && keyboard != null && keyboard.bKey.wasReleasedThisFrame)
            {
                if (hovered >= 0) Choose(hovered);
                else Close();
            }

            group.alpha = Mathf.MoveTowards(group.alpha, IsOpen ? 1f : 0f, Time.unscaledDeltaTime * 10f);
            group.blocksRaycasts = IsOpen;
            if (!IsOpen) return;
            var library = EmoteLibrary.Instance;
            foreach (var slot in slots)
            {
                slot.Body.color = slot.Index == hovered ? UiKit.Berry : UiKit.PineDeep;
                slot.Label.text = library.emotes[slot.Index].name.ToString();
            }
        }
    }
}

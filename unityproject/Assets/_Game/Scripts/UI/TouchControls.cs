using System.Collections.Generic;
using Christmas.Core;
using Christmas.Heroes;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Christmas.UI
{
    [DefaultExecutionOrder(-200)]
    public class TouchControls : MonoBehaviour
    {
        class Pad
        {
            public TouchButton Button;
            public RectTransform Rect;
            public Image Face;
            public Color Color;
        }

        const float StickRadius = 120f;
        const float LookScale = 0.32f;

        RectTransform root;
        RectTransform stickBase;
        RectTransform stickKnob;
        readonly List<Pad> pads = new();
        readonly Dictionary<int, int> roles = new();
        readonly Dictionary<int, Vector2> origins = new();
        readonly HashSet<TouchButton> down = new();
        Canvas canvas;

        public void Build(RectTransform hudRoot)
        {
            if (!TouchInput.Active) return;
            EnhancedTouchSupport.Enable();
            canvas = hudRoot.GetComponentInParent<Canvas>();
            root = UiKit.Rect("Touch", hudRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.sizeDelta = Vector2.zero;

            stickBase = UiKit.Image(root, "StickBase", UiKit.Ring, new Color(1f, 1f, 1f, 0.35f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(230f, 230f), new Vector2(StickRadius * 2f, StickRadius * 2f)).rectTransform;
            stickKnob = UiKit.Image(root, "StickKnob", UiKit.Circle, new Color(1f, 1f, 1f, 0.55f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(230f, 230f), new Vector2(96f, 96f)).rectTransform;

            AddPad(TouchButton.Fire, "touch_fire", new Vector2(-210f, 250f), 180f, UiKit.Candy);
            AddPad(TouchButton.Jump, "touch_jump", new Vector2(-75f, 120f), 118f, UiKit.Pine);
            AddPad(TouchButton.Crouch, "touch_slide", new Vector2(-345f, 105f), 100f, UiKit.PineDeep);
            AddPad(TouchButton.Dash, "touch_dash", new Vector2(-395f, 245f), 100f, UiKit.PineDeep);
            AddPad(TouchButton.Aim, "touch_aim", new Vector2(-75f, 395f), 100f, new Color(0.25f, 0.3f, 0.45f));
            AddPad(TouchButton.Reload, "R", new Vector2(-215f, 440f), 84f, new Color(0.25f, 0.3f, 0.45f));
            AddPad(TouchButton.Ability1, "E", new Vector2(-375f, 400f), 96f, UiKit.Berry);
            AddPad(TouchButton.Ability2, "F", new Vector2(-505f, 330f), 96f, UiKit.Berry);
            AddPad(TouchButton.Ultimate, "Q", new Vector2(-535f, 185f), 108f, UiKit.Gold);
            AddPad(TouchButton.Interact, "G", new Vector2(-520f, 470f), 88f, new Color(0.3f, 0.55f, 0.85f));
            AddTopPad(TouchButton.Menu, "II", new Vector2(-60f, -60f));
            AddTopPad(TouchButton.Scoreboard, "≡", new Vector2(-150f, -60f));
        }

        void AddPad(TouchButton button, string label, Vector2 position, float size, Color color)
        {
            var face = UiKit.Image(root, button.ToString(), UiKit.Circle, new Color(color.r, color.g, color.b, 0.55f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), position, new Vector2(size, size));
            UiKit.Image(face.rectTransform, "Ring", UiKit.Ring, new Color(1f, 1f, 1f, 0.6f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            string text = label.StartsWith("touch_") ? UiText.Get(label) : label;
            var caption = UiKit.Label(face.rectTransform, "Label", text, label.Length <= 2 ? 34 : 18, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size - 10f, size * 0.5f), true, 2f);
            if (label.StartsWith("touch_")) LocalizedLabel.Bind(caption, label);
            pads.Add(new Pad { Button = button, Rect = face.rectTransform, Face = face, Color = color });
        }

        void AddTopPad(TouchButton button, string label, Vector2 position)
        {
            var face = UiKit.Image(root, button.ToString(), UiKit.Circle, new Color(0.1f, 0.12f, 0.2f, 0.6f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), position, new Vector2(76f, 76f));
            UiKit.Label(face.rectTransform, "Label", label, 32, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70f, 60f), true, 2f);
            pads.Add(new Pad { Button = button, Rect = face.rectTransform, Face = face, Color = new Color(0.1f, 0.12f, 0.2f) });
        }

        void Update()
        {
            if (root == null) return;
            bool visible = HeroAvatar.Local != null && !MatchIntro.Playing && !EmoteWheel.IsOpen;
            bool gameplay = visible && !GameInput.GameplayBlocked;
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible)
            {
                TouchInput.ReleaseAll();
                roles.Clear();
                return;
            }

            down.Clear();
            Vector2 move = Vector2.zero;
            bool stick = false;
            var active = new HashSet<int>();
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            foreach (var touch in ETouch.activeTouches)
            {
                int id = touch.finger.index;
                active.Add(id);
                Vector2 position = touch.screenPosition;
                if (!roles.TryGetValue(id, out int role))
                {
                    role = Classify(position);
                    roles[id] = role;
                    origins[id] = position;
                }
                if (role >= 0)
                {
                    down.Add((TouchButton)role);
                }
                else if (role == -1 && gameplay)
                {
                    Vector2 offset = (position - origins[id]) / scale;
                    move = Vector2.ClampMagnitude(offset / StickRadius, 1f);
                    stick = true;
                    stickBase.position = origins[id];
                    stickKnob.position = origins[id] + Vector2.ClampMagnitude(position - origins[id], StickRadius * scale);
                }
                else if (role == -2 && gameplay)
                {
                    TouchInput.AddLook(touch.delta * LookScale);
                }
            }
            var stale = new List<int>();
            foreach (var id in roles.Keys)
                if (!active.Contains(id)) stale.Add(id);
            foreach (var id in stale)
            {
                roles.Remove(id);
                origins.Remove(id);
            }

            TouchInput.Move = move;
            if (!stick)
            {
                stickBase.anchoredPosition = new Vector2(230f, 230f);
                stickKnob.anchoredPosition = new Vector2(230f, 230f);
            }
            foreach (var pad in pads)
            {
                bool held = down.Contains(pad.Button);
                TouchInput.SetHeld(pad.Button, held);
                pad.Face.color = new Color(pad.Color.r, pad.Color.g, pad.Color.b, held ? 0.9f : 0.55f);
                pad.Rect.localScale = Vector3.one * (held ? 0.92f : 1f);
            }
        }

        int Classify(Vector2 position)
        {
            foreach (var pad in pads)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(pad.Rect, position, null)) continue;
                return (int)pad.Button;
            }
            return position.x < Screen.width * 0.42f ? -1 : -2;
        }
    }
}

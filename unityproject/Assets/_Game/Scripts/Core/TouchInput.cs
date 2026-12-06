using UnityEngine;

namespace Christmas.Core
{
    public enum TouchButton
    {
        Fire,
        Jump,
        Dash,
        Crouch,
        Ability1,
        Ability2,
        Ultimate,
        Reload,
        Interact,
        Aim,
        Menu,
        Scoreboard,
    }

    public static class TouchInput
    {
        static readonly int Count = System.Enum.GetValues(typeof(TouchButton)).Length;
        static readonly bool[] held = new bool[Count];
        static readonly int[] pressedFrame = new int[Count];
        static Vector2 look;
        static int lookFrame = -1;
        static bool resolved;
        static bool active;

        public static Vector2 Move { get; set; }

        public static bool Active
        {
            get
            {
                if (resolved) return active;
                resolved = true;
                string url = Application.absoluteURL ?? "";
                active = Application.isMobilePlatform || url.Contains("touch=1") || CommandLine.Has("-touch");
                return active;
            }
        }

        public static Vector2 Look
        {
            get => lookFrame == Time.frameCount ? look : Vector2.zero;
        }

        public static void AddLook(Vector2 delta)
        {
            if (lookFrame != Time.frameCount)
            {
                look = Vector2.zero;
                lookFrame = Time.frameCount;
            }
            look += delta;
        }

        public static void SetHeld(TouchButton button, bool value)
        {
            int i = (int)button;
            if (value && !held[i]) pressedFrame[i] = Time.frameCount;
            held[i] = value;
        }

        public static bool Held(TouchButton button) => Active && held[(int)button];

        public static bool Pressed(TouchButton button) => Active && pressedFrame[(int)button] == Time.frameCount && Time.frameCount > 0;

        public static void ReleaseAll()
        {
            for (int i = 0; i < Count; i++) held[i] = false;
            Move = Vector2.zero;
        }
    }
}

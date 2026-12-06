using UnityEngine;
using UnityEngine.InputSystem;

namespace Christmas.Core
{
    public static class GameInput
    {
        static InputAction move;
        static InputAction look;
        static InputAction fire;
        static InputAction jump;
        static InputAction dash;
        static InputAction crouch;
        static InputAction ability1;
        static InputAction ability2;
        static InputAction ultimate;
        static InputAction reload;
        static InputAction menu;
        static InputAction scoreboard;
        static InputAction aim;
        static InputAction voice;
        static InputAction emote;
        static InputAction interact;
        static InputAction map;
        static bool initialized;

        public static bool GameplayBlocked { get; set; }

        public static Vector2 Move => Gameplay ? Combine(move.ReadValue<Vector2>(), TouchInput.Active ? TouchInput.Move : Vector2.zero) : Vector2.zero;
        public static Vector2 Look => Gameplay ? look.ReadValue<Vector2>() + TouchInput.Look : Vector2.zero;
        public static bool FireHeld => Gameplay && (fire.IsPressed() || TouchInput.Held(TouchButton.Fire));
        public static bool FirePressed => Gameplay && (fire.WasPressedThisFrame() || TouchInput.Pressed(TouchButton.Fire));
        public static bool JumpPressed => Gameplay && (jump.WasPressedThisFrame() || TouchInput.Pressed(TouchButton.Jump));
        public static bool DashPressed => Gameplay && (dash.WasPressedThisFrame() || TouchInput.Pressed(TouchButton.Dash));
        public static bool CrouchHeld => Gameplay && (crouch.IsPressed() || TouchInput.Held(TouchButton.Crouch));
        public static bool Ability1Pressed => Gameplay && (ability1.WasPressedThisFrame() || TouchInput.Pressed(TouchButton.Ability1));
        public static bool Ability2Pressed => Gameplay && (ability2.WasPressedThisFrame() || TouchInput.Pressed(TouchButton.Ability2));
        public static bool UltimatePressed => Gameplay && (ultimate.WasPressedThisFrame() || TouchInput.Pressed(TouchButton.Ultimate));
        public static bool ReloadPressed => Gameplay && (reload.WasPressedThisFrame() || TouchInput.Pressed(TouchButton.Reload));
        public static bool MenuPressed => Ensure() && (menu.WasPressedThisFrame() || TouchInput.Pressed(TouchButton.Menu));
        public static bool ScoreboardHeld => Ensure() && (scoreboard.IsPressed() || TouchInput.Held(TouchButton.Scoreboard));
        public static bool PointerPressed => Ensure() && fire.WasPressedThisFrame();
        public static bool AimHeld => Gameplay && (aim.IsPressed() || TouchInput.Held(TouchButton.Aim));
        public static bool VoiceHeld => Gameplay && voice.IsPressed();
        public static bool EmoteHeld => Gameplay && emote.IsPressed();
        public static bool EmoteReleased => Ensure() && emote.WasReleasedThisFrame();
        public static bool InteractPressed => Gameplay && (interact.WasPressedThisFrame() || TouchInput.Pressed(TouchButton.Interact));
        public static bool MapHeld => Gameplay && map.IsPressed();
        public static bool MapPressed => Gameplay && map.WasPressedThisFrame();

        static bool Gameplay => Ensure() && !GameplayBlocked;

        static bool Ensure()
        {
            if (initialized) return true;
            initialized = true;

            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick");

            look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            fire = Button("Fire", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            dash = Button("Dash", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            crouch = Button("Crouch", "<Keyboard>/leftCtrl", "<Gamepad>/buttonEast");
            ability1 = Button("Ability1", "<Keyboard>/e", "<Gamepad>/leftShoulder");
            ability2 = Button("Ability2", "<Keyboard>/f", "<Gamepad>/rightShoulder");
            ultimate = Button("Ultimate", "<Keyboard>/q", "<Gamepad>/buttonNorth");
            reload = Button("Reload", "<Keyboard>/r", "<Gamepad>/buttonWest");
            menu = Button("Menu", "<Keyboard>/escape", "<Gamepad>/start");
            scoreboard = Button("Scoreboard", "<Keyboard>/tab", "<Gamepad>/select");
            aim = Button("Aim", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
            voice = Button("Voice", "<Keyboard>/c", "<Gamepad>/dpad/up");
            emote = Button("Emote", "<Keyboard>/b", "<Gamepad>/dpad/down");
            interact = Button("Interact", "<Keyboard>/g", "<Gamepad>/dpad/left");
            map = Button("Map", "<Keyboard>/m", "<Gamepad>/dpad/right");

            foreach (var action in new[] { move, look, fire, jump, dash, crouch, ability1, ability2, ultimate, reload, menu, scoreboard, aim, voice, emote, interact, map })
            {
                action.Enable();
            }
            return true;
        }

        static Vector2 Combine(Vector2 a, Vector2 b) => b.sqrMagnitude > a.sqrMagnitude ? b : a;

        static InputAction Button(string name, string keyboard, string gamepad)
        {
            var action = new InputAction(name, InputActionType.Button, keyboard);
            action.AddBinding(gamepad);
            return action;
        }
    }
}

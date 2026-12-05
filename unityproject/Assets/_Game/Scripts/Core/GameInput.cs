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

        public static Vector2 Move => Gameplay ? move.ReadValue<Vector2>() : Vector2.zero;
        public static Vector2 Look => Gameplay ? look.ReadValue<Vector2>() : Vector2.zero;
        public static bool FireHeld => Gameplay && fire.IsPressed();
        public static bool FirePressed => Gameplay && fire.WasPressedThisFrame();
        public static bool JumpPressed => Gameplay && jump.WasPressedThisFrame();
        public static bool DashPressed => Gameplay && dash.WasPressedThisFrame();
        public static bool CrouchHeld => Gameplay && crouch.IsPressed();
        public static bool Ability1Pressed => Gameplay && ability1.WasPressedThisFrame();
        public static bool Ability2Pressed => Gameplay && ability2.WasPressedThisFrame();
        public static bool UltimatePressed => Gameplay && ultimate.WasPressedThisFrame();
        public static bool ReloadPressed => Gameplay && reload.WasPressedThisFrame();
        public static bool MenuPressed => Ensure() && menu.WasPressedThisFrame();
        public static bool ScoreboardHeld => Ensure() && scoreboard.IsPressed();
        public static bool PointerPressed => Ensure() && fire.WasPressedThisFrame();
        public static bool AimHeld => Gameplay && aim.IsPressed();
        public static bool VoiceHeld => Gameplay && voice.IsPressed();
        public static bool EmoteHeld => Gameplay && emote.IsPressed();
        public static bool EmoteReleased => Ensure() && emote.WasReleasedThisFrame();
        public static bool InteractPressed => Gameplay && interact.WasPressedThisFrame();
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

        static InputAction Button(string name, string keyboard, string gamepad)
        {
            var action = new InputAction(name, InputActionType.Button, keyboard);
            action.AddBinding(gamepad);
            return action;
        }
    }
}

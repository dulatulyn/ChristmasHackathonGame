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
        static InputAction ability1;
        static InputAction ability2;
        static InputAction ultimate;
        static InputAction reload;
        static InputAction menu;
        static InputAction scoreboard;
        static bool initialized;

        public static bool GameplayBlocked { get; set; }

        public static Vector2 Move => Gameplay ? move.ReadValue<Vector2>() : Vector2.zero;
        public static Vector2 Look => Gameplay ? look.ReadValue<Vector2>() : Vector2.zero;
        public static bool FireHeld => Gameplay && fire.IsPressed();
        public static bool FirePressed => Gameplay && fire.WasPressedThisFrame();
        public static bool JumpPressed => Gameplay && jump.WasPressedThisFrame();
        public static bool Ability1Pressed => Gameplay && ability1.WasPressedThisFrame();
        public static bool Ability2Pressed => Gameplay && ability2.WasPressedThisFrame();
        public static bool UltimatePressed => Gameplay && ultimate.WasPressedThisFrame();
        public static bool ReloadPressed => Gameplay && reload.WasPressedThisFrame();
        public static bool MenuPressed => Ensure() && menu.WasPressedThisFrame();
        public static bool ScoreboardHeld => Ensure() && scoreboard.IsPressed();
        public static bool PointerPressed => Ensure() && fire.WasPressedThisFrame();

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
            ability1 = Button("Ability1", "<Keyboard>/leftShift", "<Gamepad>/leftShoulder");
            ability2 = Button("Ability2", "<Keyboard>/e", "<Gamepad>/rightShoulder");
            ultimate = Button("Ultimate", "<Keyboard>/q", "<Gamepad>/buttonNorth");
            reload = Button("Reload", "<Keyboard>/r", "<Gamepad>/buttonWest");
            menu = Button("Menu", "<Keyboard>/escape", "<Gamepad>/start");
            scoreboard = Button("Scoreboard", "<Keyboard>/tab", "<Gamepad>/select");

            foreach (var action in new[] { move, look, fire, jump, ability1, ability2, ultimate, reload, menu, scoreboard })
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

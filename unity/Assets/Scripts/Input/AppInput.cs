using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RbrSetup.App
{
    public enum PointerButton
    {
        Left,
        Right,
        Middle
    }

    public enum HotKey
    {
        View1,
        View2,
        View3,
        View4,
        Frame,
        ToggleOrthographic,
        ToggleBody,
        BumpTest,

        // Ctrl + key. Plain hotkeys above do not fire while Ctrl is held, so Ctrl+O doesn't also toggle ortho.
        Open,
        Save,
        Undo,
        Redo
    }

    /// <summary>
    /// Mouse and keyboard reading that works with either input backend. New Unity 6 projects use the
    /// Input System package, where the old UnityEngine.Input class throws; older projects may still
    /// use the legacy Input Manager. Unity defines ENABLE_INPUT_SYSTEM when the new one is active.
    /// </summary>
    public static class AppInput
    {
        /// <summary>Mouse position in pixels, origin bottom-left.</summary>
        public static Vector2 PointerPosition
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
                return Input.mousePosition;
#endif
            }
        }

        /// <summary>Scroll wheel movement this frame, in notches (positive = away from the user).</summary>
        public static float ScrollNotches
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                if (Mouse.current == null) return 0f;
                float y = Mouse.current.scroll.ReadValue().y;
                // Depending on the Input System version a notch reads as 120 (raw Windows delta) or 1.
                return Mathf.Abs(y) >= 10f ? y / 120f : y;
#else
                return Input.mouseScrollDelta.y;
#endif
            }
        }

        public static bool IsHeld(PointerButton button)
        {
#if ENABLE_INPUT_SYSTEM
            var control = ButtonControl(button);
            return control != null && control.isPressed;
#else
            return Input.GetMouseButton((int)button);
#endif
        }

        public static bool WasPressed(PointerButton button)
        {
#if ENABLE_INPUT_SYSTEM
            var control = ButtonControl(button);
            return control != null && control.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown((int)button);
#endif
        }

        public static bool ControlHeld
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Keyboard.current != null && Keyboard.current.ctrlKey.isPressed;
#else
                return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
#endif
            }
        }

        public static bool ShiftHeld
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
#else
                return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
            }
        }

        private static bool IsCommand(HotKey key) =>
            key == HotKey.Open || key == HotKey.Save || key == HotKey.Undo || key == HotKey.Redo;

        public static bool WasPressed(HotKey key)
        {
            if (IsCommand(key) != ControlHeld) return false;
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            switch (key)
            {
                case HotKey.View1: return keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame;
                case HotKey.View2: return keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame;
                case HotKey.View3: return keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame;
                case HotKey.View4: return keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame;
                case HotKey.Frame: return keyboard.fKey.wasPressedThisFrame;
                case HotKey.ToggleOrthographic: return keyboard.oKey.wasPressedThisFrame;
                case HotKey.ToggleBody: return keyboard.bKey.wasPressedThisFrame;
                case HotKey.BumpTest: return keyboard.tKey.wasPressedThisFrame;
                case HotKey.Open: return keyboard.oKey.wasPressedThisFrame;
                case HotKey.Save: return keyboard.sKey.wasPressedThisFrame;
                case HotKey.Undo: return keyboard.zKey.wasPressedThisFrame;
                case HotKey.Redo: return keyboard.yKey.wasPressedThisFrame;
                default: return false;
            }
#else
            switch (key)
            {
                case HotKey.View1: return Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
                case HotKey.View2: return Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2);
                case HotKey.View3: return Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3);
                case HotKey.View4: return Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4);
                case HotKey.Frame: return Input.GetKeyDown(KeyCode.F);
                case HotKey.ToggleOrthographic: return Input.GetKeyDown(KeyCode.O);
                case HotKey.ToggleBody: return Input.GetKeyDown(KeyCode.B);
                case HotKey.BumpTest: return Input.GetKeyDown(KeyCode.T);
                case HotKey.Open: return Input.GetKeyDown(KeyCode.O);
                case HotKey.Save: return Input.GetKeyDown(KeyCode.S);
                case HotKey.Undo: return Input.GetKeyDown(KeyCode.Z);
                case HotKey.Redo: return Input.GetKeyDown(KeyCode.Y);
                default: return false;
            }
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private static UnityEngine.InputSystem.Controls.ButtonControl ButtonControl(PointerButton button)
        {
            var mouse = Mouse.current;
            if (mouse == null) return null;
            switch (button)
            {
                case PointerButton.Left: return mouse.leftButton;
                case PointerButton.Right: return mouse.rightButton;
                default: return mouse.middleButton;
            }
        }
#endif
    }
}

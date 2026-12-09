using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace VACAC
{
    /// <summary>
    /// Thin input wrapper so the project works with either the new Input System
    /// (Unity 6 default) or the legacy Input Manager, with no project settings changes.
    /// </summary>
    public static class InputBridge
    {
#if ENABLE_INPUT_SYSTEM
        static Key Map(KeyCode k)
        {
            if (k >= KeyCode.Alpha1 && k <= KeyCode.Alpha9) return (Key)((int)Key.Digit1 + (k - KeyCode.Alpha1));
            if (k >= KeyCode.A && k <= KeyCode.Z) return (Key)((int)Key.A + (k - KeyCode.A));
            switch (k)
            {
                case KeyCode.Space: return Key.Space;
                case KeyCode.Escape: return Key.Escape;
                case KeyCode.Delete: return Key.Delete;
                case KeyCode.Backspace: return Key.Backspace;
                case KeyCode.LeftShift: return Key.LeftShift;
                case KeyCode.RightShift: return Key.RightShift;
                case KeyCode.LeftControl: return Key.LeftCtrl;
                case KeyCode.RightControl: return Key.RightCtrl;
                case KeyCode.Return: return Key.Enter;
                case KeyCode.F1: return Key.F1;
                default: return Key.None;
            }
        }

        static ButtonControl Button(int b)
        {
            var m = Mouse.current;
            if (m == null) return null;
            switch (b)
            {
                case 0: return m.leftButton;
                case 1: return m.rightButton;
                default: return m.middleButton;
            }
        }
#endif

        public static bool GetKey(KeyCode k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var key = Map(k);
            return kb != null && key != Key.None && kb[key].isPressed;
#else
            return Input.GetKey(k);
#endif
        }

        public static bool GetKeyDown(KeyCode k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var key = Map(k);
            return kb != null && key != Key.None && kb[key].wasPressedThisFrame;
#else
            return Input.GetKeyDown(k);
#endif
        }

        public static bool MouseDown(int button)
        {
#if ENABLE_INPUT_SYSTEM
            var c = Button(button);
            return c != null && c.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(button);
#endif
        }

        public static bool MouseHeld(int button)
        {
#if ENABLE_INPUT_SYSTEM
            var c = Button(button);
            return c != null && c.isPressed;
#else
            return Input.GetMouseButton(button);
#endif
        }

        public static Vector2 MousePosition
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

        /// <summary>Scroll in "notches" (+1 = one notch away from the user).</summary>
        public static float Scroll
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                if (Mouse.current == null) return 0f;
                float v = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(v) > 3f) v /= 120f; // Windows reports 120 per notch
                return v;
#else
                return Input.mouseScrollDelta.y;
#endif
            }
        }

        public static bool Ctrl => GetKey(KeyCode.LeftControl) || GetKey(KeyCode.RightControl);
        public static bool Shift => GetKey(KeyCode.LeftShift) || GetKey(KeyCode.RightShift);
    }
}

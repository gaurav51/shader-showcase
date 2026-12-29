using UnityEngine;
using UnityEngine.InputSystem;

namespace Vertigo
{
    /// <summary>Keyboard, mouse and gamepad, turned into an <see cref="Intent"/>. Also remembers which one was used last, for the HUD.</summary>
    public class RunnerInput : MonoBehaviour
    {
        public RunnerCamera cam;
        [Tooltip("Mouse look, degrees per pixel")] public float mouseLook = 0.085f;
        [Tooltip("Stick look, degrees per second")] public float stickLook = 230f;

        public bool Pad { get; private set; }

        public static string Label(string action, bool pad) => action switch
        {
            "jump" => pad ? "A" : "SPACE",
            "dash" => pad ? "X" : "SHIFT",
            "slide" => pad ? "B" : "C",
            "hook" => pad ? "RT" : "E",
            "slam" => pad ? "Y" : "Q",
            _ => action,
        };

        void OnEnable() => Cursor.lockState = CursorLockMode.Locked;      // Esc frees it, a click takes it back
        void OnDisable() => Cursor.lockState = CursorLockMode.None;

        public Intent Read()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            Vector2 move = Vector2.zero;
            var i = new Intent();

            if (keys != null)
            {
                move.x = Axis(keys.dKey.isPressed || keys.rightArrowKey.isPressed, keys.aKey.isPressed || keys.leftArrowKey.isPressed);
                move.y = Axis(keys.wKey.isPressed || keys.upArrowKey.isPressed, keys.sKey.isPressed || keys.downArrowKey.isPressed);
                i.jump = keys.spaceKey.wasPressedThisFrame;
                i.jumpHeld = keys.spaceKey.isPressed;
                i.dash = keys.leftShiftKey.wasPressedThisFrame || keys.rightShiftKey.wasPressedThisFrame;
                i.slideHeld = keys.cKey.isPressed || keys.leftCtrlKey.isPressed;
                i.hook = keys.eKey.wasPressedThisFrame;
                i.hookHeld = keys.eKey.isPressed;
                i.slam = keys.qKey.wasPressedThisFrame;
                if (keys.anyKey.wasPressedThisFrame) Pad = false;
                if (keys.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            }
            if (mouse != null)
            {
                if (Cursor.lockState == CursorLockMode.Locked)
                {
                    cam.Look(mouse.delta.ReadValue() * mouseLook);
                    i.hook |= mouse.leftButton.wasPressedThisFrame;
                    i.hookHeld |= mouse.leftButton.isPressed;
                }
                else if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
            }
            if (pad != null)
            {
                Vector2 stick = pad.leftStick.ReadValue(), look = pad.rightStick.ReadValue();
                if (stick.sqrMagnitude > move.sqrMagnitude) move = stick;
                if (look.sqrMagnitude > 0.01f) cam.Look(look * (look.magnitude * stickLook * Time.deltaTime));     // squared response
                bool bumper = pad.rightShoulder.wasPressedThisFrame, trigger = pad.leftTrigger.isPressed;
                i.jump |= pad.buttonSouth.wasPressedThisFrame;
                i.jumpHeld |= pad.buttonSouth.isPressed;
                i.dash |= pad.buttonWest.wasPressedThisFrame || bumper;
                i.slideHeld |= pad.buttonEast.isPressed || trigger;
                i.hook |= pad.rightTrigger.wasPressedThisFrame;
                i.hookHeld |= pad.rightTrigger.isPressed;
                i.slam |= pad.buttonNorth.wasPressedThisFrame;
                if (stick.sqrMagnitude > 0.1f || look.sqrMagnitude > 0.1f || i.jump && pad.buttonSouth.isPressed) Pad = true;
            }

            move = Vector2.ClampMagnitude(move, 1f);
            i.move = Quaternion.Euler(0f, cam.Yaw, 0f) * new Vector3(move.x, 0f, move.y);
            i.look = cam.transform.forward;
            return i;
        }

        static float Axis(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);
    }
}

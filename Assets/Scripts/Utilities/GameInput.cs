using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// One place that reads player input. Works with BOTH the old Input Manager
/// and the new Input System package, so the project compiles either way.
/// Keyboard: A/D or Left/Right = move, Space = jump, Esc = pause.
/// </summary>
public static class GameInput
{
    public static float Horizontal()
    {
#if ENABLE_INPUT_SYSTEM
        float x = 0f;
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
        }
        Gamepad gp = Gamepad.current;
        if (gp != null && Mathf.Abs(x) < 0.01f)
        {
            float stick = gp.leftStick.x.ReadValue();
            if (Mathf.Abs(stick) > 0.2f) x = stick;
            else if (gp.dpad.left.isPressed) x = -1f;
            else if (gp.dpad.right.isPressed) x = 1f;
        }
        return Mathf.Clamp(x, -1f, 1f);
#else
        return Input.GetAxisRaw("Horizontal");
#endif
    }

    public static bool JumpPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        Gamepad gp = Gamepad.current;
        return (kb != null && kb.spaceKey.wasPressedThisFrame) ||
               (gp != null && gp.buttonSouth.wasPressedThisFrame);
#else
        return Input.GetButtonDown("Jump");
#endif
    }

    public static bool JumpHeld()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        Gamepad gp = Gamepad.current;
        return (kb != null && kb.spaceKey.isPressed) ||
               (gp != null && gp.buttonSouth.isPressed);
#else
        return Input.GetButton("Jump");
#endif
    }

    public static bool PausePressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        Gamepad gp = Gamepad.current;
        return (kb != null && kb.escapeKey.wasPressedThisFrame) ||
               (gp != null && gp.startButton.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }
}

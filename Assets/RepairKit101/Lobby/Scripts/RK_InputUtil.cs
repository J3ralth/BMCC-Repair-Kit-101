using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Works with both the new Input System and the old Input Manager
public static class RK_InputUtil
{
    public static Vector2 ReadMove()
    {
        Vector2 v = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null)
        {
            if (k.aKey.isPressed) v.x -= 1f;
            if (k.dKey.isPressed) v.x += 1f;
            if (k.sKey.isPressed) v.y -= 1f;
            if (k.wKey.isPressed) v.y += 1f;
        }
        var gp = Gamepad.current;
        if (gp != null)
        {
            Vector2 s = gp.leftStick.ReadValue();
            if (s.sqrMagnitude > 0.04f) v = s;
        }
#else
        v.x = Input.GetAxisRaw("Horizontal");
        v.y = Input.GetAxisRaw("Vertical");
#endif
        return v;
    }

    // Arrow keys or right stick, snapped to 4 directions like The Binding of Isaac
    public static Vector2 ReadShoot()
    {
        Vector2 v = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null)
        {
            if (k.leftArrowKey.isPressed) v.x -= 1f;
            if (k.rightArrowKey.isPressed) v.x += 1f;
            if (k.downArrowKey.isPressed) v.y -= 1f;
            if (k.upArrowKey.isPressed) v.y += 1f;
        }
        var gp = Gamepad.current;
        if (gp != null)
        {
            Vector2 s = gp.rightStick.ReadValue();
            if (s.sqrMagnitude > 0.25f) v = s;
        }
#else
        if (Input.GetKey(KeyCode.LeftArrow)) v.x -= 1f;
        if (Input.GetKey(KeyCode.RightArrow)) v.x += 1f;
        if (Input.GetKey(KeyCode.DownArrow)) v.y -= 1f;
        if (Input.GetKey(KeyCode.UpArrow)) v.y += 1f;
#endif
        if (v == Vector2.zero) return v;
        return Mathf.Abs(v.x) >= Mathf.Abs(v.y) ? new Vector2(Mathf.Sign(v.x), 0f) : new Vector2(0f, Mathf.Sign(v.y));
    }

    // Left mouse button held: shoot towards the mouse
    public static bool MouseShootHeld()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.isPressed;
#else
        return Input.GetMouseButton(0);
#endif
    }

    public static Vector2 MouseScreen()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        return Input.mousePosition;
#endif
    }

    public static bool InteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        bool pressed = k != null && (k.eKey.wasPressedThisFrame || k.xKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame);
        var gp = Gamepad.current;
        if (gp != null && gp.buttonSouth.wasPressedThisFrame) pressed = true;
        return pressed;
#else
        return Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.Return);
#endif
    }
}

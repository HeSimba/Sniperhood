using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Обёртка над вводом. Работает и со старым Input Manager, и с новой Input System,
/// переключается автоматически по настройке Active Input Handling в Player Settings.
/// </summary>
public static class GameInput
{
    /// <summary>Сдвиг мыши за кадр (в тех же единицах, что и Input.GetAxis("Mouse X/Y")).</summary>
    public static Vector2 MouseDelta
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current == null) return Vector2.zero;
            return Mouse.current.delta.ReadValue() * 0.1f; // 0.1 = чувствительность оси Mouse X в старой системе
#else
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#endif
        }
    }

    /// <summary>Колёсико мыши: +1 вперёд, -1 назад, 0 - не крутили.</summary>
    public static float Scroll
    {
        get
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current == null) return 0f;
            float y = Mouse.current.scroll.ReadValue().y;
            return Mathf.Approximately(y, 0f) ? 0f : Mathf.Sign(y);
#else
            return Input.mouseScrollDelta.y;
#endif
        }
    }

    public static bool LeftClickDown()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    public static bool KeyDown(KeyCode code)
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null) return false;
        if (!TryGetKey(code, out Key key)) return false;
        return Keyboard.current[key].wasPressedThisFrame;
#else
        return Input.GetKeyDown(code);
#endif
    }

    public static bool KeyHeld(KeyCode code)
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null) return false;
        if (!TryGetKey(code, out Key key)) return false;
        return Keyboard.current[key].isPressed;
#else
        return Input.GetKey(code);
#endif
    }

#if ENABLE_INPUT_SYSTEM
    // Имена KeyCode и Key совпадают для букв, Escape, Tab, Space и т.п.
    static bool TryGetKey(KeyCode code, out Key key)
    {
        return Enum.TryParse(code.ToString(), out key) && key != Key.None;
    }
#endif
}
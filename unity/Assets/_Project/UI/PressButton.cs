using UnityEngine;
using UnityEngine.InputSystem;

// 担当：イハ。押している間だけ沈んで見えるボタン（OnGUI 用）。
// 文字のボタンは影の台の上に沈み、丸い画像のボタンは少し縮む。
public static class PressButton
{
    const float Depth = 3f;
    static readonly Color Shadow = new Color(0f, 0f, 0f, 0.28f);

    static Vector2 pressedAt;
    static int pressFrame = -1;
    static int usedFrame = -1;   // 1 回離した時に反応するボタンは 1 つだけ

    // 今その範囲を押さえているか
    public static bool Held(Rect area)
    {
        if (!GUI.enabled) return false;
        var pointer = Pointer.current;
        if (pointer == null || !pointer.press.isPressed) return false;
        return area.Contains(ToGUI(pointer.position.ReadValue()));
    }

    // 範囲の中で押して、範囲の中で離したら true。
    // Device Simulator だと GUI.Button が指に反応しないので、Input System を直接見ている
    public static bool Tapped(Rect area)
    {
        if (!GUI.enabled || SceneFade.Busy || Event.current.type != EventType.Repaint) return false;
        var pointer = Pointer.current;
        if (pointer == null) return false;

        var now = pointer.position.ReadValue();
        if (pointer.press.wasPressedThisFrame && pressFrame != Time.frameCount)
        {
            pressFrame = Time.frameCount;
            pressedAt = now;
        }
        if (!pointer.press.wasReleasedThisFrame || usedFrame == Time.frameCount) return false;
        if (!area.Contains(ToGUI(pressedAt)) || !area.Contains(ToGUI(now))) return false;

        usedFrame = Time.frameCount;
        return true;
    }

    public static bool Text(Rect area, string text, GUIStyle style = null)
    {
        style ??= GUI.skin.button;
        bool held = Held(area);
        var sunk = new Rect(area.x, area.y + Depth, area.width, area.height);
        if (GUI.enabled && Event.current.type == EventType.Repaint)
            GUI.DrawTexture(sunk, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Shadow, 0, 10);
        return GUI.Button(held ? sunk : area, text, style);
    }

    // 押せない時は薄く描く
    public static bool Icon(Rect area, Texture2D icon, bool enabled)
    {
        GUI.enabled = enabled;
        bool held = Held(area);
        bool clicked = GUI.Button(area, GUIContent.none, GUIStyle.none);
        GUI.enabled = true;
        if (icon == null) return clicked;

        var rect = area;
        if (held)
        {
            float shrink = area.width * 0.06f;
            rect = new Rect(area.x + shrink, area.y + shrink + Depth * 0.6f, area.width - shrink * 2f, area.height - shrink * 2f);
        }
        var color = GUI.color;
        GUI.color = held ? new Color(0.82f, 0.82f, 0.82f) : new Color(1f, 1f, 1f, enabled ? 1f : 0.35f);
        GUI.DrawTexture(rect, icon);
        GUI.color = color;
        return clicked;
    }

    static Vector2 ToGUI(Vector2 screen) => GUIUtility.ScreenToGUIPoint(new Vector2(screen.x, Screen.height - screen.y));
}

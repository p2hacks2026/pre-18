using UnityEngine;
using UnityEngine.InputSystem;

// 担当：イハ。押している間だけ沈んで見えるボタン（OnGUI 用）。
// 文字のボタンは下に影の台があり、押すとその上に沈む。丸い画像のボタンは、押すと少し縮んで下がる。
public static class PressButton
{
    const float Depth = 3f;                                       // 沈む深さ
    static readonly Color Base = new Color(0f, 0f, 0f, 0.28f);    // 文字ボタンの下の影の台

    /// <summary>今、その範囲を指（マウス）で押さえているか</summary>
    public static bool Held(Rect area)
    {
        if (!GUI.enabled) return false;
        var pointer = Pointer.current;
        if (pointer == null || !pointer.press.isPressed) return false;
        var p = pointer.position.ReadValue();
        return area.Contains(GUIUtility.ScreenToGUIPoint(new Vector2(p.x, Screen.height - p.y)));
    }

    /// <summary>文字のボタン（GUI.Button の代わり）</summary>
    public static bool Text(Rect area, string text, GUIStyle style = null)
    {
        style ??= GUI.skin.button;
        bool held = Held(area);
        if (GUI.enabled && Event.current.type == EventType.Repaint)
            GUI.DrawTexture(new Rect(area.x, area.y + Depth, area.width, area.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Base, 0, 10);
        var draw = held ? new Rect(area.x, area.y + Depth, area.width, area.height) : area;
        return GUI.Button(draw, text, style);
    }

    /// <summary>丸い画像のボタン。押せない時は薄くする</summary>
    public static bool Icon(Rect area, Texture2D icon, bool enabled)
    {
        GUI.enabled = enabled;
        bool held = Held(area);
        bool clicked = GUI.Button(area, GUIContent.none, GUIStyle.none);
        GUI.enabled = true;
        if (icon == null) return clicked;
        var draw = area;
        if (held)
        {
            float shrink = area.width * 0.06f;
            draw = new Rect(area.x + shrink, area.y + shrink + Depth * 0.6f, area.width - shrink * 2, area.height - shrink * 2);
        }
        var keep = GUI.color;
        GUI.color = held ? new Color(0.82f, 0.82f, 0.82f, 1f) : new Color(1, 1, 1, enabled ? 1f : 0.35f);
        GUI.DrawTexture(draw, icon);
        GUI.color = keep;
        return clicked;
    }
}
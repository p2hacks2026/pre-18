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

    // ---- 押したか（GUI.Button の代わり）----
    // GUI.Button は、Device Simulator（新しい Input System だけの設定）では指の操作を受け取れず、押せない。
    // そこで Input System の指・マウスを直接見て、「範囲の中で押して、範囲の中で離した」ら押したことにする。
    static Vector2 pressedAt;          // 押し始めた所（画面の座標）
    static int seenPressFrame = -1;
    static int usedFrame = -1;         // 1 回離すと、押せるボタンは 1 つだけ（先に聞いたボタンが取る）

    /// <summary>今のフレームで、この範囲を押して離したか（OnGUI の中で、毎フレーム呼ぶ）</summary>
    public static bool Tapped(Rect area)
    {
        if (!GUI.enabled || SceneFade.Busy || Event.current.type != EventType.Repaint) return false;   // 1 フレームに 1 回だけ数える
        var pointer = Pointer.current;
        if (pointer == null) return false;
        var now = pointer.position.ReadValue();
        if (pointer.press.wasPressedThisFrame && seenPressFrame != Time.frameCount)
        {
            seenPressFrame = Time.frameCount;
            pressedAt = now;
        }
        if (!pointer.press.wasReleasedThisFrame || usedFrame == Time.frameCount) return false;
        if (!area.Contains(ToGUI(pressedAt)) || !area.Contains(ToGUI(now))) return false;
        usedFrame = Time.frameCount;
        return true;
    }

    static Vector2 ToGUI(Vector2 screen) => GUIUtility.ScreenToGUIPoint(new Vector2(screen.x, Screen.height - screen.y));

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
using UnityEngine;

// 担当：らいと。消すボタン付きの入力欄（OnGUI 用）。
// スマホでは Unity の TextField だと削除キーが効かないので、キーボードを自分で開いて読む。
public static class PhoneTextField
{
    const float ClearWidth = 60f;
    static TouchScreenKeyboard keyboard;
    static string editing; // キーボードを開いている欄の名前

    public static string Draw(string name, string text, int limit, float height) =>
        Draw(GUILayoutUtility.GetRect(100f, height, GUILayout.ExpandWidth(true)), name, text, limit);

    public static string Draw(Rect area, string name, string text, int limit)
    {
        var field = new Rect(area.x, area.y, area.width - ClearWidth - 6f, area.height);
        if (editing == name && keyboard != null)
        {
            text = keyboard.text.Length > limit ? keyboard.text.Substring(0, limit) : keyboard.text;
            if (keyboard.status != TouchScreenKeyboard.Status.Visible) keyboard = null;
        }

        if (!TouchScreenKeyboard.isSupported) text = GUI.TextField(field, text, limit); // PC
        else if (GUI.Button(field, text, GUI.skin.textField))
        {
            keyboard = TouchScreenKeyboard.Open(text, TouchScreenKeyboardType.Default, false);
            editing = name;
        }

        if (PressButton.Text(new Rect(area.xMax - ClearWidth, area.y, ClearWidth, area.height), "消す")) // 押すと沈む（イハ）
        {
            if (editing == name && keyboard != null) { keyboard.active = false; keyboard = null; }
            GUIUtility.keyboardControl = 0;
            text = "";
        }
        return text;
    }
}

using UnityEngine;

// 担当：イハ。がんばれコールのカットイン：画面のあちこちに声援のふきだしが次々に出て、上に見出し、下に「〇〇 に声援が届いた！ ＋3」。
// BattleCheer.Play(...) で出す。ふきだしの描き方（Bubble）は、観客の頭の上のふきだし（BattleFan）でも使う。
public class BattleCheer : MonoBehaviour
{
    static BattleCheer instance;
    public static bool Showing => instance != null && instance.enabled;
    static Font font;

    string title, sub;
    string[] words;
    Color color;
    float start, seconds;

    public static void Play(string title, string sub, string[] words, Color color, float seconds)
    {
        if (instance == null) instance = new GameObject(nameof(BattleCheer)).AddComponent<BattleCheer>();
        instance.title = title;
        instance.sub = sub;
        instance.words = words != null && words.Length > 0 ? words : new[] { "がんばれー！" };
        instance.color = color;
        instance.seconds = seconds;
        instance.start = Time.time;
        instance.enabled = true;
    }

    public static void Stop()
    {
        if (instance != null) instance.enabled = false;
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void Update()
    {
        if (Time.time - start > seconds) enabled = false;
    }

    void OnGUI()
    {
        GUI.depth = -90;   // バトルの文字より上（覚醒カットインよりは下）
        GUI.matrix = Matrix4x4.identity;
        float w = Screen.width, h = Screen.height;
        float elapsed = Time.time - start;
        float fade = 1f - Mathf.Clamp01((elapsed - (seconds - 0.35f)) / 0.35f);

        // ふきだし：決まった並びで、少しずつ時間をずらして飛び出す（毎回同じ並び）
        var keep = Random.state;
        Random.InitState(1234);
        const int Count = 16;
        var s = BattleExtrasSettings.Current;
        bool bubbles = s.cheerBubbles || !s.fanCutIn;   // 観客のカットインを出す時は、文字のふきだしは出さない（設定で両方にもできる）
        for (int i = 0; bubbles && i < Count; i++)
        {
            float at = i * (seconds * 0.55f / Count);
            var pos = new Vector2(Mathf.Lerp(0.1f, 0.9f, Random.value) * w, Mathf.Lerp(0.24f, 0.8f, Random.value) * h);
            float tilt = Random.Range(-12f, 12f);
            if (elapsed < at) continue;
            float pop = Pop((elapsed - at) / 0.25f);
            var before = GUI.matrix;
            GUIUtility.RotateAroundPivot(tilt, pos);
            Bubble(pos, words[i % words.Length], pop, fade, h * 0.045f);
            GUI.matrix = before;
        }
        Random.state = keep;

        // 上の見出し：本人の色の帯
        float into = Pop(elapsed / 0.3f);
        var band = new Rect(w * 0.5f - w * 0.32f * into, h * 0.05f, w * 0.64f * into, h * 0.13f);
        Fill(new Rect(band.x - 4, band.y - 4, band.width + 8, band.height + 8), new Color(0.12f, 0.06f, 0.02f, fade), band.height * 0.5f + 4);
        Fill(band, new Color(color.r, color.g, color.b, fade), band.height * 0.5f);
        Text(band, title, h * 0.07f, new Color(1f, 0.97f, 0.8f, fade), fade);

        // 下の文字（後半から）
        if (elapsed > seconds * 0.45f)
        {
            float a = Mathf.Clamp01((elapsed - seconds * 0.45f) / 0.25f) * fade;
            Text(new Rect(0, h * 0.84f, w, h * 0.1f), sub, h * 0.055f, new Color(1f, 0.86f, 0.36f, a), a);
        }
    }

    // 0→1 を、少し行きすぎてもどる動きにする
    internal static float Pop(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f + 2.7f * Mathf.Pow(t - 1f, 3f) + 1.7f * Mathf.Pow(t - 1f, 2f);
    }

    /// <summary>白い丸いふきだし（こげ茶のふち）。center は画面の位置、size は文字の大きさ（ピクセル）</summary>
    public static void Bubble(Vector2 center, string text, float scale, float alpha, float size)
    {
        if (scale <= 0.01f || alpha <= 0.01f || string.IsNullOrEmpty(text)) return;
        var style = TextStyle(size * scale);
        var content = new GUIContent(text);
        var textSize = style.CalcSize(content);
        var rect = new Rect(center.x - textSize.x / 2 - size * 0.6f * scale, center.y - textSize.y / 2 - size * 0.3f * scale,
                            textSize.x + size * 1.2f * scale, textSize.y + size * 0.6f * scale);
        float r = rect.height * 0.5f;
        var ink = new Color(0.12f, 0.06f, 0.02f, alpha);
        Fill(new Rect(rect.x - 3, rect.y - 3, rect.width + 6, rect.height + 6), ink, r + 3);
        Fill(rect, new Color(1f, 1f, 1f, alpha), r);
        // しっぽ（下向きの小さな三角を、四角を回して作る）
        var tail = new Vector2(rect.center.x - rect.width * 0.15f, rect.yMax);
        var before = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, tail);
        float s = size * 0.45f * scale;
        Fill(new Rect(tail.x - s / 2, tail.y - s / 2, s, s), new Color(1f, 1f, 1f, alpha), 0);
        GUI.matrix = before;
        style.normal.textColor = style.hover.textColor = style.active.textColor = ink;
        GUI.Label(rect, content, style);
    }

    internal static void Text(Rect area, string text, float size, Color color, float alpha)
    {
        var style = TextStyle(size);
        style.normal.textColor = style.hover.textColor = style.active.textColor = new Color(0.12f, 0.06f, 0.02f, alpha);
        float o = size * 0.06f;
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI / 6f;
            GUI.Label(new Rect(area.x + Mathf.Cos(a) * o, area.y + Mathf.Sin(a) * o, area.width, area.height), text, style);
        }
        style.normal.textColor = style.hover.textColor = style.active.textColor = color;
        GUI.Label(area, text, style);
    }

    static GUIStyle TextStyle(float size)
    {
        if (font == null) font = Resources.Load<Font>("Fonts/MochiyPopOne-Regular");
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.Max(1, Mathf.RoundToInt(size)), clipping = TextClipping.Overflow, wordWrap = false };
        if (font != null) style.font = font;
        return style;
    }

    internal static void Fill(Rect area, Color color, float radius) =>
        GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);
}

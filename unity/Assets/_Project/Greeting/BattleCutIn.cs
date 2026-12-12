using UnityEngine;

// 担当：イハ。覚醒カットインの画面（上下の黒い帯・集中線・本人の色の斜めの帯と文字）。
// BattleCutIn.Play(名前, 色, 秒) で出す。カメラを顔に寄せるのは BattleDirector。
public class BattleCutIn : MonoBehaviour
{
    static BattleCutIn instance;

    string title, sub;
    Color color;
    float start, seconds;
    Font font;
    GUIStyle big, small;

    public static bool Showing => instance != null && instance.enabled;

    public static void Play(string title, string sub, Color color, float seconds)
    {
        if (instance == null) instance = new GameObject(nameof(BattleCutIn)).AddComponent<BattleCutIn>();
        instance.title = title;
        instance.sub = sub;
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
        GUI.depth = -100;   // バトルの文字より上
        GUI.matrix = Matrix4x4.identity;
        float w = Screen.width, h = Screen.height;
        float elapsed = Time.time - start;
        float into = Mathf.Clamp01(elapsed / 0.25f);                          // 0.25 秒で出てくる
        float fade = 1f - Mathf.Clamp01((elapsed - (seconds - 0.3f)) / 0.3f); // 最後の 0.3 秒で消えていく
        float ease = 1f - Mathf.Pow(1f - into, 3f);

        // 集中線：画面の外から中心に向かう白い線（少しずつ入れかわる）
        var center = new Vector2(w * 0.5f, h * 0.45f);
        Random.State keep = Random.state;
        Random.InitState((int)(Time.time * 20f));
        for (int i = 0; i < 48; i++)
        {
            float angle = Random.value * 360f;
            float length = h * (0.35f + Random.value * 0.4f);
            float thick = h * (0.004f + Random.value * 0.01f);
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, center);
            Fill(new Rect(center.x + h * 0.38f, center.y - thick / 2, length + w, thick), new Color(1f, 1f, 1f, 0.55f * fade));
            GUI.matrix = matrix;
        }
        Random.state = keep;

        // 上下の黒い帯（映画のように）
        float bar = h * 0.14f * ease;
        Fill(new Rect(0, 0, w, bar), new Color(0, 0, 0, 0.9f * fade));
        Fill(new Rect(0, h - bar, w, bar), new Color(0, 0, 0, 0.9f * fade));

        // 本人の色の斜めの帯（右から入ってくる）
        float bandH = h * 0.2f;
        float slide = (1f - ease) * w;
        var pivot = new Vector2(w * 0.5f + slide, h * 0.74f);   // 顔（画面の上寄り）にかからない高さ
        var before = GUI.matrix;
        GUIUtility.RotateAroundPivot(-7f, pivot);
        var band = new Rect(pivot.x - w, pivot.y - bandH / 2, w * 2, bandH);
        Fill(new Rect(band.x, band.y - 6, band.width, band.height + 12), new Color(0.1f, 0.06f, 0.03f, fade));
        Fill(band, new Color(color.r, color.g, color.b, 0.95f * fade));
        Fill(new Rect(band.x, band.y + band.height * 0.72f, band.width, band.height * 0.28f), new Color(0f, 0f, 0f, 0.25f * fade));

        if (font == null) font = Resources.Load<Font>("Fonts/MochiyPopOne-Regular");
        big ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        small ??= new GUIStyle(big);
        if (font != null) big.font = small.font = font;
        big.fontSize = Mathf.RoundToInt(bandH * 0.62f);
        small.fontSize = Mathf.RoundToInt(bandH * 0.17f);
        big.wordWrap = small.wordWrap = false;   // 長い文字は 2 行にせず、入る大きさまで小さくする（イハ）
        Shrink(big, title, w * 0.9f);
        Shrink(small, sub, w * 0.9f);
        var textArea = new Rect(pivot.x - w / 2, band.y - bandH * 0.08f, w, bandH * 0.8f);
        Outlined(textArea, title, big, new Color(1f, 0.95f, 0.6f, fade), bandH * 0.035f, fade);
        Outlined(new Rect(textArea.x, band.y + bandH * 0.7f, w, bandH * 0.3f), sub, small, new Color(1f, 1f, 1f, fade), bandH * 0.015f, fade);
        GUI.matrix = before;
    }

    static void Shrink(GUIStyle style, string text, float width)
    {
        if (string.IsNullOrEmpty(text)) return;
        float needed = style.CalcSize(new GUIContent(text)).x;
        if (needed > width && needed > 0f) style.fontSize = Mathf.Max(10, Mathf.FloorToInt(style.fontSize * width / needed));
    }

    static void Outlined(Rect area, string text, GUIStyle style, Color color, float width, float alpha)
    {
        style.normal.textColor = style.hover.textColor = style.active.textColor = new Color(0.12f, 0.06f, 0.02f, alpha);
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI / 6f;
            GUI.Label(new Rect(area.x + Mathf.Cos(a) * width, area.y + Mathf.Sin(a) * width, area.width, area.height), text, style);
        }
        style.normal.textColor = style.hover.textColor = style.active.textColor = color;
        GUI.Label(area, text, style);
    }

    static void Fill(Rect area, Color color)
    {
        var keep = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = keep;
    }
}

using System.Collections.Generic;
using UnityEngine;

// 担当：イハ。キャラメイクの画面の見た目の部品（OnGUI 用）。
// 角の丸い板・色の見本・木の板・ふち付きの文字を、その場で絵にして描く（画像ファイルはアイコンと背景だけ）。
// 大きさはすべて画面のピクセル。絵は大きさごとに 1 回だけ作って使い回す。
public static class CharacterMakeLook
{
    public static readonly Color Ink = Hex("#382313");           // ふち線・文字（こげ茶）
    public static readonly Color Cream = Hex("#FCEDC9");         // 板の中
    public static readonly Color Paper = Hex("#FEF8E6");         // ボタン・タイル・入力欄
    public static readonly Color SideColor = Hex("#F4E4BC");          // 左の板
    public static readonly Color Dash = Hex("#C9AE85");          // 板の内がわの点線
    public static readonly Color Sub = Hex("#93755D");           // 小さい説明の字
    public static readonly Color Accent = Hex("#C5553B");        // 選んでいる物のわく・決定
    public static readonly Color AccentText = Hex("#FBEBC6");    // 決定の字
    public static readonly Color Off = Hex("#DCC494");           // まだ押せない決定
    public static readonly Color OffText = Hex("#A88A5E");
    public static readonly Color Shadow = new Color(0.22f, 0.14f, 0.07f, 0.22f);
    public static readonly Color Hint = Hex("#A89A88");          // 入力欄の「なまえ」・えんぴつ

    public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

    // ---------- 角の丸い板（ふち線つき）。9 分割でどの大きさにものばせる ----------
    static readonly Dictionary<string, GUIStyle> boxes = new Dictionary<string, GUIStyle>();

    public static void Box(Rect r, Color fill, Color line, float lineWidth, float radius)
    {
        if (Event.current.type != EventType.Repaint) return;
        int rad = Mathf.Max(2, Mathf.RoundToInt(Mathf.Min(radius, r.width / 2f, r.height / 2f)));
        int lw = Mathf.Max(0, Mathf.RoundToInt(lineWidth));
        var key = $"{ColorUtility.ToHtmlStringRGBA(fill)}{ColorUtility.ToHtmlStringRGBA(line)}{lw}_{rad}";
        if (!boxes.TryGetValue(key, out var style))
        {
            int edge = rad + 1, size = edge * 2 + 2;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = RoundRectDistance(x + 0.5f, y + 0.5f, size, size, rad);
                    float outer = Mathf.Clamp01(0.5f - d);
                    float inner = lw > 0 ? Mathf.Clamp01(0.5f - (d + lw)) : 1f;
                    var c = Color.Lerp(line, fill, inner);
                    c.a *= outer;
                    px[y * size + x] = c;
                }
            var tex = NewTexture(size, size, px);
            style = new GUIStyle { border = new RectOffset(edge, edge, edge, edge) };
            style.normal.background = tex;
            boxes[key] = style;
        }
        style.Draw(r, false, false, false, false);
    }

    // かげ（少し下にずらした板）を付けて描く
    public static void ShadowBox(Rect r, Color fill, Color line, float lineWidth, float radius, float drop)
    {
        Box(new Rect(r.x, r.y + drop, r.width, r.height), Shadow, Color.clear, 0, radius);
        Box(r, fill, line, lineWidth, radius);
    }

    // 角の丸い四角までの距離（中がマイナス）
    static float RoundRectDistance(float x, float y, float w, float h, float rad)
    {
        float cx = Mathf.Clamp(x, rad, w - rad), cy = Mathf.Clamp(y, rad, h - rad);
        return Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - rad;
    }

    static Texture2D NewTexture(int w, int h, Color[] px)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave,
        };
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // ---------- 角の丸い四角にそった点線（板の内がわの飾り） ----------
    public static void DashedBox(Rect r, float radius, float dash, float gap, float width, Color color)
    {
        if (Event.current.type != EventType.Repaint) return;
        float rad = Mathf.Min(radius, r.width / 2f, r.height / 2f);
        void Edge(Vector2 a, Vector2 b)
        {
            float length = Vector2.Distance(a, b);
            int n = Mathf.Max(1, Mathf.FloorToInt((length + gap) / (dash + gap)));
            float step = (length - dash) / Mathf.Max(1, n - 1);
            var dir = (b - a) / Mathf.Max(0.001f, length);
            for (int i = 0; i < n; i++)
            {
                var p = a + dir * (i * step);
                var q = p + dir * dash;
                var box = Rect.MinMaxRect(Mathf.Min(p.x, q.x) - (dir.x == 0 ? width / 2f : 0), Mathf.Min(p.y, q.y) - (dir.y == 0 ? width / 2f : 0),
                                          Mathf.Max(p.x, q.x) + (dir.x == 0 ? width / 2f : 0), Mathf.Max(p.y, q.y) + (dir.y == 0 ? width / 2f : 0));
                Box(box, color, Color.clear, 0, width / 2f);
            }
        }
        float gapLen = dash + gap;
        Edge(new Vector2(r.x + rad + gap, r.y), new Vector2(r.xMax - rad - gap, r.y));
        Edge(new Vector2(r.xMax, r.y + rad + gap), new Vector2(r.xMax, r.yMax - rad - gap));
        Edge(new Vector2(r.xMax - rad - gap, r.yMax), new Vector2(r.x + rad + gap, r.yMax));
        Edge(new Vector2(r.x, r.yMax - rad - gap), new Vector2(r.x, r.y + rad + gap));
        // 角：弧にそって短い点を置く
        var corners = new[] { (r.x + rad, r.y + rad, 180f), (r.xMax - rad, r.y + rad, 270f), (r.xMax - rad, r.yMax - rad, 0f), (r.x + rad, r.yMax - rad, 90f) };
        int dots = Mathf.Max(1, Mathf.RoundToInt(rad * Mathf.PI / 2f / gapLen));
        foreach (var (cx, cy, start) in corners)
            for (int i = 0; i < dots; i++)
            {
                float a = (start + 90f * (i + 0.5f) / dots) * Mathf.Deg2Rad;
                var p = new Vector2(cx + Mathf.Cos(a) * rad, cy + Mathf.Sin(a) * rad);
                Box(new Rect(p.x - width * 0.75f, p.y - width * 0.75f, width * 1.5f, width * 1.5f), color, Color.clear, 0, width);
            }
    }

    // ---------- 色の見本（つやつやの四角） ----------
    static readonly Dictionary<string, Texture2D> swatches = new Dictionary<string, Texture2D>();

    public static Texture2D Swatch(Color color, int size)
    {
        size = Mathf.Max(16, size);
        var key = ColorUtility.ToHtmlStringRGB(color) + size;
        if (swatches.TryGetValue(key, out var tex) && tex != null) return tex;
        var px = new Color[size * size];
        float rad = size * 0.2f, lw = Mathf.Max(2f, size * 0.045f);
        var dark = Color.Lerp(color, Color.black, 0.15f);
        for (int y = 0; y < size; y++)          // y は下から
            for (int x = 0; x < size; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float d = RoundRectDistance(fx, fy, size, size, rad);
                float outer = Mathf.Clamp01(0.5f - d), inner = Mathf.Clamp01(0.5f - (d + lw));
                // 下の帯は少し暗く（角の丸みにそって、ふちから少し内がわ）
                float band = Mathf.Clamp01((size * 0.24f - fy) / 1.5f) * Mathf.Clamp01(0.5f - (d + lw + size * 0.05f));
                var c = Color.Lerp(color, dark, band);
                // 左上のつや（短い弧）
                float gx = fx - size * 0.42f, gy = fy - size * 0.46f;
                float r = Mathf.Sqrt(gx * gx + gy * gy), ang = Mathf.Atan2(gy, gx) * Mathf.Rad2Deg;
                float arc = Mathf.Clamp01(0.5f - (Mathf.Abs(r - size * 0.24f) - size * 0.035f)) * (ang > 95f && ang < 165f ? 1f : 0f);
                c = Color.Lerp(c, Color.white, arc * 0.85f);
                c = Color.Lerp(Ink, c, inner);
                c.a = outer;
                px[y * size + x] = c;
            }
        tex = NewTexture(size, size, px);
        swatches[key] = tex;
        return tex;
    }

    // ---------- 三角の矢じるし（十字キー用）。deg = 0 で上、90 で右、180 で下、270 で左 ----------
    static Texture2D triangle;

    public static void Arrow(Rect r, float deg, Color color)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (triangle == null)
        {
            const int size = 96;
            var px = new Color[size * size];
            // 角の少し丸い三角（上向き）。y は下から
            Vector2 a = new Vector2(48, 84), b = new Vector2(12, 20), c = new Vector2(84, 20);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Max(Side(p, a, b), Mathf.Max(Side(p, b, c), Side(p, c, a))) - 4f;
                    px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(0.5f - d));
                }
            triangle = NewTexture(size, size, px);
        }
        var keep = GUI.matrix;
        GUIUtility.RotateAroundPivot(deg, r.center);
        GUI.DrawTexture(r, triangle, ScaleMode.ScaleToFit, true, 0, color, 0, 0);
        GUI.matrix = keep;
    }

    // 線 ab のどちら側か（三角の中がマイナス、単位は px）
    static float Side(Vector2 p, Vector2 a, Vector2 b)
    {
        var e = b - a;
        var n = new Vector2(e.y, -e.x).normalized;
        return Vector2.Dot(p - a, n);      // 反時計回りの三角なので、右がわ（外）がプラス
    }

    // ---------- 文字（ふち付きも） ----------
    public static void Text(Rect r, string text, GUIStyle style, Color color, Color outline = default, float outlineWidth = 0f)
    {
        var keep = style.normal.textColor;
        if (outlineWidth > 0f)
        {
            style.normal.textColor = style.hover.textColor = style.active.textColor = outline;
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                GUI.Label(new Rect(r.x + Mathf.Cos(a) * outlineWidth, r.y + Mathf.Sin(a) * outlineWidth, r.width, r.height), text, style);
            }
        }
        style.normal.textColor = style.hover.textColor = style.active.textColor = color;
        GUI.Label(r, text, style);
        style.normal.textColor = style.hover.textColor = style.active.textColor = keep;
    }

    public static GUIStyle Label(Font font, int size, TextAnchor anchor)
    {
        var s = new GUIStyle(GUI.skin.label) { font = font, fontSize = Mathf.Max(1, size), alignment = anchor, wordWrap = false, clipping = TextClipping.Overflow };
        s.padding = new RectOffset(0, 0, 0, 0);
        return s;
    }

    // 絵を、縦横の比を保ってその四角の中に描く（色をかけられる）
    public static void Icon(Rect r, Texture tex, Color tint)
    {
        if (tex == null || Event.current.type != EventType.Repaint) return;
        GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true, 0, tint, 0, 0);
    }
}

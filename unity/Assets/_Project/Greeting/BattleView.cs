using System.Collections.Generic;
using UnityEngine;

// 担当：らいと。バトルの文字と暗転。
// イハ：見た目を作り直した。技名以外の文字は Mochiy Pop One、文字にふちと影、箱とボタンはメニューのアイコンと同じ「石の地・オレンジのふち」。
//       文字ごと・箱ごとに見た目を変えられるよう、下の【変更ポイント】にまとめた。
// shortcut: OnGUI の仮の見た目。全体UI（イハ）が決まったら、このファイルだけ差し替える
[RequireComponent(typeof(BattleDirector))]
public class BattleView : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】文字の見た目。1行が画面の1か所。
    //   new Look(フォント, 大きさ, 文字の色, ふちの色, ふちの太さ)
    //   フォント：Resources からの場所（拡張子なし）。"" にすると Unity の標準の字
    //   大きさ・太さ：画面の高さを 400 とした時の大きさ。ふちの太さ 0 で、ふち無し
    //   ※ 技名のフォントは声の特徴で決まる（下の MoveFont）。大きさ・色・ふちは Move / MoveDark で変える
    // ===================================================================
    const string TextFont = "Fonts/MochiyPopOne-Regular";   // 技名以外の文字のフォント（まとめて変える時はここ）

    static readonly Color Cream = new Color(1f, 0.96f, 0.86f);    // ふだんの文字
    static readonly Color Gold = new Color(1f, 0.84f, 0.36f);     // 目立たせる文字
    static readonly Color Ink = new Color(0.16f, 0.09f, 0.04f);   // ふちの色（こげ茶）

    static readonly Look Heading     = new Look(TextFont, 46,  Gold,  Ink, 3f);     // 真ん中の大きい文字（「〇〇 の勝ち！」・失敗の知らせ）
    static readonly Look HeadingDark = new Look(TextFont, 150, Gold,  Ink, 6f);     // 暗転中に出る、真ん中の特大の文字
    static readonly Look Move        = new Look("",       44,  Color.white, Ink, 3.5f); // 技名（フォントは声の特徴で変わるので "" のまま。大きさは前と同じ）
    static readonly Look MoveDark    = new Look("",       160, Color.white, Ink, 6f);   // 暗転中の技名（大きさは前と同じ）
    static readonly Look Caption     = new Look(TextFont, 24,  Cream, Ink, 2.5f);   // 左上の文字（技を出している人の名前）
    static readonly Look ScoreName   = new Look(TextFont, 20,  Gold,  Ink, 2f);     // 左右の箱：いちばん上の名前
    static readonly Look Score       = new Look(TextFont, 17,  Cream, Ink, 0f);     // 左右の箱：レベル・気合・運
    static readonly Look ScoreTotal  = new Look(TextFont, 38,  Gold,  Ink, 3f);     // 左右の箱：いちばん下の合計
    static readonly Look AwakenLine  = new Look(TextFont, 17,  Gold,  Ink, 2f);     // 左右の箱：「＋覚醒 5」（覚醒した時だけ）
    static readonly Look StoryTitle  = new Look(TextFont, 18,  Gold,  Ink, 2f);     // 下の箱：「戦いのキロク」
    static readonly Look Story       = new Look(TextFont, 15,  Cream, Ink, 0f);     // 下の箱：お話
    static readonly Look Button      = new Look(TextFont, 19,  Cream, Ink, 2f);     // 「もう一度」「次へ」「やめる」

    // 【変更ポイント】文字の影（全部の文字に付く）
    static readonly Vector2 ShadowOffset = new Vector2(0f, 3f);   // 影のずれ（右・下）。(0, 0) で影なし
    const float ShadowAlpha = 0.45f;                              // 影の濃さ（0〜1）

    // 【変更ポイント】箱とボタン（広場のメニューのアイコンと同じ色にしてある）
    static readonly Color BoxFill = new Color(0.25f, 0.23f, 0.22f, 0.9f);   // 箱の中（石の色）
    static readonly Color BoxRim = new Color(0.86f, 0.47f, 0.16f);          // 箱のふち（オレンジ）
    static readonly Color BoxLine = new Color(0.16f, 0.09f, 0.04f);         // いちばん外の細い線
    static readonly Color ButtonFill = new Color(0.33f, 0.30f, 0.28f, 0.95f); // ボタンの中
    const float BoxRadius = 14f;    // 角の丸さ
    const float RimWidth = 4f;      // オレンジのふちの太さ
    const float PressDepth = 3f;    // ボタンを押した時に沈む深さ
    // ===================================================================

    readonly struct Look
    {
        public readonly string font;
        public readonly int size;
        public readonly Color color, outline;
        public readonly float outlineWidth;
        public Look(string font, int size, Color color, Color outline, float outlineWidth)
        {
            this.font = font; this.size = size; this.color = color; this.outline = outline; this.outlineWidth = outlineWidth;
        }
    }

    BattleDirector director;

    void Awake()
    {
        director = GetComponent<BattleDirector>();
        Screen.orientation = ScreenOrientation.LandscapeLeft;
    }

    void OnGUI()
    {
        // 暗転と光は、画面いっぱいに描く
        GUI.matrix = Matrix4x4.identity;
        var full = new Rect(0, 0, Screen.width, Screen.height);

        if (director.Black > 0f)
        {
            GUI.color = new Color(0, 0, 0, director.Black);
            GUI.DrawTexture(full, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        if (director.Flash > 0f)
        {
            GUI.color = new Color(1, 1, 1, director.Flash);
            GUI.DrawTexture(full, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // 文字とボタンは、切り欠きを避けた範囲に、高さを 400 として描く（safeArea は左下が原点）
        var safe = Screen.safeArea;
        float scale = safe.height / 400f;
        GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax, 0), Quaternion.identity, new Vector3(scale, scale, 1));
        float width = safe.width / scale;

        bool dark = director.Black > 0f;
        bool result = director.Step == 4;
        var titleRect = dark ? new Rect(0, 100, width, 200) : new Rect(0, result ? 10 : 305, width, 80);
        if (director.Shouting != null)
        {
            // 技名だけ、声の特徴に合わせたフォントにする
            var look = dark ? MoveDark : Move;
            var style = Style(look, TextAnchor.MiddleCenter);
            var font = Resources.Load<Font>(MoveFont(director.Shouting.trait));
            if (font != null) { style.font = font; style.fontStyle = FontStyle.Normal; }
            FitOneLine(style, director.Title, titleRect.width - 40f);   // 長い技名は 2 行にせず、入る大きさまで小さくする（イハ）
            Text(titleRect, director.Title, style, look);
        }
        else
        {
            var look = dark ? HeadingDark : Heading;
            var style = Style(look, TextAnchor.MiddleCenter);
            FitOneLine(style, director.Title, titleRect.width - 40f);
            Text(titleRect, director.Title, style, look);
        }
        Text(new Rect(20, 15, 300, 40), director.Caption, Style(Caption, TextAnchor.MiddleLeft), Caption);

        if (director.Step > 0 && !director.HideScore)   // 3倍の演出の間は隠す（イハ：発表用の試作）
        {
            if (!director.HideMyScore) DrawScore(new Rect(20, 65, 170, 195), director.Battle.me);   // 3倍の演出の間は出さない（イハ）
            // 3倍の演出で吹き飛ぶ時は、回りながら右上へ飛んで消える（イハ：発表用の試作）
            float gone = director.OpponentBoxGone;
            if (gone < 1f)
            {
                var keep = GUI.matrix;
                var box = new Rect(width - 190, 65, 170, 195);
                if (gone > 0f)
                {
                    GUIUtility.RotateAroundPivot(80f * gone, box.center);
                    box.x += 450f * gone * gone;
                    box.y -= 160f * gone;
                }
                DrawScore(box, director.Battle.opponent);
                GUI.matrix = keep;
            }
        }
        if (result)
        {
            var box = new Rect(20, 268, width - 40, 126);
            Box(box, BoxFill);
            Text(new Rect(box.x, box.y + 8, box.width, 26), "戦いのキロク", Style(StoryTitle, TextAnchor.MiddleCenter), StoryTitle);
            var story = Style(Story, TextAnchor.UpperCenter);
            story.wordWrap = true;
            Text(new Rect(box.x + 16, box.y + 36, box.width - 32, box.height - 42), director.Battle.story, story, Story);
        }

        if (!director.Finished) return;
        if (PushButton(new Rect(width - 170, 15, 150, 45), "もう一度")) director.Replay();
        if (director.HasNext && PushButton(new Rect(20, 15, 150, 45), "次へ")) director.Next();
        else if (!director.HasNext && director.CanClose && PushButton(new Rect(20, 15, 150, 45), "やめる")) director.Close();
    }

    // CLAUDE.md の対応表。trait が無い・知らない値は normal（Potta One）
    public static string MoveFont(string trait) => "Fonts/" + (trait switch
    {
        "loud" => "DelaGothicOne",
        "quiet" => "HachiMaruPop",
        "high" => "MochiyPopOne",
        "low" => "ReggaeOne",
        _ => "PottaOne",
    }) + "-Regular";

    // レベルとランクは、ここ（対戦結果）で初めて見せる
    void DrawScore(Rect area, BattleData.Fighter f)
    {
        int step = director.Step;
        Box(area, BoxFill);
        float y = area.y + 10;
        Text(new Rect(area.x + 6, y, area.width - 12, 28), f.name, Style(ScoreName, TextAnchor.MiddleCenter), ScoreName);
        y += 32;
        var body = Style(Score, TextAnchor.MiddleCenter);
        Line($"レベル {f.level}（{f.rank}）");
        if (step >= 2) Line($"＋気合 {f.spirit}");
        // 演出で足した点数（イハ）：「＋覚醒 5」「＋応援 3」などを 1 行ずつ
        bool isMe = f == director.Battle.me;
        int bonus = isMe ? director.BonusMe : director.BonusOpponent;
        foreach (var line in director.BonusLines(isMe)) Line($"＋{line.label} {line.points}", AwakenLine);
        if (step >= 3)
        {
            Line($"運 {f.luck:+0;-0;0}");
            Text(new Rect(area.x, area.yMax - 50, area.width, 46), (f.total + bonus).ToString(), Style(ScoreTotal, TextAnchor.MiddleCenter), ScoreTotal);
        }

        void Line(string text, Look? look = null)
        {
            var l = look ?? Score;
            Text(new Rect(area.x + 6, y, area.width - 12, 24), text, look == null ? body : Style(l, TextAnchor.MiddleCenter), l);
            y += 20;   // 覚醒・応援の行が増えても、合計の数字に重ならない間隔
        }
    }

    // ---- 部品 ----

    // 石の地にオレンジのふちの、角の丸い箱
    static void Box(Rect area, Color fill)
    {
        Fill(area, BoxLine, BoxRadius);
        Fill(Inset(area, 1.5f), BoxRim, BoxRadius - 1.5f);
        Fill(Inset(area, 1.5f + RimWidth), BoxLine, BoxRadius - 1.5f - RimWidth);
        Fill(Inset(area, 3f + RimWidth), fill, BoxRadius - 3f - RimWidth);
    }

    // 押している間は沈むボタン（下に影の台がある）
    static bool PushButton(Rect area, string label)
    {
        bool held = PressButton.Held(area);
        Fill(new Rect(area.x, area.y + PressDepth, area.width, area.height), new Color(0f, 0f, 0f, 0.4f), BoxRadius);
        var shown = held ? new Rect(area.x, area.y + PressDepth, area.width, area.height) : area;
        Box(shown, held ? BoxFill : ButtonFill);
        Text(shown, label, Style(Button, TextAnchor.MiddleCenter), Button);
        return PressButton.Tapped(area);   // GUI.Button はシミュレーターで押せないため（イハ）
    }

    // 1 行に入りきらなければ、入る大きさまで文字を小さくする（折り返さない）（イハ）
    static void FitOneLine(GUIStyle style, string text, float width)
    {
        style.wordWrap = false;
        if (string.IsNullOrEmpty(text)) return;
        float needed = style.CalcSize(new GUIContent(text)).x;
        if (needed > width && needed > 0f) style.fontSize = Mathf.Max(12, Mathf.FloorToInt(style.fontSize * width / needed));
    }

    // ふちと影の付いた文字
    static void Text(Rect area, string text, GUIStyle style, Look look)
    {
        if (string.IsNullOrEmpty(text) || Event.current.type != EventType.Repaint) return;
        var keep = style.normal.textColor;
        if (ShadowOffset != Vector2.zero)
        {
            style.normal.textColor = style.hover.textColor = style.active.textColor = new Color(0f, 0f, 0f, ShadowAlpha);
            float w = look.outlineWidth;
            GUI.Label(new Rect(area.x + ShadowOffset.x, area.y + ShadowOffset.y + w * 0.5f, area.width, area.height), text, style);
        }
        if (look.outlineWidth > 0f)
        {
            style.normal.textColor = style.hover.textColor = style.active.textColor = look.outline;
            float w = look.outlineWidth;
            for (int i = 0; i < 12; i++)   // まわり 12 方向にずらして描くと、ふちになる
            {
                float a = i * Mathf.PI / 6f;
                GUI.Label(new Rect(area.x + Mathf.Cos(a) * w, area.y + Mathf.Sin(a) * w, area.width, area.height), text, style);
            }
        }
        style.normal.textColor = style.hover.textColor = style.active.textColor = keep;
        GUI.Label(area, text, style);
    }

    static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

    static GUIStyle Style(Look look, TextAnchor anchor)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = look.size, alignment = anchor, richText = false, clipping = TextClipping.Overflow };
        var font = LoadFont(look.font);
        if (font != null) style.font = font; else style.fontStyle = FontStyle.Bold;
        style.normal.textColor = style.hover.textColor = style.active.textColor = look.color;
        return style;
    }

    // 一度読んだら覚えておく。無ければ標準の字のまま（知らせは1回だけ）
    static Font LoadFont(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (fonts.TryGetValue(path, out var font)) return font;
        font = Resources.Load<Font>(path);
        if (font == null) Debug.LogWarning($"[BattleView] フォントがありません：Resources/{path}（標準の字で出します）");
        return fonts[path] = font;
    }

    static void Fill(Rect area, Color color, float radius) =>
        GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, Mathf.Max(0f, radius));

    static Rect Inset(Rect area, float by) => new Rect(area.x + by, area.y + by, area.width - by * 2, area.height - by * 2);
}

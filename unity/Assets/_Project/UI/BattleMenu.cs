using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// 担当：イハ。広場の円形メニュー。左上の丸ボタンを押すと、周りに項目が扇形に広がる。
// 「ログ」：すれちがった人の一覧（回数つき）。選んだ人から下の人まで順に再戦する（POST /battles）。
// 広場のシーンを開くと自動で作られる（シーンには置かない）。
// 座標はすべて「画面の高さを 400、左上を (0, 0)」とした値（PlazaCrowd と同じ）。
// shortcut: OnGUI の仮の見た目で、PassingList.unity の代わりに広場のパネルにした。別画面にするならエディタでシーンを作って移す
[DefaultExecutionOrder(-100)] // 移動操作より先に、メニューの上を押したか調べる
public class BattleMenu : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】メニューの中身。上から順に、扇の1つ目・2つ目…になる。
    //   1行が1項目：new Item("表示する文字", 丸の色, 押した時にすること, "絵の名前")
    //   絵の名前は UI/Resources/BattleMenuIcons の画像（省くと、色の丸に文字）。絵がある時は文字を絵の下に小さく出す
    //   押した時にすること：OpenLog（ログを開く） / () => Go("シーン名")（その画面へ移る）
    //   行を消せば項目が消え、行を足せば項目が増える（扇も自動で広がる）。
    // ===================================================================
    Item[] Items() => new[]
    {
        new Item("ログ",     new Color(0.20f, 0.55f, 1.00f), OpenLog, "log"),
        new Item("叫び直す", new Color(1.00f, 0.45f, 0.20f), () => { RecordingScreen.CanGoBack = true; Go("Recording"); }, "reshout"),   // 録画画面に「もどる」を出す
        new Item("応援を録る", new Color(0.98f, 0.62f, 0.15f), CheerRecorder.Open, "cheer"),   // 応援の声（叫びとは別。バトルで観客になった時に流れる）
        new Item("タイトルへ", new Color(0.55f, 0.5f, 0.45f), TitleScreen.Open, "title", apart: true),   // ほかの項目から離して、扇のまん中の外がわに置く
    };

    // 【変更ポイント】配置と大きさ
    //   丸ボタンの位置・大きさ・絵は、Assets/_Project/UI/Resources/BattleMenuSettings で変える（Inspector で動かせる）
    static BattleMenuSettings settings;
    static BattleMenuSettings Settings => settings != null ? settings : settings = Resources.Load<BattleMenuSettings>("BattleMenuSettings");
    static Vector2 Center => Settings != null ? Settings.center : new Vector2(48, 48);   // 丸ボタンの中心の位置
    static float MainSize => Settings != null ? Settings.size : 64f;                     // 丸ボタンの直径
    const float ItemSize = 72f;     // 項目の丸の直径
    const float Radius = 110f;      // 丸ボタンの中心から、項目の中心までの距離
    const float StartAngle = 0f;    // 1つ目の項目の向き（0 = 右、90 = 下、180 = 左、270 = 上）
    const float StepAngle = 50f;    // 項目と項目の間の角度（＋で時計回りに並ぶ）
    const float OpenSec = 0.15f;    // 広がる速さ（秒）
    const float ApartRadius = 205f; // 離して置く項目（タイトルへ）の、丸ボタンの中心からの距離。向きは扇のまん中
    const float ApartSize = 60f;    // 離して置く項目の丸の直径（ほかより少し小さい）

    // 【変更ポイント】色と文字
    static readonly Color MainColor = new Color(0.15f, 0.15f, 0.2f, 0.9f); // 丸ボタンの色
    static readonly Color TextColor = Color.white;                         // 項目の文字の色
    const string MainLabel = "≡";   // 丸ボタンの文字（閉じている時）
    const string CloseLabel = "×";  // 丸ボタンの文字（開いている時）
    const int FontSize = 18;        // 項目の文字の大きさ

    // 【変更ポイント】ログのパネル
    static readonly Rect Panel = new Rect(10, 90, 270, 235); // 位置と大きさ（下の一覧 y 330〜 に重ならないように）
    const int PerPage = 4;                                    // 1ページの人数

    // 【変更ポイント】ログの見た目（担当：けんじ）。広場の明るい背景でも読めるよう、透けないカードにする
    static readonly Color LogInk = new Color(0.2f, 0.2f, 0.2f);       // 縁取り・文字
    static readonly Color LogPaper = new Color(1f, 0.97f, 0.9f);      // 枠の中
    static readonly Color LogHeader = new Color(1f, 0.47f, 0.2f);     // 見出しの帯
    static readonly Color LogRow = Color.white;                       // 行
    static readonly Color LogRowHover = new Color(0.93f, 0.9f, 0.86f); // 押している間の行（少し暗くして、沈んだように見せる）
    static readonly Color LogSub = new Color(0.45f, 0.45f, 0.45f);    // 回数と日付
    const float LogRadius = 12f;   // 角の丸さ
    const float LogBorder = 3f;    // 縁取りの太さ
    const int LogFontSize = 16;    // 名前の文字の大きさ（見出し・回数は少し小さい）
    // ===================================================================

    readonly struct Item
    {
        public readonly string label;
        public readonly Color color;
        public readonly Action run;
        public readonly string icon;
        public readonly bool apart;   // ほかの項目から離して置く
        public Item(string label, Color color, Action run, string icon = null, bool apart = false) { this.label = label; this.color = color; this.run = run; this.icon = icon; this.apart = apart; }
    }

    [Serializable] class Passing_ { public string user_id, name, last_date; public int count; }
    [Serializable] class Passings { public Passing_[] passings; }

    const string SceneName = "Forest";
    bool menuOpen;
    float openness;          // 0（閉）〜 1（開）。広がるアニメーション用
    Passing_[] list;         // ログを開いている間だけ。null なら閉じている
    string notice = "";
    int page;
    bool busy, blocking;
    PlayerController player; // 担当：イハ。メニューを開いている間は移動を止める

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Watch()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == SceneName) new GameObject(nameof(BattleMenu)).AddComponent<BattleMenu>();
    }

    void Start() => player = FindFirstObjectByType<PlayerController>();

    void OnDestroy()
    {
        if (player != null) player.enabled = true;
    }

    void Update()
    {
        if (TitleScreen.Showing) return;   // オープニングの間は出さない（キャラの操作もオープニングが止めている）
        openness =Mathf.MoveTowards(openness, menuOpen ? 1f : 0f, Time.unscaledDeltaTime / OpenSec);

        // メニューかログを開いている間・丸ボタンを押している間は、移動させない（変わった時だけ切り替える）
        var pointer = Pointer.current;
        bool onMain = pointer != null && pointer.press.isPressed
            && Vector2.Distance(Local(pointer.position.ReadValue()), Center) <= MainSize / 2
            && (player == null || !player.StickActive);
        bool block = menuOpen || list != null || onMain || CheerRecorder.Showing;
        if (block != blocking && player != null) player.enabled = !block;
        blocking = block;
    }

    static float Scale => Screen.safeArea.height / 400f;
    static Vector2 Local(Vector2 at) => new Vector2((at.x - Screen.safeArea.x) / Scale, (Screen.safeArea.yMax - at.y) / Scale);
    static Rect Circle(Vector2 center, float size) => new Rect(center.x - size / 2, center.y - size / 2, size, size);

    // i 番目の項目の中心（離して置く項目は、扇のまん中の向きの外がわ）
    Vector2 ItemCenter(Item[] items, int i)
    {
        int fan = 0, index = 0;
        for (int k = 0; k < items.Length; k++) if (!items[k].apart) { if (k < i) index++; fan++; }
        if (items[i].apart)
        {
            float middle = (StartAngle + (fan - 1) * StepAngle / 2f) * Mathf.Deg2Rad;
            return Center + new Vector2(Mathf.Cos(middle), Mathf.Sin(middle)) * ApartRadius * openness;
        }
        float rad = (StartAngle + index * StepAngle) * Mathf.Deg2Rad;
        float radius = Mathf.Max(Radius, MainSize / 2 + ItemSize / 2 + 8);   // ボタンを大きくしても、項目が重ならない
        return Center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius * openness;
    }

    void OnGUI()
    {
        if (TitleScreen.Showing || CheerRecorder.Showing || NessieBattle.Talking) return;   // 応援を録っている間・ネッシーがしゃべっている間は、メニューを出さない
        var safe = Screen.safeArea;
        GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax, 0), Quaternion.identity, new Vector3(Scale, Scale, 1));
        var label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = FontSize, fontStyle = FontStyle.Bold };
        label.normal.textColor = label.hover.textColor = label.active.textColor = TextColor;

        if (list != null) DrawLog();

        // 項目（開いている時だけ）
        if (openness > 0f)
        {
            var items = Items();
            for (int i = 0; i < items.Length; i++)
            {
                float size = items[i].apart ? ApartSize : ItemSize;
                var rect = Circle(ItemCenter(items, i), size * openness);
                var picture = Icon(items[i].icon);
                if (picture != null)
                {
                    // 押している間は沈む（PressButton と同じ動き）
                    var shown = PressButton.Held(rect) ? Circle(ItemCenter(items, i) + new Vector2(0, 2), size * openness * 0.92f) : rect;
                    GUI.DrawTexture(shown, picture, ScaleMode.ScaleToFit);
                    if (openness >= 1f) Outlined(new Rect(rect.x - 20, rect.yMax - 4, rect.width + 40, 22), items[i].label);
                }
                else
                {
                    DrawCircle(rect, items[i].color);
                    GUI.Label(rect, items[i].label, label);
                }
                if (menuOpen && !busy && PressButton.Tapped(rect))   // GUI.Button はシミュレーターで押せないため
                {
                    menuOpen = false;
                    items[i].run();
                }
            }
        }

        // 丸ボタン（絵があれば絵。押している間は少し小さく、開いている間は少し暗く）
        var main = Circle(Center, MainSize);
        var icon = Settings != null ? Settings.icon : null;
        if (icon != null)
        {
            var p = Pointer.current;
            bool pressed = p != null && p.press.isPressed && main.Contains(Local(p.position.ReadValue()));
            var shown = Circle(Center, MainSize * (pressed ? 0.93f : 1f));
            var tint = menuOpen || list != null ? new Color(0.8f, 0.8f, 0.8f, 1f) : Color.white;
            GUI.DrawTexture(shown, icon, ScaleMode.ScaleToFit, true, 0, tint, 0, 0);
        }
        else
        {
            DrawCircle(main, MainColor);
            GUI.Label(main, menuOpen || list != null ? CloseLabel : MainLabel, new GUIStyle(label) { fontSize = 30 });
        }
        if (!busy && PressButton.Tapped(main))
        {
            if (list != null) list = null;   // ログを開いていたら閉じる
            else menuOpen = !menuOpen;
        }

        if (notice != "") GUI.Label(new Rect(Center.x + MainSize, Center.y - 15, 300, 30), notice);

        // 開いている間は、何も無い所を押すと閉じる（最後に置くので、上のボタンが先に押される）
        if ((menuOpen || list != null) && !busy && PressButton.Tapped(new Rect(-1000, -100, 20000, 600)))
        {
            menuOpen = false;
            list = null;
        }
    }

    // 項目の絵（一度読んだら覚えておく。無ければ null）
    static readonly System.Collections.Generic.Dictionary<string, Texture2D> icons = new System.Collections.Generic.Dictionary<string, Texture2D>();
    static Texture2D Icon(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (!icons.TryGetValue(name, out var texture)) icons[name] = texture = Resources.Load<Texture2D>("BattleMenuIcons/" + name);
        return texture;
    }

    // 黒いふち付きの白い文字（明るい地面の上でも読める）
    static void Outlined(Rect rect, string text)
    {
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 14, fontStyle = FontStyle.Bold };
        style.normal.textColor = style.hover.textColor = style.active.textColor = new Color(0.15f, 0.1f, 0.05f);
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0) GUI.Label(new Rect(rect.x + dx * 1.5f, rect.y + dy * 1.5f, rect.width, rect.height), text, style);
        style.normal.textColor = style.hover.textColor = style.active.textColor = Color.white;
        GUI.Label(rect, text, style);
    }

    static void DrawCircle(Rect rect, Color color) =>
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, rect.width / 2);

    // ログ（担当：けんじ）：透けないカードに、見出し（人数とのべ回数）と、各行（名前・回数・最後にすれちがった日）
    void DrawLog()
    {
        int total = 0;
        foreach (var p in list) total += p.count;

        // カードと見出しの帯
        Framed(Panel, LogPaper, LogRadius);
        var header = new Rect(Panel.x + LogBorder, Panel.y + LogBorder, Panel.width - LogBorder * 2, 30);
        var top = LogRadius - LogBorder;
        GUI.DrawTexture(header, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, LogHeader, Vector4.zero, new Vector4(top, top, 0, 0));
        var title = Style(LogFontSize - 2, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        GUI.Label(header, list.Length == 0 ? "すれちがった人" : $"{list.Length}人・のべ{total}回（選ぶと再戦）", title);

        if (list.Length == 0)
        {
            var empty = Style(LogFontSize, LogInk, TextAnchor.MiddleCenter, FontStyle.Normal);
            empty.wordWrap = true;
            GUI.Label(new Rect(Panel.x + 10, Panel.y + 40, Panel.width - 20, 80), "まだ誰ともすれちがっていません", empty);
            return;
        }

        // 各行：名前は左、回数と日付は右
        var name = Style(LogFontSize, LogInk, TextAnchor.MiddleLeft, FontStyle.Bold);
        name.clipping = TextClipping.Clip;
        var sub = Style(LogFontSize - 2, LogSub, TextAnchor.MiddleRight, FontStyle.Normal);
        int pages = (list.Length + PerPage - 1) / PerPage;
        for (int i = 0; i < PerPage && page * PerPage + i < list.Length; i++)
        {
            int index = page * PerPage + i;
            var row = new Rect(Panel.x + 10, Panel.y + 40 + i * 40, Panel.width - 20, 36);
            var shown = Pressed(row);   // 押している間は沈む（イハ：前は指を乗せた行が光っていた。スマホでは離した後も光ったままになるため）
            GUI.Label(new Rect(shown.x + 10, shown.y, shown.width - 110, shown.height), list[index].name, name);
            GUI.Label(new Rect(shown.xMax - 100, shown.y, 90, shown.height), $"{list[index].count}回  {MonthDay(list[index].last_date)}", sub);
            if (PressButton.Tapped(row) && !busy)
                StartCoroutine(Fight(index));
        }

        // ページ送り
        var bottom = Panel.yMax - 36;
        if (page > 0 && PageButton(new Rect(Panel.x + 10, bottom, 60, 28), "◀")) page--;
        if (page < pages - 1 && PageButton(new Rect(Panel.xMax - 70, bottom, 60, 28), "▶")) page++;
        GUI.Label(new Rect(Panel.x + 80, bottom, Panel.width - 160, 28), $"{page + 1} / {pages}",
            Style(LogFontSize - 2, LogInk, TextAnchor.MiddleCenter, FontStyle.Bold));
    }

    bool PageButton(Rect rect, string text)
    {
        var shown = Pressed(rect);
        GUI.Label(shown, text, Style(LogFontSize, LogInk, TextAnchor.MiddleCenter, FontStyle.Bold));
        return PressButton.Tapped(rect);
    }

    // 押しこむ型の行・ボタン：下に影の台を置き、押している間だけ台の上に沈む（イハ）。描いた場所を返す
    static Rect Pressed(Rect rect)
    {
        const float Depth = 3f;
        bool held = PressButton.Held(rect);
        GUI.DrawTexture(new Rect(rect.x, rect.y + Depth, rect.width, rect.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0f, 0f, 0f, 0.3f), 0, 8);
        var shown = held ? new Rect(rect.x, rect.y + Depth, rect.width, rect.height) : rect;
        Framed(shown, held ? LogRowHover : LogRow, 8);
        return shown;
    }

    // 縁取り付きの角丸の四角
    static void Framed(Rect rect, Color fill, float radius)
    {
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, LogInk, 0, radius);
        var inner = new Rect(rect.x + LogBorder, rect.y + LogBorder, rect.width - LogBorder * 2, rect.height - LogBorder * 2);
        GUI.DrawTexture(inner, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, fill, 0, Mathf.Max(0, radius - LogBorder));
    }

    static GUIStyle Style(int size, Color color, TextAnchor anchor, FontStyle font)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, fontStyle = font };
        style.normal.textColor = style.hover.textColor = style.active.textColor = color;
        return style;
    }

    // "2026-12-11" → "12/11"（読めなければ空）
    static string MonthDay(string date) => DateTime.TryParse(date, out var d) ? $"{d.Month}/{d.Day}" : "";

    // ---- 項目で使う動き ----

    // その名前のシーンへ移る（Build Settings に入っていなければ何もしない）
    void Go(string scene)
    {
        if (Application.CanStreamedLevelBeLoaded(scene)) SceneFade.Load(scene);
        else notice = $"{scene} の画面がありません";
    }

    void OpenLog() => StartCoroutine(Load());

    IEnumerator Load()
    {
        notice = "読み込み中…";
        page = 0;
        var me = UserSession.UserId;
        if (me == "" || UserSession.ServerUrl == "") { notice = "まだ登録していません"; yield break; }
        using var request = UnityWebRequest.Get($"{UserSession.ServerUrl}/passings/{me}");
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 10;
        yield return request.SendWebRequest();
        if (request.result != UnityWebRequest.Result.Success)
        {
            notice = "一覧を取れませんでした";
            Debug.LogWarning($"[BattleMenu] {request.error}");
            yield break;
        }
        notice = "";
        list = JsonUtility.FromJson<Passings>(request.downloadHandler.text).passings ?? new Passing_[0];
    }

    // 選んだ人と、一覧でそれより下の人に再戦を申し込んでから、演出の順番待ちに入れる（「次へ」で次の人へ）
    IEnumerator Fight(int index)
    {
        busy = true;
        notice = "準備中…";
        var ids = Array.ConvertAll(list[index..], p => p.user_id);
        foreach (var id in ids)
        {
            // shortcut: 1人ずつ順に送るので、人数が多いと待つ。遅ければ最初の1人だけ先に送り、残りは演出中に送る
            using var request = new UnityWebRequest($"{UserSession.ServerUrl}/battles/{UserSession.UserId}/{id}", "POST");
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("ngrok-skip-browser-warning", "true");
            request.timeout = 30;
            yield return request.SendWebRequest();
            // 失敗しても止めない（演出の側で前の結果を取りに行き、取れなければそう表示する）
            if (request.result != UnityWebRequest.Result.Success) Debug.LogWarning($"[BattleMenu] 再戦に失敗：{id} {request.error}");
        }
        busy = false;
        notice = "";
        list = null;
        BattleDirector.Open(ids);
    }
}

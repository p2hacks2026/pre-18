using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// 担当：イハ。広場の丸いメニュー。押すと項目が扇形に広がる。ログのカードの見た目はけんじ。
// ログで人を選ぶと、その人から下の人まで順に再戦する（POST /battles）。座標は画面の高さを 400 にした値。
// shortcut: OnGUI の仮の見た目で、PassingList.unity の代わりに広場のパネルにした。別画面にするならエディタでシーンを作って移す
[DefaultExecutionOrder(-100)]   // PlayerController より先に、メニューを押したか見る
public class BattleMenu : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】メニューの項目。上から順に扇に並ぶ。
    //   new Item(文字, 丸の色, 押した時の処理, 絵の名前)。絵は Resources/BattleMenuIcons
    // ===================================================================
    Item[] Items() => new[]
    {
        new Item("ログ",     new Color(0.20f, 0.55f, 1.00f), OpenLog, "log"),
        new Item("叫び直す", new Color(1.00f, 0.45f, 0.20f), () => { RecordingScreen.CanGoBack = true; Go("Recording"); }, "reshout"),
        new Item("応援を録る", new Color(0.98f, 0.62f, 0.15f), CheerRecorder.Open, "cheer"),
        new Item("タイトルへ", new Color(0.55f, 0.5f, 0.45f), TitleScreen.Open, "title", apart: true),   // 扇から離して外がわに置く
    };

    // 丸ボタンの位置・大きさ・絵は Resources/BattleMenuSettings で変える
    static BattleMenuSettings settings;
    static BattleMenuSettings Settings => settings != null ? settings : settings = Resources.Load<BattleMenuSettings>("BattleMenuSettings");
    static Vector2 Center => Settings != null ? Settings.center : new Vector2(48, 48);
    static float MainSize => Settings != null ? Settings.size : 64f;
    const float ItemSize = 72f;
    const float Radius = 110f;       // 丸ボタンから項目までの距離
    const float StartAngle = 0f;     // 0 = 右、90 = 下
    const float StepAngle = 50f;
    const float OpenSec = 0.15f;
    const float ApartRadius = 205f;  // 離して置く項目（タイトルへ）
    const float ApartSize = 60f;

    static readonly Color MainColor = new Color(0.15f, 0.15f, 0.2f, 0.9f);
    static readonly Color TextColor = Color.white;
    const string MainLabel = "≡";
    const string CloseLabel = "×";
    const int FontSize = 18;

    // ログ
    static readonly Rect Panel = new Rect(10, 90, 270, 235);   // 下の一覧（y 330〜）に重ならない位置
    const int PerPage = 4;

    // ログの見た目（けんじ）。明るい背景でも読めるように透けないカード
    static readonly Color LogInk = new Color(0.2f, 0.2f, 0.2f);
    static readonly Color LogPaper = new Color(1f, 0.97f, 0.9f);
    static readonly Color LogHeader = new Color(1f, 0.47f, 0.2f);
    static readonly Color LogRow = Color.white;
    static readonly Color LogRowHover = new Color(0.93f, 0.9f, 0.86f);
    static readonly Color LogSub = new Color(0.45f, 0.45f, 0.45f);
    const float LogRadius = 12f;
    const float LogBorder = 3f;
    const int LogFontSize = 16;
    // ===================================================================

    readonly struct Item
    {
        public readonly string label;
        public readonly Color color;
        public readonly Action run;
        public readonly string icon;
        public readonly bool apart;

        public Item(string label, Color color, Action run, string icon = null, bool apart = false)
        {
            this.label = label;
            this.color = color;
            this.run = run;
            this.icon = icon;
            this.apart = apart;
        }
    }

    [Serializable] class Passing_ { public string user_id, name, last_date; public int count; }
    [Serializable] class Passings { public Passing_[] passings; }

    const string SceneName = "Forest";
    bool menuOpen;
    float openness;    // 0 閉じている 〜 1 開いている
    Passing_[] list;   // ログを開いていない時は null
    string notice = "";
    int page;
    bool busy, blocking;
    PlayerController player;   // メニューを開いている間は歩かせない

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
        if (TitleScreen.Showing) return;
        openness = Mathf.MoveTowards(openness, menuOpen ? 1f : 0f, Time.unscaledDeltaTime / OpenSec);

        // メニューやログを開いている間と、丸ボタンを押している間は歩かせない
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

    // i 番目の項目の位置。apart の項目は扇のまん中の向きの外がわ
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
        float radius = Mathf.Max(Radius, MainSize / 2 + ItemSize / 2 + 8);   // 丸ボタンを大きくしても重ならないように
        return Center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius * openness;
    }

    void OnGUI()
    {
        if (TitleScreen.Showing || CheerRecorder.Showing || NessieBattle.Talking) return;
        var safe = Screen.safeArea;
        GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax, 0), Quaternion.identity, new Vector3(Scale, Scale, 1));
        var label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = FontSize, fontStyle = FontStyle.Bold };
        label.normal.textColor = label.hover.textColor = label.active.textColor = TextColor;

        if (list != null) DrawLog();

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
                    var shown = PressButton.Held(rect) ? Circle(ItemCenter(items, i) + new Vector2(0, 2), size * openness * 0.92f) : rect;
                    GUI.DrawTexture(shown, picture, ScaleMode.ScaleToFit);
                    if (openness >= 1f) Outlined(new Rect(rect.x - 20, rect.yMax - 4, rect.width + 40, 22), items[i].label);
                }
                else
                {
                    DrawCircle(rect, items[i].color);
                    GUI.Label(rect, items[i].label, label);
                }
                if (menuOpen && !busy && PressButton.Tapped(rect))
                {
                    menuOpen = false;
                    items[i].run();
                }
            }
        }

        // 丸ボタン。押している間は少し小さく、開いている間は少し暗く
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
            if (list != null) list = null;
            else menuOpen = !menuOpen;
        }

        if (notice != "") GUI.Label(new Rect(Center.x + MainSize, Center.y - 15, 300, 30), notice);

        // 何もない所を押したら閉じる。最後に聞くので、ほかのボタンが先に反応する
        if ((menuOpen || list != null) && !busy && PressButton.Tapped(new Rect(-1000, -100, 20000, 600)))
        {
            menuOpen = false;
            list = null;
        }
    }

    static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

    static Texture2D Icon(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (!icons.TryGetValue(name, out var texture)) icons[name] = texture = Resources.Load<Texture2D>("BattleMenuIcons/" + name);
        return texture;
    }

    // ふち付きの白い文字（明るい地面の上でも読めるように）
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

    // ログ（けんじ）：見出しに人数とのべ回数、行に名前・回数・最後に会った日
    void DrawLog()
    {
        int total = 0;
        foreach (var p in list) total += p.count;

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

        var name = Style(LogFontSize, LogInk, TextAnchor.MiddleLeft, FontStyle.Bold);
        name.clipping = TextClipping.Clip;
        var sub = Style(LogFontSize - 2, LogSub, TextAnchor.MiddleRight, FontStyle.Normal);
        int pages = (list.Length + PerPage - 1) / PerPage;
        for (int i = 0; i < PerPage && page * PerPage + i < list.Length; i++)
        {
            int index = page * PerPage + i;
            var row = new Rect(Panel.x + 10, Panel.y + 40 + i * 40, Panel.width - 20, 36);
            var shown = Pressed(row);   // ホバーで光らせるとスマホで光ったままになるので、押すと沈む形にした
            GUI.Label(new Rect(shown.x + 10, shown.y, shown.width - 110, shown.height), list[index].name, name);
            GUI.Label(new Rect(shown.xMax - 100, shown.y, 90, shown.height), $"{list[index].count}回  {MonthDay(list[index].last_date)}", sub);
            if (PressButton.Tapped(row) && !busy)
                StartCoroutine(Fight(index));
        }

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

    // 押している間だけ影の台の上に沈む行。描いた場所を返す
    static Rect Pressed(Rect rect)
    {
        const float Depth = 3f;
        bool held = PressButton.Held(rect);
        GUI.DrawTexture(new Rect(rect.x, rect.y + Depth, rect.width, rect.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0f, 0f, 0f, 0.3f), 0, 8);
        var shown = held ? new Rect(rect.x, rect.y + Depth, rect.width, rect.height) : rect;
        Framed(shown, held ? LogRowHover : LogRow, 8);
        return shown;
    }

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

    // "2026-12-11" → "12/11"
    static string MonthDay(string date) => DateTime.TryParse(date, out var d) ? $"{d.Month}/{d.Day}" : "";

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

    // 選んだ人から下の人まで再戦を申しこんで、まとめてバトルの順番待ちに入れる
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
            // 失敗しても続ける（バトルの側で前の結果を取りに行く）
            if (request.result != UnityWebRequest.Result.Success) Debug.LogWarning($"[BattleMenu] 再戦に失敗：{id} {request.error}");
        }
        busy = false;
        notice = "";
        list = null;
        BattleDirector.Open(ids);
    }
}

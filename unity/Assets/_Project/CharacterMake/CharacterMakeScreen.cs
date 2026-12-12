using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using static CharacterMakeLook;

// 担当：イハ（仮実装：らいと）。起動時の画面：色・目・眉・口を選び、名前と性別を入れて登録する。
// 登録済みなら、そのまま次の画面（叫びが未登録なら録画、登録済みなら広場）へ進む。
// 見た目：左にクリーム色の板（色・目・眉・口・決定）、上に名前と性別、右に選ぶ物の板、まん中に今のキャラ。背景は広場の絵。
// 板はこげ茶のふち線と内がわの点線。選んでいる物は赤いわく。アイコンは線の絵（白）に色をかけて使う。
// 流れ：はじめに名前の板（名前・性別）→ そこの「決定」でキャラメイクへ → 左下の「決定」で登録する。
// 絵は Resources/CharacterMakeUI（背景 bg_plaza とアイコン）、字は Resources/Fonts/MochiyPopOne。
public class CharacterMakeScreen : MonoBehaviour
{
    static readonly string[] Genders = { "male", "female", "other" };
    static readonly string[] GenderLabels = { "男", "女", "その他" };
    static readonly string[] Colors =
    {
        "#2E8FE6", "#F04A3F", "#8CD43A",
        "#FFDA2E", "#A050E0", "#FF6FAE",
        "#FF8C1F", "#2ED3DC", "#3A3A3A",
        "#E5CB98", "#E6A6E0", "#FFAE94",
    };
    static readonly string[] TabLabels = { "色", "目", "眉", "口", "髪" };

    // 見本の絵（1920×1080）の 0.7 倍＝高さ 756 の大きさで並べて、画面の高さに合わせてのばす
    const float BaseHeight = 756f;
    const float SideWidth = 301f, PanelWidth = 415f, PanelMargin = 22f;

    [Serializable] class NewUser { public string name; public string gender; public Face avatar; public string color; }
    [Serializable] class Created { public string user_id; }

    string userName = "", serverUrl = "", message = "";
    int gender = -1, color, tab;  // gender: -1 = まだ選んでいない。tab: 0=色 1=目 2=眉 3=口 4=髪（まっちゃん）
    bool busy = true, naming, editUrl;
    bool askUrl;                 // 接続先が決まっていない時だけ、名前の板の下に入力欄を出す（ふだんは出さない）

    readonly Face face = new Face();
    ShoutCharacter preview;      // まん中のキャラ（色と顔をすぐ見せる）
    float topY, hipY;            // キャラの頭のてっぺん・腰の高さ（カメラを合わせる）
    Vector2Int framedFor;

    Font font;
    Texture2D background, iconPencil, iconClose, iconChevron;
    Texture2D[] tabIcons, genderIcons;
    Texture2D[] hairPictures; // 髪のタイルの絵（まっちゃん：Hair.Pictures）
    float s;                     // 見本の 1px が、画面で何 px か
    Rect safe;
    readonly Dictionary<string, GUIStyle> styles = new Dictionary<string, GUIStyle>();

    TouchScreenKeyboard keyboard; // スマホでは、キーボードを自分で開いて読む（TextField だと削除キーが効かない）

    IEnumerator Start()
    {
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        serverUrl = UserSession.ServerUrl;
        askUrl = serverUrl == "";
        LoadArt();
        ShowBackground();
        ShowCharacter();
        hairPictures = Hair.Pictures();
        OpenNaming(true);                                  // はじめに名前の板を出す
        var id = UserSession.UserId;
        if (id != "" && serverUrl != "")
        {
            message = "読み込み中…";
            using var user = Get($"/users/{id}");
            yield return user.SendWebRequest();
            // サーバー（FastAPI）が「user not found」と返した時だけ、いない（DB を作り直した等）として登録し直す。
            // ngrok やサーバーが止まっている時も 404 が返るが、それは通信できないだけなので ID は消さずに先へ進む
            if (!UserMissing(user)) { yield return Proceed(id); yield break; }
            UserSession.ClearUserId();
            message = "";
        }
        busy = false;
    }

    // FastAPI の GET /users/{id} が「ユーザーがいない」と返したか（本文が {"detail":"user not found"}）
    public static bool UserMissing(UnityWebRequest request) => ServerSaidNotFound(request, "user not found");

    // FastAPI の GET /media/{id} が「まだ録画していない」と返したか（本文が {"detail":"not found"}）
    public static bool MediaMissing(UnityWebRequest request) => ServerSaidNotFound(request, "not found");

    // 404 の本文が FastAPI の {"detail":"…"} の形で、その文のときだけ true。
    // ngrok やサーバーが止まっている時の 404 は本文がちがうので false（通信できないだけと考える）
    static bool ServerSaidNotFound(UnityWebRequest request, string detail) =>
        request.responseCode == 404 && request.downloadHandler != null
        && (request.downloadHandler.text ?? "").Contains($"\"detail\":\"{detail}\"");

    // 叫びが未登録なら録画、登録済み（または通信できない）なら広場
    IEnumerator Proceed(string id)
    {
        using var media = Get($"/media/{id}");
        yield return media.SendWebRequest();
        SceneFade.Load(MediaMissing(media) ? "Recording" : "Forest");
    }

    UnityWebRequest Get(string path)
    {
        var request = UnityWebRequest.Get(UserSession.ServerUrl + path);
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 10;
        return request;
    }

    public IEnumerator Register(string name, string genderValue, string colorValue)
    {
        busy = true;
        message = "登録中…";
        var body = JsonUtility.ToJson(new NewUser { name = name.Trim(), gender = genderValue, color = colorValue, avatar = face });
        using var request = UnityWebRequest.Post(UserSession.ServerUrl + "/users", body, "application/json");
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 15;
        yield return request.SendWebRequest();
        if (request.result != UnityWebRequest.Result.Success)
        {
            message = $"登録に失敗：{request.error}";
            busy = false;
            yield break;
        }
        UserSession.SaveUserId(JsonUtility.FromJson<Created>(request.downloadHandler.text).user_id);
        SceneFade.Load("Recording");
    }

    // ===================================================================
    //  背景・キャラ・カメラ
    // ===================================================================

    void LoadArt()
    {
        font = Resources.Load<Font>("Fonts/MochiyPopOne-Regular");
        Texture2D Art(string name) => Resources.Load<Texture2D>("CharacterMakeUI/" + name);
        background = Art("bg_plaza");
        iconPencil = Art("icon_pencil");
        iconClose = Art("icon_close");
        iconChevron = Art("icon_chevron");
        tabIcons = new[] { Art("icon_drop"), Art("icon_eye"), Art("icon_brow"), Art("icon_lips"), Art("icon_hair") };
        genderIcons = new[] { Art("icon_male"), Art("icon_female"), null };
    }

    // 広場の絵を、キャラより奥に画面いっぱいに置く（はみ出す分は切る）
    void ShowBackground()
    {
        var cam = Camera.main;
        if (cam == null || background == null) return;
        var canvas = new GameObject("Background", typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 40f;
        cam.farClipPlane = Mathf.Max(cam.farClipPlane, 60f);
        var image = new GameObject("Plaza", typeof(RectTransform), typeof(UnityEngine.UI.RawImage), typeof(UnityEngine.UI.AspectRatioFitter));
        image.transform.SetParent(canvas.transform, false);
        var raw = image.GetComponent<UnityEngine.UI.RawImage>();
        raw.texture = background;
        raw.raycastTarget = false;
        var fit = image.GetComponent<UnityEngine.UI.AspectRatioFitter>();
        fit.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = (float)background.width / background.height;
    }

    void ShowCharacter()
    {
        var model = Resources.Load<GameObject>("PlazaCharacter");
        if (model == null) { message = "キャラのモデルがありません"; return; }
        // キャラの正面（カメラの側）から照らす。シーンの太陽は後ろからで、顔や体が黒っぽく見えるため（まっちゃん。録画画面と同じ）
        var sun = FindFirstObjectByType<Light>();
        if (sun != null) sun.transform.rotation = Quaternion.Euler(35f, 200f, 0f);
        preview = Instantiate(model, Vector3.zero, Quaternion.identity).AddComponent<ShoutCharacter>(); // +Z を向いて立つ
        Paint();
        preview.SetFace(face);
        var bounds = new Bounds(preview.transform.position, Vector3.zero);
        foreach (var r in preview.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
        topY = bounds.max.y;
        var hips = preview.GetComponent<Animator>() != null ? preview.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips) : null;
        hipY = hips != null ? hips.position.y : bounds.min.y + bounds.size.y * 0.45f;
    }

    void Paint()
    {
        if (preview == null) return;
        ColorUtility.TryParseHtmlString(Colors[color], out var c);
        preview.Tint(c);
    }

    void Update()
    {
        var size = new Vector2Int(Screen.width, Screen.height);
        if (size != framedFor) { framedFor = size; FrameCamera(); }
    }

    // 頭のてっぺんを画面の上から 27% に、腰を画面の下のはしに。左右は、左の板と右の板のあいだのまん中
    void FrameCamera()
    {
        var cam = Camera.main;
        if (cam == null || preview == null || topY <= hipY) return;
        const float fov = 30f, topAt = 0.27f;
        float view = (topY - hipY) / (1f - topAt);
        float distance = view * 0.5f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        float centerY = topY - (0.5f - topAt) * view;
        float aspect = (float)Screen.width / Screen.height;
        var area = Screen.safeArea;
        float unit = area.height / BaseHeight;
        float midX = (area.x + CenterX(area.width / unit) * unit) / Screen.width;   // 0〜1
        float shift = (0.5f - midX) * view * aspect;
        cam.fieldOfView = fov;
        // カメラは +Z から -Z を見る。カメラの右は世界の -X なので、キャラを左に見せるにはカメラを -X へ
        cam.transform.SetPositionAndRotation(new Vector3(-shift, centerY, distance), Quaternion.Euler(0f, 180f, 0f));
    }

    // 左の板と右の板のあいだのまん中（見本の座標）
    static float CenterX(float width) => (SideWidth + (width - PanelMargin - PanelWidth)) / 2f;

    // ===================================================================
    //  画面（OnGUI）
    // ===================================================================

    void OnGUI()
    {
        safe = Screen.safeArea;
        s = safe.height / BaseHeight;
        float width = safe.width / s;
        GUI.skin.settings.cursorColor = Ink;
        GUI.enabled = !busy;

        if (naming) NameDialog(width);
        else
        {
            SidePanel();
            TopBar(width);
            ChoicePanel(width);
        }
        GUI.enabled = true;
        if (message != "") Toast(width);
    }

    // 見本の座標 → 画面の座標
    Rect R(float x, float y, float w, float h) =>
        new Rect(safe.x + x * s, Screen.height - safe.yMax + y * s, w * s, h * s);

    GUIStyle Style(float size, TextAnchor anchor)
    {
        int px = Mathf.Max(1, Mathf.RoundToInt(size * s));
        var key = $"{px}_{anchor}";
        if (!styles.TryGetValue(key, out var style)) styles[key] = style = Label(font, px, anchor);
        return style;
    }

    static bool Hit(Rect r) => PressButton.Tapped(r);   // GUI.Button はシミュレーター（Input System だけの設定）で押せないため

    // ボタン・タイル：うすいクリーム色にこげ茶のふち。選んでいる物は赤いふち
    void Card(Rect r, bool on, float radius = 16f, float drop = 4f)
    {
        ShadowBox(r, Paper, on ? Accent : Ink, (on ? 4f : 3f) * s, radius * s, drop * s);
    }

    // 大きな板：クリーム色・太いこげ茶のふち・内がわに点線
    void Board(Rect r, float radius)
    {
        ShadowBox(r, Cream, Ink, 5 * s, radius * s, 6 * s);
        float inset = 12 * s;
        DashedBox(new Rect(r.x + inset, r.y + inset, r.width - inset * 2, r.height - inset * 2), radius * s - inset, 7 * s, 6 * s, 2.2f * s, Dash);
    }

    // 赤い決定ボタン（押せない時はうすい茶色）
    bool DecideButton(Rect r, bool ready)
    {
        ShadowBox(r, ready ? Accent : Off, ready ? Ink : OffText, (ready ? 4f : 3f) * s, 18 * s, ready ? 5 * s : 0f);
        Text(r, "決定", Style(28, TextAnchor.MiddleCenter), ready ? AccentText : OffText);
        return Hit(r) && ready;
    }

    // ---------- 左：タイトル・色／目／眉／口・決定 ----------
    void SidePanel()
    {
        if (Event.current.type == EventType.Repaint)
        {
            float right = safe.x + SideWidth * s;
            Box(new Rect(-20 * s, -20 * s, right + 20 * s, Screen.height + 40 * s), SideColor, Color.clear, 0, 1);
            Box(new Rect(right - 4 * s, 0, 4 * s, Screen.height), Ink, Color.clear, 0, 1);                  // 右のふちの線
            DashedBox(new Rect(right - 12 * s, -40 * s, 0.01f, Screen.height + 80 * s), 0, 7 * s, 6 * s, 2.2f * s, Dash); // 内がわの点線
        }

        Text(R(34, 40, 262, 46), "キャラメイク", Style(32, TextAnchor.MiddleLeft), Ink);
        Text(R(34, 84, 262, 24), "CHARACTER CREATION", Style(17, TextAnchor.MiddleLeft), Sub);

        for (int i = 0; i < TabLabels.Length; i++)
        {
            var r = R(22, 162 + i * 96, 248, 74); // 髪の分、少しつめた（元は 109 ずつ・高さ 78）
            Card(r, i == tab, 16f, 4f);
            Icon(new Rect(r.x + 30 * s, r.y + 24 * s, 30 * s, 30 * s), tabIcons[i], Ink);
            Text(new Rect(r.x + 74 * s, r.y, 150 * s, r.height), TabLabels[i], Style(24, TextAnchor.MiddleLeft), Ink);
            if (Hit(r)) tab = i;
        }

        // 決定：登録する（名前・性別・接続先が足りなければ、名前の板を開く）
        if (DecideButton(R(22, 650, 248, 66), !busy))
        {
            if (Missing() != "")
            {
                if (serverUrl.Trim() == "") { askUrl = true; editUrl = true; message = "接続先（サーバーの URL）を入れてね"; }
                OpenNaming(true);
            }
            else
            {
                UserSession.SaveServerUrl(serverUrl);
                StartCoroutine(Register(userName, Genders[gender], Colors[color]));
            }
        }
    }

    // 名前の板で足りない物（無ければ ""）
    string MissingName() => userName.Trim() == "" ? "名前を入れてね" : gender < 0 ? "性別を選んでね" : "";

    // 登録に足りない物（無ければ ""）。接続先は登録の時だけ要る
    string Missing() => MissingName() != "" ? MissingName() : serverUrl.Trim() == "" ? "接続先を入れてね" : "";

    void OpenNaming(bool open)
    {
        naming = open;
        editUrl = false;
        if (preview != null) preview.gameObject.SetActive(!open);   // 名前の板の時はキャラをかくす（見本の絵のとおり）
    }

    // ---------- 上：名前と性別 ----------
    void TopBar(float width)
    {
        float room = width - SideWidth - PanelMargin - PanelWidth;
        float w = Mathf.Min(566f, room - 24f);
        float x = CenterX(width) - w / 2f;
        ShadowBox(R(x, 31, w, 88), Cream, Ink, 4 * s, 20 * s, 5 * s);
        NameField(R(x + 13, 43, w - 275, 63), 22);
        for (int i = 0; i < 3; i++)
        {
            var r = R(x + w - 251 + i * 84, 43, 74, 63);
            Card(r, gender == i, 14f, 3f);
            GenderMark(r, i, 0.5f, 22);
            if (Hit(r)) gender = i;
        }
    }

    // ♂・♀ の線の絵、その他は「他」
    void GenderMark(Rect r, int value, float iconSize, float fontSize)
    {
        if (genderIcons[value] != null)
        {
            float a = r.height * iconSize;
            Icon(new Rect(r.center.x - a / 2f, r.center.y - a / 2f, a, a), genderIcons[value], Ink);
        }
        else Text(r, "他", Style(fontSize, TextAnchor.MiddleCenter), Ink);
    }

    // 名前の入力欄（右はしにえんぴつ）。上の帯と名前の板で同じものを使う
    void NameField(Rect r, float size)
    {
        Box(r, Paper, Ink, 3 * s, 14 * s);
        var area = new Rect(r.x + 18 * s, r.y, r.width - 70 * s, r.height);
        float p = r.height * 0.42f;
        Icon(new Rect(r.xMax - 22 * s - p, r.center.y - p / 2f, p, p), iconPencil, Hint);
        var style = Style(size, TextAnchor.MiddleLeft);
        if (TouchScreenKeyboard.isSupported)
        {
            if (keyboard != null)
            {
                userName = keyboard.text.Length > 20 ? keyboard.text.Substring(0, 20) : keyboard.text;
                if (keyboard.status != TouchScreenKeyboard.Status.Visible) keyboard = null;
            }
            if (Hit(r)) keyboard = TouchScreenKeyboard.Open(userName, TouchScreenKeyboardType.Default, false);
            Text(area, userName == "" ? "なまえ" : userName, style, userName == "" ? Hint : Ink);
            return;
        }
        GUI.SetNextControlName("name");
        userName = GUI.TextField(area, userName, 20, FieldStyle(style));
        if (Hit(r)) GUI.FocusControl("name");   // シミュレーターでは、クリックが入力欄に届かないので、押したら入力できる状態にする
        if (userName == "" && GUI.GetNameOfFocusedControl() != "name") Text(area, "なまえ", style, Hint);
    }

    // 枠の無い入力欄（板は自分で描く）
    GUIStyle FieldStyle(GUIStyle text)
    {
        var key = "field" + text.fontSize;
        if (styles.TryGetValue(key, out var style)) return style;
        // GUI.skin.textField を元にすると、ゲームの画面では黒い板が付く。何も付かないスタイルを一から作る
        style = new GUIStyle { font = font, fontSize = text.fontSize, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
        foreach (var state in new[] { style.normal, style.hover, style.focused, style.active, style.onNormal, style.onHover, style.onFocused, style.onActive })
        {
            state.background = null;
#if UNITY_EDITOR // エディタ専用の命令。スマホ用のビルドではエラーになる
            state.scaledBackgrounds = new Texture2D[0];
#endif
            state.textColor = Ink;
        }
        return styles[key] = style;
    }

    // ---------- 右：選ぶ物の板 ----------
    void ChoicePanel(float width)
    {
        float x = width - PanelMargin - PanelWidth;
        var panel = new Rect(x, 28, PanelWidth, 711);
        Board(R(panel.x, panel.y, panel.width, panel.height), 28f);
        if (tab == 0) ColorGrid(panel);
        else if (tab == 4) HairGrid(panel);
        else PartGrid(panel);
    }

    // 3 列のタイルの左上（見本の座標）
    static Rect Tile(Rect panel, int i, float h, float gapY) =>
        new Rect(panel.x + 17 + (i % 3) * (115 + 18), panel.y + 15 + (i / 3) * (h + gapY), 115, h);

    void ColorGrid(Rect panel)
    {
        for (int i = 0; i < Colors.Length; i++)
        {
            var cell = Tile(panel, i, 100, 26);
            var r = R(cell.x + (cell.width - 100) / 2f, cell.y + 8, 100, 100);
            if (i == color) Box(new Rect(r.x - 7 * s, r.y - 7 * s, r.width + 14 * s, r.height + 14 * s), Paper, Accent, 4 * s, 28 * s);
            if (Event.current.type == EventType.Repaint)
                GUI.DrawTexture(r, Swatch(Hex(Colors[i]), Mathf.RoundToInt(r.width)));
            if (Hit(r)) { color = i; Paint(); }
        }
    }

    // 髪：形を選ぶタイル（まっちゃん。名前は Hair.Names。位置は動かさない）
    void HairGrid(Rect panel)
    {
        for (int i = 0; i <= Face.Hairs; i++)
        {
            var cell = Tile(panel, i, 125, 18);
            var r = R(cell.x, cell.y, cell.width, cell.height);
            Card(r, i == face.hair, 16f, 4f);
            var picture = hairPictures != null ? hairPictures[i] : null;
            if (picture != null) Icon(R(cell.x + 6, cell.y + 6, cell.width - 12, cell.height - 12), picture, Color.white);
            else Text(r, Hair.Names[i], Style(17, TextAnchor.MiddleCenter), Ink); // 絵が撮れなかった時だけ名前
            if (Hit(r) && face.hair != i) { face.hair = i; if (preview != null) preview.SetFace(face); }
        }
    }

    // 目・眉・口：形を選ぶタイル と、位置の十字キー
    void PartGrid(Rect panel)
    {
        var (folder, name, count) = tab switch
        {
            1 => ("Eyes", "eye", Face.Eyes),
            2 => ("Brows", "brow", Face.Brows),
            _ => ("Mouths", "mouth", Face.Mouths),
        };
        var (number, x, y) = tab switch
        {
            1 => (face.eye, face.eyeX, face.eyeY),
            2 => (face.brow, face.browX, face.browY),
            _ => (face.mouth, face.mouthX, face.mouthY),
        };
        int before = number, beforeX = x, beforeY = y;

        // 形：3 列。下の十字キーの分をあけて、入るだけの高さにする（多い時は小さく）
        const float gapY = 20f;
        int rows = Mathf.CeilToInt(count / 3f);
        float room = panel.height - 15 - 230;
        float h = Mathf.Min(82f, (room - (rows - 1) * gapY) / rows);
        for (int i = 0; i < count; i++)
        {
            var r = R(Tile(panel, i, h, gapY).x, Tile(panel, i, h, gapY).y, 115, h);
            Card(r, i == number, 16f, 4f);
            Icon(new Rect(r.x + 14 * s, r.y + 8 * s, r.width - 28 * s, r.height - 16 * s), Resources.Load<Texture2D>($"Face/{folder}/{name}_{i}"), Color.white);
            if (Hit(r)) number = i;
        }

        // 位置：十字キー。上下で上下、左右は口なら左右・目と眉なら間隔（せまく／ひろく）。まん中で元にもどす
        var pad = DPad(panel, tab == 3);
        if (pad == 1) y++;
        if (pad == 2) y--;
        // 口の左右：こちらを向いたキャラなので、画面の左がキャラの +X
        if (pad == 3) x += tab == 3 ? 1 : -1;
        if (pad == 4) x += tab == 3 ? -1 : 1;
        if (pad == 5) x = y = 0;
        x = Mathf.Clamp(x, -Face.MaxStep, Face.MaxStep);
        y = Mathf.Clamp(y, -Face.MaxStep, Face.MaxStep);

        if (number == before && x == beforeX && y == beforeY) return;
        if (tab == 1) { face.eye = number; face.eyeX = x; face.eyeY = y; }
        else if (tab == 2) { face.brow = number; face.browX = x; face.browY = y; }
        else { face.mouth = number; face.mouthX = x; face.mouthY = y; }
        if (preview != null) preview.SetFace(face);
    }

    // 十字キー（4 つの四角いボタンと、まん中の丸い「もどす」）。押されたボタンを返す（0 = なし 1 = 上 2 = 下 3 = 左 4 = 右 5 = まん中）
    // sideways = true なら左右は ‹ ›、false なら間隔（左 ›‹ = せまく、右 ‹› = ひろく）
    int DPad(Rect panel, bool sideways)
    {
        const float size = 56f, step = 62f;
        float cx = panel.x + 244, cy = panel.yMax - 133;
        Text(R(panel.x + 39, cy - 80, 100, 36), "位置", Style(22, TextAnchor.MiddleLeft), Ink);

        Rect At(float dx, float dy) => R(cx + dx * step - size / 2f, cy + dy * step - size / 2f, size, size);
        var up = At(0, -1); var down = At(0, 1); var left = At(-1, 0); var right = At(1, 0);
        var middle = R(cx - 28, cy - 28, 56, 56);
        foreach (var r in new[] { up, down, left, right }) Card(r, false, 14f, 3f);
        ShadowBox(middle, Paper, Ink, 3 * s, 28 * s, 3 * s);

        float c = size * 0.36f * s;
        void Chevron(Rect r, float deg, float dx = 0f)
        {
            var box = new Rect(r.center.x - c / 2f + dx * s, r.center.y - c / 2f, c, c);
            if (Event.current.type != EventType.Repaint || iconChevron == null) return;
            var keep = GUI.matrix;
            GUIUtility.RotateAroundPivot(deg, box.center);
            GUI.DrawTexture(box, iconChevron, ScaleMode.ScaleToFit, true, 0, Ink, 0, 0);
            GUI.matrix = keep;
        }
        Chevron(up, 0f);
        Chevron(down, 180f);
        if (sideways) { Chevron(left, 270f); Chevron(right, 90f); }
        else
        {
            Chevron(left, 90f, -7f); Chevron(left, 270f, 7f);         // ›‹ せまく
            Chevron(right, 270f, -7f); Chevron(right, 90f, 7f);       // ‹› ひろく
            var caption = Style(15, TextAnchor.UpperCenter);
            Text(new Rect(left.x - 10 * s, left.yMax + 8 * s, left.width + 20 * s, 20 * s), "せまく", caption, Sub);
            Text(new Rect(right.x - 10 * s, right.yMax + 8 * s, right.width + 20 * s, 20 * s), "ひろく", caption, Sub);
        }
        Text(middle, "もどす", Style(12, TextAnchor.MiddleCenter), Ink);

        if (Hit(up)) return 1;
        if (Hit(down)) return 2;
        if (Hit(left)) return 3;
        if (Hit(right)) return 4;
        if (Hit(middle)) return 5;
        return 0;
    }

    // ---------- 名前の板（名前・性別・決定） ----------
    void NameDialog(float width)
    {
        const float w = 644f, h = 518f;
        float x = (width - w) / 2f, y = 110f;
        Board(R(x, y, w, h), 30f);

        var close = R(x + w - 68, y + 46, 30, 30);
        Icon(close, iconClose, Ink);
        if (Hit(new Rect(close.x - 12 * s, close.y - 12 * s, close.width + 24 * s, close.height + 24 * s))) OpenNaming(false);

        Icon(R(x + 45, y + 82, 24, 24), iconPencil, Ink);
        Text(R(x + 80, y + 74, 200, 40), "名前", Style(24, TextAnchor.MiddleLeft), Ink);
        NameField(R(x + 43, y + 124, w - 86, 68), 24);

        Text(R(x + 43, y + 216, 70, 40), "性別", Style(24, TextAnchor.MiddleLeft), Ink);
        Text(R(x + 103, y + 220, 400, 36), "声の判定に使います", Style(17, TextAnchor.MiddleLeft), Sub);
        const float gap = 15f;
        float bw = (w - 86 - gap * 2) / 3f;
        for (int i = 0; i < 3; i++)
        {
            var r = R(x + 43 + i * (bw + gap), y + 275, bw, 68);
            Card(r, gender == i, 16f, 4f);
            if (i < 2)
            {
                float a = r.height * 0.42f;
                Icon(new Rect(r.center.x - a - 6 * s, r.center.y - a / 2f, a, a), genderIcons[i], Ink);
                Text(new Rect(r.center.x + 12 * s, r.y, r.width / 2f, r.height), GenderLabels[i], Style(22, TextAnchor.MiddleLeft), Ink);
            }
            else Text(r, GenderLabels[i], Style(22, TextAnchor.MiddleCenter), Ink);
            if (Hit(r)) gender = i;
        }

        bool ready = !busy && MissingName() == "";
        if (DecideButton(R(x + (w - 225) / 2f, y + 393, 225, 68), ready))   // 名前と性別が決まったら、キャラメイクへ
        {
            if (serverUrl.Trim() != "") UserSession.SaveServerUrl(serverUrl);
            message = "";
            OpenNaming(false);
        }
        if (Event.current.type == EventType.Repaint && !ready && !busy)
            Text(R(x, y + 470, w, 26), MissingName(), Style(17, TextAnchor.MiddleCenter), Sub);

        // 接続先：決まっていない時だけ、板の下に出す
        if (!askUrl) return;
        var link = R((width - 347) / 2f, y + h + 12, 347, 32);
        if (editUrl) serverUrl = PhoneTextField.Draw(R(x, y + h + 12, w, 34), "url", serverUrl, 200);
        else
        {
            Box(link, Ink, Color.clear, 0, 16 * s);
            Text(link, $"接続先：{(serverUrl == "" ? "（未設定）" : serverUrl)}　押して入れる", Style(15, TextAnchor.MiddleCenter), AccentText);
            if (Hit(link)) editUrl = true;
        }
    }

    // ---------- 下：お知らせ（読み込み中・失敗など） ----------
    void Toast(float width)
    {
        var style = Style(20, TextAnchor.MiddleCenter);
        float w = Mathf.Max(487f, Mathf.Min(width - 80, style.CalcSize(new GUIContent(message)).x / s + 80));
        var r = naming ? R((width - w) / 2f, 684, w, 60) : R(CenterX(width) - w / 2f, 661, w, 70);
        Box(r, Ink, Color.clear, 0, 32 * s);
        Text(r, message, style, AccentText);
    }
}
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

// 担当：らいと（画面の見た目と技名の確認：まっちゃん）
// 録画画面：動きを撮る → 動画を見ながらアフレコ → 聞き直す → 言葉を入れて送る → キャラと技名を見て決める。
public class RecordingScreen : MonoBehaviour
{
    const int MaxSeconds = 10;
    const float MaxMegaBytes = 20f; // サーバー（routers/media.py）の上限
    const int SampleRate = 44100;


    // 撮り直し・録り直しのたびに差し替わる
    string videoPath, audioPath;
    string shout = "", serverUrl = "";

    VideoPlayer player;
    AudioSource source;
    AudioClip voice;
    bool busy, sent;
    string message = "カメラを押して、動きを撮ってください";

    // 送った後：自分のキャラが動きと声を再現し、技名を出して「はい／いいえ」を聞く
    [Serializable] class UserInfo { public string color; public Face avatar; }
    [Serializable] class SendResult { public string move_name, trait; public int level, spirit; }   // level・spirit は分析の演出を変えるためだけ。数字は画面に出さない（イハ）
    ShoutCharacter character;
    SendResult result;       // null でない間は「はい／いいえ」を待っている
    bool playing, judging, helpOpen;
    Texture2D cameraIcon, micIcon, headphonesIcon, helpIcon, ring, backIcon;
    RectTransform shadow;    // キャラの足元の影

    static GUISkin skin;     // この画面だけの見た目（ほかの画面のボタンは変えない）。static なのは、画面を移った後の自動の掃除で画像が消えないようにするため

    // 【変更ポイント】四角いボタンの色（ふつう・指を乗せた時・押した時・文字）
    static readonly Color ButtonColor = new Color(0.95f, 0.95f, 0.95f), ButtonHover = new Color(0.86f, 0.86f, 0.86f),
        ButtonPressed = new Color(0.70f, 0.70f, 0.70f), ButtonText = new Color(0.25f, 0.25f, 0.25f);

    // 【変更ポイント】パネルと文字の色（キャラメイク画面のイメージに合わせる）
    static readonly Color PanelColor = new Color(1f, 0.83f, 0.29f), PanelRim = new Color(1f, 0.94f, 0.66f),
        PanelEdge = new Color(0.87f, 0.70f, 0.28f), TextColor = new Color(0.30f, 0.20f, 0.11f),
        EmptyColor = new Color(0.92f, 0.91f, 0.89f), BackColor = new Color(0.97f, 0.93f, 0.84f);

    // 【変更ポイント】キャラの映り方
    const float CameraFov = 40f, CameraDistance = 5f, CameraHeight = 0.73f;
    const float PlazaCenter = 0.77f; // 背景の噴水（画像の真ん中）を置く位置。画面の横幅に対して、右側の真ん中
    const float Half = 0.54f; // 画面の横幅のうち、左側（映像とセリフ）の割合

    void Start()
    {
        Screen.orientation = ScreenOrientation.LandscapeLeft; // アプリは横向き
        source = gameObject.AddComponent<AudioSource>();
        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.renderMode = VideoRenderMode.APIOnly; // 映像は OnGUI で描く
        player.audioOutputMode = VideoAudioOutputMode.None; // 撮影時の音は使わない
        player.errorReceived += (_, error) => message = "動画を再生できません：" + error;

        cameraIcon = Resources.Load<Texture2D>("RecordingIcons/rec_camera");
        micIcon = Resources.Load<Texture2D>("RecordingIcons/rec_mic");
        headphonesIcon = Resources.Load<Texture2D>("RecordingIcons/rec_headphones");
        helpIcon = Resources.Load<Texture2D>("RecordingIcons/rec_help");
        ring = Resources.Load<Texture2D>("RecordingIcons/rec_ring");
        backIcon = Resources.Load<Texture2D>("RecordingIcons/rec_back"); // もどる（イハ）
        MakeBackground();

        serverUrl = UserSession.ServerUrl;
        // 未登録なら、先にキャラを作る
        if (UserSession.UserId == "" && Application.CanStreamedLevelBeLoaded("CharacterMake")) SceneFade.Load("CharacterMake");
        else StartCoroutine(ShowCharacter());
    }

    void OnDestroy() => ShoutPlayer.Stop(); // 画面を移る時は、叫び声を止める

    // 広場の景色と、キャラの足元の影。キャラの後ろに映す
    void MakeBackground()
    {
        var view = Camera.main;
        if (view == null) return;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = BackColor;
        var canvas = new GameObject("Background").AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = view;
        canvas.planeDistance = 30f;
        canvas.sortingOrder = -100; // 顔の目や口より先に描く
        // 画面いっぱいに切り抜く。キャラメイク画面と同じく、噴水がキャラの真後ろに来るように右へずらす（左はパネルで隠れる）
        var plaza = Picture("rec_plaza").GetComponent<RawImage>();
        if (plaza.texture != null)
        {
            plaza.texture.wrapMode = TextureWrapMode.Mirror;
            float fit = (float)plaza.texture.width / plaza.texture.height / view.aspect; // 横長の画面ほど、上下を切る
            plaza.uvRect = fit < 1f ? new Rect(0.5f - PlazaCenter, (1f - fit) * 0.35f, 1f, fit) : new Rect(0.5f - PlazaCenter / fit, 0f, 1f / fit, 1f);
        }
        shadow = Picture("rec_shadow");

        RectTransform Picture(string name)
        {
            var image = new GameObject(name).AddComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>("RecordingIcons/" + name);
            var area = image.rectTransform;
            area.SetParent(canvas.transform, false);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = area.offsetMax = Vector2.zero;
            return area;
        }
    }

    // 自分のキャラを、登録した色と顔で立たせる
    IEnumerator ShowCharacter()
    {
        var model = Resources.Load<GameObject>("PlazaCharacter");
        if (model == null) { Debug.LogWarning("[Recording] キャラのモデルがありません"); yield break; }
        // キャラの正面（カメラの側）から照らす。シーンの初期の光は後ろからで、顔が暗くなるため
        var sun = FindFirstObjectByType<Light>();
        if (sun != null) sun.transform.rotation = Quaternion.Euler(35f, 200f, 0f);
        character = Instantiate(model, Vector3.zero, Quaternion.identity).AddComponent<ShoutCharacter>();
        if (UserSession.UserId == "" || UserSession.ServerUrl == "") yield break;

        using var request = UnityWebRequest.Get($"{UserSession.ServerUrl}/users/{UserSession.UserId}");
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 10;
        yield return request.SendWebRequest();
        if (request.result != UnityWebRequest.Result.Success) { Debug.LogWarning("[Recording] 色と顔を取れませんでした：" + request.error); yield break; }
        var info = JsonUtility.FromJson<UserInfo>(request.downloadHandler.text);
        if (ColorUtility.TryParseHtmlString(info.color, out var color)) character.Tint(color);
        character.SetFace(info.avatar);
    }

    // キャラが画面の右側の真ん中に映るように、カメラを置く（キャラは +Z 向き）
    void LateUpdate()
    {
        var view = Camera.main;
        if (view == null) return;
        var safe = Screen.safeArea;
        float center = (safe.x + safe.width * (1f + Half) / 2f) / Screen.width; // 右側の真ん中（0〜1）
        float halfWidth = CameraDistance * Mathf.Tan(CameraFov * 0.5f * Mathf.Deg2Rad) * view.aspect;
        view.fieldOfView = CameraFov;
        view.transform.SetPositionAndRotation(new Vector3((center * 2f - 1f) * halfWidth, CameraHeight, CameraDistance), Quaternion.Euler(0f, 180f, 0f));
        if (shadow == null) return;
        float feet = 0.5f - CameraHeight / (2f * CameraDistance * Mathf.Tan(CameraFov * 0.5f * Mathf.Deg2Rad)); // 足元の高さ（0〜1）
        shadow.anchorMin = new Vector2(center - 0.16f / view.aspect, feet - 0.035f);
        shadow.anchorMax = new Vector2(center + 0.16f / view.aspect, feet + 0.035f);
    }

    void OnGUI()
    {
        // 切り欠きを避けた範囲に、高さを 400 として描く
        var safe = Screen.safeArea;
        float scale = safe.height / 400f;
        GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax, 0), Quaternion.identity, new Vector3(scale, scale, 1));
        if (skin == null) skin = MakeSkin();
        GUI.skin = skin;
        GUI.skin.label.fontSize = GUI.skin.button.fontSize = GUI.skin.textField.fontSize = 18;
        GUI.skin.label.wordWrap = true;
        float width = safe.width / scale;
        LeftGUI(width * Half);
        RightGUI(width * Half + 12f, width - 12f);
        if (helpOpen) HelpGUI(width);
        GUI.enabled = true;
    }

    [ContextMenu("技名の確認を出す（確認用・再生中に使う）")]
    void TestResult() => result = new SendResult { move_name = "永遠のファイナルファイアーアタックインパクト", trait = "loud" };

    // 左：アイコン3つ、映像、セリフと送信
    void LeftGUI(float right)
    {
        Panel(new Rect(6, 4, right - 6, 392));
        bool free = !busy && !helpOpen;
        bool editing = free && result == null;
        if (Icon(new Rect(14, 8, 64, 64), cameraIcon, editing)) Record();
        if (Icon(new Rect(86, 8, 64, 64), micIcon, editing && videoPath != null)) StartCoroutine(Dub());
        // 技名が出ている間は、キャラの方をもう一度見る
        if (Icon(new Rect(158, 8, 64, 64), headphonesIcon, free && voice != null && !playing))
        {
            if (result == null) StartCoroutine(Preview()); else PlayCharacter();
        }
        GUI.enabled = editing;
        // メニューの「叫び直す」から来た時は、送る前でも広場にもどれる（イハ）
        if (sent && result == null && PressButton.Text(new Rect(right - 96, 20, 84, 40), "広場へ")) GoToPlaza();
        else if (!sent && CanGoBack && result == null && PressButton.Icon(new Rect(right - 68, 10, 56, 56), backIcon, editing)) GoToPlaza();
        GUI.enabled = true;

        var small = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleLeft };
        GUI.Label(new Rect(14, 73, right - 24, 38), message, small);

        var frame = new Rect(14, 112, right - 24, 214);
        Fill(new Rect(frame.x - 4, frame.y - 4, frame.width + 8, frame.height + 8), Color.white, 12);
        Fill(frame, player.texture != null ? Color.black : EmptyColor);
        if (player.texture != null) GUI.DrawTexture(frame, player.texture, ScaleMode.ScaleToFit);

        GUI.Label(new Rect(14, 328, 200, 22), "叫んだ言葉", small);
        GUI.enabled = editing;
        shout = PhoneTextField.Draw(new Rect(14, 350, right - 118, 38), "shout", shout, 50);
        GUI.enabled = editing && audioPath != null && shout.Trim() != "" && serverUrl.Trim() != "";
        if (PressButton.Text(new Rect(right - 98, 350, 88, 38), "送信")) StartCoroutine(Send());
        GUI.enabled = true;
        if (editing && audioPath != null && serverUrl.Trim() == "") message = "接続先がありません。キャラを作り直してください";
    }

    // 右：キャラ（カメラに映る）の下に、技名と「はい／いいえ」
    void RightGUI(float left, float right)
    {
        if (Icon(new Rect(right - 52, 8, 52, 52), helpIcon, !busy)) helpOpen = !helpOpen;
        float width = right - left;
        if (result == null) return;

        GUI.enabled = !helpOpen;
        Panel(new Rect(left, 292, width, 104));
        // フォントは声の特徴で変わる（対応表はバトル画面と同じ）。長い技名は、1行に入る大きさまで小さくする
        var font = Resources.Load<Font>(BattleView.MoveFont(result.trait));
        Center(new Rect(left + 6, 294, width - 12, 42), result.move_name, font, 32);
        Center(new Rect(left, 334, width, 22), "こちらでよろしいですか？", null, 16);
        if (PressButton.Text(new Rect(left + 8, 358, width / 2 - 12, 34), "はい")) GoToPlaza();
        if (PressButton.Text(new Rect(left + width / 2 + 4, 358, width / 2 - 12, 34), "いいえ"))
        {
            ShoutPlayer.Stop();
            player.Pause();
            playing = false;
            result = null;
            message = "セリフや声を変えて送り直すと、技名も変わります（今は前の技のままです）";
        }
        GUI.enabled = true;
    }

    // 「？」の説明
    void HelpGUI(float width)
    {
        var area = new Rect(width - 232, 64, 220, 164);
        Panel(area);
        var rows = new[] { (cameraIcon, "を押して撮影"), (micIcon, "を押して録音"), (headphonesIcon, "を押して視聴") };
        for (int i = 0; i < rows.Length; i++)
        {
            float y = area.y + 8 + i * 50;
            if (rows[i].Item1 != null) GUI.DrawTexture(new Rect(area.x + 12, y, 44, 44), rows[i].Item1);
            GUI.Label(new Rect(area.x + 68, y + 8, 146, 30), rows[i].Item2);
        }
    }

    static GUISkin MakeSkin()
    {
        var made = Instantiate(GUI.skin);
        made.hideFlags = HideFlags.HideAndDontSave; // シーンを移った後の「使っていない物の掃除」で消されない（消えるとボタンが暗くなる）
        var button = made.button;
        button.border = new RectOffset(10, 10, 10, 10);
        made.label.normal.textColor = made.label.hover.textColor = TextColor;
        var field = made.textField; // 入力欄も白くする
        field.border = new RectOffset(10, 10, 10, 10);
        field.padding = new RectOffset(10, 10, 4, 4);
        field.alignment = TextAnchor.MiddleLeft;
        foreach (var state in new[] { field.normal, field.hover, field.focused, field.active, field.onNormal, field.onHover, field.onFocused, field.onActive })
        {
            Set(state, Color.white);
            state.textColor = TextColor;
        }
        made.settings.cursorColor = TextColor;
        Set(button.normal, ButtonColor);
        Set(button.focused, ButtonColor);
        Set(button.hover, ButtonHover);
        Set(button.active, ButtonPressed);
        return made;

        static void Set(GUIStyleState state, Color color)
        {
            state.background = Rounded(color);
#if UNITY_EDITOR // エディタ専用の命令。スマホ用のビルドではエラーになる
            state.scaledBackgrounds = new Texture2D[0];
#endif
            state.textColor = ButtonText;
        }
    }

    // 角の丸い1色の画像
    static Texture2D Rounded(Color color)
    {
        const int Size = 32;
        const float Radius = 10f;
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx = Mathf.Max(Radius - x - 0.5f, x + 0.5f - (Size - Radius), 0f);
                float dy = Mathf.Max(Radius - y - 0.5f, y + 0.5f - (Size - Radius), 0f);
                color.a = Mathf.Clamp01(Radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                texture.SetPixel(x, y, color);
            }
        texture.Apply();
        return texture;
    }

    static void Fill(Rect area, Color color, float radius = 8f) =>
        GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);

    static Rect Inset(Rect area, float by) => new Rect(area.x + by, area.y + by, area.width - by * 2, area.height - by * 2);

    // 黄色いパネル。輪の飾りは、パネルの中だけに見せる
    void Panel(Rect area)
    {
        Fill(area, PanelEdge, 18);
        Fill(Inset(area, 1.5f), PanelRim, 17);
        var inside = Inset(area, 5f);
        Fill(inside, PanelColor, 14);
        if (ring == null) return;
        GUI.BeginGroup(inside);
        GUI.DrawTexture(new Rect(inside.width - 105, -55, 130, 130), ring);
        GUI.DrawTexture(new Rect(-45, inside.height - 85, 120, 120), ring);
        GUI.EndGroup();
    }

    // 丸いアイコンのボタン。押せない時は薄くする
    // 押している間は沈む（イハ：PressButton にまとめた）
    static bool Icon(Rect area, Texture2D icon, bool enabled) => PressButton.Icon(area, icon, enabled);

    // 真ん中に1行で書く。入りきらなければ文字を小さくする
    static void Center(Rect area, string text, Font font, int size)
    {
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow, fontSize = size };
        if (font != null) style.font = font;
        float needed = style.CalcSize(new GUIContent(text)).x;
        if (needed > area.width) style.fontSize = Mathf.Max(10, (int)(size * area.width / needed));
        GUI.Label(area, text, style);
    }

    /// <summary>広場のメニュー（叫び直す）から来た時 true（イハ：BattleMenu が入れる）。初めての登録では false のまま</summary>
    public static bool CanGoBack;

    void GoToPlaza()
    {
        CanGoBack = false;
        ShoutPlayer.Stop();
        if (Application.CanStreamedLevelBeLoaded("Forest")) SceneFade.Load("Forest");
    }

    void PlayCharacter()
    {
        if (character == null) return;
        character.userId = UserSession.UserId;
        playing = true;
        StartCoroutine(PlayWithVideo());
    }

    // 判定の後：キャラの再現と、撮った映像（左の枠）を同時に流して、見比べられるようにする（まっちゃん）
    IEnumerator PlayWithVideo()
    {
        if (videoPath != null) yield return Prepare(); // 先に映像を読み込んでおく
        ShoutPlayer.Play(UserSession.UserId, () =>
        {
            playing = false;
            if (result != null) player.Pause(); // 終わった所で止めておく
        });
        if (videoPath == null || !player.isPrepared) yield break;
        // 声と動きはサーバーから読むので、キャラが動き出すのを待ってから映像も流す
        for (float t = 0; playing && !character.Playing && t < 15f; t += Time.deltaTime) yield return null;
        if (character.Playing) player.Play();
    }

    void Record()
    {
        if (NativeCamera.IsCameraBusy()) return;
        player.Stop();
        NativeCamera.RecordVideo(OnRecorded, NativeCamera.Quality.Low, MaxSeconds);
    }

    void OnRecorded(string path)
    {
        if (path == null) { message = "撮影をやめたか、許可されませんでした"; return; }
        if (new FileInfo(path).Length > MaxMegaBytes * 1024 * 1024) { message = "動画が大きすぎます。短く撮り直してください"; return; }
        videoPath = path;
        audioPath = null; // 前の声は新しい動きに使わない
        voice = null;
        player.url = path;
        message = "マイクを押すと動画が流れます。合わせて叫んでください";
    }

    IEnumerator Prepare()
    {
        player.Stop();
        player.Prepare();
        for (float t = 0; !player.isPrepared && t < 5f; t += Time.deltaTime) yield return null;
    }

    IEnumerator Dub()
    {
#if UNITY_ANDROID
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            Permission.RequestUserPermission(Permission.Microphone);
            message = "マイクを許可してから、もう一度押してください";
            yield break;
        }
#endif
        busy = true;
        yield return Prepare();
        var mic = player.isPrepared ? Microphone.Start(null, false, MaxSeconds + 2, SampleRate) : null;
        if (mic == null) { message = "録音を始められませんでした"; busy = false; yield break; }

        // マイクが動き始めてから動画を流す（頭がずれないように）
        for (float t = 0; Microphone.GetPosition(null) <= 0 && t < 2f; t += Time.deltaTime) yield return null;
        player.Play();
        message = "● 録音中";
        float length = Mathf.Min((float)player.length, MaxSeconds);
        yield return new WaitForSeconds(length);

        int recorded = Microphone.GetPosition(null);
        Microphone.End(null);
        player.Pause();
        busy = false;

        // 声は動画の長さ以下にする（CLAUDE.md の受け渡し形式）
        int count = Mathf.Min(recorded, (int)(length * mic.frequency));
        if (count <= 0) { message = "声が録れませんでした。もう一度押してください"; yield break; }
        var all = new float[count * mic.channels];
        mic.GetData(all, 0);
        var mono = new float[count];
        for (int i = 0; i < count; i++) mono[i] = all[i * mic.channels];

        voice = AudioClip.Create("voice", count, 1, mic.frequency, false);
        voice.SetData(mono, 0);
        audioPath = Path.Combine(Application.temporaryCachePath, "audio.wav");
        WriteWav(audioPath, mono, mic.frequency);
        message = $"録れました（{count / (float)mic.frequency:F1} 秒）。ヘッドホンを押すと聞き直せます";
    }

    IEnumerator Preview()
    {
        busy = true;
        yield return Prepare();
        player.Play();
        source.PlayOneShot(voice);
        yield return new WaitForSeconds(voice.length);
        player.Pause();
        busy = false;
    }

    IEnumerator Send()
    {
        busy = true;
        player.Stop();
        UserSession.SaveServerUrl(serverUrl);
        var url = UserSession.ServerUrl;
        var userId = UserSession.UserId;
        if (userId == "") { message = "先にキャラを作ってください"; busy = false; yield break; }

        judging = true;
        CharacterScan.Begin(character != null ? character.gameObject : null, voice);   // 判定の間、キャラを分析している演出（イハ。前は「判定中…」の文字）
        message = "送信中…（判定に少し時間がかかります）";
        var form = new WWWForm();
        form.AddBinaryData("video", File.ReadAllBytes(videoPath), "video.mp4", "video/mp4");
        form.AddBinaryData("audio", File.ReadAllBytes(audioPath), "audio.wav", "audio/wav");
        form.AddField("text", shout.Trim());
        using var upload = UnityWebRequest.Post(url + "/media/" + userId, form);
        yield return Request(upload);
        judging = false;
        if (upload.result != UnityWebRequest.Result.Success)
        {
            CharacterScan.End(false);
            Fail(upload);
            // サーバーの DB が作り直されていたら、キャラを作り直す
            // ngrok が止まっている時も 404 になるので、サーバーが「いない」と返した時だけ
            if (upload.responseCode == 404 && (upload.downloadHandler?.text ?? "").Contains("user not found"))
            {
                UserSession.ClearUserId();
                if (Application.CanStreamedLevelBeLoaded("CharacterMake")) SceneFade.Load("CharacterMake");
            }
            yield break;
        }
        var parsed = ParseResult(upload.downloadHandler.text);
        yield return CharacterScan.Finish(true, parsed.level);   // レベルで終わり方が変わる分析の演出が終わるまで待つ（イハ）
        message = "送信できました！";
        sent = true;
        busy = false;
        result = parsed;
        PlayCharacter();
    }

    // サーバーの返事から技名を取り出す。無ければ、その代わりの言葉を出す
    static SendResult ParseResult(string json)
    {
        SendResult parsed = null;
        try { parsed = JsonUtility.FromJson<SendResult>(json); }
        catch (ArgumentException) { }
        parsed ??= new SendResult();
        if (string.IsNullOrEmpty(parsed.move_name)) parsed.move_name = "技名はバトルでのお楽しみ";
        return parsed;
    }

    static UnityWebRequestAsyncOperation Request(UnityWebRequest request)
    {
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 120;
        return request.SendWebRequest();
    }

    void Fail(UnityWebRequest request)
    {
        var detail = request.downloadHandler?.text ?? "";
        // サーバーや ngrok が止まっている時は、本文がエラーのページ（HTML）になる。そのまま出すと読めないので、言いかえる
        if (request.result == UnityWebRequest.Result.ConnectionError || detail.TrimStart().StartsWith("<") || detail.Contains("ERR_NGROK"))
            message = "サーバーにつながりません。けんじにサーバーが動いているか聞いてください";
        else
            message = $"送信に失敗：{request.error}（{request.responseCode}）{detail.Substring(0, Mathf.Min(detail.Length, 80))}";
        Debug.LogWarning("[Recording] " + message);
        busy = false;
    }

    // 16bit モノラルの wav を書く
    public static void WriteWav(string path, float[] samples, int rate)
    {
        using var w = new BinaryWriter(File.Create(path));
        int bytes = samples.Length * 2;
        w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVE".ToCharArray());
        w.Write("fmt ".ToCharArray()); w.Write(16);
        w.Write((short)1); w.Write((short)1);          // 無圧縮、モノラル
        w.Write(rate); w.Write(rate * 2);              // 1秒あたりのバイト数
        w.Write((short)2); w.Write((short)16);         // 1点 2バイト、16bit
        w.Write("data".ToCharArray()); w.Write(bytes);
        foreach (var s in samples) w.Write((short)(Mathf.Clamp(s, -1f, 1f) * short.MaxValue));
    }
}

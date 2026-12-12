using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

// 担当：イハ。応援の声を録る（叫びとは別）。広場のメニュー「応援を録る」から開く。
// 録った声は POST /media/{user_id}/cheer でサーバーにしまう。ほかの人のバトルで自分が観客になった時、
// がんばれコール・元気を送るのカットインで、この声が流れる。
// 座標はすべて「画面の高さを 400、左上を (0, 0)」とした値（BattleMenu と同じ）。
public class CheerRecorder : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】
    const float MaxSeconds = 3f;      // 録れる長さ（秒）。カットインは 2〜3 秒なので、短めに
    const int SampleRate = 44100;
    static Rect Panel => new Rect((Screen.safeArea.width / Scale - 460f) / 2f, 18, 460, 364);   // 大きさ（画面の左右まん中に出す）
    static readonly Color Ink = new Color(0.2f, 0.12f, 0.06f);
    static readonly Color Paper = new Color(1f, 0.97f, 0.9f);
    static readonly Color Header = new Color(0.98f, 0.62f, 0.15f);
    static readonly Color Button = new Color(1f, 0.82f, 0.35f);
    static readonly Color RecordColor = new Color(0.95f, 0.3f, 0.25f);
    static readonly string[] Hints = { "「がんばれー！」", "「いけー！」", "「まけるなー！」" };
    // ===================================================================

    public static bool Showing => instance != null;
    static CheerRecorder instance;

    AudioSource source;
    AudioClip voice;
    string path;
    string message = "";
    bool busy, recording;
    float recordStart;

    public static void Open()
    {
        if (instance != null) return;
        instance = new GameObject(nameof(CheerRecorder)).AddComponent<CheerRecorder>();
    }

    void Awake() => source = gameObject.AddComponent<AudioSource>();

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (recording) Microphone.End(null);
    }

    static float Scale => Screen.safeArea.height / 400f;

    void OnGUI()
    {
        GUI.depth = -50;   // 広場のメニューより手前
        var safe = Screen.safeArea;
        GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax, 0), Quaternion.identity, new Vector3(Scale, Scale, 1));

        // うしろを暗くして、下の画面を押せないようにする
        Fill(new Rect(-safe.x / Scale, -10, 10000, 420), new Color(0f, 0f, 0f, 0.45f), 0);

        Fill(new Rect(Panel.x - 3, Panel.y - 3, Panel.width + 6, Panel.height + 6), Ink, 15);
        Fill(Panel, Paper, 12);
        var head = new Rect(Panel.x, Panel.y, Panel.width, 40);
        Fill(head, Header, 12);
        Label(head, "応援の声を録る", 20, Color.white, TextAnchor.MiddleCenter);
        Label(new Rect(Panel.x + 18, Panel.y + 48, Panel.width - 36, 84),   // 説明は 3〜4 行になるので、高さを取る
              $"ほかの人のバトルで、あなたが観客として応援する時に流れます。\n{MaxSeconds:0} 秒まで録れます。\n例：{string.Join(" ", Hints)}", 14, Ink, TextAnchor.UpperLeft);

        // 録る（録っている間は、残りの秒数と、たまっていく帯）
        var rec = new Rect(Panel.x + 20, Panel.y + 138, Panel.width - 40, 54);
        if (recording)
        {
            float k = Mathf.Clamp01((Time.time - recordStart) / MaxSeconds);
            Fill(rec, new Color(0.9f, 0.88f, 0.84f), 10);
            Fill(new Rect(rec.x, rec.y, rec.width * k, rec.height), RecordColor, 10);
            Label(rec, $"● 録音中… あと {Mathf.CeilToInt(MaxSeconds * (1f - k))} 秒", 20, Color.white, TextAnchor.MiddleCenter);
        }
        else if (Press(rec, voice == null ? "● 録る" : "● 録り直す", RecordColor, Color.white, !busy)) StartCoroutine(Record());

        var half = (Panel.width - 52) / 2;
        var play = new Rect(Panel.x + 20, Panel.y + 204, half, 44);
        var send = new Rect(play.xMax + 12, play.y, half, 44);
        if (Press(play, "▶ 聞く", Button, Ink, voice != null && !busy && !recording)) source.PlayOneShot(voice);
        if (Press(send, "送る", Button, Ink, voice != null && !busy && !recording)) StartCoroutine(Send());

        Label(new Rect(Panel.x + 12, Panel.y + 254, Panel.width - 24, 50), message, 14, Ink, TextAnchor.MiddleCenter);
        if (Press(new Rect(Panel.x + Panel.width / 2 - 60, Panel.yMax - 46, 120, 34), "とじる", new Color(0.85f, 0.85f, 0.85f), Ink, !recording && !busy))
            Destroy(gameObject);

        GUI.Button(new Rect(-safe.x / Scale, -10, 10000, 420), GUIContent.none, GUIStyle.none);   // 下の画面のボタンを押せないようにする（最後に置く）
    }

    IEnumerator Record()
    {
#if UNITY_ANDROID
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            Permission.RequestUserPermission(Permission.Microphone);
            message = "マイクを許可してから、もう一度押してください";
            yield break;
        }
#elif UNITY_IOS
        if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
        {
            yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
            if (!Application.HasUserAuthorization(UserAuthorization.Microphone)) { message = "マイクを許可してください"; yield break; }
        }
#endif
        var mic = Microphone.Start(null, false, Mathf.CeilToInt(MaxSeconds) + 1, SampleRate);
        if (mic == null) { message = "録音を始められませんでした"; yield break; }
        for (float t = 0; Microphone.GetPosition(null) <= 0 && t < 2f; t += Time.deltaTime) yield return null;
        recording = true;
        recordStart = Time.time;
        message = "";
        yield return new WaitForSeconds(MaxSeconds);
        int recorded = Microphone.GetPosition(null);
        Microphone.End(null);
        recording = false;

        int count = Mathf.Min(recorded, (int)(MaxSeconds * mic.frequency));
        if (count <= 0) { message = "声が録れませんでした。もう一度押してください"; yield break; }
        var all = new float[count * mic.channels];
        mic.GetData(all, 0);
        var mono = new float[count];
        for (int i = 0; i < count; i++) mono[i] = all[i * mic.channels];
        voice = AudioClip.Create("cheer", count, 1, mic.frequency, false);
        voice.SetData(mono, 0);
        path = Path.Combine(Application.temporaryCachePath, "cheer.wav");
        RecordingScreen.WriteWav(path, mono, mic.frequency);
        message = "録れました。「聞く」で確かめて、よければ「送る」";
    }

    IEnumerator Send()
    {
        var url = UserSession.ServerUrl;
        var userId = UserSession.UserId;
        if (userId == "" || url == "") { message = "先にキャラを作ってください"; yield break; }
        busy = true;
        message = "送信中…";
        var form = new WWWForm();
        form.AddBinaryData("audio", File.ReadAllBytes(path), "cheer.wav", "audio/wav");
        using var upload = UnityWebRequest.Post($"{url}/media/{userId}/cheer", form);
        upload.SetRequestHeader("ngrok-skip-browser-warning", "true");
        upload.timeout = 30;
        yield return upload.SendWebRequest();
        busy = false;
        message = upload.result == UnityWebRequest.Result.Success
            ? "送信できました！ バトルの応援で流れます"
            : $"送信に失敗：{upload.error}（{upload.responseCode}）";
    }

    // 押しこむ型のボタン（下に影の台。押している間だけ沈む）
    static bool Press(Rect area, string text, Color color, Color ink, bool enabled)
    {
        const float Depth = 3f;
        bool held = enabled && PressButton.Held(area);
        Fill(new Rect(area.x, area.y + Depth, area.width, area.height), new Color(0f, 0f, 0f, 0.3f), 10);
        var shown = held ? new Rect(area.x, area.y + Depth, area.width, area.height) : area;
        var c = enabled ? color : Color.Lerp(color, Color.gray, 0.6f);
        Fill(new Rect(shown.x - 2, shown.y - 2, shown.width + 4, shown.height + 4), Ink, 12);
        Fill(shown, held ? Color.Lerp(c, Color.black, 0.12f) : c, 10);
        Label(shown, text, 18, ink, TextAnchor.MiddleCenter);
        return enabled && PressButton.Tapped(area);   // GUI.Button はシミュレーターで押せないため
    }

    static void Label(Rect area, string text, int size, Color color, TextAnchor anchor)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, wordWrap = true, fontStyle = FontStyle.Bold };
        style.normal.textColor = style.hover.textColor = style.active.textColor = color;
        GUI.Label(area, text, style);
    }

    static void Fill(Rect area, Color color, float radius) =>
        GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);
}

using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

// 担当：らいと。録画画面：動きを撮る → 動画を見ながらアフレコ → 聞き直す → 言葉を入れて送る。
// shortcut: 画面は OnGUI の仮のもの。全体UI（イハ）の見た目が決まったら作り替える
public class RecordingScreen : MonoBehaviour
{
    const int MaxSeconds = 10;
    const float MaxMegaBytes = 20f; // サーバー（routers/media.py）の上限
    const int SampleRate = 44100;

    [Serializable] class NewUser { public string name = "テスト"; public string gender = "other"; public Empty avatar = new Empty(); public string color = "#3399FF"; } // 色の選択（イハ）ができるまで固定
    [Serializable] class Empty { }
    [Serializable] class Created { public string user_id; }

    // 撮り直し・録り直しのたびに差し替わる
    string videoPath, audioPath;
    string shout = "", serverUrl = "";

    VideoPlayer player;
    AudioSource source;
    AudioClip voice;
    bool busy;
    string message = "「撮影」を押して、動きを撮ってください";

    void Start()
    {
        Screen.orientation = ScreenOrientation.LandscapeLeft; // アプリは横向き
        source = gameObject.AddComponent<AudioSource>();
        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.renderMode = VideoRenderMode.APIOnly; // 映像は OnGUI で描く
        player.audioOutputMode = VideoAudioOutputMode.None; // 撮影時の音は使わない
        player.errorReceived += (_, error) => message = "動画を再生できません：" + error;

        // 接続先は画面で入れた値を覚える。初回だけ ServerUrl.txt（Git に上げない）を使う
        var asset = Resources.Load<TextAsset>("ServerUrl");
        serverUrl = PlayerPrefs.GetString("ServerUrl", asset == null ? "" : asset.text.Trim());
    }

    void OnGUI()
    {
        // 横向き：高さを 400 として描く
        float scale = Screen.height / 400f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        GUI.skin.label.fontSize = GUI.skin.button.fontSize = GUI.skin.textField.fontSize = 18;
        GUI.skin.label.wordWrap = true;
        float width = Screen.width / scale;

        GUILayout.BeginArea(new Rect(20, 20, 220, 360));
        GUI.enabled = !busy;
        if (GUILayout.Button(videoPath == null ? "撮影" : "撮り直す", GUILayout.Height(50))) Record();
        GUI.enabled = !busy && videoPath != null;
        if (GUILayout.Button("声を入れる", GUILayout.Height(50))) StartCoroutine(Dub());
        GUI.enabled = !busy && voice != null;
        if (GUILayout.Button("聞き直す", GUILayout.Height(50))) StartCoroutine(Preview());
        GUI.enabled = !busy;
        GUILayout.Label("叫んだ言葉");
        shout = GUILayout.TextField(shout, 50, GUILayout.Height(36));
        GUI.enabled = !busy && audioPath != null && shout.Trim() != "" && serverUrl.Trim() != "";
        if (GUILayout.Button("送信", GUILayout.Height(50))) StartCoroutine(Send());
        GUI.enabled = true;
        GUILayout.EndArea();

        GUI.Label(new Rect(260, 285, width - 280, 60), message);
        GUI.Label(new Rect(260, 350, 70, 30), "接続先");
        GUI.enabled = !busy;
        serverUrl = GUI.TextField(new Rect(330, 350, width - 350, 30), serverUrl);
        GUI.enabled = true;

        if (player.texture != null)
            GUI.DrawTexture(new Rect(260, 20, width - 280, 260), player.texture, ScaleMode.ScaleToFit);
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
        message = "「声を入れる」を押すと動画が流れます。合わせて叫んでください";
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
        message = $"録れました（{count / (float)mic.frequency:F1} 秒）。「聞き直す」で確認できます";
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
        var url = serverUrl.Trim().TrimEnd('/');
        PlayerPrefs.SetString("ServerUrl", url);

        // shortcut: ユーザーIDは接続先ごとに仮登録して覚える。イハの UserSession / ApiClient ができたら差し替える
        var userId = PlayerPrefs.GetString("UserId@" + url, "");
        if (userId == "")
        {
            message = "テスト用ユーザーを登録中…";
            using var create = UnityWebRequest.Post(url + "/users", JsonUtility.ToJson(new NewUser()), "application/json");
            yield return Request(create);
            if (create.result != UnityWebRequest.Result.Success) { Fail(create); yield break; }
            userId = JsonUtility.FromJson<Created>(create.downloadHandler.text).user_id;
            PlayerPrefs.SetString("UserId@" + url, userId);
        }

        message = "送信中…（判定に少し時間がかかります）";
        var form = new WWWForm();
        form.AddBinaryData("video", File.ReadAllBytes(videoPath), "video.mp4", "video/mp4");
        form.AddBinaryData("audio", File.ReadAllBytes(audioPath), "audio.wav", "audio/wav");
        form.AddField("text", shout.Trim());
        using var upload = UnityWebRequest.Post(url + "/media/" + userId, form);
        yield return Request(upload);
        if (upload.result != UnityWebRequest.Result.Success)
        {
            // サーバーの DB が作り直されていたら、次の送信で登録し直す
            if (upload.responseCode == 404) PlayerPrefs.DeleteKey("UserId@" + url);
            Fail(upload);
            yield break;
        }
        message = "送信できました！";
        busy = false;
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

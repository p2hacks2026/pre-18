using System.IO;
using UnityEngine;

// 担当：らいと。録画の試作：撮影 → 長さ・大きさ・形式を表示 → 音が鳴るか確認する。
// shortcut: 画面は OnGUI の仮のもの。方式が決まったら本番の録画画面に作り替える
public class RecordingTest : MonoBehaviour
{
    const int MaxSeconds = 10;
    const float MaxMegaBytes = 20f; // サーバー（routers/media.py）の上限

    string message = "「撮影」を押してください";
    AudioSource source;
    AudioClip beep;

    void Start()
    {
        source = gameObject.AddComponent<AudioSource>();
        var samples = new float[22050]; // 0.5秒の「ピー」
        for (int i = 0; i < samples.Length; i++) samples[i] = Mathf.Sin(2 * Mathf.PI * 880 * i / 44100f) * 0.5f;
        beep = AudioClip.Create("beep", samples.Length, 1, 44100, false);
        beep.SetData(samples, 0);
    }

    void OnGUI()
    {
        // 端末の解像度に関係なく、横幅を 400 として描く
        float scale = Screen.width / 400f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        GUI.skin.label.fontSize = GUI.skin.button.fontSize = 20;

        GUILayout.BeginArea(new Rect(20, 60, 360, 600));
        if (GUILayout.Button("撮影", GUILayout.Height(80))) Record();
        if (GUILayout.Button("音を鳴らす", GUILayout.Height(80))) source.PlayOneShot(beep);
        GUILayout.Label(message);
        GUILayout.EndArea();
    }

    void Record()
    {
        if (NativeCamera.IsCameraBusy()) return;
        NativeCamera.RecordVideo(Show, NativeCamera.Quality.Low, MaxSeconds);
    }

    void Show(string path)
    {
        if (path == null) { message = "撮影をやめたか、許可されませんでした"; return; }
        var info = NativeCamera.GetVideoProperties(path);
        float megaBytes = new FileInfo(path).Length / (1024f * 1024f);
        message = $"長さ：{info.duration / 1000f:F1} 秒（指定 {MaxSeconds} 秒）\n" +
                  $"大きさ：{megaBytes:F1} MB（上限 {MaxMegaBytes} MB）\n" +
                  $"形式：{Path.GetExtension(path)}\n" +
                  $"画面：{info.width}x{info.height} 回転 {info.rotation}";
        Debug.Log("[RecordingTest] " + path + "\n" + message);
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

// 担当：らいと。広場・あいさつ・ダンジョンはここの Play を呼ぶだけ。
// アプリ起動時に自動で作られ、シーンが変わっても残る（シーンに置かなくてよい）。
public class ShoutPlayer : MonoBehaviour
{
    [Serializable] class MediaInfo { public string audio_url; public double duration; }

    static ShoutPlayer instance;
    readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
    AudioSource source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var go = new GameObject(nameof(ShoutPlayer));
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ShoutPlayer>();
        instance.source = go.AddComponent<AudioSource>(); // 全員同じ音量（既定のまま）
    }

    // 叫び声を再生し、終わったら onComplete を呼ぶ。失敗しても必ず呼ぶ（呼び出し側の流れを止めないため）。
    // TODO: モーション再生・同時スタートはこれから足す。シグネチャは変えない。
    public static void Play(string userId, Action onComplete)
    {
        if (instance == null) { onComplete?.Invoke(); return; }
        instance.StartCoroutine(instance.Run(userId, onComplete));
    }

    IEnumerator Run(string userId, Action onComplete)
    {
        AudioClip clip = null;
        yield return Load(userId, c => clip = c);
        if (clip != null)
        {
            source.PlayOneShot(clip); // 複数人が同時に叫んでも切れない
            yield return new WaitForSeconds(clip.length);
        }
        onComplete?.Invoke();
    }

    IEnumerator Load(string userId, Action<AudioClip> done)
    {
        // shortcut: URL は Resources の ServerUrl.txt（Git に上げない）から読む仮実装。イハの ApiClient ができたら差し替える
        var asset = Resources.Load<TextAsset>("ServerUrl");
        var baseUrl = asset == null ? null : asset.text.Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(baseUrl)) { Debug.LogWarning("[ShoutPlayer] ServerUrl.txt が無いので再生しません"); done(null); yield break; }

        using (var info = UnityWebRequest.Get($"{baseUrl}/media/{UnityWebRequest.EscapeURL(userId)}"))
        {
            info.SetRequestHeader("ngrok-skip-browser-warning", "true");
            yield return info.SendWebRequest();
            if (info.result != UnityWebRequest.Result.Success) { Debug.LogWarning($"[ShoutPlayer] 情報の取得に失敗：{info.error}"); done(null); yield break; }

            var audioUrl = JsonUtility.FromJson<MediaInfo>(info.downloadHandler.text).audio_url;
            if (string.IsNullOrEmpty(audioUrl)) { done(null); yield break; }
            if (!audioUrl.StartsWith("http")) audioUrl = baseUrl + audioUrl;
            // キーは URL（?v= 付き）。撮り直すと URL が変わるので取り直す
            if (cache.TryGetValue(audioUrl, out var cached)) { done(cached); yield break; }

            using (var audio = UnityWebRequestMultimedia.GetAudioClip(audioUrl, AudioType.WAV))
            {
                audio.SetRequestHeader("ngrok-skip-browser-warning", "true");
                yield return audio.SendWebRequest();
                if (audio.result != UnityWebRequest.Result.Success) { Debug.LogWarning($"[ShoutPlayer] 音声の取得に失敗：{audio.error}"); done(null); yield break; }
                var clip = DownloadHandlerAudioClip.GetContent(audio);
                cache[audioUrl] = clip;
                done(clip);
            }
        }
    }
}

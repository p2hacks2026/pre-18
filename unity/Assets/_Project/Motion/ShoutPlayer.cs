using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

// 担当：らいと。広場・あいさつ・ダンジョンはここの Play を呼ぶだけ。
// アプリ起動時に自動で作られ、シーンが変わっても残る（シーンに置かなくてよい）。
public class ShoutPlayer : MonoBehaviour
{
    [Serializable] class MediaInfo { public string audio_url; public string motion_url; }

    static ShoutPlayer instance;
    readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
    readonly Dictionary<string, MotionData> motions = new Dictionary<string, MotionData>();
    AudioSource source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        Application.targetFrameRate = 60; // スマホは初期設定が 30 で、動きがカクつく
        var go = new GameObject(nameof(ShoutPlayer));
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ShoutPlayer>();
        instance.source = go.AddComponent<AudioSource>(); // 全員同じ音量（既定のまま）
    }

    // 叫び声とモーションを同時に再生し、終わったら onComplete を呼ぶ。失敗しても必ず呼ぶ（呼び出し側の流れを止めないため）。
    // 動くのは userId が同じ ShoutCharacter を付けたキャラ。無ければ声だけ。
    public static void Play(string userId, Action onComplete)
    {
        if (instance == null) { onComplete?.Invoke(); return; }
        instance.StartCoroutine(instance.Run(userId, onComplete));
    }

    IEnumerator Run(string userId, Action onComplete)
    {
        AudioClip clip = null;
        MotionData motion = null;
        yield return Load(userId, (c, m) => { clip = c; motion = m; });

        float length = 0f;
        if (clip != null)
        {
            source.PlayOneShot(clip); // 複数人が同時に叫んでも切れない
            length = clip.length;
        }
        if (motion != null)
        {
            foreach (var character in ShoutCharacter.All)
                if (character.userId == userId) character.PlayMotion(motion);
            length = Mathf.Max(length, motion.Duration);
        }
        if (length > 0f) yield return new WaitForSeconds(length);
        onComplete?.Invoke();
    }

    IEnumerator Load(string userId, Action<AudioClip, MotionData> done)
    {
        // shortcut: URL は Resources の ServerUrl.txt（Git に上げない）から読む仮実装。イハの ApiClient ができたら差し替える
        var asset = Resources.Load<TextAsset>("ServerUrl");
        var baseUrl = asset == null ? null : asset.text.Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(baseUrl)) { Debug.LogWarning("[ShoutPlayer] ServerUrl.txt が無いので再生しません"); done(null, null); yield break; }

        using (var info = UnityWebRequest.Get($"{baseUrl}/media/{UnityWebRequest.EscapeURL(userId)}"))
        {
            info.SetRequestHeader("ngrok-skip-browser-warning", "true");
            yield return info.SendWebRequest();
            if (info.result != UnityWebRequest.Result.Success) { Debug.LogWarning($"[ShoutPlayer] 情報の取得に失敗：{info.error}"); done(null, null); yield break; }

            var media = JsonUtility.FromJson<MediaInfo>(info.downloadHandler.text);
            AudioClip clip = null;
            MotionData motion = null;
            if (!string.IsNullOrEmpty(media.audio_url)) yield return LoadAudio(Full(baseUrl, media.audio_url), c => clip = c);
            if (!string.IsNullOrEmpty(media.motion_url)) yield return LoadMotion(Full(baseUrl, media.motion_url), m => motion = m);
            done(clip, motion);
        }
    }

    static string Full(string baseUrl, string url) => url.StartsWith("http") ? url : baseUrl + url;

    // キャッシュのキーは URL（?v= 付き）。撮り直すと URL が変わるので取り直す
    IEnumerator LoadAudio(string url, Action<AudioClip> done)
    {
        if (cache.TryGetValue(url, out var cached)) { done(cached); yield break; }
        using var request = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.WAV);
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        yield return request.SendWebRequest();
        if (request.result != UnityWebRequest.Result.Success) { Debug.LogWarning($"[ShoutPlayer] 音声の取得に失敗：{request.error}"); yield break; }
        done(cache[url] = DownloadHandlerAudioClip.GetContent(request));
    }

    IEnumerator LoadMotion(string url, Action<MotionData> done)
    {
        if (motions.TryGetValue(url, out var cached)) { done(cached); yield break; }
        using var request = UnityWebRequest.Get(url);
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        yield return request.SendWebRequest();
        if (request.result != UnityWebRequest.Result.Success) { Debug.LogWarning($"[ShoutPlayer] 動きの取得に失敗：{request.error}"); yield break; }
        var motion = MotionData.Parse(request.downloadHandler.text);
        if (motion == null) { Debug.LogWarning("[ShoutPlayer] 動きのデータが読めません"); yield break; }
        done(motions[url] = motion);
    }
}

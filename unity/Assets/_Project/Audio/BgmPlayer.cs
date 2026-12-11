using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bgm
{
    /// <summary>
    /// BGM：シーンに合わせて曲をループ再生する（担当：けんじ）。
    /// アプリ起動時に自動で作られ、シーンが変わっても消えない（シーンに置かなくてよい）。
    /// </summary>
    public class BgmPlayer : MonoBehaviour
    {
        // 【変更ポイント】音量（0〜1）。叫び声が聞こえにくいときは下げる
        const float Volume = 0.5f;

        AudioSource source;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var go = new GameObject(nameof(BgmPlayer));
            DontDestroyOnLoad(go);
            go.AddComponent<BgmPlayer>();
        }

        // 【変更ポイント】シーン名 → 曲（Audio/Resources のファイル名）。無いシーンでは止める
        static string ClipFor(string scene) => scene switch
        {
            "CharacterMake" => "bgm_title", // タイトル
            "Forest" => "bgm_title",        // 広場
            "Greeting" => "bgm_battle",     // バトル
            _ => null,                      // Recording など（録音に BGM が入らないように止める）
        };

        void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.loop = true;
            source.volume = Volume;
            source.playOnAwake = false;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            var name = ClipFor(scene.name);
            if (name == null) { source.Stop(); return; }
            if (source.isPlaying && source.clip != null && source.clip.name == name) return; // 同じ曲なら続ける
            source.clip = Resources.Load<AudioClip>(name);
            if (source.clip == null) { Debug.LogWarning($"[Bgm] 曲が見つからない：{name}"); return; }
            source.Play();
        }
    }
}

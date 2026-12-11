using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Bgm
{
    /// <summary>
    /// BGM と効果音（担当：けんじ）。
    /// - シーンに合わせて曲をループ再生する。バトルは決着したら勝ち／負けの曲に変える。
    /// - 画面をタッチ（クリック）したら効果音を鳴らす。
    /// アプリ起動時に自動で作られ、シーンが変わっても消えない（シーンに置かなくてよい）。
    /// </summary>
    public class BgmPlayer : MonoBehaviour
    {
        // 【変更ポイント】音量（0〜1）。叫び声が聞こえにくいときは下げる
        const float Volume = 0.25f;
        public const float SeVolume = 0.56f;   // ボタンの音（0.8 から 3 割下げた。オープニングのスタートの音もこれ）

        const string BattleScene = "Greeting";
        const string RecordingScene = "Recording"; // 録音に音が入らないよう、BGM も効果音も鳴らさない

        AudioSource source;   // BGM
        AudioSource seSource; // 効果音
        AudioClip tapClip;
        string sceneName;
        BattleDirector director; // バトルの進み具合を見るだけ（らいとのコードは変えない）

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
            BattleScene => "bgm_battle",    // バトル（決着後は bgm_win / bgm_lose）
            _ => null,                      // Recording など（録音に BGM が入らないように止める）
        };

        // 【変更ポイント】曲ごとの音量（0〜1）。書いていない曲は Volume
        static float VolumeFor(string clip) => clip switch
        {
            "bgm_battle" => 0.25f, // バトル：叫び声を聞かせたいので小さめ
            "bgm_win" => 0.25f,    // 勝ち
            "bgm_lose" => 0.25f,   // 負け
            _ => Volume,
        };

        void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.loop = true;
            source.volume = Volume;
            source.playOnAwake = false;

            seSource = gameObject.AddComponent<AudioSource>();
            seSource.volume = SeVolume;
            seSource.playOnAwake = false;
            tapClip = Resources.Load<AudioClip>("se_tap");

            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            sceneName = scene.name;
            director = null;
            Play(ClipFor(sceneName));
        }

        void Update()
        {
            // タッチ（スマホ）・クリック（PC）した瞬間に効果音
            var pointer = Pointer.current;
            // オープニング（イハ）の間は、タップの音の代わりにスタートの音を TitleScreen が鳴らす
            if (pointer != null && pointer.press.wasPressedThisFrame && sceneName != RecordingScene && tapClip != null && !TitleScreen.Showing)
                seSource.PlayOneShot(tapClip);

            // バトル：決着（Step 4）したら勝ち／負けの曲。やり直し・次の相手ではバトルの曲に戻す
            if (sceneName == BattleScene)
            {
                if (director == null) director = FindFirstObjectByType<BattleDirector>();
                if (director != null) Play(director.Step >= 4 && director.Battle != null
                    ? (Won(director.Battle) ? "bgm_win" : "bgm_lose")
                    : "bgm_battle");
            }
        }

        // BattleDirector と同じ判定
        static bool Won(BattleData b) => string.IsNullOrEmpty(b.winner_id)
            ? b.me.total >= b.opponent.total
            : b.winner_id == b.me.user_id;

        void Play(string name)
        {
            if (name == null) { source.Stop(); return; }
            if (source.isPlaying && source.clip != null && source.clip.name == name) return; // 同じ曲なら続ける
            source.clip = Resources.Load<AudioClip>(name);
            if (source.clip == null) { Debug.LogWarning($"[Bgm] 曲が見つからない：{name}"); return; }
            source.volume = VolumeFor(name);
            source.Play();
        }
    }
}

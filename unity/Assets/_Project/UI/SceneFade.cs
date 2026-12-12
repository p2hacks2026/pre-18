using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// 担当：イハ。シーンを切りかえる時の演出。
// アイコンの形の穴が回りながら閉じてまっ暗 → 次のシーン → 穴が開いて明るくなる。
//   SceneFade.Load("名前")                 LoadScene の代わり
//   SceneFade.Load("名前", keepDark: true) 移ったあとも暗いまま（準備できたら Reveal）
//   yield return SceneFade.Conceal()       シーンはそのままで暗くする
//   yield return SceneFade.Reveal()        暗いところから明るくする
public class SceneFade : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】
    const float OutSec = 1.1f;       // 閉じるまで
    const float HoldSec = 0.15f;     // まっ暗で待つ
    const float InSec = 0.8f;        // 開くまで
    const float StartSize = 1.5f;    // 一番大きい時の穴（1 = 画面の長い辺）
    const float Turns = 1.25f;       // 閉じる間に回る回数
    const float AppearSec = 0.15f;   // 黒が出てくるまで
    const float MaxDarkSec = 30f;    // これ以上暗いままなら自分で明るくする
    static readonly Color Dark = Color.black;
    const string MaskName = "SceneFadeMask";   // Resources の画像。穴の所だけ透明
    // ===================================================================

    static SceneFade instance;
    Texture2D mask;
    float size;
    float angle;
    float alpha;
    bool holding;
    float holdSince;

    public static bool Busy { get; private set; }

    // Domain Reload をオフにしていると static が前の Play から残るので、毎回戻す
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Busy = false;
        instance = null;
    }

    static SceneFade Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject(nameof(SceneFade));
                DontDestroyOnLoad(go);
                instance = go.AddComponent<SceneFade>();
                instance.mask = Resources.Load<Texture2D>(MaskName);
            }
            return instance;
        }
    }

    public static void Load(string scene, bool keepDark = false)
    {
        if (Busy) return;
        Instance.StartCoroutine(instance.Play(scene, keepDark));
    }

    public static IEnumerator Conceal()
    {
        var fade = Instance;
        if (fade.holding || Busy) yield break;
        fade.StartCoroutine(fade.Out(true));
        while (!fade.holding) yield return null;
    }

    public static IEnumerator Reveal()
    {
        var fade = Instance;
        fade.StopAllCoroutines();
        fade.StartCoroutine(fade.In());
        while (Busy) yield return null;
    }

    IEnumerator Play(string scene, bool keepDark)
    {
        yield return Out(false);
        yield return new WaitForSecondsRealtime(HoldSec);

        var loading = SceneManager.LoadSceneAsync(scene);
        while (loading != null && !loading.isDone) yield return null;
        yield return null;   // 新しいシーンの最初のフレームを待つ

        if (keepDark) Hold();
        else yield return In();
    }

    IEnumerator Out(bool hold)
    {
        Busy = true;
        holding = false;
        float elapsed = 0f;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / OutSec)
        {
            elapsed += Time.unscaledDeltaTime;
            float k = Smooth(t);
            size = StartSize * (1f - k * k);   // 後半で一気に小さく
            angle = Turns * 360f * k;
            alpha = AppearSec > 0f ? Mathf.Clamp01(elapsed / AppearSec) : 1f;
            yield return null;
        }
        size = 0f;
        alpha = 1f;
        if (hold) Hold();
    }

    void Hold()
    {
        holding = true;
        holdSince = Time.unscaledTime;
        size = 0f;
        alpha = 1f;
    }

    // Out の逆回し
    IEnumerator In()
    {
        Busy = true;
        holding = false;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / InSec)
        {
            float k = Smooth(1f - t);
            size = StartSize * (1f - k * k);
            angle = -Turns * 360f * k;
            alpha = Mathf.Clamp01((1f - t) / 0.2f);   // 最後に黒を消す
            yield return null;
        }
        Busy = false;
    }

    static float Smooth(float t) => t * t * (3f - 2f * t);

    void Update()
    {
        if (holding && Time.unscaledTime - holdSince > MaxDarkSec) StartCoroutine(In());
    }

    void OnGUI()
    {
        if (!Busy) return;
        GUI.depth = -10000;
        var screen = new Rect(0, 0, Screen.width, Screen.height);
        GUI.color = new Color(Dark.r, Dark.g, Dark.b, alpha);

        float s = Mathf.Max(Screen.width, Screen.height) * size;
        if (mask == null || s < 2f)
        {
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
        }
        else
        {
            // 穴の画像と、そのまわりの黒い板 4 枚をまとめて回す（回しても角が空かない）
            var center = new Vector2(Screen.width / 2f, Screen.height / 2f);
            float far = Mathf.Max(Screen.width, Screen.height) * 4f + s;
            var hole = new Rect(center.x - s / 2f, center.y - s / 2f, s, s);
            const float overlap = 0.5f;   // すき間が見えないように少し重ねる

            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, center);
            GUI.DrawTexture(hole, mask, ScaleMode.StretchToFill, true);
            GUI.DrawTexture(new Rect(center.x - far, center.y - far, far * 2f, far - s / 2f + overlap), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(center.x - far, hole.yMax - overlap, far * 2f, far), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(center.x - far, hole.y, far - s / 2f + overlap, s), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(hole.xMax - overlap, hole.y, far, s), Texture2D.whiteTexture);
            GUI.matrix = matrix;
        }
        GUI.color = Color.white;
        GUI.Button(screen, GUIContent.none, GUIStyle.none);   // 演出中は下のボタンを押させない
    }
}

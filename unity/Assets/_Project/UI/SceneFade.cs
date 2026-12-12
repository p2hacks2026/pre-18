using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// 担当：イハ。画面（シーン）を切り替える時の演出。
// 画面がアイコン（叫ぶ 2 人）の形にくりぬかれ、白いところからだけゲームが見える。ほかはまっ黒。
// その形が回りながら小さくなって消える（まっ暗）→ 次の画面へ → 形が回りながら大きくなって、明るくもどる。
// 使い方：
//   SceneFade.Load("名前")                  … SceneManager.LoadScene の代わり。演出をはさんで移る
//   SceneFade.Load("名前", keepDark: true)  … 移った後もまっ暗のまま待つ（準備ができたら Reveal を呼ぶ）
//   yield return SceneFade.Conceal();        … シーンを変えずに、まっ暗にする（そのまま待つ）
//   yield return SceneFade.Reveal();         … まっ暗なところから、形が大きくなって明るくもどる
// シーンには置かない（最初に呼ばれた時に自分で作り、画面が変わっても消えない）。
public class SceneFade : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】演出の長さと動き
    // ===================================================================
    const float OutSec = 1.1f;          // くりぬいた形が回りながら小さくなって、まっ暗になるまで（秒）
    const float HoldSec = 0.15f;        // まっ暗なまま待つ時間（秒）
    const float InSec = 0.8f;           // 形が大きくなって明るくもどるまで（秒）
    const float StartSize = 1.5f;       // いちばん大きい時の形の大きさ（画面の長い方の辺に対して。1 = 画面いっぱい）
    const float Turns = 1.25f;          // 小さくなる間に回る回数（1 = 1 回転）
    const float AppearSec = 0.15f;      // 最初に黒いところが出てくるまで（秒。0 だといきなり出る）
    const float MaxDarkSec = 30f;       // keepDark / Conceal のまま、これより長く待ったら自分で明るくする（止まったままにしない）
    static readonly Color Dark = Color.black;   // 暗転の色
    const string MaskName = "SceneFadeMask";    // くりぬく形の画像（Resources フォルダ。黒くて、穴のところだけ透明）
    // ===================================================================

    static SceneFade instance;
    Texture2D mask;
    float size;         // 0〜StartSize（画面の長い方の辺に対して）
    float angle;        // 度
    float alpha;        // 黒いところの濃さ 0〜1
    bool holding;       // まっ暗のまま待っている
    float holdSince;

    public static bool Busy { get; private set; }

    // エディタで Domain Reload がオフだと、static の値が前の Play から残る。
    // 切りかえの途中で Play を止めると Busy が true のままになり、次から移れなくなるので、Play のたびに戻す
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

    // 演出をはさんで、その名前のシーンへ移る（演出中にもう一度呼ばれても無視する）
    public static void Load(string scene, bool keepDark = false)
    {
        if (Busy) return;
        Instance.StartCoroutine(instance.Play(scene, keepDark));
    }

    // シーンを変えずに、まっ暗にする（まっ暗になったら終わる。そのまま暗いまま待つ）
    public static IEnumerator Conceal()
    {
        var self = Instance;
        if (self.holding) yield break;
        if (Busy) yield break;                                              // シーンを移っている最中
        self.StartCoroutine(self.Out(true));
        while (!self.holding) yield return null;
    }

    // まっ暗なところから、形が回りながら大きくなって明るくもどる（もどり終わったら終わる）
    public static IEnumerator Reveal()
    {
        var self = Instance;
        self.StopAllCoroutines();
        self.StartCoroutine(self.In());                                     // 最初の 1 コマで、すぐまっ暗になる
        while (Busy) yield return null;
    }

    static float Smooth(float t) => t * t * (3 - 2 * t);

    IEnumerator Play(string scene, bool keepDark)
    {
        yield return Out(false);
        yield return new WaitForSecondsRealtime(HoldSec);
        var loading = SceneManager.LoadSceneAsync(scene);                   // まっ暗なうちに、次のシーンを読みこむ
        while (loading != null && !loading.isDone) yield return null;
        yield return null;                                                  // 新しい画面の最初の 1 コマを待つ
        if (keepDark) Hold();
        else yield return In();
    }

    // 形が回りながら小さくなって、まっ暗になる
    IEnumerator Out(bool hold)
    {
        Busy = true;
        holding = false;
        float elapsed = 0;
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / OutSec)
        {
            elapsed += Time.unscaledDeltaTime;
            float k = Smooth(t);
            size = StartSize * (1 - k * k);                                 // 後半で一気に小さく
            angle = Turns * 360f * k;
            alpha = AppearSec > 0 ? Mathf.Clamp01(elapsed / AppearSec) : 1;
            yield return null;
        }
        size = 0; alpha = 1;
        if (hold) Hold();
    }

    void Hold()
    {
        holding = true;
        holdSince = Time.unscaledTime;
        size = 0; alpha = 1;
    }

    // 形が回りながら大きくなって、明るくもどる（Out の逆回し）
    IEnumerator In()
    {
        Busy = true;
        holding = false;
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / InSec)
        {
            float k = Smooth(1 - t);
            size = StartSize * (1 - k * k);
            angle = -Turns * 360f * k;
            alpha = Mathf.Clamp01((1 - t) / 0.2f);                          // 最後の 2 割で黒いところを消す
            yield return null;
        }
        Busy = false;
    }

    void Update()
    {
        if (holding && Time.unscaledTime - holdSince > MaxDarkSec) StartCoroutine(In());
    }

    void OnGUI()
    {
        if (!Busy) return;
        GUI.depth = -10000;                                                 // ほかの OnGUI（メニューなど）より上に描く
        var screen = new Rect(0, 0, Screen.width, Screen.height);
        GUI.color = new Color(Dark.r, Dark.g, Dark.b, alpha);
        float s = Mathf.Max(Screen.width, Screen.height) * size;
        if (mask == null || s < 2)
        {
            GUI.DrawTexture(screen, Texture2D.whiteTexture);                // 形が無い（小さすぎる）時は、全部まっ黒
        }
        else
        {
            // くりぬいた形と、そのまわり 4 方向の黒い板を、いっしょに回す（回しても画面の角が空かない）
            var c = new Vector2(Screen.width / 2f, Screen.height / 2f);
            float far = Mathf.Max(Screen.width, Screen.height) * 4 + s;
            var r = new Rect(c.x - s / 2, c.y - s / 2, s, s);
            var keep = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, c);
            GUI.DrawTexture(r, mask, ScaleMode.StretchToFill, true);
            const float o = 0.5f;                                           // すき間が出ないよう、少し重ねる
            GUI.DrawTexture(new Rect(c.x - far, c.y - far, far * 2, far - s / 2 + o), Texture2D.whiteTexture);   // 上
            GUI.DrawTexture(new Rect(c.x - far, r.yMax - o, far * 2, far), Texture2D.whiteTexture);             // 下
            GUI.DrawTexture(new Rect(c.x - far, r.y, far - s / 2 + o, s), Texture2D.whiteTexture);              // 左
            GUI.DrawTexture(new Rect(r.xMax - o, r.y, far, s), Texture2D.whiteTexture);                        // 右
            GUI.matrix = keep;
        }
        GUI.color = Color.white;
        GUI.Button(screen, GUIContent.none, GUIStyle.none);                 // 演出中は、下のボタンを押せないようにする
    }
}

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

// 担当：イハ。すれちがった瞬間の「乱入者あらわる！」演出。終わったらバトル演出に移る。
// BattleDirector（らいと）が、シーンを移る前に BattleNotice.Show(移る処理) を呼ぶ。
// 流れ：赤く点滅 → 警告の帯が上下から入る → 文字がドンと出る → バトルへ。
// 座標はすべて「画面の高さを 400、左上を (0, 0)」とした値。
// shortcut: OnGUI の仮の見た目。全体UIが決まったら作り替える
public class BattleNotice : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】文字。{name} は相手の名前に置きかわる
    const string Title = "乱入者あらわる！";
    const string SubTitle = "{name} が勝負をしかけてきた！";
    const string UnknownName = "なぞの挑戦者";   // 名前が取れなかった時

    // 【変更ポイント】長さ（秒）
    const float TotalSec = 2.2f;   // 全体の長さ。これが過ぎるとバトルへ
    const float FlashSec = 0.5f;   // 赤い点滅の長さ
    const int FlashCount = 2;      // 点滅の回数
    const float SlideSec = 0.25f;  // 帯が入ってくる時間
    const float TitleAtSec = 0.45f; // 文字が出る時刻

    // 【変更ポイント】色
    static readonly Color FlashColor = new Color(1f, 0f, 0f, 0.55f);   // 点滅の赤
    static readonly Color DimColor = new Color(0f, 0f, 0f, 0.6f);      // 文字の後ろの暗さ
    static readonly Color StripeA = new Color(1f, 0.85f, 0f);          // 帯のしま（黄）
    static readonly Color StripeB = new Color(0.1f, 0.1f, 0.1f);       // 帯のしま（黒）
    static readonly Color TitleColor = new Color(1f, 0.9f, 0.1f);      // 大きい文字
    static readonly Color SubColor = Color.white;                      // 小さい文字

    // 【変更ポイント】大きさ
    const int TitleSize = 64;      // 大きい文字
    const int SubSize = 26;        // 小さい文字
    const float StripeHeight = 36f; // 帯の太さ
    const float StripeWidth = 30f;  // しま1本の幅
    const float StripeSpeed = 120f; // しまが流れる速さ
    // ===================================================================

    static BattleNotice current;
    static string lastPassedId;   // 一番新しくすれちがった相手（名前を出すため）
    Action then;
    float time;
    string otherName = "";

    // すれちがいの知らせを聞いて、相手を覚えておく（BattleDirector を変えずに名前を出すため）
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Subscribe()
    {
        Passing.PassingSender.OnPassed -= Remember;
        Passing.PassingSender.OnPassed += Remember;
    }

    static void Remember(string[] ids)
    {
        if (ids.Length > 0) lastPassedId = ids[0];
    }

    // 出している間にまた呼ばれたら何もしない（相手は BattleDirector の順番待ちに入っている）
    public static void Show(Action then)
    {
        if (current != null) return;
        var go = new GameObject(nameof(BattleNotice));
        DontDestroyOnLoad(go);
        current = go.AddComponent<BattleNotice>();
        current.then = then;
    }

    IEnumerator Start()
    {
        StartCoroutine(LoadName());
        while (time < TotalSec)
        {
            time += Time.unscaledDeltaTime;
            yield return null;
        }
        Destroy(gameObject);
        then?.Invoke();
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    // 演出の最中に名前を取る（取れなければ UnknownName）
    IEnumerator LoadName()
    {
        yield return null; // OnPassed の他の受け手より先に呼ばれた時のため、1フレーム待ってから読む
        if (string.IsNullOrEmpty(lastPassedId) || UserSession.ServerUrl == "") yield break;
        using var request = UnityWebRequest.Get($"{UserSession.ServerUrl}/users/{lastPassedId}");
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 2;
        yield return request.SendWebRequest();
        if (request.result == UnityWebRequest.Result.Success)
            otherName = JsonUtility.FromJson<UserName>(request.downloadHandler.text).name;
    }

    [Serializable] class UserName { public string name; }

    void OnGUI()
    {
        GUI.depth = -100; // 広場などの UI より手前に描く
        var safe = Screen.safeArea;
        float scale = safe.height / 400f;
        GUI.matrix = Matrix4x4.identity;
        var full = new Rect(0, 0, Screen.width, Screen.height);

        // 1. 赤い点滅（画面いっぱい）
        if (time < FlashSec)
            Fill(full, FlashColor * new Color(1, 1, 1, Mathf.Abs(Mathf.Sin(time / FlashSec * FlashCount * Mathf.PI))));

        GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax, 0), Quaternion.identity, new Vector3(scale, scale, 1));
        float width = safe.width / scale;

        // 2. 警告の帯（上下から入ってくる）と、間の暗い帯
        float slide = Mathf.Clamp01((time - FlashSec * 0.5f) / SlideSec);
        if (slide <= 0f) return;
        float top = Mathf.Lerp(-StripeHeight, 110f, slide);
        float bottom = Mathf.Lerp(400f, 290f - StripeHeight, slide);
        Fill(new Rect(0, top + StripeHeight, width, bottom - top - StripeHeight), DimColor * new Color(1, 1, 1, slide));
        Stripes(top, width, 1f);
        Stripes(bottom, width, -1f);

        // 3. 文字（少し大きい所から縮んで止まる）
        if (time < TitleAtSec) return;
        float pop = Mathf.Lerp(1.6f, 1f, Mathf.Clamp01((time - TitleAtSec) / 0.15f));
        var title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(TitleSize * pop) };
        title.normal.textColor = title.hover.textColor = title.active.textColor = TitleColor;
        GUI.Label(new Rect(0, 140, width, 90), Title, title);
        var sub = new GUIStyle(title) { fontSize = SubSize };
        sub.normal.textColor = sub.hover.textColor = sub.active.textColor = SubColor;
        GUI.Label(new Rect(0, 225, width, 40), SubTitle.Replace("{name}", otherName != "" ? otherName : UnknownName), sub);
    }

    // しま模様の帯。direction で流れる向きを変える
    void Stripes(float y, float width, float direction)
    {
        float offset = Mathf.Repeat(time * StripeSpeed * direction, StripeWidth * 2);
        for (float x = offset - StripeWidth * 2; x < width; x += StripeWidth * 2)
        {
            Fill(new Rect(x, y, StripeWidth, StripeHeight), StripeA);
            Fill(new Rect(x + StripeWidth, y, StripeWidth, StripeHeight), StripeB);
        }
    }

    static void Fill(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }
}

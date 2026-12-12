using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

// 担当：イハ。すれちがった瞬間の「乱入者あらわる！」演出。終わったらバトルへ。
// ガシャーンと画面が割れる → 赤く点滅 → 警告の帯 → 文字をたたきつける → バトルへ
// 座標は画面の高さを 400 にした値。ひびは ScreenCrack、音は BattleNoticeSound。
// shortcut: OnGUI の仮の見た目。全体UIが決まったら作り替える
public class BattleNotice : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】
    const string Title = "乱入者あらわる！";
    const string SubTitle = "{name} が勝負をしかけてきた！";
    const string UnknownName = "なぞの挑戦者";

    const float TotalSec = 2.6f;
    const float FlashSec = 0.5f;    // 赤い点滅
    const int FlashCount = 2;
    const float BandSec = 0.25f;    // 帯が入りはじめる時間と、入りきるまでの時間
    const float TitleSec = 0.45f;   // 文字が出る時間
    const float ShakePower = 14f;
    const bool UseCrack = true;

    static readonly Color FlashColor = new Color(1f, 0f, 0f, 0.55f);
    static readonly Color DimColor = new Color(0f, 0f, 0f, 0.6f);
    static readonly Color Yellow = new Color(1f, 0.85f, 0f);
    static readonly Color Black = new Color(0.1f, 0.1f, 0.1f);
    static readonly Color TitleColor = new Color(1f, 0.9f, 0.1f);

    const int TitleSize = 64;
    const int SubSize = 26;
    const float StripeHeight = 36f;
    const float StripeWidth = 30f;
    const float StripeSpeed = 120f;
    // ===================================================================

    static BattleNotice current;
    static string lastPassedId;

    Action then;
    string otherName = "";
    float time;
    readonly ScreenCrack crack = new ScreenCrack();

    // then：終わったらやること（バトルへ移る処理）。name が空ならサーバーから取る
    public static void Show(Action then, string name = "")
    {
        if (current != null) return;   // 出している間は重ねない
        var go = new GameObject(nameof(BattleNotice));
        DontDestroyOnLoad(go);
        current = go.AddComponent<BattleNotice>();
        current.then = then;
        current.otherName = name ?? "";
    }

    // すれちがった相手を覚えておく（名前を出すため）
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Listen()
    {
        Passing.PassingSender.OnPassed -= OnPassed;
        Passing.PassingSender.OnPassed += OnPassed;
    }

    static void OnPassed(string[] ids)
    {
        if (ids.Length > 0) lastPassedId = ids[0];
    }

    IEnumerator Start()
    {
        StartCoroutine(LoadName());

        var speaker = gameObject.AddComponent<AudioSource>();
        speaker.PlayOneShot(BattleNoticeSound.Crash, BattleNoticeSound.CrashVolume);
        speaker.PlayOneShot(BattleNoticeSound.Alarm(TotalSec, TitleSec), BattleNoticeSound.AlarmVolume);

        if (UseCrack) crack.Break(Screen.safeArea.width / Screen.safeArea.height * 400f);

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

    IEnumerator LoadName()
    {
        yield return null;   // OnPassed がこっちより後に呼ばれることがあるので 1 フレーム待つ
        if (otherName != "" || string.IsNullOrEmpty(lastPassedId) || UserSession.ServerUrl == "") yield break;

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
        GUI.depth = -100;
        var full = new Rect(0, 0, Screen.width, Screen.height);

        GUI.matrix = Matrix4x4.identity;
        if (time < FlashSec)
        {
            float blink = Mathf.Abs(Mathf.Sin(time / FlashSec * FlashCount * Mathf.PI));
            Fill(full, FlashColor * new Color(1, 1, 1, blink));
        }
        if (time < 0.12f) Fill(full, new Color(1, 1, 1, 0.8f * (1f - time / 0.12f)));   // 割れた瞬間の白い光

        var safe = Screen.safeArea;
        float scale = safe.height / 400f;
        Vector2 shake = Shake() * scale;
        GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x + shake.x, Screen.height - safe.yMax + shake.y, 0), Quaternion.identity, new Vector3(scale, scale, 1));
        float width = safe.width / scale;

        crack.Draw(time, TotalSec);
        DrawBands(width);
        DrawTitle(width);
    }

    // 割れた時と文字が出た時に大きくゆれて、すぐおさまる
    Vector2 Shake()
    {
        float power = Mathf.Exp(-time * 9f);
        if (time > TitleSec) power = Mathf.Max(power, 0.8f * Mathf.Exp(-(time - TitleSec) * 10f));
        return new Vector2(Mathf.Sin(time * 91f), Mathf.Cos(time * 77f)) * ShakePower * power;
    }

    void DrawBands(float width)
    {
        float slide = Mathf.Clamp01((time - BandSec) / BandSec);
        if (slide <= 0f) return;

        float top = Mathf.Lerp(-StripeHeight, 110f, slide);
        float bottom = Mathf.Lerp(400f, 290f - StripeHeight, slide);
        Fill(new Rect(0, top + StripeHeight, width, bottom - top - StripeHeight), DimColor * new Color(1, 1, 1, slide));
        DrawStripes(top, width, 1f);
        DrawStripes(bottom, width, -1f);
    }

    void DrawStripes(float y, float width, float direction)
    {
        float offset = Mathf.Repeat(time * StripeSpeed * direction, StripeWidth * 2);
        for (float x = offset - StripeWidth * 2; x < width; x += StripeWidth * 2)
        {
            Fill(new Rect(x, y, StripeWidth, StripeHeight), Yellow);
            Fill(new Rect(x + StripeWidth, y, StripeWidth, StripeHeight), Black);
        }
    }

    void DrawTitle(float width)
    {
        float t = time - TitleSec;
        if (t < 0f) return;

        if (t < 0.1f) Fill(new Rect(-20, 0, width + 40, 400), new Color(1, 1, 1, 0.5f * (1f - t / 0.1f)));

        float pop = Mathf.Lerp(2.4f, 1f, t / 0.1f);   // 大きいところから一気に縮める
        GUI.Label(new Rect(0, 140, width, 90), Title, Style(Mathf.RoundToInt(TitleSize * pop), TitleColor));
        string name = otherName != "" ? otherName : UnknownName;
        GUI.Label(new Rect(0, 225, width, 40), SubTitle.Replace("{name}", name), Style(SubSize, Color.white));
    }

    static GUIStyle Style(int size, Color color)
    {
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = size };
        style.normal.textColor = color;
        return style;
    }

    public static void Fill(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }
}

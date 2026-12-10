using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// 担当：らいと。バトルの進行とカメラ。文字の表示は BattleView。
// 遭遇 → 自分の技 → 相手の技 → 点数 → 勝者と戦いのキロク。
// データは、すれちがいの相手の対戦結果（GET /battles）。無ければ Inspector の dummy。
public class BattleDirector : MonoBehaviour
{
    public GameObject model;   // Humanoid のキャラ（mii_temp）
    public BattleData dummy = new BattleData
    {
        story = "あいての声が大きすぎて、らいとの前髪が勝手に勝利のポーズを決めた。",
        me = new BattleData.Fighter { name = "らいと", move_name = "紅蓮双掌波", rank = "B", level = 62, spirit = 18, luck = 4, total = 84 },
        opponent = new BattleData.Fighter { name = "あいて", move_name = "なぞの叫び", rank = "A", level = 71, spirit = 6, luck = -3, total = 74 },
    };

    // BattleView が読む
    public string Title { get; private set; } = "";
    public string Caption { get; private set; } = "";
    public float Black { get; private set; }     // 暗転の濃さ 0〜1
    public BattleData Battle { get; private set; }
    public int Step { get; private set; }        // 0 まだ / 1 レベル / 2 ＋気合 / 3 ＋運と合計 / 4 勝者とキロク
    public bool Finished { get; private set; }
    public bool HasNext => pending.Count > 0;
    public bool CanClose => !string.IsNullOrEmpty(returnScene);

    const string SceneName = "Greeting";
    const float Spread = 1.6f;      // 中央から左右への距離
    const float MinTurnSec = 2f;    // 声が取れなくても、この秒数は見せる

    static readonly Queue<string> pending = new Queue<string>(); // まだ見せていない相手の user_id
    static string returnScene;                                   // 演出の後に戻るシーン

    ShoutCharacter left, right;
    Vector3 cameraPosition, cameraTarget;
    string otherId;                 // 今見せている相手（すれちがいで届いた時だけ）

    // すれちがいは、どの画面にいても受け取る
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Subscribe()
    {
        pending.Clear();
        returnScene = null;
        Passing.PassingSender.OnPassed -= Enqueue;
        Passing.PassingSender.OnPassed += Enqueue;
    }

    static void Enqueue(string[] userIds)
    {
        foreach (var id in userIds) pending.Enqueue(id);
        var active = SceneManager.GetActiveScene().name;
        if (active == SceneName) return; // 今の演出の後に「次へ」で見せる
        if (!Application.CanStreamedLevelBeLoaded(SceneName))
        {
            Debug.LogWarning("[Battle] Greeting シーンが Build Settings に無いので、演出を出せません");
            return;
        }
        returnScene = active;
        SceneManager.LoadScene(SceneName);
    }

    void Start()
    {
        if (pending.Count > 0) Next();
        else Replay();
    }

    public void Next()
    {
        otherId = pending.Dequeue();
        Replay();
    }

    public void Replay()
    {
        StopAllCoroutines();
        foreach (var c in new[] { left, right }) if (c != null) c.userId = ""; // 途中でやめた番の分
        StartCoroutine(Show());
    }

    public void Close()
    {
        var scene = returnScene;
        returnScene = null;
        SceneManager.LoadScene(scene);
    }

    IEnumerator Show()
    {
        Finished = false;
        Step = 0;
        Battle = null;
        Title = Caption = "";

        // 相手：すれちがいで届いた人。無ければ dummy に入れた user_id（確認用）
        var myId = otherId != null ? Read("DebugUserId") : dummy.me.user_id;
        var other = otherId ?? dummy.opponent.user_id;
        if (string.IsNullOrEmpty(myId) || string.IsNullOrEmpty(other))
        {
            if (otherId != null) { Fail("自分の user_id がありません"); yield break; }
            yield return Run(dummy);
            yield break;
        }

        Black = 1f;
        Title = "！";
        var url = $"{Read("ServerUrl").TrimEnd('/')}/battles/{myId}/{other}";
        for (int i = 0; i < 10; i++) // 戦いのキロクを作成中（pending）なら、少し待って取り直す
        {
            using var request = UnityWebRequest.Get(url);
            request.SetRequestHeader("ngrok-skip-browser-warning", "true");
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[Battle] {request.error}");
                break;
            }
            var battle = JsonUtility.FromJson<BattleData>(request.downloadHandler.text);
            if (battle.status == "ready") { yield return Run(battle); yield break; }
            yield return new WaitForSeconds(1f);
        }
        Fail("対戦結果を取れませんでした");
    }

    void Fail(string message)
    {
        Black = 0f;
        Title = message;
        Finished = true;
    }

    static string Read(string name)
    {
        var asset = Resources.Load<TextAsset>(name); // shortcut: PassingSender と同じ仮の読み方。UserSession ができたら差し替える
        return asset == null ? "" : asset.text.Trim();
    }

    IEnumerator Run(BattleData battle)
    {
        Battle = battle;
        if (left == null)
        {
            left = Spawn(-Spread, 135f, new Color(0.35f, 0.6f, 1f));
            right = Spawn(Spread, 225f, new Color(1f, 0.4f, 0.35f));
        }

        // 遭遇：暗転して「！」
        Black = 1f;
        Title = "！";
        Wide();
        Snap();
        yield return new WaitForSeconds(1.2f);
        Title = "";
        for (float t = 0; t < 0.4f; t += Time.deltaTime) { Black = 1f - t / 0.4f; yield return null; }
        Black = 0f;
        yield return new WaitForSeconds(0.8f);

        yield return Turn(left, battle.me, -Spread);
        yield return Turn(right, battle.opponent, Spread);

        // 点数：レベル → ＋気合 → ＋運
        Wide();
        yield return new WaitForSeconds(0.5f);
        for (Step = 1; Step < 4; Step++) yield return new WaitForSeconds(1.2f);

        // 決着と戦いのキロク（Step は 4）
        bool won = string.IsNullOrEmpty(battle.winner_id) ? battle.me.total >= battle.opponent.total
                                                          : battle.winner_id == battle.me.user_id;
        Title = $"{(won ? battle.me : battle.opponent).name} の勝ち！";
        Focus(won ? -Spread : Spread);
        Finished = true;
    }

    IEnumerator Turn(ShoutCharacter character, BattleData.Fighter fighter, float x)
    {
        Focus(x);
        Caption = fighter.name;
        Title = fighter.move_name;
        yield return new WaitForSeconds(0.6f);

        // userId は番の間だけ入れる（同じ人どうしでも、片方だけ動く）
        character.userId = fighter.user_id;
        float start = Time.time;
        bool done = false;
        if (string.IsNullOrEmpty(fighter.user_id)) done = true;
        else ShoutPlayer.Play(fighter.user_id, () => done = true);
        while (!done || Time.time - start < MinTurnSec) yield return null;
        character.userId = "";

        Title = Caption = "";
        yield return new WaitForSeconds(0.3f);
    }

    ShoutCharacter Spawn(float x, float yaw, Color color)
    {
        var go = Instantiate(model, new Vector3(x, 0, 0), Quaternion.Euler(0, yaw, 0));
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            foreach (var m in r.materials)
                if (!m.name.StartsWith("eye") && !m.name.StartsWith("brow")) m.color = color; // 色を選ぶ機能ができるまで固定
        return go.AddComponent<ShoutCharacter>();
    }

    void Wide() { cameraPosition = new Vector3(0, 1.5f, -5f); cameraTarget = new Vector3(0, 1.1f, 0); }
    void Focus(float x) { cameraPosition = new Vector3(x * 0.5f, 1.4f, -3.2f); cameraTarget = new Vector3(x, 1.15f, 0); }

    void Snap()
    {
        var cam = Camera.main.transform;
        cam.position = cameraPosition;
        cam.LookAt(cameraTarget);
    }

    void LateUpdate()
    {
        if (left == null) return;
        var cam = Camera.main.transform;
        float k = 1f - Mathf.Exp(-6f * Time.deltaTime); // なめらかに寄る
        cam.position = Vector3.Lerp(cam.position, cameraPosition, k);
        cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(cameraTarget - cameraPosition), k);
    }
}

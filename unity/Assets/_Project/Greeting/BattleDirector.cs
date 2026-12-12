using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// 担当：らいと。バトルの進行とカメラ。文字の表示は BattleView。
// 遭遇 → 自分の技 → 相手の技 → 激突（点数が出るたびに押し合う）→ 勝者と戦いのキロク。
// データは、すれちがいの相手の対戦結果（GET /battles）。無ければ Inspector の dummy。
public class BattleDirector : MonoBehaviour
{
    public GameObject model;   // Humanoid のキャラ（mii_temp）
    public Material effectMaterial;   // 技の色を塗る Unlit のマテリアル
    public BattleData dummy = new BattleData
    {
        story = "あいての声が大きすぎて、らいとの前髪が勝手に勝利のポーズを決めた。",
        me = new BattleData.Fighter { name = "らいと", move_name = "紅蓮双掌波", effect = "beam", rank = "B", level = 62, spirit = 18, luck = 4, total = 84 },
        opponent = new BattleData.Fighter { name = "あいて", move_name = "なぞの叫び", effect = "wave", rank = "A", level = 71, spirit = 6, luck = -3, total = 74 },
    };

    // BattleView が読む
    public string Title { get; private set; } = "";
    public string Caption { get; private set; } = "";
    public float Black { get; private set; }     // 暗転の濃さ 0〜1
    public float Flash { get; private set; }     // 白い光の濃さ 0〜1
    public BattleData Battle { get; private set; }
    public BattleData.Fighter Shouting { get; private set; } // 技名を出している人（フォントを選ぶ）
    public int Step { get; private set; }        // 0 まだ / 1 レベル / 2 ＋気合 / 3 ＋運と合計 / 4 勝者とキロク
    public bool Finished { get; private set; }
    public bool HasNext => pending.Count > 0;
    public bool CanClose => !string.IsNullOrEmpty(returnScene);

    const string SceneName = "Greeting";
    const float Spread = 1.6f;      // 中央から左右への距離
    const float MinTurnSec = 2f;    // 声が取れなくても、この秒数は見せる
    static readonly Color LeftColor = new Color(0.35f, 0.6f, 1f), RightColor = new Color(1f, 0.4f, 0.35f); // 色が取れない時

    static readonly Queue<string> pending = new Queue<string>(); // まだ見せていない相手の user_id
    static string returnScene;                                   // 演出の後に戻るシーン

    ShoutCharacter left, right;

    // 手元の光とポーズ（イハ）。番が終わっても光を持ったまま、相手の番の間もためている。設定は BattlePoseSettings
    class Charger
    {
        public ShoutCharacter who;
        public BattlePoser poser;
        public SkillEffect orb;
        public float size;
        public bool growing;     // 自分の番で、光が大きくなっている間
        Transform handL, handR;

        public Vector3 Hands
        {
            get
            {
                if (handL == null)
                {
                    var animator = who.GetComponent<Animator>();
                    handL = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                    handR = animator.GetBoneTransform(HumanBodyBones.RightHand);
                }
                return (handL.position + handR.position) * 0.5f;
            }
        }
    }
    Charger leftCharge, rightCharge;
    Vector3 cameraPosition, cameraTarget, cameraBase;
    float shake;                    // カメラの揺れの大きさ
    readonly List<SkillEffect> effects = new List<SkillEffect>();
    string otherId;                 // 今見せている相手（すれちがいで届いた時だけ）
    Color leftColor, rightColor;    // 本人が登録時に選んだ色

    // すれちがいは、どの画面にいても受け取る
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Subscribe()
    {
        pending.Clear();
        returnScene = null;
        Passing.PassingSender.OnPassed -= Enqueue;
        Passing.PassingSender.OnPassed += Enqueue;
    }

    // ログなどから、選んだ相手と順に戦う（イハ）。すれちがいのお知らせは出さずにすぐ移る
    public static void Open(string[] userIds)
    {
        foreach (var id in userIds) pending.Enqueue(id);
        returnScene = SceneManager.GetActiveScene().name;
        SceneFade.Load(SceneName, keepDark: true); // 暗いまま移り、バトルの準備ができたら開く（イハ）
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
        BattleNotice.Show(() => SceneFade.Load(SceneName, keepDark: true)); // お知らせを出してから、暗いまま移る（イハ）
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
        SceneFade.Load(scene);
    }

    IEnumerator Show()
    {
        if (left != null) yield return SceneFade.Conceal(); // 「次へ」「もう一度」の時も、暗転をはさむ（イハ）
        Finished = false;
        Step = 0;
        Battle = null;
        ResetStage();
        Title = Caption = "";

        // 相手：すれちがいで届いた人。無ければ dummy に入れた user_id（確認用）
        var myId = otherId != null ? UserSession.UserId : dummy.me.user_id;
        var other = otherId ?? dummy.opponent.user_id;
        if (string.IsNullOrEmpty(myId) || string.IsNullOrEmpty(other))
        {
            if (otherId != null) { Fail("自分の user_id がありません"); yield break; }
            yield return Run(dummy);
            yield break;
        }

        Black = 1f;
        var url = $"{UserSession.ServerUrl}/battles/{myId}/{other}";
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
        StartCoroutine(SceneFade.Reveal()); // 暗いままにしない（イハ）
        Title = message;
        Finished = true;
    }

    IEnumerator Run(BattleData battle)
    {
        Battle = battle;
        Black = 1f;
        leftColor = LeftColor;
        rightColor = RightColor;
        Face leftFace = null, rightFace = null; // 取れない時は、モデルの顔のまま
        yield return LoadLook(battle.me.user_id, c => leftColor = c, f => leftFace = f);
        yield return LoadLook(battle.opponent.user_id, c => rightColor = c, f => rightFace = f);
        if (left == null)
        {
            left = Spawn(-Spread, 135f);
            right = Spawn(Spread, 225f);
            cameraBase = Camera.main.transform.position;
        }
        left.Tint(leftColor);
        right.Tint(rightColor);
        left.SetFace(leftFace);
        right.SetFace(rightFace);
        leftCharge = NewCharger(left, battle.me.effect, leftColor);
        rightCharge = NewCharger(right, battle.opponent.effect, rightColor);

        // 遭遇：暗転が回りながら開いて、2 人が見える（イハ：前の「！」は SceneFade の演出に置きかえた）
        Wide();
        Snap();
        Black = 0f;
        yield return SceneFade.Reveal();
        yield return new WaitForSeconds(0.5f);

        yield return Turn(leftCharge, battle.me, -Spread);
        yield return Turn(rightCharge, battle.opponent, Spread);

        bool won = string.IsNullOrEmpty(battle.winner_id) ? battle.me.total >= battle.opponent.total
                                                          : battle.winner_id == battle.me.user_id;
        yield return Clash(battle, won);

        // 決着と戦いのキロク（Step は 4）
        var winner = won ? left : right;
        winner.transform.rotation = Quaternion.Euler(0, 180, 0); // 正面を向く
        Step = 4;
        Title = $"{(won ? battle.me : battle.opponent).name} の勝ち！";
        FocusWinner(won ? -Spread : Spread);
        Finished = true;
    }

    // 激突：横から映す。点数が出るたびに、ぶつかる位置が押し合って動く
    IEnumerator Clash(BattleData battle, bool won)
    {
        left.transform.rotation = Quaternion.Euler(0, 90, 0);    // 向かい合う
        right.transform.rotation = Quaternion.Euler(0, 270, 0);
        Wide();
        yield return new WaitForSeconds(0.6f);

        // ためていた光を放って、発射のポーズになる（イハ）
        ClearEffects();
        leftCharge.orb = rightCharge.orb = null;
        leftCharge.poser.Set(BattlePoser.State.Fire);
        rightCharge.poser.Set(BattlePoser.State.Fire);

        var a = new Vector3(-Spread + 0.4f, 1.05f, 0);
        var b = new Vector3(Spread - 0.4f, 1.05f, 0);
        var mine = NewEffect(battle.me.effect, leftColor);
        var theirs = NewEffect(battle.opponent.effect, rightColor);
        var core = NewEffect("bullet", Color.yellow); // ぶつかっている所の光
        float x = 0f;
        void Draw(float tipA, float tipB, float coreSize)
        {
            mine.Fire(a, new Vector3(tipA, a.y, 0));
            theirs.Fire(b, new Vector3(tipB, b.y, 0));
            core.Charge(new Vector3(tipA, a.y, 0), coreSize);
        }

        for (float t = 0; t < 0.4f; t += Time.deltaTime)
        {
            Draw(Mathf.Lerp(a.x, 0, t / 0.4f), Mathf.Lerp(b.x, 0, t / 0.4f), 0f);
            yield return null;
        }
        Impact(1f, 0.2f);

        var me = battle.me;
        var you = battle.opponent;
        for (int step = 1; step <= 3; step++)
        {
            Step = step;
            float p = me.level + (step >= 2 ? me.spirit : 0) + (step >= 3 ? me.luck : 0);
            float q = you.level + (step >= 2 ? you.spirit : 0) + (step >= 3 ? you.luck : 0);
            float target = Mathf.Clamp((p - q) / Mathf.Max(p + q, 1f) * 5f, -0.8f, 0.8f); // 強い方が押し込む
            float from = x;
            for (float t = 0; t < 1.2f; t += Time.deltaTime)
            {
                x = Mathf.Lerp(from, target, t / 0.4f) + 0.05f * Mathf.Sin(Time.time * 25f);
                shake = Mathf.Max(shake, 0.04f);
                Draw(x, x, 0.65f);
                yield return null;
            }
        }

        // 押し切る
        float end = won ? b.x : a.x, start = x;
        for (float t = 0; t < 0.35f; t += Time.deltaTime)
        {
            x = Mathf.Lerp(start, end, t / 0.35f);
            Draw(x, x, 0.8f);
            yield return null;
        }
        Impact(1f, 0.35f);
        ClearEffects();
        leftCharge.poser.Set(BattlePoser.State.None);   // 撃ち終わったら立ち姿にもどる（イハ）
        rightCharge.poser.Set(BattlePoser.State.None);

        // 負けた方が吹き飛ぶ
        var loser = (won ? right : left).transform;
        var home = loser.position;
        float side = Mathf.Sign(home.x);
        for (float t = 0; t < 0.9f; t += Time.deltaTime)
        {
            loser.position = home + new Vector3(side * 5f * t, 5f * t - 4f * t * t, 0);
            loser.rotation = Quaternion.Euler(0, side > 0 ? 270 : 90, 0) * Quaternion.Euler(-500f * t, 0, 0);
            yield return null;
        }
    }

    SkillEffect NewEffect(string kind, Color color)
    {
        var effect = new SkillEffect(kind, effectMaterial, color);
        effects.Add(effect);
        return effect;
    }

    void ClearEffects()
    {
        foreach (var e in effects) e.Destroy();
        effects.Clear();
    }

    void Impact(float flash, float power) { Flash = flash; shake = power; }

    // 「もう一度」の前に、技を消してキャラを元の位置に戻す
    void ResetStage()
    {
        ClearEffects();
        Shouting = null;
        Flash = shake = 0f;
        foreach (var c in new[] { leftCharge, rightCharge })
            if (c != null) { c.orb = null; c.poser.Set(BattlePoser.State.None); }
        leftCharge = rightCharge = null;
        if (left == null) return;
        left.transform.SetPositionAndRotation(new Vector3(-Spread, 0, 0), Quaternion.Euler(0, 135f, 0));
        right.transform.SetPositionAndRotation(new Vector3(Spread, 0, 0), Quaternion.Euler(0, 225f, 0));
    }

    // 手元の光とポーズを用意する（イハ）。初めから小さくためている
    Charger NewCharger(ShoutCharacter who, string effect, Color color)
    {
        var poser = who.GetComponent<BattlePoser>();
        if (poser == null) poser = who.gameObject.AddComponent<BattlePoser>();
        poser.effect = effect;   // 技の種類で発射のポーズが変わる（試作。BattlePoseSettings の Fire By Effect）
        var charger = new Charger { who = who, poser = poser, orb = NewEffect(effect, color), size = BattlePoseSettings.Current.idleCharge };
        poser.Set(BattlePoser.State.Charge);
        return charger;
    }

    // 光を毎フレーム手元に描く（イハ）。番の人は大きくなり、ほかの人は今の大きさのまま脈打つ
    void Update()
    {
        var s = BattlePoseSettings.Current;
        foreach (var c in new[] { leftCharge, rightCharge })
        {
            if (c == null || c.orb == null) continue;
            if (c.growing) c.size = Mathf.Min(c.size + s.growPerSec * Time.deltaTime, s.maxCharge);
            bool show = c.growing || s.keepCharge;
            float pulse = c.growing ? 1f : 1f + s.pulse * Mathf.Sin(Time.time * 6f + (c == leftCharge ? 0f : 1.7f));
            c.orb.Charge(c.Hands, show ? c.size * pulse : 0f);
        }
    }

    IEnumerator Turn(Charger charger, BattleData.Fighter fighter, float x)
    {
        var character = charger.who;
        Focus(x);
        Caption = fighter.name;
        Title = fighter.move_name;
        Shouting = fighter;
        yield return new WaitForSeconds(0.6f);

        // userId は番の間だけ入れる（同じ人どうしでも、片方だけ動く）
        character.userId = fighter.user_id;
        float start = Time.time;
        bool done = false;
        if (string.IsNullOrEmpty(fighter.user_id)) done = true;
        else ShoutPlayer.Play(fighter.user_id, () => done = true);
        // 叫んでいる間、手元の光が大きくなる（描くのは Update。光を残さない設定なら、0 から大きくする）
        if (!BattlePoseSettings.Current.keepCharge) charger.size = 0f;
        charger.growing = true;
        while (!done || Time.time - start < MinTurnSec)
        {
            shake = Mathf.Max(shake, Mathf.Min((Time.time - start) * 0.006f, 0.025f));
            yield return null;
        }
        charger.growing = false;
        character.userId = "";
        Impact(0.8f, 0.15f);

        Title = Caption = "";
        Shouting = null;
        yield return new WaitForSeconds(0.3f);
    }

    [System.Serializable] class UserInfo { public string color; public Face avatar; }

    // 取れなければ、仮の色のまま進める
    IEnumerator LoadLook(string userId, System.Action<Color> setColor, System.Action<Face> setFace)
    {
        var server = UserSession.ServerUrl;
        if (server.Length == 0 || string.IsNullOrEmpty(userId)) yield break;
        using var request = UnityWebRequest.Get($"{server}/users/{userId}");
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 5;
        yield return request.SendWebRequest();
        var info = request.result == UnityWebRequest.Result.Success
            ? JsonUtility.FromJson<UserInfo>(request.downloadHandler.text) : null;
        if (info != null) setFace(info.avatar);
        if (info != null && ColorUtility.TryParseHtmlString(info.color, out var color)) setColor(color);
        else Debug.LogWarning($"[Battle] 色を取れませんでした: {request.error ?? "色が未登録"}");
    }

    ShoutCharacter Spawn(float x, float yaw) =>
        Instantiate(model, new Vector3(x, 0, 0), Quaternion.Euler(0, yaw, 0)).AddComponent<ShoutCharacter>();

    void Wide() { cameraPosition = new Vector3(0, 1.5f, -5f); cameraTarget = new Vector3(0, 1.1f, 0); }
    // 勝者は、下の「戦いのキロク」に脚が隠れないように、引いて画面の上寄りに映す
    void FocusWinner(float x) { cameraPosition = new Vector3(x * 0.5f, 1.1f, -4.1f); cameraTarget = new Vector3(x, 0.68f, 0); }
    void Focus(float x) { cameraPosition = new Vector3(x * 0.5f, 1.4f, -3.2f); cameraTarget = new Vector3(x, 1.15f, 0); }

    void Snap()
    {
        var cam = Camera.main.transform;
        cam.position = cameraBase = cameraPosition;
        cam.LookAt(cameraTarget);
    }

    void LateUpdate()
    {
        if (left == null) return;
        var cam = Camera.main.transform;
        float k = 1f - Mathf.Exp(-6f * Time.deltaTime); // なめらかに寄る
        cameraBase = Vector3.Lerp(cameraBase, cameraPosition, k);
        cam.position = cameraBase + Random.insideUnitSphere * shake;
        shake = Mathf.MoveTowards(shake, 0f, 0.6f * Time.deltaTime);
        Flash = Mathf.MoveTowards(Flash, 0f, 3f * Time.deltaTime);
        cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(cameraTarget - cameraPosition), k);
    }
}

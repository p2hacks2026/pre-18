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
    // 演出で足した点数（イハ）：覚醒・がんばれコールなど。点数の箱に 1 行ずつ出し、合計にも足して見せる
    readonly List<(string label, int points)> bonusMe = new List<(string, int)>(), bonusOpponent = new List<(string, int)>();
    public IReadOnlyList<(string label, int points)> BonusLines(bool me) => me ? bonusMe : bonusOpponent;
    public int BonusMe => Sum(bonusMe);
    public int BonusOpponent => Sum(bonusOpponent);
    static int Sum(List<(string label, int points)> lines) { int s = 0; foreach (var l in lines) s += l.points; return s; }

    // 足せる点数。勝ち負けと戦いのキロクの文はサーバーが元の点数で決めているので、負ける人には、勝つ人を超えない分だけ（イハ）
    int Room(bool leftSide, bool won, int want)
    {
        if (leftSide == won) return want;
        int mine = (leftSide ? Battle.me : Battle.opponent).total + (leftSide ? BonusMe : BonusOpponent);
        int other = (leftSide ? Battle.opponent : Battle.me).total + (leftSide ? BonusOpponent : BonusMe);
        return Mathf.Clamp(other - mine - 1, 0, want);
    }

    // 演出を受ける人を決める：押されている方。その人に 1 点も足せないなら、勝つ人（イハ）
    bool PickSide(float x, bool won, int want)
    {
        bool leftSide = x < -0.02f || (Mathf.Abs(x) <= 0.02f && won);
        if (want > 0 && Room(leftSide, won, want) < 1) leftSide = won;
        return leftSide;
    }

    void Grant(bool leftSide, bool won, int want, string label)
    {
        int give = Room(leftSide, won, want);
        if (give > 0) (leftSide ? bonusMe : bonusOpponent).Add((label, give));
    }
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
    readonly BattleAudience audience = new BattleAudience();   // 観客（イハ）
    BattleAura leftAura, rightAura;   // 2 人のオーラ（イハ）。演出で点数を足した人だけ。足した点数が多いほど大きい
    bool auraGone;                    // 負けて吹き飛んだ後は、もう出さない
    readonly BattleAudience island = new BattleAudience();     // 島で応援する人（イハ）。衝撃では吹き飛ばない
    System.Random dice;   // この対戦だけのサイコロ（イハ）。撮り直すまで同じ演出になる。振る順番を変えないこと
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
        local = null;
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

    // サーバーを使わない対戦（イハ：広場のネッシー戦）。「もう一度」でも同じ対戦を見せる
    static BattleData local;

    public static void OpenLocal(BattleData battle)
    {
        local = battle;
        returnScene = SceneManager.GetActiveScene().name;
        SceneFade.Load(SceneName, keepDark: true);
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
        local = null;   // すれちがいの人の番になったら、ネッシー戦は終わり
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
        local = null;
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
        if (local != null) { yield return Run(local); yield break; }   // ネッシー戦（イハ）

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
        bool nessie = NessieBattle.IsNessie(battle);   // ネッシー戦：右はネッシーの見た目。運と演出の加点は無し（イハ）
        if (nessie) NessieBattle.Dress(right); else NessieBattle.Undress(right);
        leftCharge = NewCharger(left, battle.me.effect, leftColor);
        rightCharge = NewCharger(right, battle.opponent.effect, rightColor);

        // ランダムの演出（イハ）：まだ暗いうちに観客を並べる
        dice = BattleExtrasSettings.DiceFor(battle);
        if (BattleExtrasSettings.Current.audience.Roll(dice) && !nessie)
            yield return audience.Spawn(this, model, battle.me.user_id, battle.opponent.user_id);
        if (BattleExtrasSettings.Current.islandShot && BattleExtrasSettings.Current.relayIsland && !nessie)   // 島の人は、がんばれコール・元気を送るの中継で映す（サイコロは振らない）
            yield return island.SpawnIsland(this, model, battle.me.user_id, battle.opponent.user_id);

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
        BattleRelay.Stop();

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
        // 自分が勝つ時だけ、30%の確率で効果音を鳴らす（dice とは別のサイコロ。演出の振り順を変えない）
        if (won && Random.value < 0.3f)
        {
            var clip = Resources.Load<AudioClip>("WinSound");
            if (clip != null)
            {
                var src = new GameObject("WinSound").AddComponent<AudioSource>();
                src.clip = clip; src.spatialBlend = 0f; src.Play();
                Destroy(src.gameObject, clip.length + 0.5f);
            }
        }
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
        float glow = 1f;   // 覚醒した後、ぶつかっている光が大きくなる（イハ）
        var extras = BattleExtrasSettings.Current;
        bool awaken = extras.awaken.Roll(dice);
        bool cheer = extras.cheer.Roll(dice);   // 振る順番を変えると、前に出た演出が変わるので、新しい演出は後ろに足す
        bool genki = extras.genki.Roll(dice);
        bool relay = extras.relay.Roll(dice);
        bool seal = extras.seal.Roll(dice);
        if (NessieBattle.IsNessie(battle)) awaken = cheer = genki = relay = seal = false;   // ネッシー戦は加点なし（サイコロは同じ順に振っておく）
        void Draw(float tipA, float tipB, float coreSize)
        {
            mine.Fire(a, new Vector3(tipA, a.y, 0));
            theirs.Fire(b, new Vector3(tipB, b.y, 0));
            core.Charge(new Vector3(tipA, a.y, 0), coreSize * glow);
            // ぶつかる位置が相手側にあるほど押している（前のめり）、自分側にあるほど押されている（のけぞる）（イハ）
            float pressure = tipA == tipB ? Mathf.Clamp(tipA / 0.8f, -1f, 1f) : 0f;
            leftCharge.poser.push = pressure;
            rightCharge.poser.push = -pressure;
            // 押し合いの派手な効果（イハ）：ぶつかっている間だけ
            if (tipA == tipB && coreSize > 0f && extras.clashFx) { BattleClash.Set(new Vector3(tipA, a.y, 0), pressure); BattleClash.Boost(glow); }
            else BattleClash.Hide();
        }
        if (extras.clashFx) BattleClash.Begin(leftColor, rightColor);

        for (float t = 0; t < 0.4f; t += Time.deltaTime)
        {
            Draw(Mathf.Lerp(a.x, 0, t / 0.4f), Mathf.Lerp(b.x, 0, t / 0.4f), 0f);
            yield return null;
        }
        Impact(1f, 0.2f);

        // カメラ中継（イハ）：上に小さな画面を出して、角度を切りかえながら映す（決着の前まで）
        if (relay)
        {
            var leftHead = left.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
            var rightHead = right.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
            BattleRelay.Shot Face(ShoutCharacter who, Transform head, string name)
            {
                var at = head != null ? head.position : who.transform.position + Vector3.up * 1.5f;
                var front = who.transform.forward;
                return new BattleRelay.Shot(at + front * 0.9f + new Vector3(0f, 0.05f, -0.45f), at + Vector3.up * 0.05f, name);
            }
            BattleRelay.Shot Pick(int i)
            {
                switch (i)
                {
                    case 0: return Face(left, leftHead, battle.me.name);
                    case 1: return new BattleRelay.Shot(new Vector3(x, 0.3f, -2.6f), new Vector3(x, 1.1f, 0f), "激突の現場");   // 下からあおる
                    case 2: return Face(right, rightHead, battle.opponent.name);
                    case 3:
                        var crowd = audience.All;
                        if (crowd.Count > 0)
                        {
                            var fan = crowd[(int)(Time.time / extras.relaySwitchSec) % crowd.Count].transform.position;   // 観客席
                            var toStage = Vector3.ProjectOnPlane(-fan, Vector3.up).normalized;
                            return new BattleRelay.Shot(fan + toStage * 2.2f + Vector3.up * 1.5f, fan + Vector3.up * 1.1f, "観客席");
                        }
                        goto default;
                    default: return new BattleRelay.Shot(new Vector3(0f, 6f, 5f), new Vector3(0f, 1f, 0f), "上空から");
                }
            }
            BattleRelay.Play(Pick, 5);
        }

        var me = battle.me;
        var you = battle.opponent;
        for (int step = 1; step <= 3; step++)
        {
            if (step == 1 && seal) yield return Seal();       // ランダムの演出（イハ）
            if (step == 2 && cheer) yield return Cheer();
            if (step == 3 && genki) yield return Genki();
            if (step == 3 && awaken) yield return Awaken();
            Step = step;
            float p = me.level + (step >= 2 ? me.spirit : 0) + (step >= 3 ? me.luck : 0) + BonusMe;
            float q = you.level + (step >= 2 ? you.spirit : 0) + (step >= 3 ? you.luck : 0) + BonusOpponent;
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

        // 現地からの中継（イハ）：会場で応援している観客（いなければ bot）を映す。左上に LIVE、映った人の声を一斉に。
        // Relay Island がオンなら、前の「島から」（広場で島に置いた人）
        IEnumerator IslandShot(bool raise, bool leftSide)
        {
            if (!extras.islandShot) yield break;
            var crowd = extras.relayIsland ? island : audience;
            if (!extras.relayIsland && !audience.Any) audience.SpawnMobs(model);
            if (!crowd.Any) yield break;
            var keepPosition = cameraPosition;
            var keepTarget = cameraTarget;
            if (raise) crowd.Give(extras.islandSec + 0.5f);   // 元気の時は、両手を上げて送る
            // かたまりのまん中と広さを測って、人が少ない（せまい）ほど寄る
            // 会場の観客は、応援される人の側（左右）のかたまり。島の人は、いちばん集まっている所
            var group = extras.relayIsland ? crowd.All.FindAll(f => (f.transform.position - crowd.Focus).sqrMagnitude < 36f)
                                           : crowd.All.FindAll(f => (f.transform.position.x < 0f) == leftSide);
            if (group.Count == 0) group = crowd.All;
            var focus = Vector3.zero;
            foreach (var f in group) focus += f.transform.position;
            focus = group.Count > 0 ? focus / group.Count : crowd.Focus;
            float spread = 0f;
            foreach (var f in group) spread = Mathf.Max(spread, Vector3.ProjectOnPlane(f.transform.position - focus, Vector3.up).magnitude);
            float distance = Mathf.Clamp(extras.islandCameraNear + spread * 1.3f, extras.islandCameraNear, extras.islandCameraDistance);
            var toStage = Vector3.ProjectOnPlane(-focus, Vector3.up).normalized;   // みんな会場の方を向いているので、会場の側から映す
            if (toStage.sqrMagnitude < 0.01f) toStage = Vector3.back;
            cameraTarget = focus + Vector3.up * 1.0f;
            cameraPosition = focus + toStage * distance + Vector3.up * (0.6f + distance * 0.2f);   // 寄るほど目の高さに近づける
            Snap();
            Flash = 0.5f;
            BattleFanCutIn.Live(group, extras.islandLabel, extras.islandSec);
            for (float t = 0; t < extras.islandSec; t += Time.deltaTime)
            {
                Draw(x, x, 0.65f);
                shake = 0f;
                yield return null;
            }
            cameraPosition = keepPosition;
            cameraTarget = keepTarget;
            Snap();
        }

        // がんばれコール（イハ）：押されている方（五分なら勝つ方）を、みんなが応援する。カメラを引いて観客も入れる。勝ち負けは変わらない
        IEnumerator Cheer()
        {
            bool leftSide = PickSide(x, won, extras.cheerBonus);
            yield return IslandShot(false, leftSide);
            var fighter = leftSide ? battle.me : battle.opponent;
            int before = leftSide ? BonusMe : BonusOpponent;
            Grant(leftSide, won, extras.cheerBonus, "応援");
            int given = (leftSide ? BonusMe : BonusOpponent) - before;
            var keepPosition = cameraPosition;
            var keepTarget = cameraTarget;

            var words = new string[extras.cheerWords.Length];
            for (int i = 0; i < words.Length; i++) words[i] = string.Format(extras.cheerWords[i], fighter.name);
            cameraTarget = new Vector3(0f, 1.2f, 0f);
            cameraPosition = new Vector3(0f, 2.4f, -8.5f);   // 観客まで入るように引く
            Snap();
            Flash = 0.4f;
            bool bubbles = extras.cheerBubbles || !extras.fanCutIn;
            BattleCheer.Play(extras.cheerTitle, string.Format(extras.cheerSub, fighter.name, given), words, leftSide ? leftColor : rightColor, extras.cheerSec);
            for (float t = 0; t < extras.cheerSec; t += Time.deltaTime)
            {
                Draw(x, x, 0.65f);
                shake = 0f;
                yield return null;
            }
            cameraPosition = keepPosition;
            cameraTarget = keepTarget;
            Snap();
            Impact(0.5f, 0.15f);
        }

        // 元気を送る（イハ）：押されている方（五分なら勝つ方）が両手を上げ、観客と画面のはしから光が集まって頭の上に大きな玉ができる。
        // 最後に玉を激突の所へ投げこむ。勝ち負けは変わらない
        IEnumerator Genki()
        {
            bool leftSide = PickSide(x, won, extras.genkiBonus);
            yield return IslandShot(true, leftSide);
            var who = leftSide ? left : right;
            var charger = leftSide ? leftCharge : rightCharge;
            var fighter = leftSide ? battle.me : battle.opponent;
            var color = leftSide ? leftColor : rightColor;
            int before = leftSide ? BonusMe : BonusOpponent;
            Grant(leftSide, won, extras.genkiBonus, "元気");
            int given = (leftSide ? BonusMe : BonusOpponent) - before;
            var keepPosition = cameraPosition;
            var keepTarget = cameraTarget;

            float top = who.transform.position.y + 1.6f;
            foreach (var r in who.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
            var orbAt = new Vector3(who.transform.position.x, top + extras.genkiHeight, 0f);
            var orb = NewEffect(fighter.effect, Color.Lerp(color, Color.white, 0.35f));

            // 足元から玉のてっぺんまで、元気を受ける人の全身と玉が入るように引く。
            // 上の見出しと下の文字（画面の上下 2 割ずつ）にかからないよう、まん中の 6 割に収める。少し下から見上げる
            float bottom = who.transform.position.y - 0.1f;
            float topOfOrb = orbAt.y + extras.genkiSize * 0.6f;
            float tan = Mathf.Tan(Camera.main.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tall = (topOfOrb - bottom) / 0.6f;
            float centerX = who.transform.position.x * 0.3f;   // 元気を受ける人の側に少し寄せる
            float wide = (Spread + Mathf.Abs(centerX) + 0.8f) * 2f / Mathf.Max(Camera.main.aspect, 0.5f);   // 相手も横に入るように
            float distance = Mathf.Max(tall, wide) / (2f * tan);
            var middle = new Vector3(centerX, (bottom + topOfOrb) * 0.5f, 0f);
            cameraTarget = middle;
            cameraPosition = middle + new Vector3(0f, -0.15f * distance, -distance);
            Snap();
            charger.poser.Set(BattlePoser.State.Raise);
            var sources = audience.Give(extras.genkiSec);
            BattleGenki.Play(extras.genkiTitle, string.Format(extras.genkiSub, fighter.name, given), color, extras.genkiSec, orbAt, sources, extras.genkiLights);
            for (float t = 0; t < extras.genkiSec; t += Time.deltaTime)
            {
                float k = t / extras.genkiSec;
                float size = Mathf.Lerp(0.08f, extras.genkiSize, Mathf.SmoothStep(0f, 1f, k)) * (1f + 0.05f * Mathf.Sin(Time.time * 18f));
                orb.Charge(orbAt, size);
                Draw(x, x, 0.65f);
                shake = Mathf.Lerp(0f, 0.05f, k);   // 大きくなるほど地面がゆれる
                yield return null;
            }

            // 投げこむ：玉が激突の所へ飛んで、吸いこまれる
            charger.poser.Set(BattlePoser.State.Fire);
            var hit = new Vector3(x, 1.05f, 0f);
            for (float t = 0; t < 0.45f; t += Time.deltaTime)
            {
                float k = t / 0.45f;
                var at = Vector3.Lerp(orbAt, hit, k * k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.4f;
                orb.Charge(at, Mathf.Lerp(extras.genkiSize, extras.genkiSize * 0.6f, k));
                Draw(x, x, 0.65f);
                yield return null;
            }
            orb.Charge(hit, 0f);
            glow *= 1.3f;
            cameraPosition = keepPosition;
            cameraTarget = keepTarget;
            Snap();
            Impact(1f, 0.25f);
        }

        // 覚醒カットイン（イハ）：押されている方（五分なら勝つ方）の顔に寄って帯と文字を出し、叫びをもう一度流す。勝ち負けは変わらない
        // 謎の封印（イハ）：押されている方（五分なら勝つ方）の体に魔法陣が重なり、割れて、カットインで封印が解ける。大きなオーラをまとう。勝ち負けは変わらない
        IEnumerator Seal()
        {
            bool leftSide = PickSide(x, won, extras.sealBonus);
            var who = leftSide ? left : right;
            var fighter = leftSide ? battle.me : battle.opponent;
            var color = leftSide ? leftColor : rightColor;
            int before = leftSide ? BonusMe : BonusOpponent;
            Grant(leftSide, won, extras.sealBonus, "封印");
            int given = (leftSide ? BonusMe : BonusOpponent) - before;
            var keepPosition = cameraPosition;
            var keepTarget = cameraTarget;

            // 全身が入るように、正面ななめから寄る
            var body = who.transform.position + Vector3.up * 1f;
            cameraTarget = body;
            cameraPosition = body + who.transform.forward * 1.2f + new Vector3(0f, 0.3f, -3.2f);
            Snap();
            BattleSeal.Play(who.transform, color, extras.sealSec);
            for (float t = 0; t < extras.sealSec; t += Time.deltaTime)
            {
                Draw(x, x, 0.65f);
                shake = t > extras.sealSec * 0.7f ? 0.03f : 0f;   // 割れる前に地面がふるえる
                yield return null;
            }

            // 割れる：白く光って、オーラをまとい、カットイン
            Impact(1f, 0.25f);
            // オーラは、足した点数（＋封印）の分だけ Update で大きくなる
            BattleCutIn.Play(extras.sealText, string.Format(extras.sealSub, fighter.name, given), color, extras.sealCutSec);
            for (float t = 0; t < extras.sealCutSec; t += Time.deltaTime)
            {
                Draw(x, x, 0.65f);
                shake = 0f;
                yield return null;
            }
            cameraPosition = keepPosition;
            cameraTarget = keepTarget;
            Snap();
            glow *= 1.15f;
            Impact(0.6f, 0.15f);
        }

        IEnumerator Awaken()
        {
            bool leftSide = PickSide(x, won, extras.awakenBonus);
            Grant(leftSide, won, extras.awakenBonus, "覚醒");
            var who = leftSide ? left : right;
            var fighter = leftSide ? battle.me : battle.opponent;
            var head = who.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
            var forward = who.transform.forward;   // 相手の方
            var keepPosition = cameraPosition;
            var keepTarget = cameraTarget;

            // 叫びをもう一度（声と動き）。動いている間は、発射のポーズより叫びの動きが先になる
            bool done = !extras.awakenReplay || string.IsNullOrEmpty(fighter.user_id);
            if (!done)
            {
                who.userId = fighter.user_id;
                ShoutPlayer.Play(fighter.user_id, () => done = true);
            }

            // 顔のななめ前（カメラ側）から寄る。前に出した腕で顔が隠れないよう、横に回りこむ。寄っている間は揺らさない
            // 頭の骨は首の付け根にあるので、見た目の頭のてっぺんはモデルの大きさから取る。
            // 頭全体が、上の黒い帯と下の色の帯の間（画面の上から 14〜64%）に収まる距離と向きにする
            float top = head.position.y;
            foreach (var r in who.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
            float headHeight = Mathf.Max(top - head.position.y, 0.15f) * 1.15f;
            var face = new Vector3(head.position.x, head.position.y + headHeight * 0.5f, head.position.z);
            float tan = Mathf.Tan(Camera.main.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float distance = Mathf.Clamp(headHeight / (2f * tan * 0.45f), 0.6f, 3f);
            float view = 2f * distance * tan;   // その距離で画面に入る高さ
            Flash = 0.9f;
            cameraTarget = face - Vector3.up * (view * 0.11f);   // 顔を画面のまん中より少し上（39%）に出す
            cameraPosition = face + (forward * 0.55f + new Vector3(0f, 0.08f, -0.75f)).normalized * distance;
            Snap();
            shake = 0f;
            BattleCutIn.Play(extras.awakenText, string.Format(extras.awakenSub, fighter.name), leftSide ? leftColor : rightColor, extras.awakenSec);
            for (float t = 0; t < extras.awakenSec; t += Time.deltaTime)
            {
                Draw(x, x, 0.65f);
                shake = 0f;
                yield return null;
            }

            // 叫びの続きは、全身が入るように引いて見せる
            var body = who.transform.position + Vector3.up * 0.95f;
            cameraTarget = body;
            cameraPosition = body + forward * 1.4f + new Vector3(0f, 0.25f, -2.1f);
            Snap();
            glow = extras.awakenGlow;
            Impact(0.6f, 0.1f);
            while (!done)
            {
                Draw(x, x, 0.65f);
                yield return null;
            }
            who.userId = "";

            cameraPosition = keepPosition;
            cameraTarget = keepTarget;
            Snap();
            Impact(1f, 0.3f);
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
        BattleClash.End();
        leftCharge.poser.Set(BattlePoser.State.None);   // 撃ち終わったら立ち姿にもどる（イハ）
        rightCharge.poser.Set(BattlePoser.State.None);

        // 負けた方が吹き飛ぶ
        var loser = (won ? right : left).transform;
        var home = loser.position;
        float side = Mathf.Sign(home.x);
        BattleBoom.Spawn(home + Vector3.up * 1f, won ? rightColor : leftColor, 1.3f);   // アニメ調の爆発（イハ）
        var loserAura = won ? rightAura : leftAura;   // 負けた人のオーラは、爆発で消える
        if (loserAura != null) Destroy(loserAura.gameObject);
        auraGone = true;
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

    void Impact(float flash, float power)
    {
        Flash = flash;
        shake = power;
        audience.Hit(power);   // 観客がよろける・吹き飛ぶ（イハ）
    }

    // 「もう一度」の前に、技を消してキャラを元の位置に戻す
    void ResetStage()
    {
        ClearEffects();
        BattleCutIn.Stop();
        BattleCheer.Stop();
        BattleGenki.Stop();
        BattleFanCutIn.Stop();
        BattleRelay.Stop();
        BattleSeal.Stop();
        BattleClash.End();
        if (leftAura != null) Destroy(leftAura.gameObject);
        if (rightAura != null) Destroy(rightAura.gameObject);
        leftAura = rightAura = null;
        auraGone = false;
        audience.Clear();
        island.Clear();
        bonusMe.Clear();
        bonusOpponent.Clear();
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
        // オーラの大きさ：足した点数が多いほど大きい（イハ）
        var extras = BattleExtrasSettings.Current;
        // 点数を足した人にだけ出す（ふつうはオーラなし）
        if (extras.aura && !auraGone && left != null && right != null)
        {
            if (BonusMe > 0 && leftAura == null) leftAura = BattleAura.Attach(left, leftColor, extras.auraBase);
            if (BonusOpponent > 0 && rightAura == null) rightAura = BattleAura.Attach(right, rightColor, extras.auraBase);
        }
        if (leftAura != null) leftAura.Resize(Mathf.Min(extras.auraMax, extras.auraBase + BonusMe * extras.auraPerPoint));
        if (rightAura != null) rightAura.Resize(Mathf.Min(extras.auraMax, extras.auraBase + BonusOpponent * extras.auraPerPoint));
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
        if (Battle != null && fighter == Battle.opponent && NessieBattle.IsNessie(Battle)) NessieBattle.Roar(character.transform);   // ネッシーの「ボォォォ」（イハ）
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

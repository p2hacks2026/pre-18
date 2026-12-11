using System.Collections.Generic;
using UnityEngine;

// 担当：イハ。広場の人（すれちがった人・オープニングの村人）を、置いた場所のまわりで歩き回らせる。
// ・ときどき立ち止まる
// ・近くの人の所へ歩いていき、向き合って会話する（頭の上にふきだし）
// ・Locked（タップで固定）の間はその場から動かない。話しかけられたら、その場で向きだけ変えて話す
// ・叫んでいる間（ShoutCharacter.Playing）は止まる
// 使い方：PlazaWalker.Attach(キャラ, 置いた場所, 歩き回る広さ)
public class PlazaWalker : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】
    // ===================================================================
    const float WalkSpeed = 1.4f;       // 歩く速さ（m/秒）
    const float TalkChance = 0.4f;      // 立ち止まった後、会話しに行く割合（0〜1）
    const float TalkRange = 7f;         // 会話しに行く相手を探す広さ（m）
    const float TalkDistance = 1.3f;    // 会話する時の 2 人の間（m）
    const float ApproachLimit = 8f;     // 相手の所へ行くのに、これ以上かかったらやめる（秒）
    static readonly Vector2 WaitSec = new Vector2(1f, 4f);   // 立ち止まる長さ（秒）
    static readonly Vector2 TalkSec = new Vector2(4f, 8f);   // 会話の長さ（秒）
    static readonly string[] Words = { "やあ！", "へえ〜", "それな", "♪", "！？", "なるほど", "いいね！", "えっ", "ふふ", "まじ？" };
    // ===================================================================

    public static readonly List<PlazaWalker> All = new List<PlazaWalker>();

    public Vector3 Home { get; private set; }   // 置いた場所（ここを中心に歩き回る）
    public float Radius = 4f;                   // 歩き回る広さ（m）
    public bool Locked;                         // タップで固定した（その場から動かない）

    Animator animator;
    ShoutCharacter shout;
    Vector3 target;
    float wait;
    PlazaWalker partner;     // 会話の相手
    bool leader, talking;    // leader：話しかけに行った方。talking：向き合って話している
    float talkLeft, approachTime, wordLeft;
    string word = "";

    static Font font;
    static PlayerController player;

    // キャラに付けて、歩く動きを使えるようにする
    public static PlazaWalker Attach(GameObject body, Vector3 home, float radius)
    {
        var animator = body.GetComponent<Animator>();
        var controller = Resources.Load<RuntimeAnimatorController>("PlayerAnimator");
        if (animator != null && controller != null)
        {
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.SetBool("Grounded", true);
            animator.SetFloat("MotionSpeed", 1f);
        }
        var walker = body.GetComponent<PlazaWalker>();
        if (walker == null) walker = body.AddComponent<PlazaWalker>();
        walker.Radius = radius;
        walker.SetHome(home);
        return walker;
    }

    // 置いた場所を変える（ドラッグで置き直した・固定した時）
    public void SetHome(Vector3 home)
    {
        Home = home;
        target = home;
        EndTalk();
        wait = Random.Range(WaitSec.x, WaitSec.y);
    }

    void Awake()
    {
        animator = GetComponent<Animator>();
        shout = GetComponent<ShoutCharacter>();
        if (font == null) font = Resources.Load<Font>("Fonts/MochiyPopOne-Regular");
        Home = target = transform.position;
        wait = Random.Range(0.5f, WaitSec.y);
    }

    void OnEnable() => All.Add(this);

    void OnDisable()
    {
        All.Remove(this);
        EndTalk();
        if (animator != null && animator.runtimeAnimatorController != null) animator.SetFloat("Speed", 0f);
    }

    void Update()
    {
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        bool shouting = shout != null && shout.Playing;

        if (partner != null) { Talk(shouting); return; }
        if (Locked || shouting) { Stop(); return; }
        if (wait > 0)
        {
            wait -= Time.deltaTime;
            Stop();
            if (wait <= 0) Decide();
            return;
        }
        switch (Step(target))
        {
            case 1: wait = Random.Range(WaitSec.x, WaitSec.y); break;   // 着いた：立ち止まる
            case -1: wait = 0.4f; break;                                // 進めない：少し止まってから、別の所へ
        }
    }

    // 立ち止まった後に、次にすることを決める
    void Decide()
    {
        if (Random.value < TalkChance && FindPartner()) return;
        if (!Ground(Home, Radius, out target)) target = Home;
    }

    bool FindPartner()
    {
        PlazaWalker best = null;
        float nearest = TalkRange;
        foreach (var other in All)
        {
            if (other == this || other.partner != null) continue;
            var d = other.transform.position - transform.position;
            if (Mathf.Abs(d.y) > 1f || d.magnitude >= nearest) continue;
            nearest = d.magnitude; best = other;
        }
        if (best == null) return false;
        partner = best; best.partner = this;
        leader = true; best.leader = false;
        talking = best.talking = false;
        approachTime = 0;
        return true;
    }

    void Talk(bool shouting)
    {
        if (partner == null) return;
        var toPartner = partner.transform.position - transform.position; toPartner.y = 0;

        if (!talking)
        {
            if (!leader) { Stop(); Face(toPartner); return; }   // 話しかけられた方は、来るのを待つ
            if (Locked) { EndTalk(); return; }
            approachTime += Time.deltaTime;
            var spot = partner.transform.position - toPartner.normalized * TalkDistance;
            int result = shouting ? 0 : Step(spot);
            if (shouting) Stop();
            if (result == 1 || toPartner.magnitude <= TalkDistance + 0.2f)
            {
                float sec = Random.Range(TalkSec.x, TalkSec.y);
                talking = partner.talking = true;
                talkLeft = partner.talkLeft = sec;
                wordLeft = 0.2f; partner.wordLeft = 1.1f;   // 話しかけた方から話す
            }
            else if (result == -1 || approachTime > ApproachLimit) EndTalk();
            return;
        }

        // 向き合って話す
        Stop();
        Face(toPartner);
        talkLeft -= Time.deltaTime;
        wordLeft -= Time.deltaTime;
        if (wordLeft <= 0)
        {
            word = word == "" ? Words[Random.Range(0, Words.Length)] : "";
            wordLeft = word != "" ? 1.3f : Random.Range(0.6f, 1.6f);
        }
        if (leader && talkLeft <= 0) EndTalk();
    }

    void EndTalk()
    {
        if (partner != null)
        {
            var p = partner;
            partner = null;
            p.partner = null;
            p.talking = false;
            p.word = "";
            p.wait = Random.Range(WaitSec.x, WaitSec.y);
        }
        talking = false;
        word = "";
        wait = Random.Range(WaitSec.x, WaitSec.y);
    }

    // ===================================================================
    //  歩く
    // ===================================================================

    // dest へ 1 フレーム分進む。1 = 着いた、0 = 進んでいる、-1 = 進めない（段差・物・水）
    int Step(Vector3 dest)
    {
        var pos = transform.position;
        var to = dest - pos; to.y = 0;
        if (to.magnitude < 0.25f) { Stop(); return 1; }
        var dir = to.normalized;
        var next = pos + dir * Mathf.Min(WalkSpeed * Time.deltaTime, to.magnitude);
        if (!Stand(pos + dir * 0.4f, pos.y, 0.5f, out _) || !Stand(next, pos.y, 0.5f, out var ground)) { Stop(); return -1; }
        transform.SetPositionAndRotation(ground, Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 360f * Time.deltaTime));
        Speed(WalkSpeed);
        return 0;
    }

    void Stop() => Speed(0f);

    void Speed(float v)
    {
        if (animator != null && animator.runtimeAnimatorController != null) animator.SetFloat("Speed", v, 0.15f, Time.deltaTime);
    }

    void Face(Vector3 dir)
    {
        if (dir.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 240f * Time.deltaTime);
    }

    // around のまわり radius の中で、立てる地面を探す（高さが Home から大きく変わる所はだめ）
    bool Ground(Vector3 around, float radius, out Vector3 point)
    {
        for (int k = 0; k < 20; k++)
        {
            var p = Random.insideUnitCircle * radius;
            if (Stand(around + new Vector3(p.x, 0f, p.y), Home.y, 1.2f, out point)) return true;
        }
        point = around;
        return false;
    }

    // at の真下が、人が立てる地面か（平ら・高さの差が maxStep 以内・物にぶつからない）
    public static bool Stand(Vector3 at, float level, float maxStep, out Vector3 point)
    {
        point = at;
        float nearest = float.MaxValue; var normal = Vector3.zero; bool found = false;
        foreach (var hit in Physics.RaycastAll(new Ray(new Vector3(at.x, level + 6f, at.z), Vector3.down), 40f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= nearest || IsPerson(hit.transform)) continue;
            nearest = hit.distance; point = hit.point; normal = hit.normal; found = true;
        }
        return found && normal.y > 0.7f && Mathf.Abs(point.y - level) <= maxStep
            && !Physics.CheckCapsule(point + Vector3.up * 0.6f, point + Vector3.up * 1.6f, 0.35f, ~0, QueryTriggerInteraction.Ignore);
    }

    static bool IsPerson(Transform t)
    {
        if (player != null && t.IsChildOf(player.transform)) return true;
        foreach (var w in All) if (t.IsChildOf(w.transform)) return true;
        return false;
    }

    // ===================================================================
    //  頭の上：会話のふきだし・固定のピン
    // ===================================================================

    void OnGUI()
    {
        if (word == "" && !Locked) return;
        var cam = Camera.main;
        if (cam == null) return;
        var head = cam.WorldToScreenPoint(transform.position + Vector3.up * 2.1f);
        if (head.z <= 0 || head.z > 30f) return;
        float k = Screen.safeArea.height / 400f * Mathf.Clamp(10f / head.z, 0.6f, 1.4f);   // 遠いほど小さく
        var at = new Vector2(head.x, Screen.height - head.y);

        if (word != "")
        {
            var style = new GUIStyle { font = font, fontSize = Mathf.RoundToInt(13 * k), alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = new Color32(0x38, 0x23, 0x13, 0xFF);
            var size = style.CalcSize(new GUIContent(word));
            var box = new Rect(at.x - size.x / 2 - 8 * k, at.y - size.y - 14 * k, size.x + 16 * k, size.y + 6 * k);
            var line = new Color32(0x38, 0x23, 0x13, 0xFF);
            GUI.DrawTexture(new Rect(box.x - 2 * k, box.y - 2 * k, box.width + 4 * k, box.height + 4 * k), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, line, 0, (box.height + 4 * k) / 2);
            GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Color.white, 0, box.height / 2);
            // しっぽ
            GUI.DrawTexture(new Rect(at.x - 3 * k, box.yMax, 6 * k, 6 * k), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Color.white, 0, 3 * k);
            GUI.Label(box, word, style);
        }
        else if (Locked)
        {
            // ピン：赤い丸と、下にのびる針
            float r = 7 * k;
            var line = new Color32(0x38, 0x23, 0x13, 0xFF);
            GUI.DrawTexture(new Rect(at.x - 1.5f * k, at.y - 10 * k, 3 * k, 10 * k), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, line, 0, 0);
            GUI.DrawTexture(new Rect(at.x - r - 2 * k, at.y - 10 * k - r * 2 - 2 * k, r * 2 + 4 * k, r * 2 + 4 * k), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, line, 0, r + 2 * k);
            GUI.DrawTexture(new Rect(at.x - r, at.y - 10 * k - r * 2, r * 2, r * 2), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color32(0xF0, 0x4A, 0x3F, 0xFF), 0, r);
        }
    }
}

using UnityEngine;

// 担当：イハ。バトルのキャラに「ため」「発射」のポーズを取らせる。BattleDirector が付けて、Set で切りかえる。
// ポーズは叫びの動きと同じ「33 点の形」で作り、ShoutCharacter.Apply で骨に当てる。
// 叫んでいる最中（ShoutCharacter.Playing）は何もしない。叫び終わると、最後の形からポーズへなめらかに移る。
// 作り方（A・B・C）は BattlePoseSettings で選ぶ。
[DefaultExecutionOrder(100)] // ShoutCharacter（叫びの動き・立ち姿にもどす）の後に描く
[RequireComponent(typeof(ShoutCharacter))]
public class BattlePoser : MonoBehaviour
{
    public enum State { None, Charge, Fire, Raise }   // Raise：両手を上に（元気を集める。イハ）

    /// <summary>この人の技の種類（bullet / beam / wave）。発射のポーズを選ぶのに使う（BattleDirector が入れる）</summary>
    public string effect;

    /// <summary>押し合いの具合（BattleDirector が激突の間に入れる）。＋1 で押し切っている（前のめり）、－1 で押されている（のけぞる）</summary>
    public float push;
    float pushShown;   // 画面に出している具合（push に少しずつ近づける）

    // 33 点のうち使う所（MediaPipe の番号。奇数が左）
    const int LShoulder = 11, RShoulder = 12, LElbow = 13, RElbow = 14, LWrist = 15, RWrist = 16;
    const int LHip = 23, RHip = 24, LKnee = 25, RKnee = 26, LAnkle = 27, RAnkle = 28;

    ShoutCharacter character;
    State state;
    PoseMode shownMode;              // 最後に描いた作り方（途中で Off に変えた時に、立ち姿にもどすため）
    bool wasPlaying;
    Vector3[] from;                  // なめらかに移る元の形
    float blendStart;
    Vector3[] lastMotionFrame;       // 叫びの最後に描かれた形
    MotionData cachedMotion;         // B・C の形を作った叫び
    PoseMode cachedMode;
    Vector3[] cachedPose;
    readonly Vector3[] shown = new Vector3[33];

    static BattlePoseSettings S => BattlePoseSettings.Current;

    void Awake() => character = GetComponent<ShoutCharacter>();

    /// <summary>ポーズを切りかえる。None で立ち姿にもどす</summary>
    public void Set(State next)
    {
        if (next == state) return;
        state = next;
        push = 0f;
        if (next != State.Fire) pushShown = 0f;
        StartBlend(character.LastPose);
    }

    PoseMode Mode => state switch
    {
        State.Charge => S.charge,
        State.Fire => S.fire,
        State.Raise => PoseMode.Fixed,
        _ => PoseMode.Off,
    };

    void StartBlend(Vector3[] start)
    {
        from = start != null ? Normalize(start) : Build(StandShape);
        blendStart = Time.time;
    }

    void LateUpdate()
    {
        if (character.Playing)
        {
            // 叫んでいる間は叫びの動きのまま。最後の形だけ覚えておく
            wasPlaying = true;
            if (character.LastPose != null) lastMotionFrame = (Vector3[])character.LastPose.Clone();
            return;
        }
        if (wasPlaying)
        {
            wasPlaying = false;
            StartBlend(lastMotionFrame);
        }

        var mode = Mode;
        if (mode == PoseMode.Off)
        {
            if (shownMode != PoseMode.Off) character.Stand();
            shownMode = PoseMode.Off;
            return;
        }
        shownMode = mode;

        var target = Target(mode);
        float k = S.blendSec <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, (Time.time - blendStart) / S.blendSec);
        for (int i = 0; i < 33; i++) shown[i] = Vector3.Lerp(from[i], target[i], k);
        pushShown = Mathf.Lerp(pushShown, state == State.Fire ? Mathf.Clamp(push, -1f, 1f) : 0f, 1f - Mathf.Exp(-S.pushFollow * Time.deltaTime));
        Lean();
        Wiggle();
        character.Apply(shown);
    }

    // 押し合い：押している方は上半身を前へ（少し低く）、押されている方は後ろへ反らし、腰を落としてふんばる
    void Lean()
    {
        if (Mathf.Abs(pushShown) < 0.001f) return;
        float lean = pushShown > 0f ? pushShown * S.pushLean : pushShown * S.pushedLean;   // ＋前・－後ろ
        float sink = pushShown > 0f ? pushShown * S.pushLean * 0.2f : 0f;
        foreach (var i in new[] { LShoulder, RShoulder, LElbow, RElbow, LWrist, RWrist })
        {
            shown[i].z += lean;
            shown[i].y -= sink;
        }
        if (pushShown < 0f)
        {
            float crouch = -pushShown * S.pushedCrouch;
            shown[LHip].y -= crouch;
            shown[RHip].y -= crouch;
            shown[LHip].z -= lean * 0.3f;   // 上半身を反らすぶん、腰は前に残る
            shown[RHip].z -= lean * 0.3f;
        }
    }

    // ため：息をするように上下。発射：腕が細かく震える
    void Wiggle()
    {
        float t = Time.time;
        if (state == State.Charge && S.breathe > 0f)
        {
            float y = Mathf.Sin(t * S.breatheSpeed * Mathf.PI * 2f) * S.breathe;
            foreach (var i in new[] { LWrist, RWrist, LElbow, RElbow }) shown[i].y += y;
            shown[LShoulder].y += y * 0.5f;
            shown[RShoulder].y += y * 0.5f;
        }
        if ((state == State.Fire || state == State.Raise) && S.tremble > 0f)
        {
            float strength = 1f + Mathf.Max(0f, -pushShown) * (S.pushedTremble - 1f);   // 押されるほど強く震える
            var shake = new Vector3(Mathf.Sin(t * 47f), Mathf.Sin(t * 61f + 1f), 0f) * S.tremble * strength;
            shown[LWrist] += shake;
            shown[RWrist] += shake;
            shown[LElbow] += shake * 0.5f;
            shown[RElbow] += shake * 0.5f;
        }
    }

    // 元気を集めるポーズ：両手をまっすぐ上に、少し開く
    static readonly BattlePoseSettings.Shape RaiseShape = new BattlePoseSettings.Shape
    {
        stance = 0.18f, hand = new Vector3(0.24f, 2.08f, 0.04f), elbow = new Vector3(0.24f, 1.78f, 0.02f),
    };

    Vector3[] Target(PoseMode mode)
    {
        if (state == State.Raise) return Build(RaiseShape);
        var shape = state == State.Fire ? S.FireShapeFor(effect) : S.chargeShape;
        if (mode == PoseMode.Fixed) return Build(shape);

        // B・C：この人の叫びから取る（叫びが無ければ A）
        var motion = character.LastMotion;
        if (motion == null || motion.frames.Length == 0) return Build(shape);
        if (motion != cachedMotion || mode != cachedMode)
        {
            cachedMotion = motion;
            cachedMode = mode;
            var frame = mode == PoseMode.LastFrame ? LastFrame(motion) : ReachFrame(motion);
            cachedPose = frame != null ? Normalize(frame) : Build(shape);
        }
        return cachedPose;
    }

    // ---- B：最後の形（人が映っている最後のコマ） ----
    static Vector3[] LastFrame(MotionData motion)
    {
        for (int f = motion.frames.Length - 1; f >= 0; f--)
            if (!Empty(motion.frames[f])) return motion.frames[f];
        return null;
    }

    // ---- C：いちばん手を前に出した形（肩から手首が遠く、前に出ているコマ） ----
    static Vector3[] ReachFrame(MotionData motion)
    {
        Vector3[] best = null;
        float bestScore = float.MinValue;
        foreach (var p in motion.frames)
        {
            if (Empty(p)) continue;
            float width = Mathf.Max((p[LShoulder] - p[RShoulder]).magnitude, 1e-4f);
            float reach = ((p[LWrist] - p[LShoulder]).magnitude + (p[RWrist] - p[RShoulder]).magnitude) / width;
            float forward = ((p[LWrist].z - p[LShoulder].z) + (p[RWrist].z - p[RShoulder].z)) / width;
            float score = reach + forward;
            if (score > bestScore) { bestScore = score; best = p; }
        }
        return best;
    }

    static bool Empty(Vector3[] p) => p[LShoulder] == Vector3.zero && p[LHip] == Vector3.zero;

    // 大きさと位置をそろえる（腰の真ん中が足元から 0.95、腰から肩が 0.5）。混ぜても形が崩れないように
    static Vector3[] Normalize(Vector3[] p)
    {
        var result = new Vector3[33];
        var hip = (p[LHip] + p[RHip]) * 0.5f;
        float torso = ((p[LShoulder] + p[RShoulder]) * 0.5f - hip).magnitude;
        float k = torso > 1e-4f ? 0.5f / torso : 1f;
        for (int i = 0; i < 33; i++) result[i] = (p[i] - hip) * k + new Vector3(0f, 0.95f, 0f);
        return result;
    }

    // ---- A：決めたポーズを 33 点にする（x は左が－。キャラは +z を向く） ----
    static readonly BattlePoseSettings.Shape StandShape = new BattlePoseSettings.Shape
    {
        stance = 0.1f, hand = new Vector3(0.3f, 0.85f, 0f), elbow = new Vector3(0.25f, 1.17f, 0f),
    };

    /// <summary>決めたポーズ（Shape）を 33 点の形にする（観客の BattleFan も使う）</summary>
    public static Vector3[] Build(BattlePoseSettings.Shape s)
    {
        var p = new Vector3[33];
        float drop = 0.25f * s.crouch;
        float hipY = 0.95f - drop, shoulderY = hipY + 0.5f;
        float lean = s.lean;
        for (int side = -1; side <= 1; side += 2)   // -1 が左
        {
            bool left = side < 0;
            int o = left ? 0 : 1;
            float stride = left ? s.stride : -s.stride * 0.5f;
            p[LShoulder + o] = new Vector3(side * 0.18f, shoulderY, lean);
            var elbow = !left && s.oneSided ? s.otherElbow : s.elbow;   // 左右ちがう形なら、右は other
            var hand = !left && s.oneSided ? s.otherHand : s.hand;
            p[LElbow + o] = new Vector3(side * elbow.x, elbow.y - drop, elbow.z + lean);
            p[LWrist + o] = new Vector3(side * hand.x, hand.y - drop, hand.z + lean);
            p[LHip + o] = new Vector3(side * 0.1f, hipY, 0f);
            p[LAnkle + o] = new Vector3(side * s.stance, 0.08f, stride);
            // ひざ：しゃがむほど前と外へ出る
            p[LKnee + o] = new Vector3(side * (s.stance * 0.8f + 0.04f * s.crouch), 0.5f - drop * 0.4f, stride + 0.2f * s.crouch + 0.02f);
        }
        return p;
    }
}

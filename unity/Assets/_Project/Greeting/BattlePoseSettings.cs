using UnityEngine;

// 担当：イハ。バトルの「ため（チャージ）」と「発射」のポーズと、手元の光の設定。
// Assets/_Project/Greeting/Resources/BattlePoseSettings を Project で選ぶと、Inspector で変えられる。
// 再生中に変えても、その場で効く（作り方 B・C は、次に叫んだ人から）。

/// <summary>ポーズの作り方</summary>
public enum PoseMode
{
    [InspectorName("今までどおり（ポーズなし）")] Off,
    [InspectorName("A：決めたポーズ")] Fixed,
    [InspectorName("B：叫びの最後の形で止める")] LastFrame,
    [InspectorName("C：叫びの中で、いちばん手を前に出した形")] Reach,
}

[CreateAssetMenu(menuName = "XCLAIM/Battle Pose Settings", fileName = "BattlePoseSettings")]
public class BattlePoseSettings : ScriptableObject
{
    /// <summary>A：決めたポーズの形。位置は「直立した時の、体の中心の足元」から見た値（x 外側・y 上・z 前、おおよそメートル）。右側は左右反転</summary>
    [System.Serializable]
    public class Shape
    {
        [Tooltip("腰を落とす量（0 で直立、1 で深くしゃがむ）")][Range(0f, 1f)] public float crouch;
        [Tooltip("上半身を前に倒す量（＋で前、－で後ろ）")][Range(-0.3f, 0.3f)] public float lean;
        [Tooltip("手首の位置（x 外側・y 高さ・z 前）")] public Vector3 hand;
        [Tooltip("ひじの位置（x 外側・y 高さ・z 前）")] public Vector3 elbow;
        [Tooltip("足の開き（足首の、体の中心からの距離）")] public float stance = 0.2f;
        [Tooltip("左足を前、右足を後ろに出す量")] public float stride;
        [Tooltip("オン：右手を下の Other Hand・Other Elbow にする（左右ちがう形。オフなら左右対称）")] public bool oneSided;
        [Tooltip("右の手首の位置（One Sided の時だけ。x 外側・y 高さ・z 前）")] public Vector3 otherHand;
        [Tooltip("右のひじの位置（One Sided の時だけ）")] public Vector3 otherElbow;
    }

    [Header("どの作り方にするか（ここを切りかえて試す）")]
    [Tooltip("ため：自分の番の前後、相手が叫んでいる間のポーズ")] public PoseMode charge = PoseMode.Fixed;
    [Tooltip("発射：激突している間のポーズ")] public PoseMode fire = PoseMode.Fixed;

    [Header("A：決めたポーズの形")]
    public Shape chargeShape = new Shape
    {
        crouch = 0.35f, lean = 0.08f, stance = 0.26f, stride = 0.06f,
        hand = new Vector3(0.05f, 1.2f, 0.28f), elbow = new Vector3(0.3f, 1.18f, 0.08f),
    };
    public Shape fireShape = new Shape
    {
        crouch = 0.25f, lean = 0.12f, stance = 0.3f, stride = 0.25f,
        hand = new Vector3(0.07f, 1.38f, 0.62f), elbow = new Vector3(0.15f, 1.4f, 0.32f),
    };

    [Header("試作：技の種類（弾・ビーム・衝撃波）で、A の発射のポーズを変える")]
    [Tooltip("オン：下の 3 つの形を、その人の技の種類で使い分ける。オフ：全員、上の Fire Shape（元にもどす時はオフ）")]
    public bool fireByEffect = true;
    [Tooltip("弾：右手を投げるように前へ振り出し、左手は胸元へ引く")]
    public Shape fireBullet = new Shape
    {
        crouch = 0.3f, lean = 0.14f, stance = 0.3f, stride = 0.3f, oneSided = true,
        hand = new Vector3(0.22f, 1.08f, -0.05f), elbow = new Vector3(0.32f, 1.2f, -0.12f),
        otherHand = new Vector3(0.05f, 1.42f, 0.66f), otherElbow = new Vector3(0.12f, 1.43f, 0.36f),
    };
    [Tooltip("ビーム：両手をそろえて前に突き出す")]
    public Shape fireBeam = new Shape
    {
        crouch = 0.25f, lean = 0.12f, stance = 0.3f, stride = 0.25f,
        hand = new Vector3(0.07f, 1.38f, 0.62f), elbow = new Vector3(0.15f, 1.4f, 0.32f),
    };
    [Tooltip("衝撃波：両手を大きく広げて、前に押し出す")]
    public Shape fireWave = new Shape
    {
        crouch = 0.35f, lean = 0.1f, stance = 0.36f, stride = 0.12f,
        hand = new Vector3(0.48f, 1.48f, 0.42f), elbow = new Vector3(0.4f, 1.42f, 0.16f),
    };

    /// <summary>その技の種類の発射の形（試作がオフ・知らない種類なら Fire Shape）</summary>
    public Shape FireShapeFor(string effect)
    {
        if (!fireByEffect) return fireShape;
        return effect switch
        {
            "bullet" => fireBullet,
            "beam" => fireBeam,
            "wave" => fireWave,
            _ => fireShape,
        };
    }

    [Header("動き")]
    [Tooltip("ポーズに移るのにかける秒数")][Min(0f)] public float blendSec = 0.25f;
    [Tooltip("ため：息をするような揺れの大きさ（0 で揺れない）")][Min(0f)] public float breathe = 0.02f;
    [Tooltip("ため：揺れの速さ（1 秒あたりの回数）")][Min(0f)] public float breatheSpeed = 1.5f;
    [Tooltip("発射：腕の震えの大きさ（0 で震えない）")][Min(0f)] public float tremble = 0.012f;

    [Header("押し合い（激突の間。どの作り方でも効く）")]
    [Tooltip("押している方が、前のめりになる量（0 で傾かない）")][Range(0f, 0.6f)] public float pushLean = 0.25f;
    [Tooltip("押されている方が、のけぞる量（0 で傾かない）")][Range(0f, 0.6f)] public float pushedLean = 0.3f;
    [Tooltip("押されている方が、腰を落としてふんばる量")][Range(0f, 0.3f)] public float pushedCrouch = 0.08f;
    [Tooltip("押されるほど、腕の震えを何倍まで強くするか")][Min(1f)] public float pushedTremble = 2.5f;
    [Tooltip("傾きが変わる速さ（大きいほどすぐ傾く）")][Min(0.1f)] public float pushFollow = 6f;

    [Header("手元の光（チャージ）")]
    [Tooltip("オン：番が終わっても光を手元に残し、激突まで持ち続ける。オフ：今までどおり、自分の番の間だけ")] public bool keepCharge = true;
    [Tooltip("自分の番の前から手元に出しておく光の大きさ（0 で出さない）")][Min(0f)] public float idleCharge = 0.12f;
    [Tooltip("番でない間、光が脈打つ大きさ（大きさに対する割合）")][Range(0f, 0.5f)] public float pulse = 0.12f;
    [Tooltip("叫んでいる間に光が大きくなる速さ（1 秒あたり）")][Min(0f)] public float growPerSec = 0.12f;
    [Tooltip("光のいちばん大きいサイズ")][Min(0f)] public float maxCharge = 0.45f;

    static BattlePoseSettings loaded;

    /// <summary>Resources の設定。無ければ、ここに書いた初めの値で動く</summary>
    public static BattlePoseSettings Current
    {
        get
        {
            if (loaded == null) loaded = Resources.Load<BattlePoseSettings>("BattlePoseSettings");
            if (loaded == null) loaded = CreateInstance<BattlePoseSettings>();
            return loaded;
        }
    }
}

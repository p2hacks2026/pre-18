using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// 担当：らいと。叫ばせたいキャラ（Humanoid・Tポーズ・+Z 向き）に付けて userId を入れると、
// ShoutPlayer.Play(userId, ...) でそのキャラが動く。
[RequireComponent(typeof(Animator))]
public class ShoutCharacter : MonoBehaviour
{
    public string userId;
    public static readonly List<ShoutCharacter> All = new List<ShoutCharacter>();

    // 手足：骨、子の骨、向きを決める mediapipe の点（始点・終点）。親の骨を先に並べる
    static readonly (HumanBodyBones bone, HumanBodyBones child, int from, int to)[] Limbs =
    {
        (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 11, 13),
        (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 13, 15),
        (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 12, 14),
        (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 14, 16),
        (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 23, 25),
        (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 25, 27),
        (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 24, 26),
        (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 26, 28),
    };

    // Tポーズの時の状態（キャラの向きを基準にした値）
    class Rest { public Transform t; public Quaternion rotation, local; public Vector3 direction; }

    class FacePart { public Renderer renderer; public string kind; public int side; public Vector3 rest, right, up; }
    List<FacePart> faceParts;

    Rest hips, spine;
    Transform leftFoot, rightFoot;
    Vector3 hipsPosition;      // Tポーズの時の腰の位置（localPosition）
    float footHeight, maxDrop; // Tポーズの時の足の高さと、腰を下げる上限（キャラの中の長さ）
    readonly Rest[] limbs = new Rest[Limbs.Length];
    MotionData motion;
    float startTime;
    bool ready;

    void Awake() => Setup();
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public void Setup()
    {
        if (ready) return;
        var animator = GetComponent<Animator>();
        if (!animator.isHuman) { Debug.LogWarning("[ShoutCharacter] Humanoid ではないので動かせません", this); return; }
        hips = Capture(animator, HumanBodyBones.Hips, null);
        spine = Capture(animator, HumanBodyBones.Spine, null);
        for (int i = 0; i < Limbs.Length; i++) limbs[i] = Capture(animator, Limbs[i].bone, Limbs[i].child);
        leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        hipsPosition = hips.t.localPosition;
        footHeight = LowerFoot();
        maxDrop = (Height(animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg)) - footHeight) * 0.7f;
        ready = true;
        Stand();
    }

    // 動きが無い時の立ち姿：Tポーズから腕を下ろす（イハ：BattlePoser がポーズをやめる時にも呼ぶので public にした）
    public void Stand()
    {
        if (!ready) return;
        LastPose = null;
        hips.t.localPosition = hipsPosition;
        hips.t.localRotation = hips.local;
        spine.t.localRotation = spine.local;
        foreach (var r in limbs) r.t.localRotation = r.local;
        foreach (var i in new[] { 0, 2 }) // 左右の上腕（ひじから先はついてくる）
        {
            var r = limbs[i];
            var down = new Vector3(Mathf.Sign(r.direction.x) * 0.35f, -1f, 0f);
            r.t.rotation = transform.rotation * Quaternion.FromToRotation(r.direction, down) * r.rotation;
        }
    }

    Rest Capture(Animator animator, HumanBodyBones bone, HumanBodyBones? child)
    {
        var t = animator.GetBoneTransform(bone);
        var toRoot = Quaternion.Inverse(transform.rotation);
        return new Rest
        {
            t = t,
            rotation = toRoot * t.rotation,
            local = t.localRotation,
            direction = child == null ? Vector3.up : toRoot * (animator.GetBoneTransform(child.Value).position - t.position),
        };
    }

    // 服（胴体と両うで）だけ本人の色に塗る。頭・手・足は全員同じ肌色。目・眉・口・髪は元のまま
    static readonly Color Skin = new Color(1f, 0.82f, 0.67f);
    static readonly string[] ClothesParts = { "Feets.005", "Feets.009", "Feets.010" }; // モデル（PlazaCharacter）の胴体・右うで・左うで

    public void Tint(Color color)
    {
        var renderers = GetComponentsInChildren<Renderer>();
        bool hasClothes = Array.Exists(renderers, r => Array.IndexOf(ClothesParts, r.name) >= 0);
        foreach (var r in renderers)
            foreach (var m in r.materials)
            {
                if (m.name.StartsWith("eye") || m.name.StartsWith("brow") || m.name.StartsWith("mouth")) continue;
                if (!hasClothes) m.color = color; // 部品の名前が違うモデルは、今までどおり全身を塗る
                else if (!m.name.StartsWith("hair")) m.color = Array.IndexOf(ClothesParts, r.name) >= 0 ? color : Skin;
            }
    }

    // 顔：パーツの画像と位置を、本人が登録した内容にする
    public void SetFace(Face face)
    {
        face ??= new Face();
        if (faceParts == null) FindFaceParts(); // 動き出す前（Tポーズ）の位置を覚える
        var block = new MaterialPropertyBlock();
        foreach (var part in faceParts)
        {
            var (folder, name, number, x, y) = part.kind switch
            {
                "eye" => ("Eyes", "eye", face.eye, face.eyeX * part.side, face.eyeY),     // 左右は「間隔」
                "brow" => ("Brows", "brow", face.brow, face.browX * part.side, face.browY),
                _ => ("Mouths", "mouth", face.mouth, face.mouthX, face.mouthY),
            };
            var texture = Resources.Load<Texture2D>($"Face/{folder}/{name}_{number}");
            if (texture != null)
            {
                block.SetTexture("_BaseMap", texture);
                part.renderer.SetPropertyBlock(block);
            }
            // サーバーから来た値なので、顔からはみ出さない範囲に収める
            part.renderer.transform.localPosition = part.rest
                + part.right * (Mathf.Clamp(x, -Face.MaxStep, Face.MaxStep) * Face.Step)
                + part.up * (Mathf.Clamp(y, -Face.MaxStep, Face.MaxStep) * Face.Step);
        }
        Hair.Apply(this, face.hair); // 髪型（まっちゃん：Hair.cs）
    }

    void FindFaceParts()
    {
        faceParts = new List<FacePart>();
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            var material = r.sharedMaterial;
            if (material == null) continue;
            var kind = material.name.Split(' ')[0]; // 色を塗った後は「eye (Instance)」になる
            if (kind != "eye" && kind != "brow" && kind != "mouth") continue;
            var t = r.transform;
            faceParts.Add(new FacePart
            {
                renderer = r,
                kind = kind,
                side = transform.InverseTransformPoint(t.position).x < 0 ? -1 : 1,
                rest = t.localPosition,
                right = t.parent.InverseTransformVector(transform.TransformVector(Vector3.right)),
                up = t.parent.InverseTransformVector(transform.TransformVector(Vector3.up)),
            });
        }
    }

    public void PlayMotion(MotionData data) { motion = data; startTime = Time.time; LastMotion = data; }

    /// <summary>最後に叫んだ動き（イハ：BattlePoser が、叫び終わった後のポーズを作るのに使う）</summary>
    public MotionData LastMotion { get; private set; }

    /// <summary>最後に骨に当てた 33 点の形。立ち姿の時は null（イハ：BattlePoser が、ポーズへなめらかに移るのに使う）</summary>
    public Vector3[] LastPose { get; private set; }

    /// <summary>叫びの動きをしている最中か（イハ：PlazaWalker が、その間は歩かせない）</summary>
    public bool Playing => motion != null;

    [ContextMenu("叫ぶ（確認用・再生中に使う）")]
    void TestPlay() => ShoutPlayer.Play(userId, null);

    void LateUpdate()
    {
        if (motion == null || !ready) return;
        float at = (Time.time - startTime) * motion.fps;
        if (at < motion.frames.Length) { Apply(motion.At(at)); return; }

        motion = null; // 終わったら立ち姿に戻す
        Stand();
    }

    // p：33点（Unity の向きに直したもの）。骨の向きを合わせてから、低い方の足が地面に着くように腰を上下する
    public void Apply(Vector3[] p)
    {
        if (!ready) return;
        LastPose ??= new Vector3[33];
        Array.Copy(p, LastPose, 33);
        hips.t.localPosition = hipsPosition;
        var up = (p[11] + p[12]) - (p[23] + p[24]);
        up.z *= 0.5f; // 姿勢推定は直立でも前かがみになりがちなので、前後の傾きだけ弱める
        // Hips は向き直りだけ（傾きは Spine で曲げる）。モデルによって Hips の骨が足元にあり、傾けると全身が倒れるため
        var lateral = p[24] - p[23];
        lateral.y = 0f;
        Turn(hips, lateral, Vector3.up);
        Turn(spine, p[12] - p[11], up);
        for (int i = 0; i < Limbs.Length; i++)
        {
            var target = p[Limbs[i].to] - p[Limbs[i].from];
            if (target == Vector3.zero) continue; // 人が映る前のコマは 0 埋め
            // shortcut: 骨のひねりは決めていない。手首などが不自然なら足す
            limbs[i].t.rotation = transform.rotation * Quaternion.FromToRotation(limbs[i].direction, target) * limbs[i].rotation;
        }
        // shortcut: ジャンプもしゃがみに見える。直すには、サーバーが腰の高さを motion.json に足す必要がある
        float drop = Mathf.Max(footHeight - LowerFoot(), -maxDrop); // 上限は、足の推定が崩れた時に埋まらないように
        hips.t.position += transform.TransformVector(Vector3.up * drop);
    }

    float Height(Transform t) => transform.InverseTransformPoint(t.position).y;
    float LowerFoot() => Mathf.Min(Height(leftFoot), Height(rightFoot));

    // 胴体：左→右の向きと上向きから、体の向きを決める
    void Turn(Rest r, Vector3 right, Vector3 up)
    {
        var forward = Vector3.Cross(right, up);
        if (forward == Vector3.zero) return;
        r.t.rotation = transform.rotation * Quaternion.LookRotation(forward, up) * r.rotation;
    }
}

// motion.json の中身
public class MotionData
{
    [Serializable] class Header { public string format; public float fps; }

    public float fps;
    public Vector3[][] frames;
    public float Duration => frames.Length / fps;

    readonly Vector3[] blended = new Vector3[33];

    // コマとコマの間の姿勢（position はコマ番号。小数なら次のコマと混ぜる）
    public Vector3[] At(float position)
    {
        int i = (int)position;
        var a = frames[i];
        var b = frames[Mathf.Min(i + 1, frames.Length - 1)];
        for (int j = 0; j < blended.Length; j++) blended[j] = Vector3.Lerp(a[j], b[j], position - i);
        return blended;
    }

    // 姿勢推定の細かい震えを、前後 2 コマとの平均で減らす（近いコマほど重い。前後対称なので遅れない）
    // shortcut: 固定の強さ。速いパンチの勢いが弱く見えるなら Radius を 1 にする
    static Vector3[][] Smooth(Vector3[][] source)
    {
        const int Radius = 2;
        var result = new Vector3[source.Length][];
        for (int f = 0; f < source.Length; f++)
        {
            result[f] = new Vector3[33];
            if (Empty(source[f])) continue; // 人が映っていないコマは 0 埋めのまま
            float total = 0f;
            for (int k = -Radius; k <= Radius; k++)
            {
                int n = f + k;
                if (n < 0 || n >= source.Length || Empty(source[n])) continue;
                float weight = Radius + 1 - Mathf.Abs(k);
                for (int j = 0; j < 33; j++) result[f][j] += source[n][j] * weight;
                total += weight;
            }
            for (int j = 0; j < 33; j++) result[f][j] /= total;
        }
        return result;

        static bool Empty(Vector3[] frame) => frame[11] == Vector3.zero && frame[23] == Vector3.zero; // 肩と腰
    }

    // 形がおかしければ null。JsonUtility は入れ子の配列を読めないので、frames は数字を順に取り出す
    public static MotionData Parse(string json)
    {
        int at = json.IndexOf("\"frames\"", StringComparison.Ordinal);
        if (at < 0) return null;
        var header = JsonUtility.FromJson<Header>(json);
        var n = json.Substring(at + "\"frames\"".Length).Split(new[] { '[', ']', ',', ':', '}', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (header.format != "mediapipe33" || header.fps <= 0 || n.Length == 0 || n.Length % 99 != 0) return null;

        var frames = new Vector3[n.Length / 99][];
        for (int f = 0, k = 0; f < frames.Length; f++)
        {
            frames[f] = new Vector3[33];
            for (int j = 0; j < 33; j++, k += 3)
                // MediaPipe は x=画像の右, y=下, z=カメラから奥。全部反転すると、正面向きのキャラの座標になる
                frames[f][j] = -new Vector3(Num(n[k]), Num(n[k + 1]), Num(n[k + 2]));
        }
        return new MotionData { fps = header.fps, frames = Smooth(frames) };

        static float Num(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    }
}

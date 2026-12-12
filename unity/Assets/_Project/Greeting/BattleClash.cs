using UnityEngine;
using UnityEngine.Rendering;

// 担当：イハ。ビームの押し合いを豪華にする：ぶつかっている所に、
//   ・左右それぞれの色の光（押している方が大きい）と、まん中の白い芯
//   ・上下へ噴き出す火花の扇
//   ・ときどき広がる衝撃の輪
//   ・まわりへ走る稲妻
//   ・足元から舞い上がる石と土けむり
// を出し続ける。BattleClash.Begin(左の色, 右の色) → 毎フレーム Set(場所, 押し具合) → End()。
public class BattleClash : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】
    const int Bolts = 4;              // 稲妻の本数
    const int BoltPoints = 9;         // 稲妻 1 本の折れ目の数
    const float RingEvery = 0.45f;    // 衝撃の輪を出す間隔（秒）
    // ===================================================================

    static BattleClash instance;
    Color left, right;
    Vector3 point;
    float push, lastPush, strength = 1f;
    MeshRenderer leftGlow, rightGlow, core;
    readonly MeshRenderer[] rings = new MeshRenderer[3];
    readonly float[] ringStart = { -10f, -10f, -10f };
    int nextRing;
    float lastRing;
    LineRenderer[] bolts;
    ParticleSystem sparks, rocks, dust;
    float sparkStock, rockStock, dustStock;

    public static void Begin(Color leftColor, Color rightColor)
    {
        End();
        instance = new GameObject(nameof(BattleClash)).AddComponent<BattleClash>();
        instance.Build(leftColor, rightColor);
    }

    /// <summary>at はぶつかっている所。push は ＋1 で左が押し切り、－1 で右が押し切り</summary>
    public static void Set(Vector3 at, float push)
    {
        if (instance == null) return;
        instance.point = at;
        instance.push = push;
        instance.gameObject.SetActive(true);
    }

    /// <summary>派手さの倍率（覚醒・封印の後などに上げる）</summary>
    public static void Boost(float strength)
    {
        if (instance != null) instance.strength = strength;
    }

    public static void Hide()
    {
        if (instance != null) instance.gameObject.SetActive(false);
    }

    public static void End()
    {
        if (instance != null) Destroy(instance.gameObject);
        instance = null;
    }

    void Build(Color l, Color r)
    {
        left = l;
        right = r;
        leftGlow = BattleFx.Ball(transform, l, true, 2f, 0.6f, 30);
        rightGlow = BattleFx.Ball(transform, r, true, 2f, 0.6f, 31);
        for (int i = 0; i < rings.Length; i++) rings[i] = BattleFx.Ball(transform, new Color(1f, 1f, 1f, 0f), true, 0.2f, 0f, 32 + i);
        core = BattleFx.Ball(transform, Color.white, false, 0.6f, 0.4f, 36);
        sparks = BattleFx.Particles(transform, true, 0.3f, 500, 0.8f, true);
        rocks = BattleFx.Particles(transform, false, 1f, 150, 1.6f, false);
        dust = BattleFx.Particles(transform, false, 0f, 150, -0.05f, false);

        bolts = new LineRenderer[Bolts];
        var shader = Resources.Load<Shader>("Effects/SkillEffectGlow");
        for (int i = 0; i < Bolts; i++)
        {
            var go = new GameObject("Bolt", typeof(LineRenderer));
            go.transform.SetParent(transform, false);
            var line = go.GetComponent<LineRenderer>();
            var material = shader != null ? new Material(shader) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_Color", Color.white);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_Edge", 0.6f);
            material.renderQueue = 3040;
            line.sharedMaterial = material;
            line.positionCount = BoltPoints;
            line.widthMultiplier = 0.04f;
            line.shadowCastingMode = ShadowCastingMode.Off;
            bolts[i] = line;
        }
    }

    void LateUpdate()
    {
        float t = Time.time;
        float dt = Time.deltaTime;
        float moving = Mathf.Clamp01(Mathf.Abs(push - lastPush) / Mathf.Max(dt, 0.001f) * 0.5f);   // 押し返している時ほど激しく
        lastPush = push;
        float power = strength * (1f + moving);
        transform.position = point;

        // 光：押している方の光が大きく、相手側に食いこむ
        float flicker = 1f + 0.12f * Mathf.Sin(t * 37f) + 0.08f * Mathf.Sin(t * 53f);
        float l = Mathf.Lerp(0.7f, 1.5f, (push + 1f) * 0.5f) * strength;
        float r = Mathf.Lerp(1.5f, 0.7f, (push + 1f) * 0.5f) * strength;
        leftGlow.transform.localPosition = Vector3.left * 0.25f * l;
        leftGlow.transform.localScale = Vector3.one * 0.9f * l * flicker;
        rightGlow.transform.localPosition = Vector3.right * 0.25f * r;
        rightGlow.transform.localScale = Vector3.one * 0.9f * r * flicker;
        BattleFx.SetColor(leftGlow, new Color(left.r, left.g, left.b, 0.75f));
        BattleFx.SetColor(rightGlow, new Color(right.r, right.g, right.b, 0.75f));
        core.transform.localScale = Vector3.one * 0.45f * strength * (2f - flicker);

        // 衝撃の輪：ぶつかる向き（横）を軸にした、平たい光の輪が広がる
        if (t - lastRing > RingEvery / Mathf.Max(power, 0.5f))
        {
            lastRing = t;
            ringStart[nextRing] = t;
            nextRing = (nextRing + 1) % rings.Length;
        }
        for (int i = 0; i < rings.Length; i++)
        {
            float k = (t - ringStart[i]) / 0.4f;
            bool alive = k >= 0f && k < 1f;
            rings[i].enabled = alive;
            if (!alive) continue;
            float size = Mathf.Lerp(0.3f, 2.6f, 1f - (1f - k) * (1f - k)) * strength;
            rings[i].transform.localScale = new Vector3(0.05f, size, size);
            var c = Color.Lerp(Color.white, i % 2 == 0 ? left : right, k);
            BattleFx.SetColor(rings[i], new Color(c.r, c.g, c.b, 0.8f * (1f - k)));
        }

        // 火花：上下へ扇のように噴き出す（左右の色がまざる）
        int n = Count(ref sparkStock, 160f * power);
        for (int i = 0; i < n; i++)
        {
            float up = Random.value < 0.6f ? 1f : -0.6f;
            var v = new Vector3(Random.Range(-2.5f, 2.5f), up * Random.Range(3f, 8f), Random.Range(-3f, 3f));
            var c = Random.value < 0.33f ? Color.white : Random.value < 0.5f ? left : right;
            BattleFx.Emit(sparks, point, v, Random.Range(0.04f, 0.09f), Random.Range(0.25f, 0.5f), Color.Lerp(c, Color.white, 0.4f));
        }

        // 足元：石が跳ね上がり、土けむりが立つ
        var ground = new Vector3(point.x, 0.05f, point.z);
        n = Count(ref rockStock, 20f * power);
        for (int i = 0; i < n; i++)
            BattleFx.Emit(rocks, ground + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.5f, 0.5f)),
                          new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(3f, 5.5f), Random.Range(-1.5f, 1.5f)),
                          Random.Range(0.06f, 0.14f), Random.Range(0.6f, 1f), new Color(0.45f, 0.4f, 0.35f));
        n = Count(ref dustStock, 14f * power);
        for (int i = 0; i < n; i++)
            BattleFx.Emit(dust, ground + new Vector3(Random.Range(-0.8f, 0.8f), 0f, Random.Range(-0.6f, 0.6f)),
                          new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(0.3f, 0.8f), Random.Range(-0.8f, 0.8f)),
                          Random.Range(0.6f, 1.1f), Random.Range(0.8f, 1.2f), new Color(0.75f, 0.7f, 0.62f, 0.5f));

        // 稲妻：数フレームごとに形を変えて、ちかちか光る
        for (int i = 0; i < bolts.Length; i++)
        {
            var line = bolts[i];
            bool on = Random.value < 0.55f;
            line.enabled = on;
            if (!on) continue;
            var dir = Random.onUnitSphere;
            dir.x *= 0.4f;   // 横（ビームの向き）より、上下・前後に走らせる
            dir.Normalize();
            float length = Random.Range(0.8f, 1.6f) * strength;
            var side = Vector3.Cross(dir, Vector3.right).normalized;
            for (int j = 0; j < BoltPoints; j++)
            {
                float k = j / (float)(BoltPoints - 1);
                var jag = side * Random.Range(-0.12f, 0.12f) * (j == 0 ? 0f : 1f);
                line.SetPosition(j, point + dir * length * k + jag);
            }
            var c = Color.Lerp(i % 2 == 0 ? left : right, Color.white, 0.6f);
            line.startColor = line.endColor = c;
            line.sharedMaterial.SetColor("_Color", c);
            line.widthMultiplier = Random.Range(0.025f, 0.06f) * strength;
        }
    }

    static int Count(ref float stock, float rate)
    {
        stock += rate * Time.deltaTime;
        int n = (int)stock;
        stock -= n;
        return n;
    }

    void OnDestroy() { if (instance == this) instance = null; }
}

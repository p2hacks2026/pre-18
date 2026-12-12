using UnityEngine;

// 担当：イハ。封印が解けた人の、身の回りの大きなオーラ：体を包む縦長の光（脈打つ）と、足元から炎のように立ちのぼる粒、
// ときどき走る火花。BattleAura.Attach(人, 色, 大きさ) で付ける。外す時は Destroy。
public class BattleAura : MonoBehaviour
{
    MeshRenderer outer;
    ParticleSystem flames, sparks;
    Transform body;
    Color color, bright;
    float size, start, flameStock, sparkStock;
    float target;   // 大きさをここへ近づける（点数が増えると大きくなる）

    /// <summary>大きさを変える。大きくなる時は、ぶわっと炎を噴き出す</summary>
    public void Resize(float next)
    {
        if (next > target + 0.01f && flames != null)
            for (int i = 0; i < 80; i++)
                BattleFx.Emit(flames, body.position + Vector3.up * Random.Range(0.2f, 1.6f), Random.onUnitSphere * 4f + Vector3.up * 3f, Random.Range(0.3f, 0.6f) * next, 0.6f, bright);
        target = next;
    }

    public static BattleAura Attach(Component who, Color color, float size)
    {
        var aura = new GameObject(nameof(BattleAura)).AddComponent<BattleAura>();
        aura.body = who.transform;
        aura.color = color;
        aura.bright = Color.Lerp(color, Color.white, 0.6f);
        aura.size = aura.target = size;
        aura.start = Time.time;
        // ふちだけ光る殻（ぼかしを－にすると、まん中が透けて、ふちが光る。るかの衝撃波の膜と同じ使い方）。体は透けて見える
        aura.outer = BattleFx.Ball(aura.transform, new Color(color.r, color.g, color.b, 0f), true, -1.8f, 0.8f, 20);
        aura.flames = BattleFx.Particles(aura.transform, true, 0f, 600, -0.25f, false);
        aura.sparks = BattleFx.Particles(aura.transform, true, 0.3f, 120, 0f, true);
        aura.LateUpdate();
        return aura;
    }

    void LateUpdate()
    {
        if (body == null) { Destroy(gameObject); return; }
        float t = Time.time - start;
        size = Mathf.Lerp(size, target, 1f - Mathf.Exp(-4f * Time.deltaTime));
        float grow = BattleCheer.Pop(t / 0.5f);   // 出た時にぶわっと広がる
        var center = body.position + Vector3.up * 1f;
        transform.position = center;

        float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 9f) + 0.04f * Mathf.Sin(Time.time * 23f);
        outer.transform.localScale = new Vector3(1.9f, 3.1f, 1.9f) * size * grow * pulse;
        float strong = Mathf.InverseLerp(0.5f, 1.6f, size);   // 小さいうちは薄く、大きくなるほど濃く
        BattleFx.SetColor(outer, new Color(color.r, color.g, color.b, Mathf.Lerp(0.3f, 0.6f, strong)));

        // 炎：体から離れた輪から、上へ立ちのぼる。カメラ側（体の前）には出さない（体が見えるように）
        var cam = Camera.main;
        var toCamera = cam != null ? Vector3.ProjectOnPlane(cam.transform.position - body.position, Vector3.up).normalized : Vector3.back;
        int n = Count(ref flameStock, 220f * size);
        for (int i = 0; i < n; i++)
        {
            var around = Random.insideUnitCircle.normalized;
            if (Vector3.Dot(new Vector3(around.x, 0f, around.y), toCamera) > 0.35f) continue;
            around *= Random.Range(0.6f, 0.95f) * Mathf.Max(size, 0.8f);
            var at = body.position + new Vector3(around.x, Random.Range(0f, 0.6f), around.y);
            var v = new Vector3(around.x * 0.3f, Random.Range(2.5f, 4.5f) * size, around.y * 0.3f);   // 少し外へ広がる
            BattleFx.Emit(flames, at, v, Random.Range(0.2f, 0.4f) * size, Random.Range(0.4f, 0.7f), Random.value < 0.3f ? bright : color);
        }
        // 火花：ときどき外へ走る
        n = Count(ref sparkStock, 25f);
        for (int i = 0; i < n; i++)
        {
            var dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y);
            BattleFx.Emit(sparks, center + dir * 0.8f * size, dir * Random.Range(4f, 7f), 0.06f * size, 0.3f, Color.white);
        }
    }

    static int Count(ref float stock, float rate)
    {
        stock += rate * Time.deltaTime;
        int n = (int)stock;
        stock -= n;
        return n;
    }
}

// 風：木をゆらす強さをシェーダーに伝えて、カメラのまわりに白い風の線を流す
// シーンの空のオブジェクトにつけるだけで動く（メニュー Tools > Plaza > 風を置く）
using UnityEngine;

public class PlazaWind : MonoBehaviour
{
    [Tooltip("風の吹く向き（Y の高さは使わない）")]
    public Vector3 direction = new Vector3(1f, 0f, 0.3f);
    [Range(0f, 2f), Tooltip("ふだんの風の強さ")]
    public float strength = 0.6f;
    [Range(0f, 2f), Tooltip("ときどき吹く突風の強さ")]
    public float gust = 0.6f;

    [Header("風の線")]
    [Range(0, 20)] public int lineCount = 6;
    [Tooltip("カメラから何 m のあたりに線を出すか")]
    public float radius = 14f;
    public float lineLength = 3.5f;
    public float lineWidth = 0.06f;
    public float speed = 6f;
    [Tooltip("1 本の線が見えている時間（秒）")]
    public float lifeTime = 2.2f;
    public Color color = new Color(1f, 1f, 1f, 0.85f);
    [Tooltip("線のシェーダー（Plaza/WindLine）。ゲームを書き出したときにも入るように、ここで持っておく")]
    public Shader lineShader;

    static readonly int WindId = Shader.PropertyToID("_PlazaWind");
    const int Points = 20;

    class Streak
    {
        public LineRenderer line;
        public Vector3 start;
        public float age, life, wave, curl;
    }

    Streak[] streaks = new Streak[0];
    Material lineMaterial;
    static PlazaWind active;                     // 風が 2 つ置かれていても、動かすのは 1 つだけ

    void Reset() => lineShader = Shader.Find("Plaza/WindLine");

    void OnEnable()
    {
        if (active == null) active = this;
        var shader = lineShader != null ? lineShader : Shader.Find("Plaza/WindLine");
        if (shader != null) lineMaterial = new Material(shader);
    }

    void OnDisable()
    {
        foreach (var s in streaks)
            if (s != null && s.line != null) Destroy(s.line.gameObject);
        streaks = new Streak[0];
        if (lineMaterial != null) Destroy(lineMaterial);
        if (active != this) return;
        active = null;
        Shader.SetGlobalVector(WindId, Vector4.zero);
    }

    void Update()
    {
        if (active == null) active = this;
        if (active != this) return;
        var dir = new Vector3(direction.x, 0f, direction.z);
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.right;
        dir.Normalize();

        // 突風：ゆっくり変わるノイズで、ときどき強くなる
        float g = Mathf.Clamp01(Mathf.PerlinNoise(Time.time * 0.25f, 0.5f) * 2f - 0.6f) * gust;
        Shader.SetGlobalVector(WindId, new Vector4(dir.x, dir.z, strength, g));

        UpdateLines(dir, g);
    }

    void UpdateLines(Vector3 dir, float g)
    {
        var cam = Camera.main;
        if (cam == null || lineMaterial == null) return;

        if (streaks.Length != lineCount)
        {
            foreach (var s in streaks)
                if (s != null && s.line != null) Destroy(s.line.gameObject);
            streaks = new Streak[lineCount];
            for (int i = 0; i < lineCount; i++)
            {
                streaks[i] = new Streak { line = NewLine(i) };
                Respawn(streaks[i], cam, dir);
                streaks[i].age = Random.Range(0f, streaks[i].life);   // 出るタイミングをずらす
            }
        }

        var side = Vector3.Cross(Vector3.up, dir);
        foreach (var s in streaks)
        {
            s.age += Time.deltaTime;
            if (s.age > s.life) Respawn(s, cam, dir);

            // 頭が進み、しっぽがついていく。途中で「くるん」と丸まる線もある
            float head = s.age * speed * (1f + g);
            for (int i = 0; i < Points; i++)
            {
                float k = i / (Points - 1f);
                float d = head - lineLength * (1f - k);
                var p = s.start + dir * d
                        + Vector3.up * Mathf.Sin(d * 0.9f + s.wave) * 0.25f
                        + side * Mathf.Sin(d * 0.5f + s.wave) * 0.3f;
                float loop = Mathf.Clamp01(1f - Mathf.Abs(d - s.curl) / 1.2f);
                float a = (d - s.curl) * 2.6f;
                p += (Vector3.up * (1f - Mathf.Cos(a)) * 0.5f - dir * Mathf.Sin(a) * 0.5f) * loop;
                s.line.SetPosition(i, p);
            }

            float fade = Mathf.Sin(Mathf.Clamp01(s.age / s.life) * Mathf.PI);
            var c = color;
            c.a *= fade;
            s.line.startColor = new Color(c.r, c.g, c.b, 0f);
            s.line.endColor = c;
        }
    }

    LineRenderer NewLine(int i)
    {
        var go = new GameObject("WindLine" + i);
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = lineMaterial;
        line.positionCount = Points;
        line.useWorldSpace = true;
        line.numCapVertices = 4;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.widthCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.6f, 1), new Keyframe(1, 0.3f));
        line.widthMultiplier = lineWidth;
        return line;
    }

    void Respawn(Streak s, Camera cam, Vector3 dir)
    {
        // カメラの前のほう、風上から出す
        var fwd = cam.transform.forward;
        fwd.y = 0;
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
        fwd.Normalize();
        var center = cam.transform.position + fwd * radius * 0.6f;
        var offset = Random.insideUnitCircle * radius;
        var start = center + new Vector3(offset.x, 0, offset.y) - dir * lineLength;
        float ground = Physics.Raycast(start + Vector3.up * 50f, Vector3.down, out var hit, 200f) ? hit.point.y : cam.transform.position.y - 1.5f;
        start.y = ground + Random.Range(0.6f, 3f);

        s.start = start;
        s.age = 0f;
        s.life = lifeTime * Random.Range(0.8f, 1.2f);
        s.wave = Random.Range(0f, 6.28f);
        s.curl = Random.value < 0.5f ? Random.Range(1.5f, 6f) : -100f;   // 半分の線だけ丸まる
        s.line.widthMultiplier = lineWidth;
    }
}

// 野外ステージのライトを自動で動かす（OutdoorStage.fbx を取り込むと自動で付く）
// ・SpotHead_*（上からつるしたライト）と FloorHead_*（前の床のライト）の頭を、首ふりさせる
// ・それぞれに光の筋（Plaza/StageBeam）を付けて、色をゆっくり変える
// ・動き方は「ゆらゆら → 交差 → ぐるぐる → そろって客席へ」を順番にくり返す
// ・NeonStep_*（階段の光る線）は、下から順番に明るくなる
// 遊んでいる間だけ動きます（▶ を押すと見られる）
using System.Collections.Generic;
using UnityEngine;

public class PlazaStageLights : MonoBehaviour
{
    [Header("ライトの動き")]
    [Tooltip("動きを切りかえる間隔（秒）")]
    public float patternSeconds = 8f;
    [Tooltip("首ふりの速さ")]
    public float speed = 1f;
    [Tooltip("首ふりの大きさ（度）")]
    public float swing = 35f;

    [Header("光の筋")]
    [Tooltip("光の筋の長さ m")]
    public float beamLength = 12f;
    [Range(2f, 25f), Tooltip("光の筋の広がり（度）")]
    public float beamAngle = 9f;
    [Range(0f, 3f), Tooltip("光の筋の明るさ")]
    public float beamIntensity = 0.7f;
    [Tooltip("本物のスポットライトも付ける（ステージや地面が照らされる。重いときは外す）")]
    public bool realLights = true;
    public float lightIntensity = 40f;

    [Header("色")]
    [Tooltip("色が 1 周する時間（秒）")]
    public float colorCycleSeconds = 12f;
    [Range(0f, 1f)] public float saturation = 0.55f;

    [Header("階段のネオン")]
    public float stepChaseSpeed = 2.5f;

    class Head
    {
        public Transform t;
        public Quaternion rest;
        public bool floor;
        public int index;
        public MeshRenderer beam;
        public Light light;
    }

    readonly List<Head> heads = new List<Head>();
    readonly List<Renderer> steps = new List<Renderer>();
    readonly List<Color> stepColors = new List<Color>();
    MaterialPropertyBlock block;
    Mesh beamMesh;
    Material beamMaterial;

    void Start()
    {
        block = new MaterialPropertyBlock();
        beamMaterial = Resources.Load<Material>("PlazaStageBeam");
        if (beamMaterial == null) Debug.LogWarning("[Plaza] Resources/PlazaStageBeam.mat が無いので、光の筋は出ません。");
        beamMesh = MakeCone(beamLength, beamLength * Mathf.Tan(beamAngle * Mathf.Deg2Rad), 0.12f, 24);

        int up = 0, down = 0;
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            bool floor = t.name.StartsWith("FloorHead_");
            if (floor || t.name.StartsWith("SpotHead_"))
            {
                var h = new Head { t = t, rest = t.localRotation, floor = floor, index = floor ? up++ : down++ };
                // 光の筋：頭の向き（つるしたライトは下、床のライトは上）にのばす
                var dir = floor ? Vector3.up : Vector3.down;
                var go = new GameObject("Beam");
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(t, false);
                go.transform.localPosition = dir * 0.3f;
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                if (beamMaterial != null)
                {
                    go.AddComponent<MeshFilter>().sharedMesh = beamMesh;
                    h.beam = go.AddComponent<MeshRenderer>();
                    h.beam.sharedMaterial = beamMaterial;
                    h.beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    h.beam.receiveShadows = false;
                }
                if (realLights)
                {
                    var lgo = new GameObject("Spot");
                    lgo.hideFlags = HideFlags.DontSave;
                    lgo.transform.SetParent(go.transform, false);
                    lgo.transform.localRotation = Quaternion.LookRotation(Vector3.up);   // 筋の向き（筋の +Y）に光らせる
                    h.light = lgo.AddComponent<Light>();
                    h.light.type = LightType.Spot;
                    h.light.spotAngle = beamAngle * 2.4f;
                    h.light.range = beamLength * 1.6f;
                    h.light.intensity = lightIntensity;
                    h.light.shadows = LightShadows.None;
                }
                heads.Add(h);
            }
            else if (t.name.StartsWith("NeonStep_") && t.TryGetComponent<Renderer>(out var r))
            {
                steps.Add(r);
                var m = r.sharedMaterial;
                stepColors.Add(m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white);
            }
        }
        // 階段は下の段から順番に
        var order = new List<int>();
        for (int i = 0; i < steps.Count; i++) order.Add(i);
        order.Sort((a, b) => string.CompareOrdinal(steps[a].name, steps[b].name));
        var s2 = new List<Renderer>(); var c2 = new List<Color>();
        foreach (var i in order) { s2.Add(steps[i]); c2.Add(stepColors[i]); }
        steps.Clear(); steps.AddRange(s2); stepColors.Clear(); stepColors.AddRange(c2);
    }

    void Update()
    {
        float t = Time.time;
        int pattern = Mathf.FloorToInt(t / Mathf.Max(1f, patternSeconds)) % 4;
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.Repeat(t, patternSeconds) / 1.2f);   // 切りかえは 1.2 秒でなめらかに
        int prevPattern = (pattern + 3) % 4;

        foreach (var h in heads)
        {
            Vector2 a = Lerp(Aim(prevPattern, h, t), Aim(pattern, h, t), blend);
            // pan = 縦の軸まわり、tilt = 横の軸まわり（休みの向きからの角度）
            h.t.localRotation = Quaternion.AngleAxis(a.x, Vector3.up) * Quaternion.AngleAxis(a.y, Vector3.right) * h.rest;

            float hue = Mathf.Repeat(t / Mathf.Max(1f, colorCycleSeconds) + h.index * 0.17f + (h.floor ? 0.5f : 0f), 1f);
            var color = Color.HSVToRGB(hue, saturation, 1f);
            if (h.beam != null)
            {
                h.beam.GetPropertyBlock(block);
                block.SetColor("_Color", color);
                block.SetFloat("_Intensity", beamIntensity);
                h.beam.SetPropertyBlock(block);
            }
            if (h.light != null) h.light.color = color;
        }

        // 階段のネオン：下の段から順番に明るく
        for (int i = 0; i < steps.Count; i++)
        {
            float k = 0.55f + 0.45f * Mathf.Max(0f, Mathf.Sin(t * stepChaseSpeed - i * 0.9f));
            steps[i].GetPropertyBlock(block);
            block.SetColor("_EmissionColor", stepColors[i] * k * 1.3f);
            steps[i].SetPropertyBlock(block);
        }
    }

    // 動き方ごとの向き（x = 首ふり、y = かたむき）。ローカルの +Z が客席の向き
    // つるしたライト（下向き）は y がマイナスで客席へ、床のライト（上向き）は y がプラスで客席へかたむく
    Vector2 Aim(int pattern, Head h, float t)
    {
        float w = t * speed;
        float side = (h.index % 2 == 0) ? -1f : 1f;
        float lean = h.floor ? 15f : -30f;           // 客席のほうへ少しかたむける
        switch (pattern)
        {
            case 0:  // ゆらゆら（全部そろって左右に）
                return new Vector2(Mathf.Sin(w * 0.9f) * swing, lean + Mathf.Sin(w * 0.6f) * 8f);
            case 1:  // 交差（となりどうし反対に）
                return new Vector2(side * Mathf.Sin(w * 1.3f) * swing, lean + 10f * side);
            case 2:  // ぐるぐる（円をかく。1 つずつずらす）
                float p = w * 1.6f + h.index * 0.8f;
                return new Vector2(Mathf.Cos(p) * swing * 0.8f, lean + Mathf.Sin(p) * swing * 0.6f);
            default: // そろって客席へ、ゆっくり波打つ
                return new Vector2(Mathf.Sin(w * 0.5f + h.index * 0.6f) * swing * 0.4f, lean * 1.5f);
        }
    }

    static Vector2 Lerp(Vector2 a, Vector2 b, float k) => a + (b - a) * k;

    // 根もとが細く、先が太い円すい（+Y にのびる。uv.y = 0 根もと → 1 先）
    static Mesh MakeCone(float length, float radius, float rootRadius, int seg)
    {
        var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        float slope = (radius - rootRadius) / length;
        for (int i = 0; i <= seg; i++)
        {
            float a = 2f * Mathf.PI * i / seg;
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            var n = (d - Vector3.up * slope).normalized;
            verts.Add(d * rootRadius); normals.Add(n); uvs.Add(new Vector2(i / (float)seg, 0f));
            verts.Add(d * radius + Vector3.up * length); normals.Add(n); uvs.Add(new Vector2(i / (float)seg, 1f));
        }
        for (int i = 0; i < seg; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            tris.AddRange(new[] { a, b, d, a, d, c });
        }
        var mesh = new Mesh { name = "StageBeamCone", hideFlags = HideFlags.DontSave };
        mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        mesh.bounds = new Bounds(Vector3.up * length / 2, new Vector3(radius * 2, length, radius * 2));
        return mesh;
    }

    void OnDestroy()
    {
        if (beamMesh != null) Destroy(beamMesh);
    }
}

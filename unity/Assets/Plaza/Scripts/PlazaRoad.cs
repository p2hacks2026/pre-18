// 道と川。点を置くと、なめらかな道（または川）を地面にそって作る。
// 作り方：メニュー Tools > Plaza > 道と川をつくる → 「道を作る」か「川を作る」
//         → Scene ビューで Shift + 左クリックで点を足す
// ・道：灰色のレンガ。当たり判定は無し（下の地面の上をそのまま歩ける）
// ・川：水が「はじめの点 → おわりの点」へ流れる。岸に見えない壁を付けられる（渡れない川）
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class PlazaRoad : MonoBehaviour
{
    public enum Kind { Road, River }

    [Tooltip("道（灰色のレンガ）か、川（流れる水）か")]
    public Kind kind = Kind.Road;
    [Tooltip("点（このオブジェクトから見た位置）。Scene ビューで動かせる")]
    public List<Vector3> points = new List<Vector3>();
    [Range(0.5f, 20f), Tooltip("幅 m（川は水の幅）")]
    public float width = 2.5f;
    [Range(0f, 2f), Tooltip("両はしのふちの幅 m（道は濃い灰色、川は砂の岸）")]
    public float edgeWidth = 0.2f;
    [Tooltip("ぐるっと一周する形にする")]
    public bool loop = false;
    [Tooltip("川だけ：岸に見えない壁を付けて、渡れないようにする")]
    public bool blockPlayer = true;
    [Tooltip("地面にそわせる")]
    public bool snapToGround = true;
    [Tooltip("地面から浮かせる高さ m（重なるときは、上にしたい方を少し大きく。橋のように道を川の上に通すなど）")]
    public float lift = 0.04f;
    [Range(0.2f, 2f), Tooltip("細かさ m（小さいほどなめらか）")]
    public float step = 0.5f;

    [Header("川だけ：地面をへこませる")]
    [Range(0f, 3f), Tooltip("川の底の深さ m（0 = へこませない）")]
    public float carveDepth = 0.6f;
    [Range(0.5f, 6f), Tooltip("岸の坂の幅 m（大きいほどなだらか）")]
    public float bankWidth = 2f;
    [Range(0f, 1f), Tooltip("水面を、まわりの地面から何 m 下げるか")]
    public float waterDrop = 0.2f;

    const string WallName = "Wall_River";

    // 川の水面と川底の高さ（線の点ごと、ワールドの y）。作り直すときに計算して、場面に保存する
    [SerializeField, HideInInspector] List<float> waterLevels = new List<float>();
    [SerializeField, HideInInspector] List<float> bedLevels = new List<float>();
    [SerializeField, HideInInspector] List<bool> inWaterBody = new List<bool>();
    [SerializeField, HideInInspector] bool flowReversed;
    public IReadOnlyList<float> BedLevels => bedLevels;

    void OnEnable()
    {
        var mf = GetComponent<MeshFilter>();
        if (mf.sharedMesh == null) Rebuild();
        if (kind == Kind.River) PlazaRiverCarve.Schedule();
    }

    // 川を消したり隠したりしたら、地面のへこみも作り直す
    void OnDisable()
    {
        if (kind == Kind.River) PlazaRiverCarve.Schedule();
    }

    public List<Vector3> CurveWorld() => SampleCurve();

#if UNITY_EDITOR
    void OnValidate() => UnityEditor.EditorApplication.delayCall += () =>
    {
        if (this == null) return;
        ApplyMaterials();
        Rebuild();
    };

    void Reset() => ApplyMaterials();

    // 道・川のマテリアルを Assets/Plaza/Materials に用意して付ける（無ければ作る）
    public void ApplyMaterials()
    {
        var mats = kind == Kind.River
            ? new[] { GetMaterial("PlazaRiver", "ToonRiver", null, Color.white), GetMaterial("PlazaRiverBank", "Toon", null, new Color(0.99f, 0.88f, 0.62f)) }
            : new[] { GetMaterial("PlazaRoad", "Toon", "RoadBrick", Color.white), GetMaterial("PlazaRoadEdge", "Toon", null, new Color(0.42f, 0.42f, 0.48f)) };
        var mr = GetComponent<MeshRenderer>();
        if (mats[0] != null && mats[1] != null && (mr.sharedMaterials.Length != 2 || mr.sharedMaterials[0] != mats[0] || mr.sharedMaterials[1] != mats[1]))
            mr.sharedMaterials = mats;
    }

    static Material GetMaterial(string name, string shaderFile, string texture, Color color)
    {
        string path = "Assets/Plaza/Materials/" + name + ".mat";
        var m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        var shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/Plaza/Shaders/" + shaderFile + ".shader");
        if (shader == null) return null;
        if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Plaza/Materials"))
            UnityEditor.AssetDatabase.CreateFolder("Assets/Plaza", "Materials");
        m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", 0f);
        if (texture != null)
            m.SetTexture("_BaseMap", UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Plaza/Textures/" + texture + ".png"));
        UnityEditor.AssetDatabase.CreateAsset(m, path);
        return m;
    }
#endif

    // 点のあいだをなめらかにつないだ線（ワールドの位置）
    List<Vector3> SampleCurve()
    {
        var result = new List<Vector3>();
        int n = points.Count;
        if (n < 2) return result;
        int segments = loop ? n : n - 1;
        Vector3 P(int i) => transform.TransformPoint(points[loop ? (i % n + n) % n : Mathf.Clamp(i, 0, n - 1)]);
        for (int s = 0; s < segments; s++)
        {
            Vector3 p0 = P(s - 1), p1 = P(s), p2 = P(s + 1), p3 = P(s + 2);
            int count = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(p1, p2) / step));
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                result.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t
                                   + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t));
            }
        }
        result.Add(loop ? result[0] : P(n - 1));
        return result;
    }

    // 真上から下へ光線を飛ばして、地面の高さを調べる（見えない壁と、自分は無視）
    float GroundY(Vector3 p)
    {
        if (!snapToGround) return p.y;
        var hits = Physics.RaycastAll(p + Vector3.up * 50f, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        foreach (var h in hits)
        {
            if (h.collider.name.StartsWith("Wall") || h.collider.transform.IsChildOf(transform)) continue;
            if (h.point.y > best) best = h.point.y;
        }
        return float.IsNegativeInfinity(best) ? p.y : best;
    }

    // 複製すると形（Mesh）も共有されるので、そのときは自分用を作り直す
    bool SharedWithOther(Mesh mesh)
    {
        foreach (var other in FindObjectsByType<PlazaRoad>(FindObjectsSortMode.None))
        {
            if (other == this) continue;
            if (other.GetComponent<MeshFilter>().sharedMesh == mesh) return true;
            var w = other.transform.Find(WallName);
            if (w != null && w.TryGetComponent<MeshCollider>(out var c) && c.sharedMesh == mesh) return true;
        }
        return false;
    }

    Mesh OwnMesh(Mesh mesh, string name)
    {
        if (mesh == null || mesh.name != name || SharedWithOther(mesh)) mesh = new Mesh { name = name };
        mesh.Clear();
        return mesh;
    }

    public void Rebuild()
    {
        var mf = GetComponent<MeshFilter>();
        var mesh = OwnMesh(mf.sharedMesh, "PlazaRoadMesh");
        mf.sharedMesh = mesh;

        var curve = SampleCurve();
        bool carved = kind == Kind.River && carveDepth > 0f;
        if (carved && curve.Count >= 2)
        {
            PlazaRiverCarve.RestoreAll();                     // へこませる前の地面で、水面の高さを決める
            Physics.SyncTransforms();
            ComputeLevels(curve);
        }
        if (kind == Kind.River) PlazaRiverCarve.ApplyAll();   // 地面をへこませてから、岸の高さを調べる
        UpdateWall(curve);
        if (curve.Count < 2) return;
        if (snapToGround) Physics.SyncTransforms();

        // 1 か所につき：左のふち（外→内）/ 水の左 / 水の右 / 右のふち（内→外）
        float half = width * 0.5f;
        float water = carved ? PlazaRiverCarve.Reach(half, bankWidth) : half;   // へこんだ川は、水を岸の下までのばす（地面にかくれる）
        float outer = carved ? water + edgeWidth : half + edgeWidth;
        int E = carved ? 4 : 1;                                                   // 岸の坂にそわせるため、ふちを細かく分ける
        var offsets = new List<float>();
        for (int k = 0; k <= E; k++) offsets.Add(-Mathf.Lerp(outer, half, k / (float)E));
        offsets.Add(-water); offsets.Add(water);
        for (int k = 0; k <= E; k++) offsets.Add(Mathf.Lerp(half, outer, k / (float)E));
        int stride = offsets.Count, wl = E + 1;

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var across = new List<Vector2>();
        float dist = 0f;
        for (int i = 0; i < curve.Count; i++)
        {
            var right = Right(curve, i);
            if (i > 0) dist += Vector3.Distance(curve[i], curve[i - 1]);
            // へこんだ川の水面（湖や海の中は、その水面より少し下にして、湖・海の水に隠す）
            float waterY = 0f;
            if (carved && i < waterLevels.Count) waterY = waterLevels[i] - (inWaterBody[i] ? 0.03f : 0f);
            for (int k = 0; k < stride; k++)
            {
                float o = offsets[k];
                var p = curve[i] + right * o;
                bool isWater = k == wl || k == wl + 1;
                p.y = carved && isWater ? waterY : GroundY(p) + lift;
                verts.Add(transform.InverseTransformPoint(p));
                uvs.Add(new Vector2(o / 2f, (carved && flowReversed ? -dist : dist) / 2f));   // 模様 1 枚 = 2m。低い方へ流れる
                across.Add(new Vector2(o / half, 0f));        // 川のシェーダー用：左の岸 -1 〜 右の岸 1
            }
        }

        var main = new List<int>();
        var edge = new List<int>();
        for (int i = 0; i < curve.Count - 1; i++)
        {
            int a = i * stride, b = a + stride;
            void Quad(List<int> list, int l, int r)
            {
                list.Add(a + l); list.Add(b + l); list.Add(b + r);
                list.Add(a + l); list.Add(b + r); list.Add(a + r);
            }
            for (int k = 0; k < E; k++) Quad(edge, k, k + 1);
            Quad(main, wl, wl + 1);
            for (int k = wl + 2; k < stride - 1; k++) Quad(edge, k, k + 1);
        }
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetUVs(1, across);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(main, 0);
        mesh.SetTriangles(edge, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // 水面の高さを決める：
    //  ・湖や海の上の点は、その水面の高さ
    //  ・陸の上は、地面から waterDrop 下
    //  ・水は低い方へ流れるので、低い端に向かって水面が上がらないようにする（湖から出た川は、湖の高さから下るだけ）
    void ComputeLevels(List<Vector3> curve)
    {
        int n = curve.Count;
        var surfaces = new List<(Bounds b, float y)>();
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (r.name == "Lake" || r.name == "Sea") surfaces.Add((r.bounds, r.bounds.max.y));

        float drop = Mathf.Min(waterDrop, carveDepth * 0.9f);
        var raw = new float[n];
        var inside = new bool[n];
        for (int i = 0; i < n; i++)
        {
            float g = GroundY(curve[i]);
            raw[i] = g - drop;
            foreach (var (b, y) in surfaces)
            {
                var p = curve[i];
                if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z || g >= y) continue;
                if (!inside[i] || y < raw[i]) raw[i] = y;
                inside[i] = true;
            }
        }
        flowReversed = raw[n - 1] > raw[0];                   // 高い端から低い端へ流れる
        waterLevels.Clear(); bedLevels.Clear(); inWaterBody.Clear();
        for (int i = 0; i < n; i++) { waterLevels.Add(0f); bedLevels.Add(0f); inWaterBody.Add(inside[i]); }
        float level = float.MaxValue;
        float water = Mathf.Max(0.2f, carveDepth - drop);     // 水の深さ
        for (int k = 0; k < n; k++)
        {
            int i = flowReversed ? n - 1 - k : k;
            level = Mathf.Min(level, raw[i]);
            waterLevels[i] = level;
            bedLevels[i] = level - water;
        }
    }

    Vector3 Right(List<Vector3> curve, int i)
    {
        Vector3 prev = curve[Mathf.Max(i - 1, 0)], next = curve[Mathf.Min(i + 1, curve.Count - 1)];
        if (loop && (i == 0 || i == curve.Count - 1)) { prev = curve[curve.Count - 2]; next = curve[1]; }
        var forward = next - prev;
        forward.y = 0;
        if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
        return Vector3.Cross(Vector3.up, forward.normalized);
    }

    // 川の両岸に見えない壁（当たり判定だけ）を作る。道や「渡れる川」なら消す
    void UpdateWall(List<Vector3> curve)
    {
        var wall = transform.Find(WallName);
        bool want = kind == Kind.River && blockPlayer && curve.Count >= 2;
        if (!want)
        {
            if (wall != null)
            {
                if (Application.isPlaying) Destroy(wall.gameObject);
                else DestroyImmediate(wall.gameObject);
            }
            return;
        }
        if (wall == null)
        {
            wall = new GameObject(WallName).transform;
            wall.SetParent(transform, false);
            wall.gameObject.AddComponent<MeshCollider>();
        }
        var col = wall.GetComponent<MeshCollider>();
        var mesh = OwnMesh(col.sharedMesh, "PlazaRiverWall");

        if (snapToGround) Physics.SyncTransforms();
        float half = width * 0.5f;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        foreach (float side in new[] { -half, half })
        {
            int start = verts.Count;
            for (int i = 0; i < curve.Count; i++)
            {
                var p = curve[i] + Right(curve, i) * side;
                float y = GroundY(p);
                verts.Add(wall.InverseTransformPoint(new Vector3(p.x, y - 0.5f, p.z)));
                verts.Add(wall.InverseTransformPoint(new Vector3(p.x, y + 2.5f, p.z)));
            }
            for (int i = 0; i < curve.Count - 1; i++)
            {
                int a = start + i * 2, b = a + 2;
                tris.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });   // 表
                tris.AddRange(new[] { a, b + 1, b, a, a + 1, b + 1 });   // 裏
            }
        }
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        col.sharedMesh = null;
        col.sharedMesh = mesh;
    }
}

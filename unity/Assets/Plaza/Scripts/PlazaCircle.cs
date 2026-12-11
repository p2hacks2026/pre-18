// 自分で置ける、レンガの丸い広場。
// 作り方：メニュー Tools > Plaza > 丸い広場を置く（または「道と川」ウィンドウのボタン）
// ・移動ツール（W）で好きな所へ。地面のでこぼこに自動でそう
// ・大きさ・ふちの太さは Inspector で変えられる
// ・レンガは道ツールと同じ（PlazaRoad / PlazaRoadEdge のマテリアル）。輪の向きに並ぶ
using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class PlazaCircle : MonoBehaviour
{
    [Range(1f, 30f), Tooltip("半径 m（ふちを含む）")]
    public float radius = 5f;
    [Range(0f, 2f), Tooltip("ふち（濃い色の石）の太さ m。0 でふちなし")]
    public float edgeWidth = 0.5f;
    [Range(0f, 0.3f), Tooltip("地面から浮かせる高さ m（地面に埋まらないように）")]
    public float lift = 0.04f;
    [Tooltip("地面のでこぼこにそわせる")]
    public bool snapToGround = true;

    const string MeshName = "PlazaCircleMesh";

    void OnEnable()
    {
        if (GetComponent<MeshFilter>().sharedMesh == null) Rebuild();
    }

#if UNITY_EDITOR
    void OnValidate() => UnityEditor.EditorApplication.delayCall += () =>
    {
        if (this == null) return;
        ApplyMaterials();
        Rebuild();
    };

    void Reset() => ApplyMaterials();

    // 動かしたら地面にそわせ直す
    void Update()
    {
        if (Application.isPlaying || !transform.hasChanged) return;
        transform.hasChanged = false;
        Rebuild();
    }

    public void ApplyMaterials()
    {
        var mats = new[]
        {
            GetMaterial("PlazaRoad", "RoadBrick", Color.white),
            GetMaterial("PlazaRoadEdge", null, new Color(0.42f, 0.42f, 0.48f)),
        };
        if (mats[0] == null || mats[1] == null) return;
        var mr = GetComponent<MeshRenderer>();
        if (mr.sharedMaterials.Length != 2 || mr.sharedMaterials[0] != mats[0] || mr.sharedMaterials[1] != mats[1])
            mr.sharedMaterials = mats;
    }

    // 道ツールと同じマテリアルを使う（無ければ同じ設定で作る）
    static Material GetMaterial(string name, string texture, Color color)
    {
        string path = "Assets/Plaza/Materials/" + name + ".mat";
        var m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        var shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/Plaza/Shaders/Toon.shader");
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

    // 真上から光線を飛ばして地面の高さを調べる（見えない壁・自分・ほかの広場は無視）。ローカルの高さで返す
    float GroundLocalY(Vector3 local)
    {
        if (!snapToGround) return 0f;
        var p = transform.TransformPoint(local);
        float best = float.NegativeInfinity;
        foreach (var h in Physics.RaycastAll(p + Vector3.up * 50f, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.name.StartsWith("Wall") || h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<PlazaCircle>() != null) continue;
            if (h.point.y > best) best = h.point.y;
        }
        return float.IsNegativeInfinity(best) ? 0f : transform.InverseTransformPoint(new Vector3(p.x, best, p.z)).y;
    }

    public void Rebuild()
    {
        var mf = GetComponent<MeshFilter>();
        var mesh = mf.sharedMesh;
        bool shared = false;                                   // 複製すると形も共有されるので、そのときは自分用を作る
        if (mesh != null)
            foreach (var other in FindObjectsByType<PlazaCircle>(FindObjectsSortMode.None))
                if (other != this && other.GetComponent<MeshFilter>().sharedMesh == mesh) shared = true;
        if (mesh == null || mesh.name != MeshName || shared) mesh = new Mesh { name = MeshName };
        mesh.Clear();
        if (snapToGround) Physics.SyncTransforms();

        float inner = Mathf.Max(0.1f, radius - edgeWidth);
        int rings = Mathf.Max(2, Mathf.CeilToInt(inner / 0.5f));            // 0.5m ごとの輪
        int segs = Mathf.Clamp(Mathf.CeilToInt(2f * Mathf.PI * radius / 0.5f), 24, 256);
        var verts = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var brick = new System.Collections.Generic.List<int>();
        var edge = new System.Collections.Generic.List<int>();

        // 1 つの輪の点（つなぎ目でレンガがずれないよう、最後の点は最初と同じ位置で UV だけ違う）
        int Ring(float r)
        {
            int start = verts.Count;
            int bricks = Mathf.Max(1, Mathf.RoundToInt(2f * Mathf.PI * r / 2f));  // 模様 1 枚 = 2m
            for (int i = 0; i <= segs; i++)
            {
                float a = 2f * Mathf.PI * i / segs;
                var local = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                local.y = GroundLocalY(local) + lift;
                verts.Add(local);
                uvs.Add(new Vector2(bricks * (float)i / segs, r / 2f));
            }
            return start;
        }
        void Band(int a, int b, System.Collections.Generic.List<int> tris)
        {
            for (int i = 0; i < segs; i++)
                tris.AddRange(new[] { a + i, b + i, b + i + 1, a + i, b + i + 1, a + i + 1 });
        }

        // まん中
        int center = verts.Count;
        verts.Add(new Vector3(0f, GroundLocalY(Vector3.zero) + lift, 0f));
        uvs.Add(new Vector2(0f, 0f));
        int prev = Ring(inner / rings);
        for (int i = 0; i < segs; i++) brick.AddRange(new[] { center, prev + i, prev + i + 1 });
        for (int k = 2; k <= rings; k++)
        {
            int cur = Ring(inner * k / rings);
            Band(prev, cur, brick);
            prev = cur;
        }
        if (edgeWidth > 0.01f)                                               // ふち
        {
            int outer = Ring(radius);
            Band(prev, outer, edge);
        }

        mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(brick, 0);
        mesh.SetTriangles(edge, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mf.sharedMesh = mesh;
    }
}

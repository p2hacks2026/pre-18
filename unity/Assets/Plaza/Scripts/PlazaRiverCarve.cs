// 川の形に合わせて、島の地面（IslandGround）と小石（Pebbles）をへこませる。
// 川を引く・動かす・消すと自動で作り直される（自分で付ける必要はない）。
// 元の形は original に覚えておき、毎回そこから作り直すので、何度やっても深くなりすぎない。
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class PlazaRiverCarve : MonoBehaviour
{
    [Tooltip("へこませる前の形（自動で入る）")]
    public Mesh original;

    static readonly string[] Targets = { "IslandGround", "Pebbles" };

    // 川の中心からの横の距離 d で、どのくらいへこむか（1 = 川の底、0 = へこまない）
    // 岸の坂は、川の幅のふち（d = half）の少し内側から始まって、少し外側で終わる
    public static float Profile(float d, float half, float bank)
    {
        float inner = half - bank * 0.6f, outer = half + bank * 0.4f;
        float t = Mathf.Clamp01((d - inner) / Mathf.Max(outer - inner, 0.01f));
        return 1f - t * t * (3f - 2f * t);
    }

    public static float Reach(float half, float bank) => half + bank * 0.4f;

    // いったん全部、へこませる前の形に戻す（川の水面の高さを、元の地面で調べるため）
    public static void RestoreAll()
    {
        if (Application.isPlaying) return;
        foreach (var c in FindObjectsByType<PlazaRiverCarve>(FindObjectsSortMode.None))
        {
            if (c.original == null) continue;
            var mf = c.GetComponent<MeshFilter>();
            var col = c.GetComponent<MeshCollider>();
            if (col != null && col.sharedMesh != c.original) col.sharedMesh = c.original;
            if (mf != null && mf.sharedMesh != c.original) mf.sharedMesh = c.original;
        }
    }

    // 場面にある川ぜんぶで、地面をへこませ直す（遊んでいる間はしない）
    public static void ApplyAll()
    {
        if (Application.isPlaying) return;
        var rivers = new List<(PlazaRoad road, List<Vector3> curve)>();
        foreach (var r in FindObjectsByType<PlazaRoad>(FindObjectsSortMode.None))
        {
            if (!r.isActiveAndEnabled || r.kind != PlazaRoad.Kind.River || r.carveDepth <= 0f) continue;
            var c = r.CurveWorld();
            if (c.Count >= 2) rivers.Add((r, c));
        }
        foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if (System.Array.IndexOf(Targets, mf.name) < 0) continue;
            var carve = mf.GetComponent<PlazaRiverCarve>();
            if (carve == null)
            {
                if (rivers.Count == 0) continue;
                carve = mf.gameObject.AddComponent<PlazaRiverCarve>();
            }
            carve.Apply(mf, rivers);
        }
    }

#if UNITY_EDITOR
    static bool scheduled;
    // あとでまとめて 1 回だけ作り直す（川を消したとき・元に戻したときなど）
    public static void Schedule()
    {
        if (scheduled) return;
        scheduled = true;
        UnityEditor.EditorApplication.delayCall += () => { scheduled = false; ApplyAll(); };
    }
#else
    public static void Schedule() { }
#endif

    void Apply(MeshFilter mf, List<(PlazaRoad road, List<Vector3> curve)> rivers)
    {
        if (original == null) original = mf.sharedMesh;
        if (original == null) return;
        var col = GetComponent<MeshCollider>();

        if (rivers.Count == 0)
        {
            // 川が無くなったら元の形に戻す
            if (mf.sharedMesh != original) mf.sharedMesh = original;
            if (col != null && col.sharedMesh != original) col.sharedMesh = original;
            return;
        }

        string carvedName = original.name + "_Carved";
        var mesh = mf.sharedMesh;
        if (mesh == null || mesh == original || mesh.name != carvedName)
        {
            mesh = Instantiate(original);
            mesh.name = carvedName;
        }

        var src = original.vertices;
        var verts = (Vector3[])src.Clone();
        var toWorld = transform.localToWorldMatrix;
        var toLocal = transform.worldToLocalMatrix;

        foreach (var (road, curve) in rivers)
        {
            float half = road.width * 0.5f, bank = road.bankWidth, depth = road.carveDepth;
            float reach = Reach(half, bank);
            // 川のまわりの四角（ここから外の点は調べない）
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var p in curve)
            {
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
            minX -= reach; maxX += reach; minZ -= reach; maxZ += reach;

            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 w0 = toWorld.MultiplyPoint3x4(verts[i]);
                if (w0.x < minX || w0.x > maxX || w0.z < minZ || w0.z > maxZ) continue;
                float d = DistanceXZ(curve, w0, out int seg, out float t);
                if (d >= reach) continue;
                float p = Profile(d, half, bank);
                Vector3 orig = toWorld.MultiplyPoint3x4(src[i]);
                // 川底の高さ（川が決めた高さ。無ければ、元の地面から depth 下）
                var beds = road.BedLevels;
                float target = beds.Count == curve.Count
                    ? Mathf.Lerp(orig.y, Mathf.Lerp(beds[seg], beds[seg + 1], t), p)
                    : orig.y - depth * p;
                // 低くするだけ（川が重なっても、深い方だけになる）
                if (target < w0.y)
                    verts[i] = toLocal.MultiplyPoint3x4(new Vector3(w0.x, target, w0.z));
            }
        }

        mesh.vertices = verts;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (mf.sharedMesh != mesh) mf.sharedMesh = mesh;
        if (col != null) { col.sharedMesh = null; col.sharedMesh = mesh; }
    }

    static float DistanceXZ(List<Vector3> curve, Vector3 p, out int bestSeg, out float bestT)
    {
        float best = float.MaxValue;
        bestSeg = 0; bestT = 0f;
        for (int s = 0; s < curve.Count - 1; s++)
        {
            float ax = curve[s].x, az = curve[s].z;
            float dx = curve[s + 1].x - ax, dz = curve[s + 1].z - az;
            float len2 = dx * dx + dz * dz;
            float t = len2 > 1e-8f ? Mathf.Clamp01(((p.x - ax) * dx + (p.z - az) * dz) / len2) : 0f;
            float ex = ax + dx * t - p.x, ez = az + dz * t - p.z;
            float d2 = ex * ex + ez * ez;
            if (d2 < best) { best = d2; bestSeg = s; bestT = t; }
        }
        return Mathf.Sqrt(best);
    }
}

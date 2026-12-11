// 広場を整えるメニュー（画面いちばん上のメニュー Tools > Plaza > 広場を整える）
// ・地面につける … 置いたパーツ（Assets/Plaza/Models の物）の足もとを、島の地面・広場の床にぴったりつける
//                   大きな木は、近くのレンガの花壇のまん中にそろえる（石だたみも同じまん中へ）
// ・道を整える   … 点の間かくをそろえてなめらかにし、はしを近くの道・丸い広場につなぐ。点が無い道は消す
// ・鳩を置く     … 噴水・ベンチ・像・花壇・屋台などのまわりに、小さな群れで鳩を置く（像の頭にも 1 羽）
// どれも Ctrl + Z で元に戻せます
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlazaTidy
{
    const string Models = "Assets/Plaza/Models/";

    [MenuItem("Tools/Plaza/広場を整える（ぜんぶ）", false, 35)]
    static void TidyAll()
    {
        Undo.SetCurrentGroupName("広場を整える");
        int g = Undo.GetCurrentGroup();
        int a = GroundAll();
        int b = TidyRoads();
        int c = PlacePigeons();
        Undo.CollapseUndoOperations(g);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[Plaza] 整えました：地面につけた物 {a} 個、道 {b} 本、鳩 {c} 羽。元に戻すときは Ctrl + Z。");
    }

    [MenuItem("Tools/Plaza/広場を整える：地面につけるだけ", false, 36)]
    static void MenuGround() { Run("地面につける", () => $"地面につけた物 {GroundAll()} 個"); }

    [MenuItem("Tools/Plaza/広場を整える：道だけ", false, 37)]
    static void MenuRoads() { Run("道を整える", () => $"整えた道 {TidyRoads()} 本"); }

    [MenuItem("Tools/Plaza/広場を整える：鳩だけ", false, 38)]
    static void MenuPigeons() { Run("鳩を置く", () => $"置いた鳩 {PlacePigeons()} 羽"); }

    static void Run(string name, System.Func<string> work)
    {
        Undo.SetCurrentGroupName(name);
        int g = Undo.GetCurrentGroup();
        string msg = work();
        Undo.CollapseUndoOperations(g);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[Plaza] {msg}。元に戻すときは Ctrl + Z。");
    }

    // ---------- 共通 ----------
    // 置いたパーツ（いちばん外のプレハブ）と、その元のファイル名
    static List<(GameObject go, string model)> Parts()
    {
        var list = new List<(GameObject, string)>();
        foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var go = t.gameObject;
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;
                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (string.IsNullOrEmpty(path) || !path.StartsWith(Models)) continue;
                list.Add((go, System.IO.Path.GetFileNameWithoutExtension(path)));
            }
        return list;
    }

    static bool HasAncestor(Transform t, string prefix)
    {
        for (; t != null; t = t.parent) if (t.name.StartsWith(prefix)) return true;
        return false;
    }

    // 地面 = 島の地面（IslandGround）と広場の床（PlazaGround）
    static bool IsGround(Collider c, Transform self)
    {
        if (self != null && c.transform.IsChildOf(self)) return false;
        return c.name == "IslandGround" || HasAncestor(c.transform, "PlazaGround");
    }

    static bool GroundY(Vector3 p, Transform self, out float y)
    {
        y = float.NegativeInfinity;
        foreach (var h in Physics.RaycastAll(new Vector3(p.x, 300f, p.z), Vector3.down, 600f, ~0, QueryTriggerInteraction.Ignore))
            if (IsGround(h.collider, self) && h.point.y > y) y = h.point.y;
        return !float.IsNegativeInfinity(y);
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // 平たく広い物（床・石だたみ・ステージ）は全体の下を、ほかの物（木・街灯など）は根もとのまわりだけ調べる
    static readonly HashSet<string> Wide = new HashSet<string> { "PlazaGround", "CobblePatch", "OutdoorStage", "LawnMound", "Stall" };

    // 床のようにしく物（タイルの床・石だたみ）は、下の地面より上に出す（埋まらないように）
    static readonly HashSet<string> Floors = new HashSet<string> { "PlazaGround", "CobblePatch" };

    // 足もとの何か所かで地面の高さを調べる。ふつうはいちばん低い所（浮かないように）、床はいちばん高い所（埋まらないように）
    static bool FootprintY(GameObject go, out float y)
    {
        var b = WorldBounds(go);
        string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
        string model = path == null ? "" : System.IO.Path.GetFileNameWithoutExtension(path);
        bool wide = Wide.Contains(model);
        bool floor = Floors.Contains(model);
        float cap = wide ? float.PositiveInfinity : 0.6f * Mathf.Max(1f, go.transform.lossyScale.x);   // 崖の下まで落ちないように
        var c = go.transform.position;
        y = floor ? float.NegativeInfinity : float.PositiveInfinity;
        bool any = false;
        var samples = new List<Vector3> { c };
        foreach (float k in new[] { 0.35f, 0.7f })
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                samples.Add(new Vector3(c.x + Mathf.Cos(a) * Mathf.Min(b.extents.x * k, cap), 0f, c.z + Mathf.Sin(a) * Mathf.Min(b.extents.z * k, cap)));
            }
        foreach (var s in samples)
            if (GroundY(s, go.transform, out float gy)) { y = floor ? Mathf.Max(y, gy) : Mathf.Min(y, gy); any = true; }
        if (floor && any) y += 0.02f;                                // 少しだけ上に（ちらつかないように）
        return any;
    }

    // ---------- 1. 地面につける ----------
    static readonly HashSet<string> Skip = new HashSet<string> { "IslandMap", "Pigeon" };

    public static int GroundAll()
    {
        Physics.SyncTransforms();
        var parts = Parts().Where(p => !Skip.Contains(p.model)).ToList();
        int count = 0;

        // 広場の床を先に（ほかの物はその上に立つ）
        foreach (var (go, model) in parts.Where(p => p.model == "PlazaGround"))
            if (FootprintY(go, out float y)) { Move(go, y); count++; }
        Physics.SyncTransforms();

        // 大きな木・石だたみを、近くの花壇のまん中にそろえる
        var done = new HashSet<GameObject>();
        foreach (var (planter, _) in parts.Where(p => p.model == "BrickPlanter"))
        {
            var group = new List<GameObject> { planter };
            float s = planter.transform.lossyScale.x;
            foreach (var (go, model) in parts)
            {
                if (done.Contains(go) || (model != "BigTree" && model != "CobblePatch")) continue;
                float reach = (model == "BigTree" ? 4f : 7f) * s;
                if (Flat(go.transform.position - planter.transform.position).magnitude > reach) continue;
                Undo.RecordObject(go.transform, "そろえる");
                var p = planter.transform.position;
                go.transform.position = new Vector3(p.x, go.transform.position.y, p.z);
                if (model == "BigTree")
                {
                    go.transform.rotation = planter.transform.rotation;
                    go.transform.localScale = planter.transform.localScale;   // 木の根もとは花壇の土の高さに合わせてある
                }
                group.Add(go);
                done.Add(go);
            }
            Physics.SyncTransforms();
            float gy = float.NegativeInfinity;
            foreach (var go in group)
                if (FootprintY(go, out float y)) gy = Mathf.Max(gy, y);
            if (float.IsNegativeInfinity(gy)) continue;
            foreach (var go in group) { Move(go, gy); count++; }
            done.Add(planter);
        }

        foreach (var (go, model) in parts)
        {
            if (model == "PlazaGround" || done.Contains(go)) continue;
            if (FootprintY(go, out float y)) { Move(go, y); count++; }
        }

        // 丸い広場は自分で地面にそう。道より少し上にして、重なってちらつかないように
        foreach (var c in Object.FindObjectsByType<PlazaCircle>(FindObjectsSortMode.None))
        {
            Undo.RecordObject(c, "丸い広場");
            c.lift = 0.08f;
            if (GroundY(c.transform.position, c.transform, out float y))
            {
                Undo.RecordObject(c.transform, "丸い広場");
                c.transform.position = new Vector3(c.transform.position.x, y, c.transform.position.z);
            }
            c.Rebuild();
            count++;
        }
        return count;
    }

    static void Move(GameObject go, float y)
    {
        Undo.RecordObject(go.transform, "地面につける");
        var p = go.transform.position;
        go.transform.position = new Vector3(p.x, y, p.z);
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // ---------- 2. 道を整える ----------
    public static int TidyRoads()
    {
        Physics.SyncTransforms();
        var roads = Object.FindObjectsByType<PlazaRoad>(FindObjectsSortMode.None)
                          .Where(r => r.kind == PlazaRoad.Kind.Road).ToList();
        foreach (var r in roads.Where(r => r.points.Count < 2).ToList())   // 点が無い道は消す
        {
            Undo.DestroyObjectImmediate(r.gameObject);
            roads.Remove(r);
        }
        if (roads.Count == 0) return 0;

        // いまの形（ほかの道につなぐのに使う）
        var curves = roads.ToDictionary(r => r, r => r.CurveWorld());
        var circles = Object.FindObjectsByType<PlazaCircle>(FindObjectsSortMode.None);

        int i = 0;
        foreach (var road in roads)
        {
            var dense = curves[road];
            if (dense.Count < 2) continue;
            // 1) 長さにそって、ほぼ 5m ごとに点を置き直す（間かくがそろって、カーブがなめらかに）
            var acc = new List<float> { 0f };
            for (int k = 1; k < dense.Count; k++) acc.Add(acc[k - 1] + Vector3.Distance(dense[k - 1], dense[k]));
            float len = acc[acc.Count - 1];
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 5f));
            var pts = new List<Vector3>();
            for (int k = 0; k <= n; k++)
            {
                if (road.loop && k == n) break;
                pts.Add(At(dense, acc, len * k / n));
            }
            // 2) 小さなガタガタをならす（はしは動かさない）
            for (int pass = 0; pass < 2; pass++)
            {
                var sm = new List<Vector3>(pts);
                for (int k = 0; k < pts.Count; k++)
                {
                    bool end = !road.loop && (k == 0 || k == pts.Count - 1);
                    if (end) continue;
                    var a = pts[(k - 1 + pts.Count) % pts.Count];
                    var b = pts[(k + 1) % pts.Count];
                    sm[k] = pts[k] * 0.5f + (a + b) * 0.25f;
                }
                pts = sm;
            }
            // 3) はしを、近くの道・丸い広場につなぐ
            if (!road.loop)
                foreach (int e in new[] { 0, pts.Count - 1 })
                    pts[e] = Connect(pts[e], road, roads, curves, circles);
            // 4) 高さは地面にそろえる（道ツールも地面にそわせる）
            for (int k = 0; k < pts.Count; k++)
                if (GroundY(pts[k], null, out float y)) pts[k] = new Vector3(pts[k].x, y, pts[k].z);

            Undo.RecordObject(road, "道を整える");
            road.points = pts.Select(p => road.transform.InverseTransformPoint(p)).ToList();
            road.snapToGround = true;
            road.step = 0.4f;
            road.lift = 0.04f + 0.006f * i++;      // 重なる所でちらつかないよう、少しずつ高さを変える
            road.Rebuild();
        }
        return roads.Count;
    }

    static Vector3 At(List<Vector3> pts, List<float> acc, float d)
    {
        for (int k = 1; k < pts.Count; k++)
            if (acc[k] >= d)
            {
                float t = Mathf.InverseLerp(acc[k - 1], acc[k], d);
                return Vector3.Lerp(pts[k - 1], pts[k], t);
            }
        return pts[pts.Count - 1];
    }

    static Vector3 Connect(Vector3 p, PlazaRoad self, List<PlazaRoad> roads, Dictionary<PlazaRoad, List<Vector3>> curves, PlazaCircle[] circles)
    {
        float best = 3.5f;
        Vector3 to = p;
        foreach (var c in circles)                        // 丸い広場：ふちの少し内側へ
        {
            var d = Flat(p - c.transform.position);
            float rad = c.radius * c.transform.lossyScale.x;
            if (d.magnitude < rad - 0.5f) return p;           // もう広場の中
            float gap = d.magnitude - rad;
            if (gap < best && d.sqrMagnitude > 1e-4f)
            {
                best = gap;
                to = c.transform.position + d.normalized * (rad - 0.6f);
            }
        }
        foreach (var r in roads)                          // ほかの道：いちばん近い所へ
        {
            if (r == self) continue;
            var cv = curves[r];
            for (int k = 1; k < cv.Count; k++)
            {
                var q = ClosestOnSegment(p, cv[k - 1], cv[k]);
                float d = Flat(q - p).magnitude;
                if (d < best) { best = d; to = q; }
            }
        }
        return to;
    }

    static Vector3 ClosestOnSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = Flat(b - a);
        float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(Flat(p - a), ab) / ab.sqrMagnitude);
        return Vector3.Lerp(a, b, t);
    }

    // ---------- 3. 鳩を置く ----------
    // 鳩の群れを置く物（上から順に。同じ種類の物には 1 群れだけ。全部で MaxFlocks 群れまで）
    static readonly string[] FlockAt = { "Fountain", "Bench", "BrickPlanter", "Stall" };
    const int MaxFlocks = 4;

    public static int PlacePigeons()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Pigeon.fbx");
        if (prefab == null) { Debug.LogWarning("[Plaza] " + Models + "Pigeon.fbx がありません。"); return 0; }
        Physics.SyncTransforms();

        var old = GameObject.Find("Pigeons");
        if (old != null) Undo.DestroyObjectImmediate(old);
        var group = new GameObject("Pigeons");
        Undo.RegisterCreatedObjectUndo(group, "鳩を置く");

        // 鳩の大きさ：Mii の大きさに合わせる（鳩は Mii = 1m のときの大きさで作ってある）
        float scale = 1f;
        foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (root.name.Contains("Mii")) { scale = root.transform.lossyScale.x; break; }

        var rand = new System.Random(20261211);
        float R(float a, float b) => a + (float)rand.NextDouble() * (b - a);
        int count = 0;
        var placed = new List<Vector3>();
        var parts = Parts();

        int flocksMade = 0;
        foreach (var target in FlockAt)
        {
            if (flocksMade >= MaxFlocks) break;
            var found = parts.FirstOrDefault(p => p.model == target);
            if (found.go == null) continue;
            var go = found.go;
            string model = found.model;
            int flocks = 1;
            flocksMade++;
            var b = WorldBounds(go);
            float ring = Mathf.Max(b.extents.x, b.extents.z);
            for (int f = 0; f < flocks; f++)
            {
                // 群れの場所：物のまわり（広場の床は中のあいている所）
                float a = R(0f, Mathf.PI * 2f);
                float dist = model == "PlazaGround" ? ring * R(0.3f, 0.7f) : ring + scale * R(0.8f, 1.8f);
                var center = go.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * dist;
                float facing = R(0f, 360f);
                int n = rand.Next(2, 4);
                for (int k = 0; k < n; k++)
                {
                    for (int tries = 0; tries < 6; tries++)
                    {
                        var p = center + new Vector3(R(-1f, 1f), 0f, R(-1f, 1f)) * scale * 1.1f;
                        if (!GroundY(p, null, out float y) || y < -0.1f) continue;    // 海・湖には置かない
                        p.y = y;
                        if (placed.Any(q => (q - p).magnitude < 0.45f * scale)) continue;
                        if (Blocked(p, scale)) continue;
                        Spawn(prefab, group.transform, p, facing + R(-70f, 70f), rand.NextDouble() < 0.3, scale * R(0.9f, 1.1f));
                        placed.Add(p);
                        count++;
                        break;
                    }
                }
            }
        }

        // 像の頭の上に 1 羽
        foreach (var (go, model) in parts.Where(p => p.model == "ClarkStatue").Take(1))
        {
            var b = WorldBounds(go);
            var top = new Vector3(go.transform.position.x, b.max.y + 1f, go.transform.position.z);
            if (Physics.Raycast(top, Vector3.down, out var hit, 5f * Mathf.Max(1f, scale), ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.transform.IsChildOf(go.transform))
            {
                Spawn(prefab, group.transform, hit.point, go.transform.eulerAngles.y + 180f, false, scale * 0.9f);
                count++;
            }
        }

        if (count == 0) Undo.DestroyObjectImmediate(group);
        return count;
    }

    // ほかの物（かべ・ベンチ・木など）にめりこむ所には置かない
    static bool Blocked(Vector3 p, float scale)
    {
        foreach (var c in Physics.OverlapSphere(p + Vector3.up * 0.3f * scale, 0.22f * scale, ~0, QueryTriggerInteraction.Ignore))
            if (!IsGround(c, null)) return true;
        return false;
    }

    static void Spawn(GameObject prefab, Transform parent, Vector3 p, float yaw, bool pecking, float scale)
    {
        var bird = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        bird.transform.SetParent(parent, false);
        bird.transform.SetPositionAndRotation(p, Quaternion.Euler(pecking ? 18f : 0f, yaw, 0f));   // 3 割はえさをつつく
        bird.transform.localScale = Vector3.one * scale;
        Undo.RegisterCreatedObjectUndo(bird, "鳩を置く");
    }
}

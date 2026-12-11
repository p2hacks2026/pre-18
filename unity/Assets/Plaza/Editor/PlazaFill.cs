// 島のあいている所に、小物（植えこみ・花・草・石・キノコ・木）を自動で置いて、さびしさを減らす。ネッシーを海に置く
// メニュー：Tools > Plaza > すきまをかざる ／ ネッシーを海に置く（どちらも Ctrl + Z で元に戻せる）
// 道・丸い広場・置いた物・浜・森・Mii のまわりはよける。もう一度押すと、前に置いた小物を消して置き直す
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlazaFill
{
    const string Models = "Assets/Plaza/Models/";
    const string GroupName = "Decorations";

    [MenuItem("Tools/Plaza/すきまをかざる（小物を置く）", false, 22)]
    static void MenuFill() => Run("すきまをかざる", () => $"置いた小物 {Fill()} 個");

    [MenuItem("Tools/Plaza/ネッシーを海に置く", false, 23)]
    static void MenuNessie() => Run("ネッシーを置く", () => PlaceNessie() ? "ネッシーを海に置きました" : "ネッシーを置けませんでした（島か SeaNessie.fbx がありません）");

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
    static GameObject Island()
    {
        foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);
                if (path == Models + "IslandMap.fbx") return t.gameObject;
            }
        return null;
    }

    static float MiiScale(out Vector3 miiPos)
    {
        miiPos = new Vector3(9999, 0, 9999);
        foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (root.name.Contains("Mii")) { miiPos = root.transform.position; return root.transform.lossyScale.x; }
        return 1f;
    }

    static GameObject Load(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Models + name + ".fbx");

    // いちばん上に当たった物が島の地面なら、その高さ（ほかの物の上や、広場の床の上なら false）
    static bool OpenGround(Vector3 p, out float y)
    {
        y = 0;
        var hits = Physics.RaycastAll(new Vector3(p.x, 300f, p.z), Vector3.down, 600f, ~0, QueryTriggerInteraction.Ignore);
        if (hits.Length == 0) return false;
        var top = hits.OrderByDescending(h => h.point.y).First();
        if (top.collider.name != "IslandGround") return false;
        y = top.point.y;
        return true;
    }

    static float DistToPolyline(Vector3 p, List<Vector3> pts)
    {
        float best = float.MaxValue;
        for (int i = 0; i + 1 < pts.Count; i++)
        {
            var a = new Vector2(pts[i].x, pts[i].z);
            var b = new Vector2(pts[i + 1].x, pts[i + 1].z);
            var q = new Vector2(p.x, p.z);
            var ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude) : 0f;
            best = Mathf.Min(best, (a + ab * t - q).magnitude);
        }
        return best;
    }

    // ---------- すきまをかざる ----------
    struct Item { public string model; public float size; public float scaleMin, scaleMax; }

    // かざりの組み合わせ（ひとかたまりで置く）
    static readonly Item[][] Themes =
    {
        new[] { It("DecoFlowers", 0.5f), It("DecoFlowers", 0.5f), It("DecoGrass", 0.4f) },
        new[] { It("DecoBush", 0.8f), It("DecoFlowers", 0.5f), It("DecoFlowers", 0.5f) },
        new[] { It("DecoBush", 0.8f), It("DecoBush", 0.8f), It("DecoGrass", 0.4f) },
        new[] { It("DecoRocks", 0.8f), It("DecoGrass", 0.4f), It("DecoMushrooms", 0.4f) },
        new[] { It("Tree", 1.2f, 0.9f, 1.15f), It("DecoBush", 0.8f), It("DecoFlowers", 0.5f), It("DecoMushrooms", 0.4f) },
        new[] { It("DecoGrass", 0.4f), It("DecoGrass", 0.4f), It("DecoFlowers", 0.5f) },
        new[] { It("Tree", 1.2f, 0.9f, 1.15f), It("Tree", 1.2f, 0.8f, 1.0f), It("DecoGrass", 0.4f) },
    };
    static readonly float[] ThemeWeight = { 3, 3, 2, 2, 2, 2, 1 };

    static Item It(string m, float size, float a = 0.8f, float b = 1.2f) => new Item { model = m, size = size, scaleMin = a, scaleMax = b };

    // 置いてある物（Models のプレハブ）。島・鳩・ネッシー・前に置いた小物はのぞく
    static List<GameObject> PlacedParts()
    {
        var list = new List<GameObject>();
        foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name == GroupName || root.name == "Pigeons") continue;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var go = t.gameObject;
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;
                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (string.IsNullOrEmpty(path) || !path.StartsWith(Models)) continue;
                string n = System.IO.Path.GetFileNameWithoutExtension(path);
                if (n == "IslandMap" || n == "Pigeon" || n == "SeaNessie") continue;
                list.Add(go);
            }
        }
        return list;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // いちばんあいている所（まわりの物・道・広場からいちばん遠い所）から順に、かざりのかたまりを置いていく。
    // どこも「さびしい」と言えない広さ（gap）になるまでくり返す
    public static int Fill()
    {
        var island = Island();
        if (island == null) { Debug.LogWarning("[Plaza] 島（IslandMap）がシーンにありません。"); return 0; }

        var old = GameObject.Find(GroupName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        Physics.SyncTransforms();

        float scale = MiiScale(out var miiPos);
        var prefabs = Themes.SelectMany(t => t).Select(i => i.model).Distinct().ToDictionary(m => m, Load);
        foreach (var kv in prefabs.Where(kv => kv.Value == null))
            Debug.LogWarning("[Plaza] " + Models + kv.Key + ".fbx がありません。");

        var roads = Object.FindObjectsByType<PlazaRoad>(FindObjectsSortMode.None).Where(r => r.points.Count >= 2).ToList();
        var curves = roads.ToDictionary(r => r, r => r.CurveWorld());
        var circles = Object.FindObjectsByType<PlazaCircle>(FindObjectsSortMode.None);

        var forestT = island.transform.Find("Forest");
        Bounds? forest = null;
        if (forestT != null && forestT.TryGetComponent<Renderer>(out var fr)) forest = fr.bounds;

        Bounds area = default;
        bool any = false;
        foreach (var c in island.GetComponentsInChildren<Collider>())
            if (c.name == "IslandGround") { if (!any) area = c.bounds; else area.Encapsulate(c.bounds); any = true; }
        if (!any) { Debug.LogWarning("[Plaza] 島の地面（IslandGround）の当たり判定がありません。"); return 0; }

        // まわりの物（中心と半径）
        var obstacles = PlacedParts().Select(go => { var b = WorldBounds(go); return (c: Flat(b.center), r: Mathf.Max(b.extents.x, b.extents.z)); }).ToList();
        float walk = 1.2f * scale;                                       // 道や物のまわりに残す歩くすきま

        // 置けるかもしれない場所（2m ごと）と、そこの「あき具合」
        var cand = new List<Vector3>();
        var empty = new List<float>();
        for (float x = area.min.x + 1f; x < area.max.x; x += 2f)
            for (float z = area.min.z + 1f; z < area.max.z; z += 2f)
            {
                var p = new Vector3(x, 0, z);
                if (forest.HasValue && forest.Value.Contains(new Vector3(x, forest.Value.center.y, z))) continue;
                if (!OpenGround(p, out float y) || !Inland(p, y, 6f)) continue;
                if ((Flat(p) - Flat(miiPos)).magnitude < 3f * scale) continue;
                float e = float.MaxValue;
                foreach (var r in roads) e = Mathf.Min(e, DistToPolyline(p, curves[r]) - r.width * 0.5f);
                foreach (var c in circles) e = Mathf.Min(e, (Flat(c.transform.position) - Flat(p)).magnitude - c.radius - c.edgeWidth);
                foreach (var o in obstacles) e = Mathf.Min(e, (o.c - Flat(p)).magnitude - o.r);
                if (e < walk + 0.5f * scale) continue;                   // 道・物にくっつきすぎる所には置かない
                p.y = y;
                cand.Add(p);
                empty.Add(e);
            }

        var group = new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(group, "すきまをかざる");
        var rand = new System.Random(20261212);
        float R(float a, float b) => a + (float)rand.NextDouble() * (b - a);

        float gap = 3.2f * scale;                                       // これより広くあいている所がなくなるまでうめる
        var placed = new List<(Vector3 p, float r)>();
        int count = 0, clusters = 0;
        while (cand.Count > 0 && clusters < 300)
        {
            int best = 0;
            for (int i = 1; i < empty.Count; i++) if (empty[i] > empty[best]) best = i;
            if (empty[best] < gap) break;
            var c0 = cand[best];
            clusters++;

            // 広くあいている所ほど、木の入った大きなかたまりにする
            var theme = Pick(rand, empty[best] > gap * 2.2f);
            float yaw0 = R(0, 360);
            float clusterR = 0f;
            for (int i = 0; i < theme.Length; i++)
            {
                var it = theme[i];
                if (!prefabs.TryGetValue(it.model, out var prefab) || prefab == null) continue;
                float s = scale * R(it.scaleMin, it.scaleMax);
                float rad = it.size * s;
                for (int tries = 0; tries < 6; tries++)
                {
                    var p = i == 0 ? c0 : c0 + Quaternion.Euler(0, yaw0 + i * 115f + R(-35, 35), 0) * Vector3.forward * R(0.9f, 1.7f) * scale;
                    if (!OpenGround(p, out float y) || !Inland(p, y, 5f)) continue;
                    p.y = y;
                    if (placed.Any(q => (Flat(q.p) - Flat(p)).magnitude < q.r + rad)) continue;
                    if (Near(p, rad + walk, roads, curves, circles)) continue;
                    if (Blocked(p, rad)) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    go.transform.SetParent(group.transform, false);
                    go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, R(0, 360), 0));
                    go.transform.localScale = Vector3.one * s;
                    Undo.RegisterCreatedObjectUndo(go, "すきまをかざる");
                    placed.Add((p, rad));
                    clusterR = Mathf.Max(clusterR, (Flat(p) - Flat(c0)).magnitude + rad);
                    count++;
                    break;
                }
            }
            clusterR = Mathf.Max(clusterR, 1f * scale);

            // 置いたかたまりのまわりの「あき具合」を小さくする
            for (int i = empty.Count - 1; i >= 0; i--)
            {
                float d = (Flat(cand[i]) - Flat(c0)).magnitude - clusterR;
                if (d < walk) { cand.RemoveAt(i); empty.RemoveAt(i); continue; }
                empty[i] = Mathf.Min(empty[i], d);
            }
        }

        if (count == 0) Undo.DestroyObjectImmediate(group);
        return count;
    }
    static Item[] Pick(System.Random rand, bool big)
    {
        // big = 広くあいている所：木の入ったかたまりを選びやすくする
        var w = ThemeWeight.Select((x, i) => Themes[i].Any(it => it.model == "Tree") ? (big ? x * 3f : x * 0.5f) : x).ToArray();
        float total = w.Sum(), r = (float)rand.NextDouble() * total;
        for (int i = 0; i < Themes.Length; i++) { r -= w[i]; if (r <= 0) return Themes[i]; }
        return Themes[0];
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

    // まわり 8 方向も平らな島の地面なら「内陸」（浜と海ぎわの坂にはおかない）
    static bool Inland(Vector3 p, float y, float d)
    {
        for (int k = 0; k < 8; k++)
        {
            float a = k * Mathf.PI / 4f;
            var q = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d;
            bool hit = false;
            foreach (var h in Physics.RaycastAll(new Vector3(q.x, 300f, q.z), Vector3.down, 600f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.name == "IslandGround") { hit = h.point.y > y - 0.05f; break; }
            if (!hit) return false;
        }
        return true;
    }

    // 道と丸い広場のそば
    static bool Near(Vector3 p, float margin, List<PlazaRoad> roads, Dictionary<PlazaRoad, List<Vector3>> curves, PlazaCircle[] circles)
    {
        foreach (var r in roads)
            if (DistToPolyline(p, curves[r]) < r.width * 0.5f + margin) return true;
        foreach (var c in circles)
            if ((Flat(c.transform.position) - Flat(p)).magnitude < c.radius + c.edgeWidth + margin) return true;
        return false;
    }

    // ほかの物（置いた物・かべなど）とぶつかる
    static bool Blocked(Vector3 p, float rad)
    {
        foreach (var c in Physics.OverlapSphere(p + Vector3.up * (rad + 0.3f), rad + 0.3f, ~0, QueryTriggerInteraction.Ignore))
            if (c.name != "IslandGround") return true;
        return false;
    }

    // ---------- ネッシー ----------
    public static bool PlaceNessie()
    {
        var island = Island();
        var prefab = Load("SeaNessie");
        if (island == null || prefab == null) return false;

        var old = GameObject.Find("SeaNessie");
        if (old != null) Undo.DestroyObjectImmediate(old);

        float scale = MiiScale(out _);
        // 島の東西のうち広場に近い方（島の +X 側）の沖。水面の高さ = 島の高さ − 0.4
        Bounds area = default; bool any = false;
        foreach (var c in island.GetComponentsInChildren<Collider>())
            if (c.name == "IslandGround") { if (!any) area = c.bounds; else area.Encapsulate(c.bounds); any = true; }
        var t = island.transform;
        var plaza = t.position;
        float x = any ? area.max.x + 22f : plaza.x + 60f;
        var p = new Vector3(x, t.position.y - 0.4f * t.lossyScale.y, plaza.z);

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = "SeaNessie";
        go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, -90, 0));
        go.transform.localScale = Vector3.one * scale;
        Undo.RegisterCreatedObjectUndo(go, "ネッシーを置く");
        Selection.activeGameObject = go;
        return true;
    }
}

// Unity がスクリプトを読み込んだとき（またはシーンを開いたとき）、Forest シーンにまだ小物がなければ、
// 1 回だけ自動で「すきまをかざる」と「ネッシーを海に置く」をして、シーンを保存する。
// もう一度やりたいときは、メニューの Tools > Plaza > すきまをかざる を押す
[InitializeOnLoad]
static class PlazaFillAuto
{
    const string Key = "PlazaFill.AutoDone.v1";

    static PlazaFillAuto()
    {
        EditorApplication.delayCall += TryAuto;
        EditorSceneManager.sceneOpened += (s, m) => EditorApplication.delayCall += TryAuto;
    }

    static void TryAuto()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorPrefs.GetBool(Key, false)) return;
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "Forest" || !scene.isLoaded) return;
        if (GameObject.Find("Decorations") != null) { EditorPrefs.SetBool(Key, true); return; }
        if (AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Plaza/Models/DecoBush.fbx") == null ||
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Plaza/Models/SeaNessie.fbx") == null) return;   // まだ読み込み中

        Undo.SetCurrentGroupName("すきまをかざる（自動）");
        int g = Undo.GetCurrentGroup();
        int n = PlazaFill.Fill();
        bool nessie = GameObject.Find("SeaNessie") != null || PlazaFill.PlaceNessie();
        Undo.CollapseUndoOperations(g);
        if (n == 0) return;                                              // 島がまだない等：次の機会にもう一度
        EditorPrefs.SetBool(Key, true);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Plaza] 自動で小物を {n} 個置き、{(nessie ? "ネッシーも海に置いて" : "")}シーンを保存しました。元に戻すときは Ctrl + Z。");
    }
}
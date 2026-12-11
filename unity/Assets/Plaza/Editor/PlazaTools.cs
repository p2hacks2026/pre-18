// 広場・島づくり用のメニュー（画面いちばん上のメニュー Tools > Plaza）
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class PlazaTools
{
    const string Models = "Assets/Plaza/Models/";
    const string Materials = "Assets/Plaza/Materials/";

    // ---------- 島をまるごと置く ----------
    [MenuItem("Tools/Plaza/島をまるごと置く（地図・パーツ・風）", false, 0)]
    static void PlaceIsland()
    {
        var map = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "IslandMap.fbx");
        if (map == null)
        {
            EditorUtility.DisplayDialog("Plaza", Models + "IslandMap.fbx がありません。", "OK");
            return;
        }
        var island = (GameObject)PrefabUtility.InstantiatePrefab(map);
        island.transform.position = Vector3.zero;
        Undo.RegisterCreatedObjectUndo(island, "島を置く");
        int count = PlaceParts(island);
        if (Object.FindFirstObjectByType<PlazaWind>() == null) CreateWind();
        Selection.activeGameObject = island;
        Debug.Log($"[Plaza] 島を置きました（パーツ {count} 個）。");
    }

    // ---------- 目印にパーツを置く ----------
    [MenuItem("Tools/Plaza/選んだ地図の目印にパーツを置く", false, 1)]
    static void PlaceSelected()
    {
        int count = 0;
        foreach (var go in Selection.gameObjects) count += PlaceParts(go);
        Debug.Log($"[Plaza] パーツを {count} 個置きました。");
    }

    [MenuItem("Tools/Plaza/選んだ地図の目印にパーツを置く", true)]
    static bool PlaceSelectedValid() => Selection.gameObjects.Length > 0;

    // Spot_〇〇（_1 などの番号は無視）の場所に Models/〇〇.fbx を置く。置いたパーツの中の目印にも置く
    static int PlaceParts(GameObject root)
    {
        string groupName = root.name + "_Parts";
        var old = GameObject.Find(groupName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        var group = new GameObject(groupName);
        Undo.RegisterCreatedObjectUndo(group, "パーツを置く");
        int count = PlaceInto(root, group.transform, 0);
        if (count == 0) Undo.DestroyObjectImmediate(group);
        return count;
    }

    static int PlaceInto(GameObject root, Transform group, int depth)
    {
        if (depth > 3) return 0;
        int count = 0;
        foreach (var spot in root.GetComponentsInChildren<Transform>(true))
        {
            if (!spot.name.StartsWith("Spot_")) continue;
            string key = Regex.Replace(spot.name.Substring(5), @"_\d+$", "");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Models + key + ".fbx");
            if (prefab == null) continue;   // PlayerStart・Plaza2・Stage などは目印だけ
            var part = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            part.transform.SetPositionAndRotation(spot.position, spot.rotation);
            part.transform.SetParent(group, true);
            Undo.RegisterCreatedObjectUndo(part, "パーツを置く");
            count += 1 + PlaceInto(part, group, depth + 1);
        }
        return count;
    }

    // ---------- 道と川 ----------
    [MenuItem("Tools/Plaza/道を作る", false, 20)]
    [MenuItem("GameObject/Plaza/道を作る", false, 10)]
    public static void CreateRoad() => CreatePath(PlazaRoad.Kind.Road);

    [MenuItem("Tools/Plaza/川を作る", false, 21)]
    [MenuItem("GameObject/Plaza/川を作る", false, 11)]
    public static void CreateRiver() => CreatePath(PlazaRoad.Kind.River);

    static void CreatePath(PlazaRoad.Kind kind)
    {
        bool river = kind == PlazaRoad.Kind.River;
        string groupName = river ? "Rivers" : "Roads";
        var parent = GameObject.Find(groupName);
        if (parent == null)
        {
            parent = new GameObject(groupName);
            Undo.RegisterCreatedObjectUndo(parent, "道・川を作る");
        }
        var go = new GameObject(river ? "River" : "Road", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent.transform, false);
        var path = go.AddComponent<PlazaRoad>();
        path.kind = kind;
        if (river)
        {
            path.width = 4f;
            path.edgeWidth = 0.6f;
            path.lift = 0.05f;
        }
        path.ApplyMaterials();
        Undo.RegisterCreatedObjectUndo(go, "道・川を作る");
        Selection.activeGameObject = go;
        SceneView.lastActiveSceneView?.Focus();
        Debug.Log($"[Plaza] {(river ? "川" : "道")}を作りました。Scene ビューで Shift + 左クリックすると、地面に点を足せます。");
    }
    // ---------- 丸い広場 ----------
    [MenuItem("Tools/Plaza/丸い広場を置く", false, 22)]
    [MenuItem("GameObject/Plaza/丸い広場を置く", false, 12)]
    public static void CreateCircle()
    {
        var parent = GameObject.Find("Squares");
        if (parent == null)
        {
            parent = new GameObject("Squares");
            Undo.RegisterCreatedObjectUndo(parent, "丸い広場を置く");
        }
        var go = new GameObject("CircleSquare", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent.transform, false);
        // Scene ビューのまん中に見えている地面に置く
        var view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            var cam = view.camera.transform;
            go.transform.position = Physics.Raycast(cam.position, cam.forward, out var hit, 500f) ? hit.point : view.pivot;
        }
        var circle = go.AddComponent<PlazaCircle>();
        circle.ApplyMaterials();
        circle.Rebuild();
        Undo.RegisterCreatedObjectUndo(go, "丸い広場を置く");
        Selection.activeGameObject = go;
        Debug.Log("[Plaza] 丸い広場を置きました。移動（W）で好きな所へ。大きさは Inspector の Radius で変えられます。");
    }

    // ---------- 風 ----------
    [MenuItem("Tools/Plaza/風を置く", false, 30)]
    static void CreateWind()
    {
        var go = new GameObject("Wind");
        var wind = go.AddComponent<PlazaWind>();
        wind.lineShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Plaza/Shaders/WindLine.shader");
        Undo.RegisterCreatedObjectUndo(go, "風を置く");
        Selection.activeGameObject = go;
    }
}

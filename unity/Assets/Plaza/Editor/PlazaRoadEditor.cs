// 道（PlazaRoad）を Scene ビューで編集する
//  ・Shift + 左クリック：地面の上に点を足す（道の最後につながる）
//  ・白い丸をドラッグ：点を動かす（地面にくっつく）
//  ・白い丸をクリックすると黄色になる → Inspector のボタンで消す / 次に足す
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PlazaRoad))]
public class PlazaRoadEditor : Editor
{
    int selected = -1;

    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox(
            "Scene ビューで：\n" +
            "・Shift + 左クリック … 地面に点を足す\n" +
            "・白い丸をドラッグ … 点を動かす\n" +
            "・白い丸をクリック … 選ぶ（黄色）→ 下のボタンで消す・足す", MessageType.Info);
        DrawDefaultInspector();

        var road = (PlazaRoad)target;
        bool valid = selected >= 0 && selected < road.points.Count;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField(valid ? $"選んでいる点：{selected + 1} 番目" : "選んでいる点：なし");
        using (new EditorGUI.DisabledScope(!valid))
        {
            if (GUILayout.Button("選んだ点を消す"))
            {
                Undo.RecordObject(road, "道の点を消す");
                road.points.RemoveAt(selected);
                selected = -1;
                road.Rebuild();
            }
            if (GUILayout.Button("選んだ点の次に点を足す"))
            {
                Undo.RecordObject(road, "道の点を足す");
                var a = road.points[selected];
                var b = selected + 1 < road.points.Count ? road.points[selected + 1] : a + (a - (selected > 0 ? road.points[selected - 1] : a - Vector3.forward * 3f));
                road.points.Insert(selected + 1, (a + b) * 0.5f);
                selected++;
                road.Rebuild();
            }
        }
        if (GUILayout.Button("作り直す（地面を動かしたあとに押す）"))
            road.Rebuild();
    }

    static bool GroundHit(Ray ray, out Vector3 point)
    {
        Physics.SyncTransforms();
        point = default;
        float best = float.PositiveInfinity;
        foreach (var h in Physics.RaycastAll(ray, 1000f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.name.StartsWith("Wall") || h.distance >= best) continue;
            best = h.distance;
            point = h.point;
        }
        return !float.IsPositiveInfinity(best);
    }

    void OnSceneGUI()
    {
        var road = (PlazaRoad)target;
        var tr = road.transform;
        var e = Event.current;

        // 道の線（点を結んだ形）
        if (road.points.Count > 1)
        {
            var line = new Vector3[road.points.Count + (road.loop ? 1 : 0)];
            for (int i = 0; i < line.Length; i++) line[i] = tr.TransformPoint(road.points[i % road.points.Count]);
            Handles.color = new Color(1f, 1f, 1f, 0.5f);
            Handles.DrawAAPolyLine(3f, line);
        }

        // 点（白い丸）
        for (int i = 0; i < road.points.Count; i++)
        {
            var w = tr.TransformPoint(road.points[i]);
            float size = HandleUtility.GetHandleSize(w) * 0.12f;
            if (e.type == EventType.MouseDown && e.button == 0 && !e.shift && HandleUtility.DistanceToCircle(w, size) < 2f)
            {
                selected = i;
                Repaint();
            }
            Handles.color = i == selected ? Color.yellow : Color.white;
            EditorGUI.BeginChangeCheck();
            var moved = Handles.FreeMoveHandle(w, size, Vector3.zero, Handles.SphereHandleCap);
            if (EditorGUI.EndChangeCheck())
            {
                if (GroundHit(HandleUtility.GUIPointToWorldRay(HandleUtility.WorldToGUIPoint(moved)), out var hit))
                    moved = hit;
                Undo.RecordObject(road, "道の点を動かす");
                road.points[i] = tr.InverseTransformPoint(moved);
                selected = i;
                road.Rebuild();
            }
        }

        // Shift + 左クリックで点を足す（そのあいだは、ほかの物を選ばない）
        if (e.shift)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive);
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
            if (e.type == EventType.MouseDown && e.button == 0 &&
                GroundHit(HandleUtility.GUIPointToWorldRay(e.mousePosition), out var p))
            {
                Undo.RecordObject(road, "道の点を足す");
                road.points.Add(tr.InverseTransformPoint(p));
                selected = road.points.Count - 1;
                road.Rebuild();
                e.Use();
                Repaint();
            }
        }
    }
}

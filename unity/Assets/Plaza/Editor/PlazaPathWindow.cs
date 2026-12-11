// 道と川をつくるウィンドウ（メニュー Tools > Plaza > 道と川をつくる）
using UnityEditor;
using UnityEngine;

public class PlazaPathWindow : EditorWindow
{
    Vector2 scroll;

    [MenuItem("Tools/Plaza/道と川をつくる（ウィンドウ）", false, 19)]
    static void Open() => GetWindow<PlazaPathWindow>("道と川").Show();

    void OnHierarchyChange() => Repaint();
    void OnSelectionChange() => Repaint();

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "1. 下のボタンで、新しい道か川を作る\n" +
            "2. Scene ビューで Shift + 左クリック … 地面に点を足す\n" +
            "3. 白い丸をドラッグ … 点を動かす\n" +
            "4. 白い丸をクリック（黄色になる）… Inspector のボタンで消す・間に足す\n" +
            "川の水は、はじめに置いた点 → おわりの点 の向きに流れます。", MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("新しい道を作る（灰色のレンガ）", GUILayout.Height(36))) PlazaTools.CreateRoad();
            if (GUILayout.Button("新しい川を作る（流れる水）", GUILayout.Height(36))) PlazaTools.CreateRiver();
        }
        if (GUILayout.Button("丸い広場を置く（Scene ビューのまん中に置く）", GUILayout.Height(30))) PlazaTools.CreateCircle();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("いまある道と川（押すと選べます）", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        var all = FindObjectsByType<PlazaRoad>(FindObjectsSortMode.None);
        if (all.Length == 0) EditorGUILayout.LabelField("まだありません");
        foreach (var path in all)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                string label = $"{(path.kind == PlazaRoad.Kind.River ? "川" : "道")}　{path.name}（点 {path.points.Count} 個）";
                bool isSelected = Selection.activeGameObject == path.gameObject;
                if (GUILayout.Toggle(isSelected, label, "Button") && !isSelected)
                {
                    Selection.activeGameObject = path.gameObject;
                    SceneView.lastActiveSceneView?.FrameSelected();
                }
                if (GUILayout.Button("作り直す", GUILayout.Width(70))) path.Rebuild();
            }
        }
        EditorGUILayout.EndScrollView();
    }
}

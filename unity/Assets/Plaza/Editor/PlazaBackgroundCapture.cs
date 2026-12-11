using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 担当：イハ。広場の背景の絵を 1920×1080 の PNG で保存する（キャラメイクの画面の背景などに使う）。
// 3D の世界だけを撮るので、ボタンや文字（画面の上の UI）は写らない。キャラ（体が骨で動くモデル）も消して撮る。
// 使い方：上のメニューの Tools → Plaza → 背景の絵を撮る（…）。保存先はダウンロードの PlazaBackground.png。
// 画面を出さずに撮るときは：Unity.exe -batchmode -projectPath <unity> -executeMethod PlazaBackgroundCapture.Batch -quit
public static class PlazaBackgroundCapture
{
    const int Width = 1920, Height = 1080;

    [MenuItem("Tools/Plaza/背景の絵を撮る（Scene の見ている所から）", false, 50)]
    static void FromSceneView()
    {
        var view = SceneView.lastActiveSceneView;
        if (view == null || view.camera == null)
        {
            EditorUtility.DisplayDialog("背景の絵を撮る", "Scene の画面を一度クリックしてから、もう一度押してください。", "OK");
            return;
        }
        var t = view.camera.transform;
        Reveal(Capture(t.position, t.rotation, view.camera.fieldOfView, DefaultPath()));
    }

    [MenuItem("Tools/Plaza/背景の絵を撮る（Main Camera の位置から）", false, 51)]
    static void FromMainCamera()
    {
        var main = Camera.main;
        if (main == null)
        {
            EditorUtility.DisplayDialog("背景の絵を撮る", "シーンに Main Camera が見つかりません。", "OK");
            return;
        }
        Reveal(Capture(main.transform.position, main.transform.rotation, main.fieldOfView, DefaultPath()));
    }

    static string Downloads()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        Directory.CreateDirectory(folder);
        return folder;
    }
    static string DefaultPath() => Path.Combine(Downloads(), "PlazaBackground.png");
    static void Reveal(string path) { if (path != null) EditorUtility.RevealInFinder(path); }

    // 画面を出さない Unity（-batchmode -executeMethod PlazaBackgroundCapture.Batch）から呼ぶ。
    // Forest を開き、噴水のまわりをぐるっと回って、大きな木がよく入る向きから何枚か撮る（ダウンロード/PlazaBackground_候補）
    public static void Batch()
    {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Forest.unity");
        var outDir = Path.Combine(Downloads(), "PlazaBackground_候補");
        Directory.CreateDirectory(outDir);
        var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        var fountains = Array.FindAll(all, x => x.name.StartsWith("Fountain"));
        var trees = Array.FindAll(all, x => x.name.StartsWith("BigTree"));
        Debug.Log($"[背景の絵] 噴水 {fountains.Length} こ、大きな木 {trees.Length} 本");
        var main = Camera.main;
        if (main != null) Capture(main.transform.position, main.transform.rotation, main.fieldOfView, Path.Combine(outDir, "main_camera.png"));
        if (fountains.Length == 0) return;
        var f = fountains[0].position;
        Physics.SyncTransforms();
        int n = 0;
        foreach (var (dist, height, fov) in new[] { (11f, 1.8f, 45f), (17f, 2.6f, 40f) })
        {
            for (int k = 0; k < 12; k++)
            {
                float a = k * 30f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var ground = f + dir * dist + Vector3.up * 30f;
                if (!Physics.Raycast(ground, Vector3.down, out var hit, 60f)) continue;      // 下に地面が無い（海の上など）
                var eye = hit.point + Vector3.up * height;
                var look = f + Vector3.up * 1.6f;
                var forward = (look - eye).normalized;
                if (Physics.Raycast(eye, forward, out var block, Vector3.Distance(eye, look) - 3f)) continue;  // 手前に何かある
                // 大きな木が何本、画面に入るか
                int seen = 0;
                foreach (var t in trees)
                {
                    var v = Quaternion.Inverse(Quaternion.LookRotation(forward)) * (t.position + Vector3.up * 3f - eye);
                    if (v.z > 2f && v.z < 70f && Mathf.Abs(Mathf.Atan2(v.x, v.z)) < fov * 0.5f * Mathf.Deg2Rad * 16f / 9f) seen++;
                }
                var name = $"d{dist:0}_deg{k * 30:000}_trees{seen}.png";
                Capture(eye, Quaternion.LookRotation(forward), fov, Path.Combine(outDir, name));
                n++;
            }
        }
        Debug.Log($"[背景の絵] {n} 枚撮りました：{outDir}");
    }

    static string Capture(Vector3 position, Quaternion rotation, float fov, string path)
    {
        // 空の色などは Main Camera に合わせる
        var go = new GameObject("PlazaBackgroundCapture") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        var main = Camera.main;
        if (main != null)
        {
            cam.CopyFrom(main);
            var src = main.GetUniversalAdditionalCameraData();
            var dst = cam.GetUniversalAdditionalCameraData();
            dst.renderPostProcessing = src.renderPostProcessing;
            dst.antialiasing = src.antialiasing;
        }
        cam.transform.SetPositionAndRotation(position, rotation);
        cam.fieldOfView = fov;
        cam.aspect = (float)Width / Height;
        cam.enabled = false;

        // キャラ（骨で動くモデル）を一時的に消す
        var hidden = new List<Renderer>();
        foreach (var r in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (!r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }

        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        var shot = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        try
        {
            var request = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
            else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }

            var keep = RenderTexture.active;
            RenderTexture.active = rt;
            shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            shot.Apply();
            RenderTexture.active = keep;

            File.WriteAllBytes(path, shot.EncodeToPNG());
            Debug.Log($"[背景の絵] 保存しました：{path}");
            return path;
        }
        finally
        {
            foreach (var r in hidden) if (r != null) r.forceRenderingOff = false;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(shot);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}

using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

// プロジェクトの初期設定（イハ）。メニュー Tools → Project Setup から実行する。
// 何度実行しても同じ結果になる。決めた値は CLAUDE.md の「Unity 環境」と合わせる。
public static class ProjectSetup
{
    const string Root = "Assets/_Project";

    // CLAUDE.md の担当表のフォルダ
    static readonly string[] Folders =
    {
        "Common", "CharacterMake", "UI",          // イハ
        "Passing", "Plaza",                       // けんじ
        "Recording", "Motion", "Greeting",        // らいと
        "Dungeon",                                // まっちゃん
        "Art",                                    // るか
    };

    // ビルドに入れる順（先頭が起動シーン）
    static readonly string[] Scenes =
    {
        "UI/Title",
        "CharacterMake/CharacterMake",
        "UI/PassingList",
        "Recording/Recording",
        "Greeting/Greeting",
        "Plaza/Plaza",
        "Dungeon/Dungeon",
    };

    // URP テンプレートの説明用サンプル
    static readonly string[] Samples =
    {
        "Assets/Readme.asset",
        "Assets/TutorialInfo",
        "Assets/Scenes",
    };

    [MenuItem("Tools/Project Setup")]
    public static void Run()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // フォルダ。中身が空でも Git に残るよう .gitkeep を置く（Unity はドットファイルを無視する）
        foreach (var f in Folders)
        {
            var dir = $"{Root}/{f}";
            Directory.CreateDirectory(dir);
            var keep = Path.Combine(dir, ".gitkeep");
            if (!File.Exists(keep)) File.WriteAllText(keep, "");
        }
        AssetDatabase.Refresh();

        // シーン（無いものだけ作る）
        foreach (var s in Scenes)
        {
            var path = $"{Root}/{s}.unity";
            if (File.Exists(path)) continue;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, path);
        }
        EditorBuildSettings.scenes = Scenes
            .Select(s => new EditorBuildSettingsScene($"{Root}/{s}.unity", true))
            .ToArray();
        EditorSceneManager.OpenScene($"{Root}/{Scenes[0]}.unity");

        foreach (var p in Samples)
            if (AssetDatabase.IsValidFolder(p) || File.Exists(p)) AssetDatabase.DeleteAsset(p);

        // Player Settings
        // 会社名を変えると、エディタの保存データ（user_id・接続先）の置き場所が変わってリセットされるので、既定のままにする
        PlayerSettings.companyName = "DefaultCompany";
        PlayerSettings.productName = "XCLA!M";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.p2hacks2026.pre18");
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.p2hacks2026.pre18");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.iOS.locationUsageDescription = "近くの人とのすれちがいを判定するために使います（アプリを開いている間だけ）";
        PlayerSettings.iOS.cameraUsageDescription = "叫ぶときの動きを撮影するために使います";
        PlayerSettings.iOS.microphoneUsageDescription = "叫び声を録音するために使います";

        AssetDatabase.SaveAssets();
        Debug.Log("Project Setup 完了");
    }
}

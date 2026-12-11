using System.IO;
using UnityEditor;
using UnityEngine;

// 担当：るか。調整値のファイルが無ければ作る（手で作らなくていいように）。
static class SkillEffectSettingsCreator
{
    const string Path = "Assets/_Project/Art/Resources/Effects/SkillEffectSettings.asset";

    [InitializeOnLoadMethod]
    static void Init() => EditorApplication.delayCall += Create;

    static void Create()
    {
        if (File.Exists(Path)) return;
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
        AssetDatabase.Refresh();
        AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SkillEffectSettings>(), Path);
        AssetDatabase.SaveAssets();
    }
}

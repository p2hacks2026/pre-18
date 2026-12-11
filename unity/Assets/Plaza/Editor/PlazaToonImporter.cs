// Plaza フォルダに入れた FBX を、自動でトゥーン調にする（エディター専用）
// ・マテリアルを Plaza/Toon にして、Blender で付けた色を写す
// ・「Water」は噴水の動く水（Plaza/ToonWater）、「Sea」「Lake」は海と湖（Plaza/ToonSea）
// ・「IslandGround」は島の地面（Plaza/ToonGround。草・砂・岩を頂点の色で塗り分ける）
// ・木の葉と幹は風でゆれるようにする
// ・鳩以外には当たり判定（Mesh Collider）を付ける。海と湖の水面には付けない
// ・「Wall」で始まる物は見えない壁にする（見た目を消して、当たり判定だけ残す）
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

public class PlazaToonImporter : AssetPostprocessor
{
    const string ShaderFolder = "Assets/Plaza/Shaders/";
    const string TextureFolder = "Assets/Plaza/Textures/";

    // URP の標準の処理より後に動かして、シェーダーを上書きする
    public override int GetPostprocessOrder() => 100;

    // 数字を変えると、Plaza の FBX が自動で読み込み直される
    public override uint GetVersion() => 22;

    static bool IsPlaza(string path) => path.Replace('\\', '/').StartsWith("Assets/Plaza/");

    void OnPreprocessModel()
    {
        if (!IsPlaza(assetPath)) return;
        var importer = (ModelImporter)assetImporter;
        importer.addCollider = !(assetPath.EndsWith("Pigeon.fbx") || assetPath.EndsWith("DecoFlowers.fbx") || assetPath.EndsWith("DecoGrass.fbx")
                                  || assetPath.EndsWith("DecoMushrooms.fbx") || assetPath.EndsWith("SeaNessie.fbx"));   // 小さな花・草・キノコとネッシーは通りぬけられる
        importer.isReadable = assetPath.EndsWith("IslandMap.fbx");   // 川で地面をへこませるため、形を読めるようにする
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
    }

    void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] clips)
    {
        if (!IsPlaza(assetPath)) return;

        string name = description.materialName;
        string file = name == "Water" ? "ToonWater.shader"
                    : name == "Sea" || name == "Lake" ? "ToonSea.shader"
                    : name == "IslandGround" ? "ToonGround.shader"
                    : name == "IslandRiver" ? "ToonRiver.shader"
                    : "Toon.shader";
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderFolder + file);
        if (shader == null)
        {
            Debug.LogWarning($"[Plaza] {ShaderFolder}{file} が無いので、{assetPath} は普通の見た目のままです。" +
                             "シェーダーを入れたあと、メニュー Tools > Plaza > モデルを読み込み直す を押してください。");
            return;
        }
        material.shader = shader;

        if (name == "Lake")   // 湖は海より明るい緑っぽい青で、静か
        {
            material.SetColor("_DeepColor", new Color(0.20f, 0.62f, 0.78f));
            material.SetColor("_ShallowColor", new Color(0.45f, 0.86f, 0.86f));
            material.SetFloat("_WaveHeight", 0.03f);
            material.SetFloat("_FoamSpeed", 0.15f);
            material.SetFloat("_FoamLines", 1.5f);
            material.SetFloat("_Sparkle", 0.35f);
            material.SetFloat("_Ripples", 1f);       // 輪の波紋
            material.SetFloat("_RippleSize", 3.5f);
            material.SetFloat("_Wavelets", 1f);      // 風のさざ波
            // 半透明（底と魚が透けて見える）
            material.SetFloat("_Alpha", 0.72f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
        if (name == "IslandGround")   // 草の柄：濃淡の三角（少し密に）、黄色 12%・赤 5%
        {
            material.SetFloat("_GrassPattern", 9);
            material.SetFloat("_PatternDensity", 1.6f);
            material.SetFloat("_YellowRatio", 0.12f);
            material.SetFloat("_RedRatio", 0.05f);
        }
        if (name == "Sea" || name == "Lake" || name == "IslandGround" || name == "IslandRiver") return;   // 色はシェーダー側で決める

        // Blender で決めた数字をそのまま Unity の色にする（トゥーンらしく、こい色になる）
        if (description.TryGetProperty("DiffuseColor", out Vector4 c))
            material.SetColor("_BaseColor", new Color(c.x, c.y, c.z, 1));

        // Textures フォルダにマテリアルと同じ名前の画像があれば、模様として貼る（地面の石畳など）
        var pattern = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + name + ".png");
        if (pattern != null)
        {
            material.SetTexture("_BaseMap", pattern);
            material.SetColor("_BaseColor", Color.white);
        }

        // 光らせるのは街灯のランプだけ（Blender は光らない部品にも「光る白」を書き出すので、名前で決める）
        if (material.HasProperty("_EmissionColor"))
            material.SetColor("_EmissionColor", name == "LampGlass" ? new Color(1f, 0.8f, 0.35f) * 0.6f : Color.black);

        // ステージのネオン（看板・階段の線・ライトのレンズ）：自分の色で光る。線なし
        if (name.StartsWith("Neon"))
        {
            if (description.TryGetProperty("DiffuseColor", out Vector4 nc))
                material.SetColor("_EmissionColor", new Color(nc.x, nc.y, nc.z) * 1.3f);
            material.SetFloat("_OutlineWidth", 0f);
        }

        // 風でゆれる：広場の木（葉と幹）
        if (name == "Leaf" || name == "LeafDark" || name == "Bark" || name == "Reed" || name == "Cattail")
            material.SetFloat("_WindSway", 1f);

        // 広場の大きな木：葉だけ少しゆれる（幹は花壇にめりこまないよう、ゆらさない）
        // 森の木の表面の柄（葉っぱ＝針葉の「へ」の字、幹＝樹皮のすじ）
        if (name == "ForestLeaf" || name == "ForestLeafDark")
            material.SetFloat("_WindSway", 0.2f);     // 森の木の葉も、風で少しゆれる

        if (name == "ForestLeaf" || name == "ForestLeafDark" || name == "ForestTrunk")
        {
            Color bc = material.GetColor("_BaseColor");
            material.SetFloat("_SurfacePattern", name == "ForestTrunk" ? 2f : 1f);
            material.SetColor("_PatternColor", bc * (name == "ForestTrunk" ? 0.72f : 0.74f));
            material.SetColor("_PatternLight", Color.Lerp(bc, new Color(0.85f, 1f, 0.7f), 0.45f));
        }

        // 広場の大きな木：葉っぱ＝広葉の柄、幹と根＝樹皮の柄
        if (name.StartsWith("BigLeaf") || name.StartsWith("BigBark"))
        {
            Color bc = material.GetColor("_BaseColor");
            bool bark = name.StartsWith("BigBark");
            material.SetFloat("_SurfacePattern", bark ? 2f : 3f);
            material.SetFloat("_SurfaceScale", bark ? 0.8f : 1f);
            material.SetColor("_PatternColor", bc * (bark ? 0.7f : 0.75f));
            material.SetColor("_PatternLight", Color.Lerp(bc, new Color(0.9f, 1f, 0.65f), 0.5f));
        }

        if (name.StartsWith("BigLeaf"))
            material.SetFloat("_WindSway", 0.25f);

        // すきまの小物：植えこみは広葉の柄でゆれる、花と草はよくゆれて線は細く、キノコも線は細く
        if (name.StartsWith("BushLeaf"))
        {
            Color bc = material.GetColor("_BaseColor");
            material.SetFloat("_SurfacePattern", 3f);
            material.SetFloat("_SurfaceScale", 0.6f);
            material.SetColor("_PatternColor", bc * 0.75f);
            material.SetColor("_PatternLight", Color.Lerp(bc, new Color(0.9f, 1f, 0.65f), 0.5f));
            material.SetFloat("_WindSway", 0.4f);
        }
        if (name.StartsWith("Flower") || name.StartsWith("TallGrass"))
        {
            material.SetFloat("_WindSway", name.StartsWith("TallGrass") ? 2f : 1.5f);
            material.SetFloat("_OutlineWidth", 0.02f);
        }
        if (name.StartsWith("Mush"))
            material.SetFloat("_OutlineWidth", 0.03f);

        // 石だたみの石と土のふちは、線を細く（小さな石がたくさんあるので）
        if (name == "Cobble" || name == "CobbleLight" || name == "CobbleGrout" || name == "PathDirt")
            material.SetFloat("_OutlineWidth", 0.02f);

        // 湖のハスとアシは細い・うすいので線なし
        if (name.StartsWith("Lily") || name == "Reed" || name == "Cattail")
            material.SetFloat("_OutlineWidth", 0f);

        // けもの道の土は線なし（ふちに黒い線が出ないように）
        if (name == "TrailDirt")
            material.SetFloat("_OutlineWidth", 0f);

        // 小石は線なし（遠くで黒い点に見えないように）
        if (name.StartsWith("Pebble"))
            material.SetFloat("_OutlineWidth", 0f);

        // まだデザイン中の場所の板は、ふちの線を細く
        if (name == "Placeholder")
            material.SetFloat("_OutlineWidth", 0.03f);
    }

    void OnPostprocessModel(GameObject root)
    {
        if (!IsPlaza(assetPath)) return;
        if (assetPath.EndsWith("OutdoorStage.fbx") && root.GetComponent<PlazaStageLights>() == null)
            root.AddComponent<PlazaStageLights>();   // 遊んでいる間、ライトが自動で動く
        if (assetPath.EndsWith("IslandMap.fbx") && root.GetComponent<PlazaWind>() == null)
        {
            // 島を置けば風も吹く（風の線のシェーダーもここで持たせる）
            var wind = root.AddComponent<PlazaWind>();
            wind.lineShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Plaza/Shaders/WindLine.shader");
        }
        if (assetPath.EndsWith("SeaNessie.fbx") && root.GetComponent<PlazaNessie>() == null)
            root.AddComponent<PlazaNessie>();         // 海をゆっくり泳いで、ときどきもぐる
        if (assetPath.EndsWith("Pigeon.fbx") && root.GetComponent<PlazaPigeon>() == null)
            root.AddComponent<PlazaPigeon>();         // 鳩が勝手に少し歩いたり、つついたりする
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            var renderer = t.GetComponent<MeshRenderer>();
            if (renderer == null) continue;

            if (t.name.StartsWith("Wall"))
            {
                // 見えない壁：当たり判定だけ残す
                if (t.GetComponent<MeshCollider>() == null)
                    t.gameObject.AddComponent<MeshCollider>().sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(renderer);
            }
            else if (t.name == "Sea" || t.name == "Lake" || t.name == "River")
            {
                // 水面の上は歩けない（岸の見えない壁で止まる）。影も落とさない
                var col = t.GetComponent<MeshCollider>();
                if (col != null) Object.DestroyImmediate(col);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            else if (t.name.StartsWith("Fish_"))
            {
                // 湖の魚：遊んでいる間、PlazaFish が泳がせる
                var col = t.GetComponent<MeshCollider>();
                if (col != null) Object.DestroyImmediate(col);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                if (t.GetComponent<PlazaFish>() == null) t.gameObject.AddComponent<PlazaFish>();
            }
            else if (t.name.StartsWith("SpotHead_") || t.name.StartsWith("FloorHead_") || t.name.StartsWith("NeonStep_"))
            {
                // ステージのライトの頭と階段の光る線：当たり判定なし（ライトは PlazaStageLights が動かす）
                var col = t.GetComponent<MeshCollider>();
                if (col != null) Object.DestroyImmediate(col);
                if (t.name.StartsWith("NeonStep_")) renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            else if (t.name == "CobblePatch")
            {
                // 石だたみは地面にしく板。当たり判定なし（つまずかない）・影も落とさない
                var col = t.GetComponent<MeshCollider>();
                if (col != null) Object.DestroyImmediate(col);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            else if (t.name == "AnimalTrails")
            {
                // けもの道は地面にしく帯。当たり判定なし・影も落とさない
                var col = t.GetComponent<MeshCollider>();
                if (col != null) Object.DestroyImmediate(col);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            else if (t.name == "Forest" || t.name == "CityFar" || t.name == "Pebbles" || t.name.StartsWith("LakeLilies") || t.name.StartsWith("LakeReeds") || t.name.StartsWith("LakeRocks"))
            {
                // 崖の上の森・小石・湖のかざり・鉄骨渡りの遠くの街は飾り。当たり判定は要らない
                var col = t.GetComponent<MeshCollider>();
                if (col != null) Object.DestroyImmediate(col);
                if (t.name == "Pebbles" || t.name == "LakeLilies") renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }

    [MenuItem("Tools/Plaza/モデルを読み込み直す", false, 40)]
    static void ReimportAll()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Plaza" }))
            AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
    }
}

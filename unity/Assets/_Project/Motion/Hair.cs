using UnityEngine;

// 担当：まっちゃん（らいとの許可を得て、Face.cs と ShoutCharacter.SetFace から呼ぶ）。
// 髪型：0 はモデルに最初から付いている髪。1〜Face.Hairs は Art/Resources/Hair/hair_N.fbx（るか）に付け替える。
// 髪の .fbx は「体の原点のまま」書き出してあるので、キャラの根元に置いてから頭の骨に付ける（Tポーズの時に呼ぶ）。
// 確かめ方：再生中にキャラへ「Hair」コンポーネントを足し、Number を動かすと髪が変わる。
public class Hair : MonoBehaviour
{
    const string Added = "Hair (選んだ髪)";
    const string Original = "hair"; // モデル（PlazaCharacter）に最初から付いている髪の部品の名前

    // 髪型の名前（番号の順。るかの make_hairs.py より）。キャラメイクで絵が撮れなかった時だけタイルに出す
    public static readonly string[] Names =
    {
        "はじめの\n髪", "外はね\nボブ", "丸い\nボブ", "ロング", "短髪", "ツンツン\n短髪", "ふさふさ\nミディアム", "ポニー\nテール", "アフロ風",
    };

    [Range(0, Face.Hairs)] public int number;

    public static void Apply(ShoutCharacter character, int number)
    {
        var root = character.transform;
        // 前に付けた髪を外す（顔を選び直すたびに呼ばれる）
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == Added) { t.gameObject.SetActive(false); Destroy(t.gameObject); } // 消えるのはフレームの終わりなので、先に隠す

        // 無い・知らない番号は 0（最初からの髪）と同じ
        var model = number >= 1 && number <= Face.Hairs ? Resources.Load<GameObject>($"Hair/hair_{number}") : null;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            if (r.name == Original) r.enabled = model == null;
        if (model == null) return;

        var hair = Instantiate(model, root, false);
        hair.name = Added;
        foreach (var t in hair.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = character.gameObject.layer;
        var head = character.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
        if (head != null) hair.transform.SetParent(head, true); // 頭の向きについていく
    }

    // キャラメイクのタイル用：髪ごとに、キャラの頭をななめ前から撮った絵（番号の順）。撮れなければ null
    public static Texture2D[] Pictures(int size = 384)
    {
        var model = Resources.Load<GameObject>("PlazaCharacter");
        if (model == null) return null;
        const int Layer = 31; // 撮るための層。ほかのカメラには写さない
        var body = Instantiate(model, new Vector3(0f, -1000f, 0f), Quaternion.identity); // 画面のカメラに入らない地面の下
        var character = body.AddComponent<ShoutCharacter>();
        character.Tint(Color.white); // 顔を肌色にする（服は白）
        body.layer = Layer;
        foreach (var t in body.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;

        // どの髪も同じ大きさで写るように、全部の髪が入る箱を先に測る
        var all = new Bounds();
        for (int i = 0; i <= Face.Hairs; i++)
        {
            Apply(character, i);
            foreach (var r in body.GetComponentsInChildren<Renderer>())
            {
                if (r.name != Added && r.name != Original && r.transform.parent?.name != Added) continue;
                if (all.size == Vector3.zero) all = r.bounds; else all.Encapsulate(r.bounds);
            }
        }
        if (all.size == Vector3.zero) { Destroy(body); return null; }

        var camera = new GameObject("Hair Camera").AddComponent<Camera>();
        camera.cullingMask = 1 << Layer;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.996f, 0.973f, 0.902f); // タイルと同じクリーム色
        camera.fieldOfView = 30f;
        var view = Quaternion.Euler(8f, 200f, 0f); // キャラは +Z 向き。少し上・少し横の正面から
        // 髪の箱がちょうど入る距離（少しだけ余白）
        float distance = Mathf.Max(all.extents.x, all.extents.y) / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.08f + all.extents.z;
        camera.transform.SetPositionAndRotation(all.center - view * Vector3.forward * distance, view);
        camera.targetTexture = new RenderTexture(size, size, 24) { antiAliasing = 4 };

        // 撮る間だけ、太陽を顔の正面から当てる（シーンの光は後ろからで、顔が暗く写るため）。撮ったら戻す
        var sun = FindFirstObjectByType<Light>();
        var sunRotation = sun != null ? sun.transform.rotation : Quaternion.identity;
        if (sun != null) sun.transform.rotation = Quaternion.Euler(35f, 200f, 0f);

        var pictures = new Texture2D[Face.Hairs + 1];
        var keep = RenderTexture.active;
        for (int i = 0; i <= Face.Hairs; i++)
        {
            Apply(character, i);
            camera.Render();
            RenderTexture.active = camera.targetTexture;
            pictures[i] = new Texture2D(size, size, TextureFormat.RGBA32, true); // 小さく出してもギザギザにならないよう、縮小版も作る
            pictures[i].ReadPixels(new Rect(0, 0, size, size), 0, 0);
            pictures[i].Apply(true);
        }
        RenderTexture.active = keep;
        if (sun != null) sun.transform.rotation = sunRotation;
        camera.targetTexture.Release();
        Destroy(camera.targetTexture);
        Destroy(camera.gameObject);
        Destroy(body);
        return pictures;
    }

    // 確認用：インスペクターで番号を変えると、その髪になる
    void OnValidate()
    {
        if (!Application.isPlaying) return;
        var character = GetComponent<ShoutCharacter>();
        if (character != null) Apply(character, number);
    }
}

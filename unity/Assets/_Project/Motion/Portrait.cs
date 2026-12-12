using UnityEngine;

// 担当：まっちゃん。その人の色・顔・髪でキャラを出し、頭を正面から撮った絵を作る（広場の一覧の顔など）。
// 見えない所（地面の下）に出して、撮る専用のカメラで 1 回だけ撮り、すぐ消す。
public static class Portrait
{
    const int Layer = 31; // 撮るための層。ほかのカメラには写さない

    // background：絵の背景の色（その人の色を入れると、一覧で色もわかる）。撮れなければ null
    public static Texture2D Take(Color color, Face face, Color background, int size = 256)
    {
        var model = Resources.Load<GameObject>("PlazaCharacter");
        if (model == null) return null;
        var body = Object.Instantiate(model, new Vector3(0f, -1000f, 0f), Quaternion.identity);
        var character = body.AddComponent<ShoutCharacter>();
        character.Tint(color);
        character.SetFace(face); // 髪も変わる
        foreach (var t in body.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;

        // 体の上の方（頭と髪）が入るように撮る
        var all = new Bounds();
        foreach (var r in body.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (all.size == Vector3.zero) all = r.bounds; else all.Encapsulate(r.bounds);
        }
        if (all.size == Vector3.zero) { Object.Destroy(body); return null; }
        float head = all.size.y * 0.36f;                                   // 頭の高さ（全身に対して）
        var center = new Vector3(all.center.x, all.max.y - head * 0.5f, all.center.z);

        var camera = new GameObject("Portrait Camera").AddComponent<Camera>();
        camera.cullingMask = 1 << Layer;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = background;
        camera.fieldOfView = 30f;
        var view = Quaternion.Euler(0f, 180f, 0f); // キャラは +Z 向き。正面から
        float distance = head * 0.72f / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        camera.transform.SetPositionAndRotation(center - view * Vector3.forward * distance, view);
        camera.targetTexture = new RenderTexture(size, size, 24) { antiAliasing = 4 };

        // 撮る間だけ、太陽を顔の正面から当てる。撮ったら戻す
        var sun = Object.FindFirstObjectByType<Light>();
        var sunRotation = sun != null ? sun.transform.rotation : Quaternion.identity;
        if (sun != null) sun.transform.rotation = Quaternion.Euler(35f, 200f, 0f);

        camera.Render();
        var keep = RenderTexture.active;
        RenderTexture.active = camera.targetTexture;
        var picture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        picture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        picture.Apply(true);
        RenderTexture.active = keep;

        if (sun != null) sun.transform.rotation = sunRotation;
        camera.targetTexture.Release();
        Object.Destroy(camera.targetTexture);
        Object.Destroy(camera.gameObject);
        Object.Destroy(body);
        return picture;
    }
}

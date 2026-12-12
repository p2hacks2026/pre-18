using UnityEngine;

// 担当：まっちゃん（らいとの許可を得て、Face.cs と ShoutCharacter.SetFace から呼ぶ）。
// 髪型：0 はモデルに最初から付いている髪。1〜Face.Hairs は Art/Resources/Hair/hair_N.fbx（るか）に付け替える。
// 髪の .fbx は「体の原点のまま」書き出してあるので、キャラの根元に置いてから頭の骨に付ける（Tポーズの時に呼ぶ）。
// 確かめ方：再生中にキャラへ「Hair」コンポーネントを足し、Number を動かすと髪が変わる。
public class Hair : MonoBehaviour
{
    const string Added = "Hair (選んだ髪)";
    const string Original = "hair"; // モデル（PlazaCharacter）に最初から付いている髪の部品の名前

    [Range(0, Face.Hairs)] public int number;

    public static void Apply(ShoutCharacter character, int number)
    {
        var root = character.transform;
        // 前に付けた髪を外す（顔を選び直すたびに呼ばれる）
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == Added) Destroy(t.gameObject);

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

    // 確認用：インスペクターで番号を変えると、その髪になる
    void OnValidate()
    {
        if (!Application.isPlaying) return;
        var character = GetComponent<ShoutCharacter>();
        if (character != null) Apply(character, number);
    }
}

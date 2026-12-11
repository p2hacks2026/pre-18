using UnityEngine;

// 担当：るか。エフェクトの見た目の確認用。空の GameObject に付けて Play すると、弾→ビーム→衝撃波を順に出す。
// 本番のシーンには置かない。
public class SkillEffectPreview : MonoBehaviour
{
    const float ChargeSeconds = 1.5f, FireSeconds = 2f, TravelSeconds = 0.4f;
    static readonly string[] Kinds = { "bullet", "beam", "wave" };

    [SerializeField] Color color = new Color(0.2f, 0.55f, 1f);
    [SerializeField] bool darkBackground = true;

    SkillEffect effect;
    int index;
    float start;

    void Start()
    {
        var cam = Camera.main;
        if (cam != null)
        {
            cam.transform.SetPositionAndRotation(new Vector3(0, 1f, -5f), Quaternion.identity);
            if (darkBackground)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.08f, 0.09f, 0.14f);
            }
        }
        Next(0);
    }

    void Next(int i)
    {
        effect?.Destroy();
        index = i;
        effect = new SkillEffect(Kinds[index], null, color);
        start = Time.time;
    }

    void Update()
    {
        if (effect == null) Next(index); // Play 中にスクリプトが読み直された時
        var from = new Vector3(-1.5f, 1f, 0);
        var to = new Vector3(1.5f, 1f, 0);
        float t = Time.time - start;
        if (t < ChargeSeconds) effect.Charge(from, Mathf.Min(t * 0.4f, 0.45f));
        else if (t < ChargeSeconds + FireSeconds) effect.Fire(from, Vector3.Lerp(from, to, (t - ChargeSeconds) / TravelSeconds));
        else Next((index + 1) % Kinds.Length);
    }

    void OnGUI()
    {
        GUI.Label(new Rect(20, 20, 300, 40), Kinds[index]);
    }

    void OnDestroy() => effect?.Destroy();
}

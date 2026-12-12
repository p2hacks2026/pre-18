// ネッシー：ふだんは海の中にかくれていて、1〜2 時間に 1 回（ランダム）、30 秒〜2 分（ランダム）だけ顔を出す。
// 出ている間は、置いた場所のまわりの海をゆっくり輪になって泳ぎ、時間がきたら頭からもぐって消える。
// SeaNessie.fbx を読み込むと自動でつく。遊んでいる間だけ動く。
// ためしたいときは、遊んでいる間に Inspector の Plaza Nessie の右上「︙」→「今すぐ出す」
using UnityEngine;

public class PlazaNessie : MonoBehaviour
{
    [Tooltip("クールタイム：もぐってから次に出てくるまでの時間（秒）の範囲。3600 = 1 時間。この中からランダム")]
    public Vector2 coolTime = new Vector2(3600f, 7200f);
    [Tooltip("ゲームを始めてから、最初に出てくるまでの時間（秒）の範囲。この中からランダム")]
    public Vector2 firstCoolTime = new Vector2(3600f, 7200f);
    [Tooltip("出ている時間（秒）の範囲。出るたびに、この中からランダム")]
    public Vector2 showTimeRange = new Vector2(30f, 120f);
    [Tooltip("泳ぐ輪の半径（m）。置いた場所がまん中")]
    public float swimRadius = 10f;
    [Tooltip("泳ぐ速さ（m/秒）")]
    public float swimSpeed = 1.2f;

    enum Phase { Hidden, Rise, Swim, Dive }
    Phase phase = Phase.Hidden;
    Vector3 center;
    float angle, dir = 1f, timer, phaseTime, sink = 1f, height;
    Renderer[] renderers;

    void Start()
    {
        center = transform.position;
        height = 4.2f * Mathf.Max(transform.lossyScale.y, 0.01f);
        swimRadius = Mathf.Max(swimRadius, 0.5f);
        renderers = GetComponentsInChildren<Renderer>(true);
        Hide(Random.Range(firstCoolTime.x, firstCoolTime.y));
    }

    [ContextMenu("今すぐ出す")]
    public void AppearNow()
    {
        if (phase == Phase.Hidden) Appear();
    }

    // ネッシー戦の後（イハ）：出ていれば、今すぐもぐる
    public void DiveNow()
    {
        if (phase == Phase.Rise || phase == Phase.Swim) Go(Phase.Dive, 2.5f);
    }

    void Hide(float wait)
    {
        phase = Phase.Hidden;
        timer = 0f;
        phaseTime = wait;
        sink = 1f;
        Show(false);
    }

    void Appear()
    {
        angle = Random.Range(0f, Mathf.PI * 2f);              // 毎回ちがう所から出てくる
        dir = Random.value < 0.5f ? 1f : -1f;
        Show(true);
        Go(Phase.Rise, 3f);
    }

    void Show(bool on)
    {
        foreach (var r in renderers) if (r != null) r.enabled = on;
    }

    Vector3 Pos() => center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * swimRadius;

    void Update()
    {
        float dt = Time.deltaTime;
        timer += dt;

        switch (phase)
        {
            case Phase.Hidden:
                if (timer > phaseTime) Appear();
                return;
            case Phase.Rise:
                sink = 1f - Mathf.SmoothStep(0f, 1f, timer / phaseTime);
                if (timer > phaseTime) Go(Phase.Swim, Mathf.Max(Random.Range(showTimeRange.x, showTimeRange.y) - 5.5f, 1f));   // 出てくる 3 秒＋もぐる 2.5 秒をふくめて、出ている時間
                break;
            case Phase.Swim:
                sink = 0f;
                if (timer > phaseTime) Go(Phase.Dive, 2.5f);
                break;
            case Phase.Dive:
                sink = Mathf.SmoothStep(0f, 1f, timer / phaseTime);
                if (timer > phaseTime) { Hide(Random.Range(coolTime.x, coolTime.y)); return; }
                break;
        }

        angle += dir * swimSpeed / swimRadius * dt;

        // ゆらゆら浮きしずみしながら、進む向きを向く（ネッシーの顔は +Z 側）
        float t = Time.time;
        var p = Pos();
        p.y = center.y + Mathf.Sin(t * 1.3f) * 0.08f * height / 4.2f - sink * height * 1.05f;
        transform.position = p;
        var tangent = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * dir;
        float yaw = Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg;
        float roll = Mathf.Sin(t * 0.9f) * 4f;
        float pitch = Mathf.Sin(t * 1.3f + 1f) * 3f + (phase == Phase.Dive ? 15f * sink : 0f) + (phase == Phase.Rise ? -12f * sink : 0f);   // もぐるときは頭を下げる
        transform.rotation = Quaternion.Euler(pitch, yaw, roll);
    }

    void Go(Phase next, float time)
    {
        phase = next;
        timer = 0f;
        phaseTime = time;
    }
}

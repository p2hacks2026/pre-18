using UnityEngine;

// 担当：イハ。バトルの観客 1 人。両手を上げて跳ねながら応援し、衝撃でよろけたり吹き飛んだりする。
// BattleAudience が作る。ポーズは BattlePoser と同じ 33 点の形で、ShoutCharacter.Apply で骨に当てる。
[DefaultExecutionOrder(100)] // ShoutCharacter の後に描く
[RequireComponent(typeof(ShoutCharacter))]
public class BattleFan : MonoBehaviour
{
    // 応援のポーズ：両手を上げる（左右で振る）
    static readonly BattlePoseSettings.Shape Cheer = new BattlePoseSettings.Shape
    {
        stance = 0.14f, hand = new Vector3(0.3f, 1.9f, 0.06f), elbow = new Vector3(0.3f, 1.62f, 0.02f),
    };

    public string userId;            // モブは ""
    public Color color = Color.white;   // 爆発の火花の色
    public AudioClip voice;          // 応援の声（無ければ叫びの出だし。どちらも無ければ null）
    public float voiceLength;        // 流す長さ（叫びの出だしの時は短く切る）
    public float Height => height;
    public bool Flying => flying;

    ShoutCharacter character;
    Vector3 home;
    Quaternion facing;
    float phase, speed;
    Vector3 velocity, spin, stagger;
    bool flying;
    float height = 1.8f;             // 足元から頭のてっぺんまで（ふきだしを出す高さ）
    string bubble;                   // 頭の上のふきだし（がんばれコールの間）
    float bubbleStart, bubbleUntil;

    /// <summary>頭の上にふきだしを出して、その間は大きく跳ねる</summary>
    public void Shout(string text, float delay, float seconds)
    {
        bubble = text;
        bubbleStart = Time.time + delay;
        bubbleUntil = bubbleStart + seconds;
    }

    // 元気を送るポーズ：両手をまっすぐ上に（跳ねない・振らない）
    static readonly BattlePoseSettings.Shape Offer = new BattlePoseSettings.Shape
    {
        stance = 0.16f, hand = new Vector3(0.2f, 2.05f, 0.05f), elbow = new Vector3(0.22f, 1.75f, 0.03f),
    };
    float offerUntil;

    /// <summary>この秒数、両手を上げて元気を送る</summary>
    public void Give(float seconds) => offerUntil = Time.time + seconds;

    bool Giving => Time.time < offerUntil;

    bool Shouting =>bubble != null && Time.time >= bubbleStart && Time.time < bubbleUntil;

    void OnGUI()
    {
        if (!Shouting || flying || Camera.main == null) return;
        GUI.depth = -80;
        GUI.matrix = Matrix4x4.identity;
        var screen = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * (height + 0.25f));
        if (screen.z <= 0f) return;
        float t = Time.time - bubbleStart;
        float pop = Mathf.Clamp01(t / 0.15f) * (1f + 0.15f * Mathf.Sin(Mathf.Clamp01(t / 0.3f) * Mathf.PI));
        float fade = Mathf.Clamp01((bubbleUntil - Time.time) / 0.25f);
        BattleCheer.Bubble(new Vector2(screen.x, Screen.height - screen.y), bubble, pop, fade, Screen.height * 0.03f);
    }

    public void Setup(Vector3 at, Vector3 lookAt, int index)
    {
        character = GetComponent<ShoutCharacter>();
        home = at;
        var dir = lookAt - at;
        dir.y = 0f;
        facing = Quaternion.LookRotation(dir.sqrMagnitude > 0.001f ? dir : Vector3.back);
        transform.SetPositionAndRotation(home, facing);
        phase = index * 1.7f;            // 1 人ずつずらして、そろわないように跳ねる
        speed = 5.5f + (index % 3) * 0.8f;
        float top = at.y;
        foreach (var r in GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
        if (top - at.y > 0.3f) height = top - at.y;
    }

    /// <summary>衝撃を受ける。center は衝撃の中心、power は BattleDirector.Impact の強さ</summary>
    public void Hit(Vector3 center, float power)
    {
        if (flying) return;
        var s = BattleExtrasSettings.Current;
        var away = transform.position - center;
        away.y = 0f;
        away = away.sqrMagnitude > 0.001f ? away.normalized : Vector3.right;
        if (power >= s.audienceFlyAt)
        {
            flying = true;
            float k = s.audienceFlyPower * (0.8f + 0.4f * Mathf.Repeat(phase, 1f));
            velocity = away * k + Vector3.up * k * 1.1f;
            spin = new Vector3(-600f, 200f * Mathf.Sign(away.x), 300f);
            BattleBoom.Spawn(transform.position + Vector3.up * height * 0.5f, color, 0.6f);   // アニメ調の爆発（イハ）
        }
        else stagger += away * power * 1.2f;   // よろける（あとで元の場所にもどる）
    }

    void LateUpdate()
    {
        if (character == null) return;
        float t = Time.time;
        if (flying)
        {
            velocity += Physics.gravity * Time.deltaTime;
            transform.position += velocity * Time.deltaTime;
            transform.rotation *= Quaternion.Euler(spin * Time.deltaTime);
            if (transform.position.y < home.y - 20f) gameObject.SetActive(false);   // 見えなくなったら止める
        }
        else
        {
            stagger = Vector3.Lerp(stagger, Vector3.zero, 1f - Mathf.Exp(-3f * Time.deltaTime));
            float hop = Giving ? 0f : Mathf.Abs(Mathf.Sin(t * speed * 0.5f * (Shouting ? 1.8f : 1f) + phase)) * BattleExtrasSettings.Current.audienceHop * (Shouting ? 2.2f : 1f);
            transform.SetPositionAndRotation(home + stagger + Vector3.up * hop, facing);
        }

        // 両手を上げて振る（吹き飛んでいる間も、手を上げたまま）
        var p = BattlePoser.Build(Giving && !flying ? Offer : Cheer);
        float wave = Giving && !flying ? Mathf.Sin(t * 20f + phase) * 0.01f : Mathf.Sin(t * speed + phase) * 0.12f;   // 送っている間は、ふるえるだけ
        p[15].x -= wave;   // 左の手首
        p[16].x -= wave;   // 右の手首
        character.Apply(p);
    }
}

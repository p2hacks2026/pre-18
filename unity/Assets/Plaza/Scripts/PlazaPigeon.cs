// 鳩が、置いた場所のまわりで勝手に少し動く（立ち止まる・つつく・向きを変える・とことこ歩く・ときどきぴょんと跳ねる）
// Pigeon.fbx を読み込むと自動でつく。遊んでいる間だけ動き、止めると元の場所に戻る
using UnityEngine;

public class PlazaPigeon : MonoBehaviour
{
    [Tooltip("置いた場所から、どこまで歩きまわるか（鳩の大きさ 1 のとき m）")]
    public float wanderRadius = 0.8f;
    [Tooltip("歩く速さ（鳩の大きさ 1 のとき m/秒）")]
    public float walkSpeed = 0.35f;
    [Tooltip("ひとつの動きのあと、次の動きまで休む時間（秒）")]
    public Vector2 restTime = new Vector2(0.6f, 2.5f);

    enum Mode { Rest, Peck, Turn, Walk, Hop }

    Vector3 home, target, from;
    float yaw, targetYaw, timer, duration, scale;
    Mode mode = Mode.Rest;

    void Start()
    {
        home = transform.position;
        yaw = transform.eulerAngles.y;
        scale = Mathf.Max(transform.lossyScale.y, 0.01f);
        transform.rotation = Quaternion.Euler(0, yaw, 0);    // 置いたときの「つついている傾き」は、動きの中でつける
        Rest(Random.Range(0f, 2f));                          // みんなが同時に動き出さないように
    }

    void Rest(float t)
    {
        mode = Mode.Rest;
        duration = t;
        timer = 0;
    }

    void Next()
    {
        timer = 0;
        float r = Random.value;
        if (r < 0.35f) { mode = Mode.Peck; duration = Random.Range(0.8f, 1.8f); }
        else if (r < 0.55f) { mode = Mode.Turn; targetYaw = yaw + Random.Range(-120f, 120f); duration = 0.4f; }
        else if (r < 0.92f && PickTarget()) { mode = Mode.Walk; }
        else if (PickTarget(0.35f)) { mode = Mode.Hop; duration = 0.45f; }
        else Rest(Random.Range(restTime.x, restTime.y));
    }

    // 置いた場所のまわりで、同じくらいの高さの地面を探す（ベンチや像の上の鳩が落ちないように）
    bool PickTarget(float maxStep = -1f)
    {
        for (int i = 0; i < 6; i++)
        {
            var off = Random.insideUnitCircle * wanderRadius * scale;
            var p = home + new Vector3(off.x, 0, off.y);
            if (maxStep > 0) p = transform.position + Vector3.ClampMagnitude(p - transform.position, maxStep * scale);
            if (!Ground(p, out float y) || Mathf.Abs(y - home.y) > 0.15f * scale) continue;
            p.y = y;
            if ((p - transform.position).magnitude < 0.08f * scale) continue;
            from = transform.position;
            target = p;
            var d = target - from;
            targetYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            duration = d.magnitude / (walkSpeed * scale);
            return true;
        }
        return false;
    }

    bool Ground(Vector3 p, out float y)
    {
        y = p.y;
        var hits = Physics.RaycastAll(p + Vector3.up * 1.5f * scale, Vector3.down, 3f * scale, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        foreach (var h in hits)
            if (!h.transform.IsChildOf(transform) && h.point.y > best) best = h.point.y;
        if (float.IsNegativeInfinity(best)) return false;
        y = best;
        return true;
    }

    void Update()
    {
        timer += Time.deltaTime;
        float k = duration > 0 ? Mathf.Clamp01(timer / duration) : 1f;
        float pitch = 0, bob = 0;

        switch (mode)
        {
            case Mode.Peck:                                   // こつこつ地面をつつく
                pitch = Mathf.Max(0, Mathf.Sin(timer * 14f)) * 28f * (1 - k * k);
                break;
            case Mode.Turn:
                yaw = Mathf.LerpAngle(yaw, targetYaw, k);
                break;
            case Mode.Walk:                                   // 向きを変えてから、とことこ歩く（頭を前後にふる）
                yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, 540f * Time.deltaTime);
                transform.position = Vector3.Lerp(from, target, k);
                bob = k < 1f ? Mathf.Abs(Mathf.Sin(timer * 16f)) * 0.025f * scale : 0f;   // 着いたらぴったり地面に
                pitch = Mathf.Sin(timer * 16f) * 6f;
                break;
            case Mode.Hop:                                    // ぴょんと小さく跳ぶ（羽をばたつかせるかわりに少し前のめり）
                yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, 720f * Time.deltaTime);
                transform.position = Vector3.Lerp(from, target, k);
                bob = Mathf.Sin(k * Mathf.PI) * 0.18f * scale;
                pitch = -10f * Mathf.Sin(k * Mathf.PI);
                break;
        }

        var pos = transform.position;
        if (mode == Mode.Walk || mode == Mode.Hop)
            pos.y = Mathf.Lerp(from.y, target.y, k) + bob;
        transform.position = pos;
        transform.rotation = Quaternion.Euler(pitch, yaw, 0);

        if (k >= 1f)
        {
            if (mode == Mode.Rest) Next();
            else Rest(Random.Range(restTime.x, restTime.y));
        }
    }
}

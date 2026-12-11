// 湖の魚。遊んでいる間、最初の場所のまわりを、ゆっくりぶらぶら泳ぐ。
// 島の地図（IslandMap）を読み込むと、Fish_1〜 に自動で付く（自分で付ける必要はない）。
using UnityEngine;

public class PlazaFish : MonoBehaviour
{
    [Tooltip("泳ぎまわる広さ（最初の場所からの半径 m）")]
    public float radius = 3.5f;
    [Tooltip("泳ぐ速さ m/秒")]
    public float speed = 0.5f;
    [Tooltip("曲がる速さ 度/秒")]
    public float turnSpeed = 70f;
    [Tooltip("体をくねらせる強さ 度")]
    public float wiggle = 9f;

    Vector3 home;
    Vector3 target;
    Quaternion heading;
    float seed;
    float restUntil;

    void Start()
    {
        home = transform.position;
        heading = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        seed = Random.value * 100f;
        PickTarget();
    }

    void PickTarget()
    {
        var c = Random.insideUnitCircle * radius;
        target = home + new Vector3(c.x, 0f, c.y);
    }

    void Update()
    {
        float t = Time.time + seed;
        var to = target - transform.position;
        to.y = 0f;
        if (to.magnitude < 0.4f)
        {
            PickTarget();
            if (Random.value < 0.35f) restUntil = Time.time + Random.Range(0.8f, 2.5f);   // ときどき止まる
        }

        bool resting = Time.time < restUntil;
        if (to.sqrMagnitude > 1e-4f)
            heading = Quaternion.RotateTowards(heading, Quaternion.LookRotation(to.normalized), turnSpeed * Time.deltaTime);

        // ときどき速くなったり遅くなったり
        float v = resting ? 0.05f : speed * (0.75f + 0.35f * Mathf.Sin(t * 0.9f));
        var pos = transform.position + heading * Vector3.forward * v * Time.deltaTime;
        pos.y = home.y + Mathf.Sin(t * 0.6f) * 0.05f;
        transform.position = pos;

        // 泳ぐときは体をくねらせる（止まっているときは小さく）
        float wag = Mathf.Sin(t * (resting ? 3f : 9f)) * wiggle * (resting ? 0.3f : 1f);
        transform.rotation = heading * Quaternion.Euler(0f, wag, 0f);
    }
}

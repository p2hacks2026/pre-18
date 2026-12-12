using System.Collections.Generic;
using UnityEngine;

// 担当：イハ。アニメ調の爆発：白い閃光 → 黄・オレンジの火の玉がふくらむ → 黒っぽい煙が広がる。星形の火花が飛び散り、
// 画面には集中線と「ドカーン！」の文字。吹き飛ぶ時（観客・負けた人）に出す。BattleBoom.Spawn(場所, 色, 大きさ)。
public class BattleBoom : MonoBehaviour
{
    static readonly string[] Words = { "ドカーン！", "ドーン！！", "バゴォン！", "ズガーン！" };
    static float lastWord = -10f;   // 文字は同時にたくさん出すと読めないので、少し間をあける
    static int wordIndex;

    MeshRenderer flash, fire, glow;
    readonly List<(MeshRenderer ball, Vector3 velocity, float size)> smoke = new List<(MeshRenderer, Vector3, float)>();
    ParticleSystem stars, sparks;
    float start, size;
    Color color;
    string word;
    float wordTilt;
    int seed;   // 集中線の並び（爆発ごとに変える）

    /// <summary>at に爆発を出す。color は火花の色（その人の色）、scale は大きさ（1 で直径約 2m）</summary>
    public static void Spawn(Vector3 at, Color color, float scale)
    {
        var s = BattleExtrasSettings.Current;
        if (!s.boom) return;
        var boom = new GameObject(nameof(BattleBoom)).AddComponent<BattleBoom>();
        boom.transform.position = at;
        boom.Build(color, scale * s.boomScale);
        if (s.boomWord && Time.time - lastWord > 0.35f)
        {
            lastWord = Time.time;
            boom.word = Words[wordIndex++ % Words.Length];
            boom.wordTilt = (wordIndex % 2 == 0 ? 1f : -1f) * 10f;
        }
    }

    void Build(Color c, float scale)
    {
        color = c;
        size = scale;
        seed = Random.Range(0, 100000);
        start = Time.time;
        // 後に作った物を手前に描く：煙 → 火 → 閃光
        for (int i = 0; i < 7; i++)
        {
            var dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) * 0.8f + 0.2f;
            var ball = BattleFx.Ball(transform, new Color(0.25f, 0.2f, 0.22f, 0f), false, 1.2f, 0.7f, i);
            smoke.Add((ball, dir * Random.Range(1.2f, 2.2f) * scale, Random.Range(0.6f, 1f) * scale));
        }
        glow = BattleFx.Ball(transform, new Color(1f, 0.45f, 0.1f, 1f), true, 2.2f, 0.3f, 10);
        fire = BattleFx.Ball(transform, new Color(1f, 0.7f, 0.15f, 1f), false, 0.6f, 0.6f, 11);
        flash = BattleFx.Ball(transform, Color.white, false, 0.3f, 0f, 12);
        stars = BattleFx.Particles(transform, false, 1f, 80, 0.6f, false);
        sparks = BattleFx.Particles(transform, true, 0.3f, 80, 0.3f, true);
        var bright = Color.Lerp(c, Color.white, 0.4f);
        for (int i = 0; i < 36; i++)
        {
            var v = Random.onUnitSphere * Random.Range(3f, 7f) * scale + Vector3.up * 2f * scale;
            var pick = i % 3 == 0 ? new Color(1f, 0.9f, 0.3f) : i % 3 == 1 ? bright : Color.white;
            BattleFx.Emit(stars, transform.position, v, Random.Range(0.12f, 0.28f) * scale, Random.Range(0.5f, 0.9f), pick);
        }
        for (int i = 0; i < 40; i++)
            BattleFx.Emit(sparks, transform.position, Random.onUnitSphere * Random.Range(6f, 11f) * scale, 0.08f * scale, Random.Range(0.25f, 0.45f), new Color(1f, 0.8f, 0.4f));
        Update();
        Destroy(gameObject, 2.2f);
    }

    void Update()
    {
        float t = Time.time - start;
        // 閃光：一瞬で大きくなって消える
        float f = Mathf.Clamp01(t / 0.12f);
        flash.transform.localScale = Vector3.one * size * Mathf.Lerp(0.6f, 1.6f, f);
        BattleFx.SetColor(flash, new Color(1f, 1f, 0.95f, 1f - f));
        // 火の玉：ポンとふくらんで、色が濃くなりながら消える
        float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.3f), 3f);
        float fade = 1f - Mathf.Clamp01((t - 0.25f) / 0.45f);
        fire.transform.localScale = Vector3.one * size * Mathf.Lerp(0.3f, 1.9f, k);
        BattleFx.SetColor(fire, new Color(1f, Mathf.Lerp(0.85f, 0.35f, Mathf.Clamp01(t / 0.5f)), 0.15f, fade));
        glow.transform.localScale = Vector3.one * size * Mathf.Lerp(0.5f, 3.2f, k);
        BattleFx.SetColor(glow, new Color(1f, 0.45f, 0.1f, 0.8f * fade));
        // 煙：火の後から広がって、上へのぼりながら薄くなる
        foreach (var (ball, velocity, s) in smoke)
        {
            float g = Mathf.Clamp01((t - 0.1f) / 1.6f);
            ball.transform.localPosition = velocity * (1f - Mathf.Pow(1f - g, 2f)) * 0.9f + Vector3.up * g * size;
            ball.transform.localScale = Vector3.one * s * Mathf.Lerp(0.4f, 1.6f, g);
            BattleFx.SetColor(ball, new Color(0.3f, 0.26f, 0.28f, t < 0.1f ? 0f : 0.85f * (1f - g)));
        }
    }

    // 画面：集中線と擬音の文字
    void OnGUI()
    {
        var cam = Camera.main;
        if (cam == null) return;
        float t = Time.time - start;
        var screen = cam.WorldToScreenPoint(transform.position);
        if (screen.z <= 0f) return;
        GUI.depth = -60;
        GUI.matrix = Matrix4x4.identity;
        var center = new Vector2(screen.x, Screen.height - screen.y);
        float h = Screen.height;

        if (t < 0.3f)   // 集中線：爆発の所に向かって、細い三角を並べる
        {
            float a = 1f - t / 0.3f;
            var keep = Random.state;
            Random.InitState(seed);
            for (int i = 0; i < 36; i++)
            {
                float angle = i * 10f + Random.Range(-4f, 4f);
                float inner = h * Random.Range(0.12f, 0.22f) * size;
                float length = h * 0.9f;
                var before = GUI.matrix;
                GUIUtility.RotateAroundPivot(angle, center);
                BattleCheer.Fill(new Rect(center.x + inner, center.y - h * 0.004f, length, h * 0.008f), new Color(1f, 1f, 1f, 0.75f * a), 0);
                GUI.matrix = before;
            }
            Random.state = keep;
        }

        if (word != null && t < 1.1f)
        {
            float pop = BattleCheer.Pop(t / 0.18f);
            float alpha = 1f - Mathf.Clamp01((t - 0.8f) / 0.3f);
            float fontSize = h * 0.11f * pop;
            var area = new Rect(center.x - h, center.y - h * 0.22f - fontSize, h * 2f, fontSize * 1.4f);
            var before = GUI.matrix;
            GUIUtility.RotateAroundPivot(wordTilt, area.center);
            // 太い黒ふち＋黄色の文字（少しずらした赤の影）
            BattleCheer.Text(new Rect(area.x + fontSize * 0.06f, area.y + fontSize * 0.06f, area.width, area.height), word, fontSize, new Color(0.85f, 0.15f, 0.1f, alpha), alpha);
            BattleCheer.Text(area, word, fontSize, new Color(1f, 0.92f, 0.25f, alpha), alpha);
            GUI.matrix = before;
        }
    }
}

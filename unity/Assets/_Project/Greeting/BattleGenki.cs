using System.Collections.Generic;
using UnityEngine;

// 担当：イハ。元気を送る：観客と画面のはしから、光のつぶが次々に飛んで、頭の上の玉に吸いこまれる。上に見出し、下に「〇〇 にみんなの元気が集まった！ ＋7」。
// 玉そのもの（3D の光）は BattleDirector が SkillEffect.Charge で出す。ここは画面の上に描くつぶと文字だけ。
public class BattleGenki : MonoBehaviour
{
    static BattleGenki instance;
    public static bool Showing => instance != null && instance.enabled;

    string title, sub;
    Color color;
    float start, seconds;
    Vector3 target;
    readonly List<Vector3> sources = new List<Vector3>();
    int lights;

    /// <summary>target は玉の場所、sources は光が出てくる場所（観客）。lights は画面のはしから来る光の数</summary>
    public static void Play(string title, string sub, Color color, float seconds, Vector3 target, IEnumerable<Vector3> sources, int lights)
    {
        if (instance == null) instance = new GameObject(nameof(BattleGenki)).AddComponent<BattleGenki>();
        instance.title = title;
        instance.sub = sub;
        instance.color = color;
        instance.seconds = seconds;
        instance.target = target;
        instance.sources.Clear();
        instance.sources.AddRange(sources);
        instance.lights = lights;
        instance.start = Time.time;
        instance.enabled = true;
    }

    public static void Stop()
    {
        if (instance != null) instance.enabled = false;
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void Update()
    {
        if (Time.time - start > seconds) enabled = false;
    }

    void OnGUI()
    {
        var cam = Camera.main;
        if (cam == null) return;
        GUI.depth = -90;
        GUI.matrix = Matrix4x4.identity;
        float w = Screen.width, h = Screen.height;
        float elapsed = Time.time - start;
        float fade = 1f - Mathf.Clamp01((elapsed - (seconds - 0.3f)) / 0.3f);
        var goal = ToGui(cam, target);
        var light = Color.Lerp(color, Color.white, 0.55f);

        // 光のつぶ：1 つずつ時間をずらして出て、ゆるく曲がりながら玉へ吸いこまれる（くり返す）
        const float Travel = 0.9f;
        var keep = Random.state;
        Random.InitState(4321);
        int total = sources.Count * 4 + lights;
        for (int i = 0; i < total; i++)
        {
            Vector2 from;
            if (i < sources.Count * 4) from = ToGui(cam, sources[i % sources.Count] + Vector3.up * Random.Range(1.6f, 2.1f));
            else
            {
                // 画面の左右と下のはしから
                float edge = Random.value;
                from = edge < 0.35f ? new Vector2(-10f, Random.Range(0.2f, 1f) * h)
                     : edge < 0.7f ? new Vector2(w + 10f, Random.Range(0.2f, 1f) * h)
                     : new Vector2(Random.value * w, h + 10f);
            }
            float offset = Random.value * Travel;
            float bend = Random.Range(-0.25f, 0.25f);
            float size = Random.Range(0.008f, 0.016f) * h;
            float t = elapsed - offset;
            if (t < 0f || elapsed > seconds - 0.2f) continue;
            float k = (t % Travel) / Travel;
            k = k * k;   // だんだん速く
            var mid = (from + goal) * 0.5f + new Vector2(-(goal - from).y, (goal - from).x) * bend;
            var p = Vector2.Lerp(Vector2.Lerp(from, mid, k), Vector2.Lerp(mid, goal, k), k);
            float s = size * (1f - 0.5f * k);
            float a = fade * Mathf.Clamp01(k * 6f);
            BattleCheer.Fill(new Rect(p.x - s * 1.8f, p.y - s * 1.8f, s * 3.6f, s * 3.6f), new Color(light.r, light.g, light.b, 0.25f * a), s * 1.8f);
            BattleCheer.Fill(new Rect(p.x - s / 2, p.y - s / 2, s, s), new Color(1f, 1f, 1f, a), s / 2);
        }
        Random.state = keep;

        // 上の見出し
        float into = BattleCheer.Pop(elapsed / 0.3f);
        var band = new Rect(w * 0.5f - w * 0.34f * into, h * 0.05f, w * 0.68f * into, h * 0.13f);
        BattleCheer.Fill(new Rect(band.x - 4, band.y - 4, band.width + 8, band.height + 8), new Color(0.12f, 0.06f, 0.02f, fade), band.height * 0.5f + 4);
        BattleCheer.Fill(band, new Color(color.r, color.g, color.b, fade), band.height * 0.5f);
        BattleCheer.Text(band, title, h * 0.065f, new Color(1f, 0.97f, 0.8f, fade), fade);

        // 下の文字（後半から）
        if (elapsed > seconds * 0.5f)
        {
            float a = Mathf.Clamp01((elapsed - seconds * 0.5f) / 0.25f) * fade;
            BattleCheer.Text(new Rect(0, h * 0.84f, w, h * 0.1f), sub, h * 0.055f, new Color(1f, 0.86f, 0.36f, a), a);
        }
    }

    static Vector2 ToGui(Camera cam, Vector3 world)
    {
        var s = cam.WorldToScreenPoint(world);
        return new Vector2(s.x, Screen.height - s.y);
    }
}

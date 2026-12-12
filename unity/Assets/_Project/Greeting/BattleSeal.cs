using UnityEngine;

// 担当：イハ。謎の封印：その人の体に、紫の魔法陣（まん中に「封」の字、まわりに回る文字の輪）が重なり、
// ひびが入って、かけらになって飛び散る。BattleSeal.Play(人の場所, 色, 秒数)。割れた後は BattleCutIn とオーラ（BattleAura）。
public class BattleSeal : MonoBehaviour
{
    static readonly Color SealColor = new Color(0.62f, 0.3f, 1f);
    static readonly Color Ink = new Color(0.08f, 0.02f, 0.12f);
    const string Glyphs = "封印解放禁忌覚醒秘力魂";

    static BattleSeal instance;
    Transform target;
    float start, seconds;
    Color color;

    public static bool Showing => instance != null && instance.enabled;

    /// <summary>target の体に魔法陣を重ねる。seconds の 7 割で割れはじめ、最後に飛び散る</summary>
    public static void Play(Transform target, Color color, float seconds)
    {
        if (instance == null) instance = new GameObject(nameof(BattleSeal)).AddComponent<BattleSeal>();
        instance.target = target;
        instance.color = color;
        instance.seconds = seconds;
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
        if (Time.time - start > seconds + 0.6f) enabled = false;
    }

    void OnGUI()
    {
        var cam = Camera.main;
        if (cam == null || target == null) return;
        GUI.depth = -88;
        GUI.matrix = Matrix4x4.identity;
        float h = Screen.height;
        float t = Time.time - start;
        var screen = cam.WorldToScreenPoint(target.position + Vector3.up * 1f);
        var center = new Vector2(screen.x, Screen.height - screen.y);
        float radius = h * 0.3f * BattleCheer.Pop(t / 0.35f);
        float breakAt = seconds * 0.7f;
        float shatter = Mathf.Clamp01((t - seconds) / 0.6f);   // 0〜1：飛び散る
        float shake = t > breakAt && shatter <= 0f ? h * 0.006f * Mathf.Sin(t * 90f) : 0f;   // 割れる前は小きざみにふるえる
        center.x += shake;

        // うしろを暗い紫に
        float veil = (t < 0.2f ? t / 0.2f : 1f) * (1f - shatter);
        BattleCheer.Fill(new Rect(0, 0, Screen.width, h), new Color(0.1f, 0f, 0.18f, 0.45f * veil), 0);

        if (shatter <= 0f)
        {
            float glow = 0.6f + 0.4f * Mathf.Sin(t * 8f);
            var c = Color.Lerp(SealColor, Color.white, t > breakAt ? (t - breakAt) / (seconds - breakAt) * 0.7f : 0f);
            Ring(center, radius * 1.12f, h * 0.012f, new Color(c.r, c.g, c.b, 0.35f * glow));   // 外のぼんやりした光
            Ring(center, radius, h * 0.008f, c);
            Ring(center, radius * 0.78f, h * 0.005f, c);
            Ring(center, radius * 0.42f, h * 0.006f, c);

            // 2 つの四角を重ねた星（45 度ずらした四角のふち）
            for (int k = 0; k < 2; k++)
            {
                var before = GUI.matrix;
                GUIUtility.RotateAroundPivot(k * 45f + t * 30f, center);
                float side = radius * 0.78f * 1.414f;
                GUI.DrawTexture(new Rect(center.x - side / 2, center.y - side / 2, side, side), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, h * 0.004f, 0);
                GUI.matrix = before;
            }

            // 回る文字の輪
            for (int i = 0; i < 12; i++)
            {
                float angle = i * 30f - t * 40f;
                var at = center + new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * radius * 0.9f;
                var before = GUI.matrix;
                GUIUtility.RotateAroundPivot(angle + 90f, at);
                BattleCheer.Text(new Rect(at.x - h * 0.04f, at.y - h * 0.04f, h * 0.08f, h * 0.08f), Glyphs[i % Glyphs.Length].ToString(), h * 0.045f, c, 1f);
                GUI.matrix = before;
            }

            // まん中の「封」
            BattleCheer.Text(new Rect(center.x - radius, center.y - radius * 0.4f, radius * 2f, radius * 0.8f), "封", radius * 0.55f, Color.white, 1f);

            // ひび：割れる少し前から、まん中から外へ白い線がのびる
            if (t > breakAt)
            {
                float grow = Mathf.Clamp01((t - breakAt) / (seconds - breakAt));
                var keep = Random.state;
                Random.InitState(99);
                for (int i = 0; i < 9; i++)
                {
                    float angle = i * 40f + Random.Range(-15f, 15f);
                    float length = radius * Random.Range(0.6f, 1.1f) * grow;
                    var before = GUI.matrix;
                    GUIUtility.RotateAroundPivot(angle, center);
                    BattleCheer.Fill(new Rect(center.x, center.y - h * 0.003f, length, h * 0.006f), Color.white, 0);
                    GUI.matrix = before;
                }
                Random.state = keep;
            }
        }
        else
        {
            // 飛び散る：魔法陣のかけら（紫と白の小さな板）が外へ飛んで、回りながら消える。最初に白く光る
            BattleCheer.Fill(new Rect(0, 0, Screen.width, h), new Color(1f, 1f, 1f, 0.8f * (1f - shatter * 4f)), 0);
            var keep = Random.state;
            Random.InitState(7);
            for (int i = 0; i < 40; i++)
            {
                float angle = Random.value * Mathf.PI * 2f;
                float from = radius * Random.Range(0.1f, 1f);
                float speed = h * Random.Range(0.4f, 1.1f);
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var at = center + dir * (from + speed * shatter) + Vector2.up * h * 0.3f * shatter * shatter;
                float s = h * Random.Range(0.015f, 0.04f);
                var before = GUI.matrix;
                GUIUtility.RotateAroundPivot(Random.Range(0f, 360f) + shatter * 720f, at);
                var c = i % 3 == 0 ? Color.white : SealColor;
                BattleCheer.Fill(new Rect(at.x - s / 2, at.y - s / 4, s, s / 2), new Color(c.r, c.g, c.b, 1f - shatter), 0);
                GUI.matrix = before;
            }
            Random.state = keep;
        }
    }

    // ふちだけの丸
    static void Ring(Vector2 center, float radius, float width, Color c) =>
        GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2, radius * 2), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, width, radius);
}

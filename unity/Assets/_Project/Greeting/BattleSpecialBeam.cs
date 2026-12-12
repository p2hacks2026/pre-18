using System.Collections;
using UnityEngine;
using UnityEngine.Video;

// 担当：イハ。発表用の試作「3倍の必殺技」。
// バトル中に K キーを押した時だけ出る（デバッグ）。ふつうのバトルでは絶対に出ない。
// 自分は 15 点のまま押しこまれ、赤く燃えて（3倍）→ 録った叫びを流しながら光をためて放ち、＋150 して押し返して勝つ。
// 演出中の言葉は効果音の文字だけ。その間は点数の箱も隠す。進め方は BattleDirector の SpecialBeam()。
// やめる時は、BattleDirector の specialBeam と K キーの所、BattleView の HideScore などを消す。
public class BattleSpecialBeam : MonoBehaviour
{
    public const int Bonus = 150;
    public static readonly Color Blue = new Color(0.45f, 0.82f, 1f);
    public static readonly Color Red = new Color(1f, 0.18f, 0.12f);

    // 演出中に出す文字（言葉は使わず、効果音の文字だけ）
    public const string BoostText = "ゴゴゴゴゴ……！！";
    public const string BoostSub = "ドドドドドドドドド";
    public const string FireText = "ズドォォォン！！";
    public const string BonusLabel = "3倍";

    // K キーを押した時だけ true。バトルを出る・次の人へ進む・遊びはじめで false に戻る
    public static bool ForceOnce;

    public static bool Is(BattleData.Fighter f) => f != null && ForceOnce;

    // 見せる用の対戦データ（元のデータは変えない）：自分は 15 点、技名はそのまま、勝つのは自分
    public static BattleData Prepare(BattleData battle)
    {
        var b = JsonUtility.FromJson<BattleData>(JsonUtility.ToJson(battle));
        var me = b.me;
        me.effect = "beam";
        me.rank = "C";
        me.level = 12; me.spirit = 2; me.luck = 1;
        me.total = me.level + me.spirit + me.luck;
        b.winner_id = me.user_id;
        b.story = $"{b.opponent.name} の {b.opponent.move_name} に押しこまれ、もうだめだと思った最後の最後。" +
                  $"{me.name} は 3倍の力で真っ赤に燃え、すべてを押し返した。";
        return b;
    }

    // ---- 画面の演出（3倍の赤・集中線・効果音の文字）と音・火花 ----

    enum Phase { Boost, Chant, Fire }
    static BattleSpecialBeam instance;
    static readonly string[] Letters = { "ゴ", "ゴ", "ゴ", "ゴ" };
    Phase phase;
    float start, seconds;
    AudioSource source;
    ParticleSystem sparks;

    static BattleSpecialBeam Get()
    {
        if (instance == null)
        {
            instance = new GameObject("SpecialBeam").AddComponent<BattleSpecialBeam>();
            instance.sparks = BattleFx.Particles(instance.transform, true, 0.6f, 1500, -0.15f, true);
        }
        return instance;
    }

    static void Begin(Phase phase, float sec, AudioClip clip, float volume)
    {
        var k = Get();
        k.phase = phase;
        k.start = Time.time;
        k.seconds = sec;
        if (k.source == null) { k.source = k.gameObject.AddComponent<AudioSource>(); k.source.spatialBlend = 0f; }
        k.source.PlayOneShot(clip, volume);   // 前の音は鳴らしたまま、重ねる
    }

    public static void Boost(float sec) => Begin(Phase.Boost, sec, Roar(sec + 0.4f), 1f);
    public static void Chant(float sec) => Begin(Phase.Chant, sec, Hum(sec + 0.3f), 0.85f);
    public static void Fire(float sec) => Begin(Phase.Fire, sec, Boom(3.4f), 1f);

    // 体のまわりから火花を出す（毎フレーム呼ぶ）
    public static void Spark(Vector3 at, Color color, int count, float speed)
    {
        var k = Get();
        for (int i = 0; i < count; i++)
        {
            var dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) * 1.5f + 0.3f;   // 上へ吹き上がる
            var c = Color.Lerp(color, Color.white, Random.value * 0.5f);
            BattleFx.Emit(k.sparks, at + Random.insideUnitSphere * 0.35f, dir * speed * Random.Range(0.5f, 1.2f),
                          Random.Range(0.03f, 0.09f), Random.Range(0.3f, 0.7f), c);
        }
    }

    public static void Stop()
    {
        if (instance != null) Destroy(instance.gameObject);
        instance = null;
    }

    // ---- 再現映像（この演出の時だけ） ----
    // Assets/_Project/Greeting/Resources/SpecialBeam/ に「Replay」という名前の動画（mp4 など）を置くと、
    // 赤く燃えた後に画面いっぱいで流す（映像の音も出す）。無ければ飛ばして、いつものためる演出にする
    public const string ReplayPath = "SpecialBeam/Replay";
    const float ReplayMaxSec = 20f;   // 長い映像でも、ここで切る
    public static VideoClip ReplayClip => Resources.Load<VideoClip>(ReplayPath);
    RenderTexture video;
    float videoStart;

    public static IEnumerator PlayReplay(VideoClip clip)
    {
        var k = Get();
        var player = k.gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.isLooping = false;
        player.renderMode = VideoRenderMode.RenderTexture;
        var rt = new RenderTexture((int)Mathf.Max(clip.width, 16), (int)Mathf.Max(clip.height, 16), 0);
        player.targetTexture = rt;
        player.audioOutputMode = VideoAudioOutputMode.Direct;
        player.clip = clip;
        player.Prepare();
        for (float wait = 0f; !player.isPrepared && wait < 3f; wait += Time.deltaTime) yield return null;
        if (player.isPrepared)
        {
            k.video = rt;
            k.videoStart = Time.time;
            player.Play();
            float length = Mathf.Min((float)clip.length, ReplayMaxSec);
            for (float t = 0; t < length && (player.isPlaying || t < 0.5f); t += Time.deltaTime) yield return null;
        }
        if (k != null) { k.video = null; Destroy(player); }
        rt.Release();
    }

    void OnGUI()
    {
        GUI.depth = -20;   // バトルの文字より手前に描く
        if (Event.current.type != EventType.Repaint) return;
        float t = Time.time - start;
        var full = new Rect(0, 0, Screen.width, Screen.height);

        if (video != null)
        {
            // 再現映像：黒の上に、画面いっぱいに収めて流す。左上に「再現映像」
            GUI.matrix = Matrix4x4.identity;
            Tint(full, Color.black);
            GUI.DrawTexture(full, video, ScaleMode.ScaleToFit);
            var area = Screen.safeArea;
            float s = area.height / 400f;
            GUI.matrix = Matrix4x4.TRS(new Vector3(area.x, Screen.height - area.yMax, 0), Quaternion.identity, new Vector3(s, s, 1));
            bool blink = (Time.time - videoStart) % 1f < 0.6f;
            if (blink) { GUI.color = Red; GUI.DrawTexture(new Rect(22, 24, 14, 14), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Red, 0, 7f); GUI.color = Color.white; }
            Letter(new Vector2(110, 31), "再現映像", 22f, Resources.Load<Font>("Fonts/DelaGothicOne-Regular"), Color.white, Red);
            GUI.matrix = Matrix4x4.identity;
            return;
        }

        // 画面の色：3倍の間は赤く脈打ち、放つ時は青白く光る
        GUI.matrix = Matrix4x4.identity;
        if (phase == Phase.Fire) Tint(full, new Color(Blue.r, Blue.g, Blue.b, 0.25f * Mathf.Clamp01(1f - t / 2f)));
        else
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (phase == Phase.Boost ? 14f : 9f));
            Tint(full, new Color(Red.r, Red.g, Red.b, (phase == Phase.Boost ? 0.22f : 0.12f) + 0.1f * pulse));
        }
        if (phase != Phase.Boost || t > 0.2f) SpeedLines(full, phase == Phase.Fire ? Blue : Red, phase == Phase.Fire ? 1f : 0.6f);

        var safe = Screen.safeArea;
        float scale = safe.height / 400f;
        GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax, 0), Quaternion.identity, new Vector3(scale, scale, 1));
        float width = safe.width / scale;
        var font = Resources.Load<Font>("Fonts/DelaGothicOne-Regular");

        if (phase == Phase.Chant)
        {
            // 1 文字ずつ、ぽんと大きく出て、だんだん強くふるえる
            float gap = 110f;
            float left = width * 0.5f - gap * 1.5f;
            for (int i = 0; i < Letters.Length; i++)
            {
                float k = t - seconds * i / Letters.Length;
                if (k < 0f) continue;
                float pop = k < 0.15f ? Mathf.Lerp(2f, 1f, k / 0.15f) : 1f;
                var jitter = Random.insideUnitCircle * Mathf.Min(1f + t * 2f, 6f);
                Letter(new Vector2(left + gap * i + jitter.x, 160f + jitter.y), Letters[i], 96f * pop, font, Color.Lerp(Color.white, Blue, 0.35f), Blue);
            }
        }
        else if (phase == Phase.Fire)
        {
            float a = Mathf.Clamp01(1f - (t - 1.8f) / 0.8f);
            float size = Mathf.Lerp(220f, 140f, Mathf.Clamp01(t / 0.25f));
            var jitter = Random.insideUnitCircle * 7f * a;
            var c = Color.Lerp(Color.white, Blue, 0.3f); c.a = a;
            Letter(new Vector2(width * 0.5f + jitter.x, 170f + jitter.y), FireText, size, font, c, Blue);
        }
        GUI.matrix = Matrix4x4.identity;
    }

    void Update()
    {
        if (phase == Phase.Fire && Time.time - start > 3.6f) Stop();
    }

    static void Tint(Rect area, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    // 画面のふちから中心へ向かう集中線
    static void SpeedLines(Rect full, Color color, float strength)
    {
        var center = full.center;
        float reach = full.width * 0.75f;
        var rnd = new System.Random((int)(Time.time * 20f));   // 1 秒に 20 回、線が入れかわる
        var keep = GUI.matrix;
        var c = Color.Lerp(color, Color.white, 0.6f); c.a = 0.45f * strength;
        GUI.color = c;
        for (int i = 0; i < 70; i++)
        {
            float angle = (float)rnd.NextDouble() * 360f;
            float length = reach * (0.25f + 0.35f * (float)rnd.NextDouble());
            float thick = 2f + 7f * (float)rnd.NextDouble();
            GUI.matrix = keep;
            GUIUtility.RotateAroundPivot(angle, center);
            GUI.DrawTexture(new Rect(center.x + reach - length, center.y - thick * 0.5f, length, thick), Texture2D.whiteTexture);
        }
        GUI.matrix = keep;
        GUI.color = Color.white;
    }

    // ふちと外の光が付いた文字列（まん中に置く）
    static void Letter(Vector2 center, string text, float size, Font font, Color color, Color glow)
    {
        if (color.a <= 0f) return;
        var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(size), alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
        if (font != null) style.font = font; else style.fontStyle = FontStyle.Bold;
        var area = new Rect(center.x - 700f, center.y - size, 1400f, size * 2f);
        float w = Mathf.Max(3f, size * 0.05f);
        void Ring(float r, Color c)
        {
            style.normal.textColor = style.hover.textColor = style.active.textColor = c;
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                GUI.Label(new Rect(area.x + Mathf.Cos(a) * r, area.y + Mathf.Sin(a) * r, area.width, area.height), text, style);
            }
        }
        Ring(w * 2.6f, new Color(glow.r, glow.g, glow.b, 0.35f * color.a));
        Ring(w, new Color(0.03f, 0.08f, 0.22f, color.a));
        style.normal.textColor = style.hover.textColor = style.active.textColor = color;
        GUI.Label(area, text, style);
    }

    // ---- 星になる（キラーン） ----

    // 空のかなたの位置で、十字の星が光って消える。音も鳴らす
    public static void Twinkle(Vector3 world)
    {
        var star = new GameObject("Twinkle").AddComponent<Star>();
        star.world = world;
        var src = star.gameObject.AddComponent<AudioSource>();
        src.spatialBlend = 0f;
        src.PlayOneShot(Kiran(1.4f), 0.8f);
    }

    class Star : MonoBehaviour
    {
        public Vector3 world;
        float start;
        const float Life = 1.5f;

        void Start() => start = Time.time;
        void Update() { if (Time.time - start > Life) Destroy(gameObject); }

        void OnGUI()
        {
            GUI.depth = -21;
            if (Event.current.type != EventType.Repaint || Camera.main == null) return;
            var p = Camera.main.WorldToScreenPoint(world);
            if (p.z < 0f) return;
            var center = new Vector2(p.x, Screen.height - p.y);
            float t = (Time.time - start) / Life;
            // ぱっと大きくなって、くるっと回りながら小さくなる
            float grow = t < 0.15f ? t / 0.15f : Mathf.Lerp(1f, 0f, (t - 0.15f) / 0.85f);
            float size = Screen.height * 0.22f * grow;
            if (size <= 0.5f) return;
            var keep = GUI.matrix;
            Ray(center, size, size * 0.07f, 15f + 120f * t, new Color(1f, 1f, 0.75f, 0.95f));
            Ray(center, size * 0.55f, size * 0.05f, 60f + 120f * t, new Color(1f, 0.95f, 0.6f, 0.8f));
            GUI.matrix = keep;
            GUI.color = new Color(1f, 1f, 1f, 0.9f);
            float dot = size * 0.16f;
            GUI.DrawTexture(new Rect(center.x - dot, center.y - dot, dot * 2f, dot * 2f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Color.white, 0, dot);
            GUI.color = Color.white;
        }

        // 中心で交わる 2 本の細長いひし形（十字の光）
        static void Ray(Vector2 center, float length, float thick, float angle, Color c)
        {
            var keep = GUI.matrix;
            for (int i = 0; i < 2; i++)
            {
                GUI.matrix = keep;
                GUIUtility.RotateAroundPivot(angle + i * 90f, center);
                GUI.DrawTexture(new Rect(center.x - length, center.y - thick * 0.5f, length * 2f, thick), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, thick * 0.5f);
            }
            GUI.matrix = keep;
        }
    }

    // ---- 音（その場で作る） ----

    // キラーン：高い音が 2 つ重なって、きらきらしながら消える
    static AudioClip Kiran(float sec)
    {
        int n = (int)(sec * Rate);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float shimmer = 1f + 0.3f * Mathf.Sin(2f * Mathf.PI * 11f * t);
            float a = Mathf.Sin(2f * Mathf.PI * 2093f * t) * Mathf.Exp(-t * 3f);
            float b = t > 0.08f ? Mathf.Sin(2f * Mathf.PI * 3136f * (t - 0.08f)) * Mathf.Exp(-(t - 0.08f) * 2.5f) : 0f;
            float sweep = Mathf.Sin(2f * Mathf.PI * (1500f + 3000f * Mathf.Min(t / 0.12f, 1f)) * t) * Mathf.Exp(-t * 25f) * 0.3f;
            data[i] = Mathf.Clamp((a * 0.5f + b * 0.45f + sweep) * shimmer * 0.6f, -1f, 1f);
        }
        return Clip("BeamKiran", data);
    }

    const int Rate = 44100;

    // 3倍：ボッと燃え上がる音と、うなる低い音
    static AudioClip Roar(float sec)
    {
        int n = (int)(sec * Rate);
        var data = new float[n];
        var rnd = new System.Random(3);
        float low = 0f;
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate, k = (float)i / n;
            float white = (float)(rnd.NextDouble() * 2 - 1);
            low += (white - low) * 0.15f;
            phase += 2 * System.Math.PI * (70 + 30 * Mathf.Sin(t * 9f)) / Rate;
            float growl = (float)System.Math.Sin(phase) * 0.5f + (float)System.Math.Sin(phase * 1.5) * 0.25f;
            float flare = low * 3f * Mathf.Exp(-t * 2.5f);
            float env = Mathf.Clamp01(t * 30f) * Mathf.Clamp01((1f - k) * 10f);
            data[i] = Mathf.Clamp((flare + growl * 0.7f) * env * 0.8f, -1f, 1f);
        }
        return Clip("BeamRoar", data);
    }

    // ためる音：低い唸りがだんだん高く・大きくなり、パチパチが混ざる
    static AudioClip Hum(float sec)
    {
        int n = (int)(sec * Rate);
        var data = new float[n];
        var rnd = new System.Random(7);
        double phase = 0;
        float crackle = 0f;
        for (int i = 0; i < n; i++)
        {
            float k = (float)i / n;
            phase += 2 * System.Math.PI * (55 + 300 * k * k) / Rate;
            float tone = (float)(System.Math.Sin(phase) * 0.6 + System.Math.Sin(phase * 2.01) * 0.25 + System.Math.Sin(phase * 3.02) * 0.12);
            float wobble = 1f + 0.25f * Mathf.Sin(i * 2f * Mathf.PI * (6f + 16f * k) / Rate);
            if (rnd.NextDouble() < 0.0008 + 0.005 * k) crackle = 1f;
            crackle *= 0.995f;
            float noise = (float)(rnd.NextDouble() * 2 - 1) * crackle * 0.5f;
            float env = Mathf.Lerp(0.2f, 0.9f, k) * Mathf.Clamp01((1f - k) * 30f);
            data[i] = Mathf.Clamp((tone * wobble + noise) * env * 0.6f, -1f, 1f);
        }
        return Clip("BeamHum", data);
    }

    // 放つ音：ドンという低い音と、ゴーッという太い風
    static AudioClip Boom(float sec)
    {
        int n = (int)(sec * Rate);
        var data = new float[n];
        var rnd = new System.Random(11);
        float low = 0f, low2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float white = (float)(rnd.NextDouble() * 2 - 1);
            low += (white - low) * 0.08f;
            low2 += (low - low2) * 0.2f;
            float rush = low2 * 3.5f * Mathf.Clamp01(t * 20f) * Mathf.Exp(-t * 0.6f);
            float thump = Mathf.Sin(2f * Mathf.PI * (48f - 18f * Mathf.Min(t, 1f)) * t) * Mathf.Exp(-t * 2.2f);
            float hiss = white * 0.25f * Mathf.Exp(-t * 6f);
            data[i] = Mathf.Clamp((rush + thump * 0.9f + hiss) * 0.7f, -1f, 1f);
        }
        return Clip("BeamBoom", data);
    }

    static AudioClip Clip(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}

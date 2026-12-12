using UnityEngine;

// 担当：イハ。録画画面で送った後、サーバーが判定している間に出す「キャラを分析している」演出。
// 光の輪がキャラの体を上下に走り、まわりを枠で囲み、下に録った声の波形を読み取るように光らせる。効果音つき。
// 使い方：CharacterScan.Begin(キャラ, 録った声) → 判定が終わったら CharacterScan.End(うまくいったか)
public class CharacterScan : MonoBehaviour
{
    // ===== 【変更ポイント】 =====================================================
    static readonly Color Glow = new Color(0.35f, 0.95f, 1f);   // 光の色（水色）
    const float SweepSec = 1.6f;          // 輪が足元から頭まで行く秒数
    const float RingWide = 1.5f;          // 輪の大きさ（キャラの横幅の何倍か）
    const float HumVolume = 0.25f;        // ずっと鳴る「ウーン」の音の大きさ
    const float BlipVolume = 0.35f;       // 「ピッ」の音の大きさ
    const float DoneVolume = 0.5f;        // 終わった時の「ピロン」の音の大きさ
    const int Bars = 48;                  // 声の波形の本数
    // ===========================================================================

    static CharacterScan instance;

    Transform target;
    Bounds body;
    float[] wave;                         // 声の波形（0〜1、Bars 本）
    float since, nextBlip, fade = 1f;
    bool ending;
    MeshRenderer ring, halo;
    ParticleSystem dots;
    AudioSource hum, sfx;
    AudioClip blip, done;

    /// <summary>分析の演出を始める（キャラが無くても、枠と音だけは出す）</summary>
    public static void Begin(GameObject character, AudioClip voice)
    {
        if (instance != null) Destroy(instance.gameObject);
        instance = new GameObject(nameof(CharacterScan)).AddComponent<CharacterScan>();
        instance.Setup(character != null ? character.transform : null, voice);
    }

    /// <summary>分析の演出を終える。ok なら「ピロン」と鳴らして、光を消していく</summary>
    public static void End(bool ok)
    {
        if (instance == null || instance.ending) return;
        instance.ending = true;
        instance.hum.Stop();
        if (ok) instance.sfx.PlayOneShot(instance.done, DoneVolume);
    }

    void Setup(Transform character, AudioClip voice)
    {
        target = character;
        body = Measure();
        wave = Waveform(voice);

        float wide = Mathf.Max(body.size.x, body.size.z, 0.6f) * RingWide;
        ring = BattleFx.Ball(transform, Glow, true, -1.6f, 0f, 20);       // ふちだけ光る、平たい輪
        ring.transform.localScale = new Vector3(wide, 0.03f, wide);
        halo = BattleFx.Ball(transform, Glow * 0.5f, true, 1f, 0.3f, 19);   // 輪のまわりの、ぼんやりした光
        halo.transform.localScale = new Vector3(wide * 1.2f, 0.25f, wide * 1.2f);
        dots = BattleFx.Particles(transform, true, 0.6f, 400, -0.05f, false);

        hum = gameObject.AddComponent<AudioSource>();
        hum.clip = Hum();
        hum.loop = true;
        hum.volume = HumVolume;
        hum.Play();
        sfx = gameObject.AddComponent<AudioSource>();
        blip = Tone(new[] { 1600f }, 0.06f);
        done = Tone(new[] { 880f, 1320f }, 0.14f);
    }

    // キャラの体の大きさ（取れなければ、ふつうの大きさ）
    Bounds Measure()
    {
        if (target == null) return new Bounds(new Vector3(0f, 0.8f, 0f), new Vector3(0.6f, 1.6f, 0.6f));
        var renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(target.position + Vector3.up * 0.8f, new Vector3(0.6f, 1.6f, 0.6f));
        var b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    void Update()
    {
        since += Time.deltaTime;
        if (target != null) body.center = new Vector3(target.position.x, body.center.y, target.position.z);   // キャラが動いても付いていく
        if (ending)
        {
            fade -= Time.deltaTime / 0.5f;
            if (fade <= 0f) { Destroy(gameObject); return; }
        }

        // 輪：足元 → 頭 → 足元を、ゆっくり行き来する
        float k = 0.5f - 0.5f * Mathf.Cos(since * Mathf.PI / SweepSec);
        var at = new Vector3(body.center.x, Mathf.Lerp(body.min.y + 0.02f, body.max.y + 0.05f, k), body.center.z);
        ring.transform.position = halo.transform.position = at;
        float flicker = 0.85f + 0.15f * Mathf.Sin(since * 31f);
        BattleFx.SetColor(ring, Glow * (1.6f * flicker * fade));
        BattleFx.SetColor(halo, Glow * (0.35f * fade));
        if (hum.isPlaying) hum.pitch = Mathf.Lerp(0.85f, 1.25f, k);   // 輪が上がると音も高くなる

        // 輪のふちから、小さな光の粒が立ちのぼる
        if (!ending)
        {
            float radius = ring.transform.localScale.x * 0.5f;
            for (int i = 0; i < 2; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                var p = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                BattleFx.Emit(dots, p, Vector3.up * Random.Range(0.2f, 0.6f), Random.Range(0.02f, 0.05f), Random.Range(0.4f, 0.8f), Glow);
            }
            if (since >= nextBlip)
            {
                nextBlip = since + Random.Range(0.18f, 0.4f);
                sfx.pitch = Random.Range(0.8f, 1.35f);
                sfx.PlayOneShot(blip, BlipVolume);
            }
        }
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        var view = Camera.main;
        if (view == null) return;
        GUI.depth = 10;   // 録画画面のパネルやボタンより奥
        GUI.matrix = Matrix4x4.identity;

        // キャラを囲む四角（画面の座標）
        var box = ScreenBox(view);
        float unit = Screen.safeArea.height / 400f;
        float pad = 14f * unit;
        box = new Rect(box.x - pad, box.y - pad, box.width + pad * 2f, box.height + pad * 2f);
        float pulse = 0.75f + 0.25f * Mathf.Sin(since * 6f);
        var line = new Color(Glow.r, Glow.g, Glow.b, 0.9f * fade * pulse);

        // 四すみのかぎ
        float len = Mathf.Min(box.width, box.height) * 0.18f, w = 3f * unit;
        Corner(box.xMin, box.yMin, 1, 1);
        Corner(box.xMax, box.yMin, -1, 1);
        Corner(box.xMin, box.yMax, 1, -1);
        Corner(box.xMax, box.yMax, -1, -1);
        void Corner(float x, float y, int dx, int dy)
        {
            Fill(new Rect(dx > 0 ? x : x - len, dy > 0 ? y : y - w, len, w), line);
            Fill(new Rect(dx > 0 ? x : x - w, dy > 0 ? y : y - len, w, len), line);
        }

        // 輪の高さを走る横の線（まわりがぼんやり光る）
        var ringAt = view.WorldToScreenPoint(ring.transform.position);
        if (ringAt.z > 0f)
        {
            float y = Screen.height - ringAt.y;
            for (int i = 3; i >= 1; i--)
                Fill(new Rect(box.xMin, y - i * 2f * unit, box.width, i * 4f * unit), new Color(Glow.r, Glow.g, Glow.b, 0.12f * fade));
            Fill(new Rect(box.xMin, y - unit, box.width, 2f * unit), new Color(1f, 1f, 1f, 0.9f * fade));
        }

        // 下に、録った声の波形。読み取っている所までが明るい
        if (wave != null)
        {
            float height = 34f * unit, gap = 2f * unit;
            float top = Mathf.Min(box.yMax + 8f * unit, Screen.height - Screen.safeArea.y - height - 4f * unit);
            float barWidth = (box.width - gap * (Bars - 1)) / Bars;
            float head = (since / (SweepSec * 2f)) % 1f;
            for (int i = 0; i < Bars; i++)
            {
                float t = (float)i / (Bars - 1);
                bool read = t <= head;
                float h = Mathf.Max(2f * unit, height * wave[i] * (read ? 1f : 0.6f));
                var c = read ? new Color(Glow.r, Glow.g, Glow.b, 0.95f * fade) : new Color(Glow.r, Glow.g, Glow.b, 0.25f * fade);
                Fill(new Rect(box.xMin + i * (barWidth + gap), top + (height - h) / 2f, barWidth, h), c);
            }
            Fill(new Rect(box.xMin + head * box.width - unit, top - 3f * unit, 2f * unit, height + 6f * unit), new Color(1f, 1f, 1f, 0.9f * fade));
        }
    }

    Rect ScreenBox(Camera view)
    {
        float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3(i % 2 == 0 ? body.min.x : body.max.x, (i / 2) % 2 == 0 ? body.min.y : body.max.y, i / 4 == 0 ? body.min.z : body.max.z);
            var p = view.WorldToScreenPoint(corner);
            xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x);
            yMin = Mathf.Min(yMin, Screen.height - p.y); yMax = Mathf.Max(yMax, Screen.height - p.y);
        }
        return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
    }

    static void Fill(Rect area, Color color) =>
        GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, 0);

    // 声を Bars 本に分けて、それぞれの大きさ（声が無ければ、それらしい形）
    static float[] Waveform(AudioClip voice)
    {
        var bars = new float[Bars];
        if (voice != null && voice.samples > Bars)
        {
            var data = new float[voice.samples * voice.channels];
            if (voice.GetData(data, 0))
            {
                int step = data.Length / Bars;
                float loudest = 0.0001f;
                for (int i = 0; i < Bars; i++)
                {
                    float peak = 0f;
                    for (int j = i * step; j < (i + 1) * step; j++) peak = Mathf.Max(peak, Mathf.Abs(data[j]));
                    bars[i] = peak;
                    loudest = Mathf.Max(loudest, peak);
                }
                for (int i = 0; i < Bars; i++) bars[i] = Mathf.Clamp01(0.1f + 0.9f * bars[i] / loudest);
                return bars;
            }
        }
        for (int i = 0; i < Bars; i++) bars[i] = 0.25f + 0.6f * Mathf.Abs(Mathf.Sin(i * 0.7f) * Mathf.Sin(i * 0.23f + 1f));
        return bars;
    }

    // ---- 効果音（ファイルを使わず、ここで作る）----

    const int Rate = 44100;

    // 低い「ウーン」：2 秒でつながるように、0.5Hz の倍数の音だけを使う
    static AudioClip Hum()
    {
        int n = Rate * 2;
        var s = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float wobble = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 4f * t);
            s[i] = wobble * (0.5f * Mathf.Sin(2f * Mathf.PI * 110f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 220.5f * t) + 0.12f * Mathf.Sin(2f * Mathf.PI * 331f * t));
        }
        var clip = AudioClip.Create("ScanHum", n, 1, Rate, false);
        clip.SetData(s, 0);
        return clip;
    }

    // 短い電子音を、順に鳴らす
    static AudioClip Tone(float[] notes, float each)
    {
        int per = (int)(Rate * each);
        var s = new float[per * notes.Length];
        for (int k = 0; k < notes.Length; k++)
            for (int i = 0; i < per; i++)
            {
                float t = (float)i / Rate;
                float envelope = Mathf.Min(1f, i / (Rate * 0.004f)) * Mathf.Exp(-t * 18f / Mathf.Max(each, 0.05f) * 0.1f) * (1f - (float)i / per);
                s[k * per + i] = 0.8f * envelope * (Mathf.Sin(2f * Mathf.PI * notes[k] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * notes[k] * t));
            }
        var clip = AudioClip.Create("ScanTone", s.Length, 1, Rate, false);
        clip.SetData(s, 0);
        return clip;
    }
}

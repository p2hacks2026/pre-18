using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 担当：イハ。録画画面で送った後、サーバーが判定している間に出す「キャラを分析している」演出。
// 光の輪がキャラの体を上下に走り、まわりを枠で囲み、読み取っているような文字と、録った声の波形を流す。効果音つき。
// 判定が終わったら、レベルで終わり方が変わる（数字は画面に出さない。CLAUDE.md の決まり）：
//    1〜20：分析が止まり、落ち葉が吹きぬける
//   21〜40：ふつうに終わる（ピロン）
//   41〜94：分析がだんだん速くなり、測りきれずに機械が壊れる
//   95〜100：ふつうに終わる（ピロン）
// 使い方：CharacterScan.Begin(キャラ, 録った声) → 判定が返ったら yield return CharacterScan.Finish(うまくいったか, レベル)
public class CharacterScan : MonoBehaviour
{
    // ===== 【変更ポイント】 =====================================================
    static readonly Color Glow = new Color(0.35f, 0.95f, 1f);    // 光の色（水色）
    static readonly Color Alarm = new Color(1f, 0.25f, 0.2f);    // 壊れる前の色（赤）
    const float SweepSec = 1.6f;          // 輪が足元から頭まで行く秒数
    const float RingWide = 1.5f;          // 輪の大きさ（キャラの横幅の何倍か）
    const float HumVolume = 0.25f;        // ずっと鳴る「ウーン」の音の大きさ
    const float BlipVolume = 0.35f;       // 「ピッ」の音の大きさ
    const float DoneVolume = 0.5f;        // 「ピロン」の音の大きさ
    const float BreakVolume = 0.8f;       // 壊れる時の「ボンッ」の音の大きさ
    const float WindVolume = 0.6f;        // 落ち葉の風の音の大きさ
    const int Bars = 48;                  // 声の波形の本数
    const int LeafLevel = 20;             // これ以下は落ち葉
    const int BreakFrom = 41, BreakTo = 94; // この間は壊れる
    const float SpeedUpSec = 2.6f;        // 壊れるまでに、だんだん速くなる秒数
    const float LeafSec = 3f;             // 落ち葉が吹いている秒数
    // ===========================================================================

    static CharacterScan instance;

    Transform target;
    Bounds body;
    float[] wave;                         // 声の波形（0〜1、Bars 本）
    float since, sweep, nextBlip, nextLine, fade = 1f;
    float speed = 1f;                     // 分析の速さ（壊れる前に上がる）
    float heat;                           // 0〜1：赤くなり、ふるえる
    float flash;                          // 壊れた瞬間の白い光
    bool stopped, broken, ending;
    MeshRenderer ring, halo;
    ParticleSystem dots, shards;
    AudioSource hum, sfx;
    AudioClip blip, done, alarm, boom, wind, fizzle;
    readonly List<string> lines = new List<string>();   // 読み取っているような文字（数字のレベルは出さない）
    readonly List<Leaf> leaves = new List<Leaf>();
    readonly List<Vector4> cracks = new List<Vector4>();
    Texture2D leafTexture;
    GUIStyle mono;

    struct Leaf { public Vector2 at, velocity; public float angle, spin, size, wobble; public Color color; }

    /// <summary>分析の演出を始める（キャラが無くても、枠と音だけは出す）</summary>
    public static void Begin(GameObject character, AudioClip voice)
    {
        if (instance != null) Destroy(instance.gameObject);
        instance = new GameObject(nameof(CharacterScan)).AddComponent<CharacterScan>();
        instance.Setup(character != null ? character.transform : null, voice);
    }

    /// <summary>すぐ消す（失敗した時など）</summary>
    public static void End(bool ok) => instance?.StartCoroutine(instance.Ending(ok ? 30 : 0, ok));

    /// <summary>判定のレベルで終わり方を変えて、終わるまで待つ。level が 0 以下なら（分からない時）ふつうに終わる</summary>
    public static IEnumerator Finish(bool ok, int level)
    {
        if (instance == null || instance.ending) yield break;
        var scan = instance;
        yield return scan.StartCoroutine(scan.Ending(level <= 0 ? 30 : level, ok));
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
        shards = BattleFx.Particles(transform, true, 1f, 300, 1.2f, true);

        hum = gameObject.AddComponent<AudioSource>();
        hum.clip = Hum();
        hum.loop = true;
        hum.volume = HumVolume;
        hum.Play();
        sfx = gameObject.AddComponent<AudioSource>();
        blip = Tone(new[] { 1600f }, 0.06f);
        done = Tone(new[] { 880f, 1320f }, 0.14f);
        alarm = Tone(new[] { 1900f, 1400f }, 0.07f);
        fizzle = Tone(new[] { 660f, 520f, 390f }, 0.16f);
        boom = Noise(0.9f, 26f, 55f);
        wind = Noise(LeafSec, 0f, 0f);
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

    // ---- 終わり方 ----

    IEnumerator Ending(int level, bool ok)
    {
        if (ending) yield break;
        ending = true;
        if (!ok) { hum.Stop(); yield return FadeOut(); yield break; }

        if (level <= LeafLevel) yield return Leaves();
        else if (level >= BreakFrom && level <= BreakTo) yield return Break();
        else { hum.Stop(); sfx.pitch = 1f; sfx.PlayOneShot(done, DoneVolume); }
        yield return FadeOut();
    }

    IEnumerator FadeOut()
    {
        while (fade > 0f) { fade -= Time.deltaTime / 0.5f; yield return null; }
        Destroy(gameObject);
    }

    // 1〜20：分析がしぼんで止まり、落ち葉が吹きぬける
    IEnumerator Leaves()
    {
        stopped = true;
        sfx.pitch = 1f;
        sfx.PlayOneShot(fizzle, DoneVolume);
        for (float t = 0; t < 0.6f; t += Time.deltaTime) { hum.pitch = Mathf.Lerp(1f, 0.4f, t / 0.6f); hum.volume = HumVolume * (1f - t / 0.6f); yield return null; }
        hum.Stop();
        lines.Clear();
        lines.Add("……");
        leafTexture = MakeLeaf();
        sfx.PlayOneShot(wind, WindVolume);
        float unit = Screen.safeArea.height / 400f;
        for (float t = 0; t < LeafSec; t += Time.deltaTime)
        {
            // 画面の左から、ばらばらに吹いてくる
            if (t < LeafSec - 0.8f && Random.value < Time.deltaTime * 26f)
            {
                var colors = new[] { new Color(0.85f, 0.45f, 0.12f), new Color(0.75f, 0.3f, 0.1f), new Color(0.9f, 0.7f, 0.2f), new Color(0.55f, 0.35f, 0.15f) };
                leaves.Add(new Leaf
                {
                    at = new Vector2(-30f * unit, Random.Range(0.05f, 0.85f) * Screen.height),
                    velocity = new Vector2(Random.Range(260f, 420f), Random.Range(-20f, 60f)) * unit,
                    angle = Random.Range(0f, 360f), spin = Random.Range(-400f, 400f),
                    size = Random.Range(14f, 26f) * unit, wobble = Random.Range(0f, 10f),
                    color = colors[Random.Range(0, colors.Length)],
                });
            }
            for (int i = 0; i < leaves.Count; i++)
            {
                var leaf = leaves[i];
                leaf.at += new Vector2(leaf.velocity.x, leaf.velocity.y + Mathf.Sin(Time.time * 4f + leaf.wobble) * 90f * unit) * Time.deltaTime;
                leaf.angle += leaf.spin * Time.deltaTime;
                leaves[i] = leaf;
            }
            yield return null;
        }
    }

    // 41〜94：だんだん速くなり、測りきれずに壊れる
    IEnumerator Break()
    {
        float nextAlarm = 0f;
        for (float t = 0; t < SpeedUpSec; t += Time.deltaTime)
        {
            float k = t / SpeedUpSec;
            speed = Mathf.Lerp(1f, 7f, k * k);
            heat = Mathf.SmoothStep(0f, 1f, k);
            hum.pitch = Mathf.Lerp(1.1f, 2.8f, k);
            if (k > 0.45f && t >= nextAlarm)
            {
                nextAlarm = t + Mathf.Lerp(0.35f, 0.1f, k);
                sfx.pitch = 1f;
                sfx.PlayOneShot(alarm, BlipVolume);
            }
            yield return null;
        }

        // 壊れる：白く光って、枠が割れ、かけらが飛び散る
        broken = true;
        hum.Stop();
        sfx.pitch = 1f;
        sfx.PlayOneShot(boom, BreakVolume);
        flash = 1f;
        var box = ScreenBox(Camera.main);
        for (int i = 0; i < 9; i++)   // ひび（中心から外へ、ぎざぎざに）
        {
            var from = box.center;
            float a = i / 9f * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
            for (int s = 0; s < 4; s++)
            {
                float len = Mathf.Max(box.width, box.height) * Random.Range(0.12f, 0.22f);
                a += Random.Range(-0.5f, 0.5f);
                var to = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * len;
                cracks.Add(new Vector4(from.x, from.y, to.x, to.y));
                from = to;
            }
        }
        var at = ring.transform.position;
        for (int i = 0; i < 160; i++)
        {
            var dir = Random.onUnitSphere;
            BattleFx.Emit(shards, at + dir * 0.2f, dir * Random.Range(2f, 6f) + Vector3.up * 2f, Random.Range(0.03f, 0.08f), Random.Range(0.6f, 1.3f), Color.Lerp(Glow, Alarm, Random.value));
        }
        ring.enabled = halo.enabled = false;
        lines.Clear();
        for (float t = 0; t < 1.6f; t += Time.deltaTime) { flash = Mathf.Max(0f, 1f - t / 0.35f); yield return null; }
    }

    // ---- 毎フレーム ----

    void Update()
    {
        float dt = Time.deltaTime;
        since += dt;
        if (!stopped && !broken) sweep += dt * speed;
        if (target != null) body.center = new Vector3(target.position.x, body.center.y, target.position.z);   // キャラが動いても付いていく

        // 輪：足元 → 頭 → 足元を、行き来する（落ち葉の時は、足元へしぼむ）
        float k = stopped ? 0f : 0.5f - 0.5f * Mathf.Cos(sweep * Mathf.PI / SweepSec);
        var at = new Vector3(body.center.x, Mathf.Lerp(body.min.y + 0.02f, body.max.y + 0.05f, k), body.center.z);
        if (stopped) at.y = Mathf.Lerp(ring.transform.position.y, body.min.y + 0.02f, dt * 6f);
        ring.transform.position = halo.transform.position = at;
        var color = Color.Lerp(Glow, Alarm, heat);
        float flicker = 0.85f + 0.15f * Mathf.Sin(since * 31f * speed);
        float dim = stopped ? 0.35f : 1f;
        BattleFx.SetColor(ring, color * (1.6f * flicker * fade * dim));
        BattleFx.SetColor(halo, color * (0.35f * fade * dim));
        if (hum.isPlaying && !ending) hum.pitch = Mathf.Lerp(0.85f, 1.25f, k);   // 輪が上がると音も高くなる

        if (!ending || (!stopped && !broken))
        {
            // 輪のふちから、小さな光の粒が立ちのぼる
            float radius = ring.transform.localScale.x * 0.5f;
            for (int i = 0; i < Mathf.CeilToInt(2 * speed); i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                var p = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                BattleFx.Emit(dots, p, Vector3.up * Random.Range(0.2f, 0.6f) * speed, Random.Range(0.02f, 0.05f), Random.Range(0.4f, 0.8f), color);
            }
            if (since >= nextBlip && !ending)
            {
                nextBlip = since + Random.Range(0.18f, 0.4f);
                sfx.pitch = Random.Range(0.8f, 1.35f);
                sfx.PlayOneShot(blip, BlipVolume);
            }
            // 読み取っているような文字を、下から足していく（速いほど速く流れる）
            if (since >= nextLine)
            {
                nextLine = since + 0.12f / speed;
                lines.Add(heat > 0.6f && Random.value < heat ? Overflow() : Reading());
                while (lines.Count > 9) lines.RemoveAt(0);
            }
        }
    }

    static readonly string[] Words = { "声紋", "音圧", "周波数", "気合", "叫び", "姿勢", "腕の角度", "声の高さ", "ふるえ", "勢い", "魂", "ノリ" };
    static readonly string[] Ends = { "解析中", "照合中", "計測中", "読み取り中", "OK", "抽出中" };

    // 「声紋 ▓▓▓▓░░ 0x3FA2 照合中」のような 1 行（ここの数字は、レベルとは関係ないでたらめ）
    static string Reading()
    {
        int fill = Random.Range(1, 9);
        return $"{Words[Random.Range(0, Words.Length)]} {new string('▓', fill)}{new string('░', 8 - fill)} 0x{Random.Range(0, 0xFFFF):X4} {Ends[Random.Range(0, Ends.Length)]}";
    }

    // 測りきれない時の 1 行
    static string Overflow()
    {
        var options = new[] { "？？？？？？", "測定不能", "上限をこえています", "ERROR", "!!!!!!!!", "▓▓▓▓▓▓▓▓▓▓▓▓" };
        return options[Random.Range(0, options.Length)];
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        var view = Camera.main;
        if (view == null) return;
        GUI.depth = 10;   // 録画画面のパネルやボタンより奥
        GUI.matrix = Matrix4x4.identity;
        float unit = Screen.safeArea.height / 400f;

        // 熱くなるほど、全体がふるえる
        var shake = heat > 0f && !broken ? new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * heat * 5f * unit : Vector2.zero;
        var box = ScreenBox(view);
        float pad = 14f * unit;
        box = new Rect(box.x - pad + shake.x, box.y - pad + shake.y, box.width + pad * 2f, box.height + pad * 2f);
        var tone = Color.Lerp(Glow, Alarm, heat);
        float pulse = 0.75f + 0.25f * Mathf.Sin(since * 6f * speed);
        float dim = stopped ? 0.4f : 1f;
        var line = new Color(tone.r, tone.g, tone.b, 0.9f * fade * pulse * dim);

        if (!broken)
        {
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

            // 輪の高さを走る横の線
            var ringAt = view.WorldToScreenPoint(ring.transform.position);
            if (ringAt.z > 0f && !stopped)
            {
                float y = Screen.height - ringAt.y + shake.y;
                for (int i = 3; i >= 1; i--)
                    Fill(new Rect(box.xMin, y - i * 2f * unit, box.width, i * 4f * unit), new Color(tone.r, tone.g, tone.b, 0.12f * fade));
                Fill(new Rect(box.xMin, y - unit, box.width, 2f * unit), new Color(1f, 1f, 1f, 0.9f * fade));
            }

            // 熱くなったら、枠の上に「測りきれない」ゲージ（数字は出さない）
            if (heat > 0.05f)
            {
                var gauge = new Rect(box.xMin, box.yMin - 18f * unit, box.width, 8f * unit);
                Fill(gauge, new Color(0f, 0f, 0f, 0.5f * fade));
                float k = Mathf.Min(1f, heat * 1.15f);
                Fill(new Rect(gauge.x, gauge.y, gauge.width * k, gauge.height), new Color(tone.r, tone.g, tone.b, 0.95f * fade));
                if (heat > 0.85f) Fill(new Rect(gauge.xMax, gauge.y - 2f * unit, (Random.value * 20f + 6f) * unit, gauge.height + 4f * unit), new Color(1f, 1f, 1f, 0.9f * fade));   // はみ出す
            }
        }

        // 読み取っているような文字（枠の左）
        mono ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, wordWrap = false, clipping = TextClipping.Overflow };
        mono.fontSize = Mathf.Max(8, Mathf.RoundToInt(11f * unit));
        mono.normal.textColor = mono.hover.textColor = mono.active.textColor = new Color(tone.r, tone.g, tone.b, 0.9f * fade * dim);
        float textRight = box.xMin - 10f * unit;
        float lineHeight = 14f * unit;
        for (int i = 0; i < lines.Count; i++)
        {
            var area = new Rect(textRight - 220f * unit, box.center.y - lines.Count * lineHeight / 2f + i * lineHeight, 220f * unit, lineHeight);
            GUI.Label(new Rect(area.x + shake.x, area.y + shake.y, area.width, area.height), lines[i], mono);
        }

        // 下に、録った声の波形。読み取っている所までが明るい
        if (wave != null && !broken)
        {
            float height = 34f * unit, gap = 2f * unit;
            float top = Mathf.Min(box.yMax + 8f * unit, Screen.height - Screen.safeArea.y - height - 4f * unit);
            float barWidth = (box.width - gap * (Bars - 1)) / Bars;
            float head = stopped ? 0f : (sweep / (SweepSec * 2f)) % 1f;
            for (int i = 0; i < Bars; i++)
            {
                float t = (float)i / (Bars - 1);
                bool read = t <= head;
                float h = Mathf.Max(2f * unit, height * wave[i] * (read ? 1f : 0.6f) * (stopped ? 0.3f : 1f));
                var c = read ? new Color(tone.r, tone.g, tone.b, 0.95f * fade) : new Color(tone.r, tone.g, tone.b, 0.25f * fade * dim);
                Fill(new Rect(box.xMin + i * (barWidth + gap), top + (height - h) / 2f, barWidth, h), c);
            }
            if (!stopped) Fill(new Rect(box.xMin + head * box.width - unit, top - 3f * unit, 2f * unit, height + 6f * unit), new Color(1f, 1f, 1f, 0.9f * fade));
        }

        // 壊れた後：ひびと、ちらつくノイズ
        if (broken)
        {
            foreach (var c in cracks) Segment(new Vector2(c.x, c.y), new Vector2(c.z, c.w), 3f * unit, new Color(1f, 1f, 1f, 0.9f * fade));
            for (int i = 0; i < 6; i++)
                Fill(new Rect(box.xMin, Random.Range(box.yMin, box.yMax), box.width, Random.Range(1f, 4f) * unit), new Color(1f, 1f, 1f, Random.Range(0.1f, 0.5f) * fade));
        }
        if (flash > 0f) Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(1f, 1f, 1f, flash * 0.85f));

        // 落ち葉
        if (leafTexture != null)
        {
            foreach (var leaf in leaves)
            {
                var keep = GUI.matrix;
                GUIUtility.RotateAroundPivot(leaf.angle, leaf.at);
                GUI.DrawTexture(new Rect(leaf.at.x - leaf.size / 2f, leaf.at.y - leaf.size / 4f, leaf.size, leaf.size / 2f), leafTexture, ScaleMode.StretchToFill, true, 0, new Color(leaf.color.r, leaf.color.g, leaf.color.b, fade), 0, 0);
                GUI.matrix = keep;
            }
        }
    }

    Rect ScreenBox(Camera view)
    {
        if (view == null) return new Rect(Screen.width * 0.6f, Screen.height * 0.2f, Screen.width * 0.2f, Screen.height * 0.6f);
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

    // 太さのある線（回した細長い四角）
    static void Segment(Vector2 from, Vector2 to, float width, Color color)
    {
        var keep = GUI.matrix;
        float angle = Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;
        GUIUtility.RotateAroundPivot(angle, from);
        Fill(new Rect(from.x, from.y - width / 2f, Vector2.Distance(from, to), width), color);
        GUI.matrix = keep;
    }

    // 葉っぱの形（白。色は描く時に付ける）
    static Texture2D MakeLeaf()
    {
        const int W = 64, H = 32;
        var texture = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W, v = (y + 0.5f) / H * 2f - 1f;
                float half = Mathf.Sin(u * Mathf.PI) * Mathf.Pow(1f - u, 0.3f);   // 先がとがった葉
                float edge = half - Mathf.Abs(v);
                float a = Mathf.Clamp01(edge * 12f);
                float vein = Mathf.Abs(v) < 0.06f || (Mathf.Abs(Mathf.Repeat(u * 6f + Mathf.Abs(v) * 2f, 1f) - 0.5f) < 0.05f && Mathf.Abs(v) < half * 0.8f) ? 0.7f : 1f;
                texture.SetPixel(x, y, new Color(vein, vein, vein, a));
            }
        texture.Apply();
        return texture;
    }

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
                float envelope = Mathf.Min(1f, i / (Rate * 0.004f)) * (1f - (float)i / per);
                s[k * per + i] = 0.8f * envelope * (Mathf.Sin(2f * Mathf.PI * notes[k] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * notes[k] * t));
            }
        var clip = AudioClip.Create("ScanTone", s.Length, 1, Rate, false);
        clip.SetData(s, 0);
        return clip;
    }

    // ノイズの音。decay > 0 なら「ボンッ」（すぐ消える＋低い音）、0 なら「ヒュオォ」という風（ゆっくりふくらんで消える）
    static AudioClip Noise(float seconds, float decay, float low)
    {
        int n = (int)(Rate * seconds);
        var s = new float[n];
        var random = new System.Random(7);
        float smooth = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float white = (float)(random.NextDouble() * 2.0 - 1.0);
            if (decay > 0f)
            {
                float envelope = Mathf.Exp(-t * decay / seconds * 0.25f) * Mathf.Min(1f, i / (Rate * 0.002f));
                s[i] = envelope * (0.6f * white + 0.8f * Mathf.Sin(2f * Mathf.PI * low * t * (1f - t * 0.5f)));
            }
            else
            {
                float k = t / seconds;
                float cutoff = 0.02f + 0.06f * (0.5f + 0.5f * Mathf.Sin(t * 5f));   // 風がうなる
                smooth += (white - smooth) * cutoff;
                s[i] = 3f * smooth * Mathf.Sin(Mathf.PI * k);
            }
        }
        var clip = AudioClip.Create("ScanNoise", n, 1, Rate, false);
        clip.SetData(s, 0);
        return clip;
    }
}

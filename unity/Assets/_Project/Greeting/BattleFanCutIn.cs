using System.Collections.Generic;
using UnityEngine;

// 担当：イハ。応援キャラのカットイン：選ばれた観客が、1 人ずつ枠に入って画面に割りこみ、応援する。
// それぞれの観客の前に小さなカメラを置いて、その絵（RenderTexture）を枠に出す。同時に、その人たちの応援の声を一斉に流す。
// がんばれコール・元気を送るの時に BattleDirector が出す。
public class BattleFanCutIn : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】
    const int TextureWidth = 256, TextureHeight = 336;   // 1 人分の絵の細かさ
    const float Distance = 1.15f;     // 観客の顔から、カメラまでの距離（m）
    const float FieldOfView = 34f;
    const float SlideSec = 0.22f;     // 1 人が飛びこむ時間
    const float Stagger = 0.12f;      // 1 人ずつずらす時間
    static readonly Color Ink = new Color(0.12f, 0.06f, 0.02f);
    // ===================================================================

    class Shot
    {
        public BattleFan fan;
        public Camera camera;
        public RenderTexture texture;
        public AudioSource voice;
        public float stopAt;
    }

    static BattleFanCutIn instance;
    readonly List<Shot> shots = new List<Shot>();
    Color color;
    float start, seconds;

    public static bool Showing => instance != null && instance.shots.Count > 0;
    public static bool LiveShowing => instance != null && Time.time < instance.liveUntil;

    public static void Play(List<BattleFan> fans, Color color, float seconds)
    {
        if (instance == null) instance = new GameObject(nameof(BattleFanCutIn)).AddComponent<BattleFanCutIn>();
        instance.Begin(fans, color, seconds);
    }

    public static void Stop()
    {
        if (instance != null) { instance.Clear(); instance.StopLiveVoices(); instance.liveUntil = 0f; }
    }

    // ---- 島からの中継（イハ）：左上に LIVE の文字を出して、映っている人の声を一斉に流す（枠は出さない） ----
    string liveText;
    float liveStart, liveUntil;
    readonly List<AudioSource> liveVoices = new List<AudioSource>();

    public static void Live(List<BattleFan> fans, string text, float seconds)
    {
        if (instance == null) instance = new GameObject(nameof(BattleFanCutIn)).AddComponent<BattleFanCutIn>();
        instance.StartLive(fans, text, seconds);
    }

    void StartLive(List<BattleFan> fans, string text, float seconds)
    {
        StopLiveVoices();
        liveText = text;
        liveStart = Time.time;
        liveUntil = Time.time + seconds;
        var s = BattleExtrasSettings.Current;
        foreach (var fan in fans)
        {
            if (fan == null || fan.voice == null) continue;
            var voice = gameObject.AddComponent<AudioSource>();
            voice.clip = fan.voice;
            voice.volume = s.fanVoiceVolume;
            voice.Play();
            voice.SetScheduledEndTime(AudioSettings.dspTime + Mathf.Min(fan.voiceLength, seconds + 0.5f));
            liveVoices.Add(voice);
        }
    }

    void StopLiveVoices()
    {
        foreach (var v in liveVoices) if (v != null) Destroy(v);
        liveVoices.Clear();
    }

    void DrawLive()
    {
        if (Time.time >= liveUntil || !BattleExtrasSettings.Current.liveTag) return;   // 赤い帯は、設定でオンの時だけ
        float h = Screen.height;
        float k = Mathf.Clamp01((Time.time - liveStart) / 0.2f);
        var area = new Rect(h * 0.04f, h * 0.2f, h * 0.62f, h * 0.085f);
        BattleCheer.Fill(new Rect(area.x - 3, area.y - 3, area.width * k + 6, area.height + 6), Ink, area.height / 2 + 3);
        BattleCheer.Fill(new Rect(area.x, area.y, area.width * k, area.height), new Color(0.85f, 0.12f, 0.12f), area.height / 2);
        if (k < 1f) return;
        bool blink = Mathf.Repeat(Time.time, 1f) < 0.6f;
        var dot = area.height * 0.36f;
        if (blink) BattleCheer.Fill(new Rect(area.x + area.height * 0.35f, area.center.y - dot / 2, dot, dot), Color.white, dot / 2);
        BattleCheer.Text(new Rect(area.x + area.height * 0.4f, area.y, area.width - area.height * 0.4f, area.height), liveText, area.height * 0.5f, Color.white, 1f);
    }

    void Begin(List<BattleFan> fans, Color c, float sec)
    {
        Clear();
        color = c;
        seconds = sec;
        start = Time.time;
        var s = BattleExtrasSettings.Current;
        foreach (var fan in fans)
        {
            if (fan == null) continue;
            var shot = new Shot { fan = fan };
            shot.texture = new RenderTexture(TextureWidth, TextureHeight, 24) { name = "FanCutIn" };
            shot.camera = new GameObject("FanCutInCamera").AddComponent<Camera>();
            shot.camera.transform.SetParent(transform);
            shot.camera.targetTexture = shot.texture;
            shot.camera.fieldOfView = FieldOfView;
            shot.camera.nearClipPlane = 0.05f;
            shot.camera.depth = -10;
            if (Camera.main != null)
            {
                shot.camera.clearFlags = Camera.main.clearFlags;
                shot.camera.backgroundColor = Camera.main.backgroundColor;
            }
            if (fan.voice != null)
            {
                shot.voice = gameObject.AddComponent<AudioSource>();
                shot.voice.clip = fan.voice;
                shot.voice.volume = s.fanVoiceVolume;
                shot.voice.Play();   // みんな一斉に
                shot.stopAt = Time.time + fan.voiceLength;
            }
            shots.Add(shot);
        }
        Aim();
    }

    void Clear()
    {
        foreach (var shot in shots)
        {
            if (shot.camera != null) Destroy(shot.camera.gameObject);
            if (shot.texture != null) { shot.texture.Release(); Destroy(shot.texture); }
            if (shot.voice != null) Destroy(shot.voice);
        }
        shots.Clear();
    }

    void OnDestroy()
    {
        Clear();
        StopLiveVoices();
        if (instance == this) instance = null;
    }

    void LateUpdate()
    {
        if (shots.Count == 0) return;
        foreach (var shot in shots)
            if (shot.voice != null && shot.voice.isPlaying && Time.time >= shot.stopAt) shot.voice.Stop();   // 叫びの代わりの時は、出だしで切る
        if (Time.time - start > seconds) { Clear(); return; }
        Aim();
    }

    // 観客は跳ねているので、毎フレーム顔の前にカメラを合わせる（上半身が入るように）
    void Aim()
    {
        foreach (var shot in shots)
        {
            if (shot.fan == null || shot.camera == null) continue;
            var t = shot.fan.transform;
            var face = t.position + Vector3.up * (shot.fan.Height * 0.8f);
            var forward = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.back;
            shot.camera.transform.position = face + forward * Distance + Vector3.up * 0.05f;
            shot.camera.transform.LookAt(face - Vector3.up * 0.12f);
        }
    }

    void OnGUI()
    {
        GUI.depth = -85;
        GUI.matrix = Matrix4x4.identity;
        DrawLive();
        if (shots.Count == 0) return;
        GUI.depth = -85;   // バトルの文字より上。がんばれコールの見出し（-90）よりは下
        GUI.matrix = Matrix4x4.identity;
        float w = Screen.width, h = Screen.height;
        float elapsed = Time.time - start;
        float fade = 1f - Mathf.Clamp01((elapsed - (seconds - 0.25f)) / 0.25f);

        // うしろを少し暗くして、カットインを目立たせる
        BattleCheer.Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.3f * fade * Mathf.Clamp01(elapsed / 0.2f)), 0);

        int n = shots.Count;
        float pw = Mathf.Min(w * 0.86f / n, h * 0.42f);
        float ph = Mathf.Min(pw * TextureHeight / TextureWidth, h * 0.58f);
        pw = ph * TextureWidth / TextureHeight;
        float gap = pw * 0.08f;
        float left = (w - (pw * n + gap * (n - 1))) / 2f;
        for (int i = 0; i < n; i++)
        {
            var shot = shots[i];
            float t = (elapsed - i * Stagger) / SlideSec;
            if (t <= 0f) continue;
            float pop = BattleCheer.Pop(t);
            bool fromTop = i % 2 == 1;
            float slide = (1f - Mathf.Clamp01(t)) * h * 0.7f * (fromTop ? -1f : 1f);   // 上下から交互に飛びこむ
            float talk = shot.voice != null && shot.voice.isPlaying ? Mathf.Sin(Time.time * 30f + i) * ph * 0.012f : 0f;   // 声が出ている間は小きざみにゆれる
            var center = new Vector2(left + pw / 2 + i * (pw + gap), h * 0.5f + slide + talk);
            var area = new Rect(center.x - pw / 2 * pop, center.y - ph / 2 * pop, pw * pop, ph * pop);

            var before = GUI.matrix;
            GUIUtility.RotateAroundPivot(fromTop ? 5f : -5f, center);
            float rim = Mathf.Max(4f, h * 0.008f);
            BattleCheer.Fill(new Rect(area.x - rim * 2, area.y - rim * 2, area.width + rim * 4, area.height + rim * 4), new Color(Ink.r, Ink.g, Ink.b, fade), rim * 3);
            BattleCheer.Fill(new Rect(area.x - rim, area.y - rim, area.width + rim * 2, area.height + rim * 2), new Color(color.r, color.g, color.b, fade), rim * 2);
            if (shot.texture != null)
                GUI.DrawTexture(area, shot.texture, ScaleMode.ScaleAndCrop, false, 0, new Color(1f, 1f, 1f, fade), 0, rim);
            GUI.matrix = before;
        }
    }
}

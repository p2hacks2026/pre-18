using System;
using UnityEngine;

// 担当：イハ。カメラ中継：激突の間、画面の上にテレビ中継のような小さな画面（ワイプ）を出して、いろんな角度から映す。
// 2 台目のカメラの絵（RenderTexture）を枠に入れて出す。映す角度は BattleDirector が決めて渡す（Shot）。
// カットイン（覚醒・がんばれコール・元気・中継）が出ている間は隠す。
public class BattleRelay : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】
    const int TextureWidth = 384, TextureHeight = 216;   // 絵の細かさ（16:9）
    const float FieldOfView = 40f;
    static readonly Color Ink = new Color(0.12f, 0.06f, 0.02f);
    static readonly Color Rim = new Color(1f, 0.85f, 0.4f);
    static readonly Color LiveRed = new Color(0.88f, 0.12f, 0.12f);
    // ===================================================================

    /// <summary>映す角度 1 つ：カメラの位置、見る所、下に出す文字</summary>
    public struct Shot
    {
        public Vector3 position, target;
        public string label;
        public Shot(Vector3 position, Vector3 target, string label) { this.position = position; this.target = target; this.label = label; }
    }

    static BattleRelay instance;
    Camera cam;
    RenderTexture texture;
    Func<int, Shot> shots;
    int count;
    float start, switchSec;
    int shown = -1;
    float cutAt;   // 角度が切りかわった時（一瞬白く光らせる）

    public static void Play(Func<int, Shot> shots, int count)
    {
        if (instance == null) instance = new GameObject(nameof(BattleRelay)).AddComponent<BattleRelay>();
        instance.Begin(shots, count);
    }

    public static void Stop()
    {
        if (instance != null) Destroy(instance.gameObject);
    }

    void Begin(Func<int, Shot> s, int n)
    {
        shots = s;
        count = Mathf.Max(1, n);
        start = Time.time;
        shown = -1;
        switchSec = BattleExtrasSettings.Current.relaySwitchSec;
        if (texture == null) texture = new RenderTexture(TextureWidth, TextureHeight, 24) { name = "Relay" };
        if (cam == null)
        {
            cam = new GameObject("RelayCamera").AddComponent<Camera>();
            cam.transform.SetParent(transform);
            cam.targetTexture = texture;
            cam.fieldOfView = FieldOfView;
            cam.nearClipPlane = 0.05f;
            cam.depth = -10;
            if (Camera.main != null)
            {
                cam.clearFlags = Camera.main.clearFlags;
                cam.backgroundColor = Camera.main.backgroundColor;
            }
        }
    }

    void OnDestroy()
    {
        if (texture != null) { texture.Release(); Destroy(texture); }
        if (instance == this) instance = null;
    }

    // ほかのカットインが出ている間は隠す（その間はカメラも止めて、軽くする）
    static bool Hidden => BattleCutIn.Showing || BattleSeal.Showing || BattleCheer.Showing || BattleGenki.Showing || BattleFanCutIn.Showing || BattleFanCutIn.LiveShowing;

    void LateUpdate()
    {
        if (shots == null || cam == null) return;
        cam.enabled = !Hidden;
        int index = (int)((Time.time - start) / switchSec) % count;
        if (index != shown) { shown = index; cutAt = Time.time; }
        var shot = shots(index);   // 動いている物を追うので、毎フレーム聞く
        cam.transform.position = shot.position;
        cam.transform.LookAt(shot.target);
    }

    void OnGUI()
    {
        if (shots == null || Hidden) return;
        GUI.depth = -70;   // バトルの文字より上、カットインより下
        GUI.matrix = Matrix4x4.identity;
        var safe = Screen.safeArea;
        float scale = safe.height / 400f;
        var s = BattleExtrasSettings.Current;
        float w = s.relayWidth * scale, h = w * TextureHeight / TextureWidth;
        float pop = BattleCheer.Pop((Time.time - start) / 0.3f);
        var center = new Vector2(safe.x + safe.width / 2f, Screen.height - safe.yMax + s.relayTop * scale + h / 2f);
        var area = new Rect(center.x - w / 2 * pop, center.y - h / 2 * pop, w * pop, h * pop);
        float rim = Mathf.Max(3f, 3f * scale);

        BattleCheer.Fill(new Rect(area.x - rim * 2, area.y - rim * 2, area.width + rim * 4, area.height + rim * 4), Ink, rim * 3);
        BattleCheer.Fill(new Rect(area.x - rim, area.y - rim, area.width + rim * 2, area.height + rim * 2), Rim, rim * 2);
        GUI.DrawTexture(area, texture, ScaleMode.ScaleAndCrop, false, 0, Color.white, 0, rim);
        float flash = 1f - Mathf.Clamp01((Time.time - cutAt) / 0.15f);   // 切りかわった時に一瞬白く
        if (flash > 0f) BattleCheer.Fill(area, new Color(1f, 1f, 1f, flash * 0.6f), rim);
        if (pop < 0.9f) return;

        // 左上：● LIVE（点滅）。赤い帯は、設定でオンの時だけ
        float tag = h * 0.17f;
        if (s.liveTag)
        {
            var live = new Rect(area.x + rim * 2, area.y + rim * 2, tag * 3.2f, tag);
            BattleCheer.Fill(live, LiveRed, tag * 0.25f);
            if (Mathf.Repeat(Time.time, 1f) < 0.6f) BattleCheer.Fill(new Rect(live.x + tag * 0.3f, live.center.y - tag * 0.18f, tag * 0.36f, tag * 0.36f), Color.white, tag * 0.18f);
            BattleCheer.Text(new Rect(live.x + tag * 0.6f, live.y, live.width - tag * 0.6f, live.height), s.relayLabel, tag * 0.62f, Color.white, 1f);
        }

        // 下：いま映している所
        var label = shots(shown < 0 ? 0 : shown).label;
        if (!string.IsNullOrEmpty(label))
        {
            var bar = new Rect(area.x, area.yMax - tag * 1.15f, area.width, tag * 1.15f);
            BattleCheer.Fill(bar, new Color(0f, 0f, 0f, 0.55f), 0);
            BattleCheer.Text(bar, label, tag * 0.6f, Color.white, 1f);
        }
    }
}

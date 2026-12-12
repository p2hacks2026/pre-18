using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// 担当：イハ。起動した時のオープニング。島の上に重ねて出す。
// 村人が歩き回る中をカメラが島のあちこちを映して、ロゴと TAP TO START。
// タップしたら、初回はキャラ作りへ、登録済みなら島へ（叫びがまだなら録画へ）。
// 出ている間は Showing が true で、プレイヤーの操作やメニューは止まる。
public class TitleScreen : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】
    const string SceneName = "Forest";
    const int VillagerCount = 10;
    const float WanderRadius = 7f;
    const float ShotSec = 6f;        // 1 か所を映す時間
    const float ShotTurn = 28f;      // その間にカメラが回る角度
    const float CutSec = 0.35f;      // 場所を変える時の暗転
    const float LogoDelay = 0.8f;
    const float LogoPopSec = 0.6f;
    const float LogoWidth = 0.62f;   // 画面の幅に対して
    const float LogoMaxHeight = 0.6f;
    const float LogoCenterY = 0.38f;
    const float CameraFov = 45f;
    // 映す場所（シーンの中の名前）。見つからない物は飛ばす
    static readonly string[] Spots =
    {
        "Fountain", "ClockTower", "OutdoorStage", "BigTree", "ClarkStatue", "Stall", "SeaTorii", "SeaShrineHall", "LanternStand",
    };
    // キャラ作りと同じ 12 色
    static readonly string[] Colors =
    {
        "#2E8FE6", "#F04A3F", "#8CD43A", "#FFDA2E", "#A050E0", "#FF6FAE",
        "#FF8C1F", "#2ED3DC", "#3A3A3A", "#E5CB98", "#E6A6E0", "#FFAE94",
    };
    static readonly Color Ink = new Color32(0x1A, 0x14, 0x10, 0xFF);
    // ===================================================================

    public static bool Showing { get; private set; }
    static bool launched;
    static bool openOnLoad;

    // 歩き回りは PlazaWalker に任せる
    class Villager { public Transform body; }

    struct Shot { public Vector3 center; public float size; }

    readonly List<Villager> villagers = new List<Villager>();
    readonly List<Shot> shots = new List<Shot>();
    PlayerController player;
    CameraFollow follow;
    Camera cam;
    float keepFov;
    Texture2D logo;
    AudioClip startClip;
    Font font;
    float since;
    float cover;      bool starting, finished;
    bool checkDone;
    string next = "";     // タップした後に行くシーン。空ならこのまま島
    string status = "";

    // Domain Reload がオフでも Play のたびに最初から
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Showing = false;
        launched = false;
    }

    // メニューの「タイトルへ」。島を読み直してオープニングをもう一度出す
    public static void Open()
    {
        if (Showing || SceneFade.Busy) return;
        openOnLoad = true;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        SceneFade.Load(SceneName);
    }

    static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= OnLoaded;
        if (!openOnLoad || scene.name != SceneName) return;
        openOnLoad = false;
        Showing = true;
        new GameObject(nameof(TitleScreen)).AddComponent<TitleScreen>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (launched) return;
        launched = true;
        if (SceneManager.GetActiveScene().name != SceneName) return;
        Showing = true;
        new GameObject(nameof(TitleScreen)).AddComponent<TitleScreen>();
    }

    void Awake()
    {
        Showing = true;
        player = FindFirstObjectByType<PlayerController>();
        follow = FindFirstObjectByType<CameraFollow>();
        if (player != null) player.enabled = false;
        if (follow != null) follow.enabled = false;
        cam = Camera.main;
        if (cam != null) { keepFov = cam.fieldOfView; cam.fieldOfView = CameraFov; }
        logo = Resources.Load<Texture2D>("TitleUI/logo");
        startClip = Resources.Load<AudioClip>("TitleUI/se_start");
        font = Resources.Load<Font>("Fonts/MochiyPopOne-Regular");
    }

    void Start()
    {
        FindShots();
        SpawnVillagers();
        StartCoroutine(Tour());
        StartCoroutine(Check());
    }

    void OnDestroy()
    {
        // 途中で消えても操作は元にもどす
        Showing = false;
        if (player != null) player.enabled = true;
        if (follow != null) follow.enabled = true;
        if (cam != null && keepFov > 0) cam.fieldOfView = keepFov;
        foreach (var v in villagers) if (v.body != null) Destroy(v.body.gameObject);
    }

    // タップした後の行き先を、裏で先に調べておく
    IEnumerator Check()
    {
        var id = UserSession.UserId;
        if (id == "") { next = "CharacterMake"; checkDone = true; yield break; }
        if (UserSession.ServerUrl == "") { checkDone = true; yield break; }

        using (var user = Get($"/users/{id}"))
        {
            yield return user.SendWebRequest();
            // サーバーが「いない」と言った時だけ登録し直す。つながらないだけなら島へ
            if (CharacterMakeScreen.UserMissing(user))
            {
                UserSession.ClearUserId();
                next = "CharacterMake";
                checkDone = true;
                yield break;
            }
        }
        using (var media = Get($"/media/{id}"))
        {
            yield return media.SendWebRequest();
            if (CharacterMakeScreen.MediaMissing(media)) next = "Recording";
        }
        checkDone = true;
    }

    static UnityWebRequest Get(string path)
    {
        var request = UnityWebRequest.Get(UserSession.ServerUrl + path);
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 10;
        return request;
    }

    // シーンが変わっても最後まで鳴るように、消えないオブジェクトで鳴らす
    void PlayStart()
    {
        if (startClip == null) return;
        var go = new GameObject("TitleStartSound");
        DontDestroyOnLoad(go);
        var source = go.AddComponent<AudioSource>();
        source.PlayOneShot(startClip, Bgm.BgmPlayer.SeVolume);
        Destroy(go, startClip.length + 0.2f);
    }

    void Update()
    {
        since += Time.deltaTime;

        var pointer = Pointer.current;
        if (!starting && since > LogoDelay + LogoPopSec * 0.5f && pointer != null && pointer.press.wasPressedThisFrame)
            StartCoroutine(Begin());
    }

    IEnumerator Begin()
    {
        starting = true;
        PlayStart();
        float waited = 0;
        while (!checkDone && waited < 12f) { status = "LOADING..."; waited += Time.deltaTime; yield return null; }
        status = "";
        if (next != "") { SceneFade.Load(next); yield break; }

        // 島へ。暗いうちにカメラと操作を元にもどす
        yield return SceneFade.Conceal();
        finished = true;
        Showing = false;
        foreach (var v in villagers) if (v.body != null) Destroy(v.body.gameObject);
        villagers.Clear();
        if (cam != null) cam.fieldOfView = keepFov;
        if (player != null) player.enabled = true;
        if (follow != null) follow.enabled = true;
        yield return SceneFade.Reveal();
        Destroy(gameObject);
    }

    // ---- カメラ：島のあちこちを回りながら映す ----

    void FindShots()
    {
        var center = player != null ? player.transform.position : Vector3.zero;
        shots.Add(new Shot { center = center, size = 16f });   // 最初は広場全体

        var all = new List<Transform>();
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            all.AddRange(root.GetComponentsInChildren<Transform>());
        foreach (var name in Spots)
        {
            var t = all.Find(x => x.gameObject.activeInHierarchy && (x.name == name || x.name.StartsWith(name + " ")));
            if (t == null) continue;
            var renderers = t.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) continue;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            shots.Add(new Shot { center = bounds.center, size = Mathf.Max(bounds.size.x, bounds.size.z, bounds.size.y * 0.6f) });
        }
    }

    IEnumerator Tour()
    {
        if (cam == null || shots.Count == 0) yield break;
        for (int i = 0; ; i++)
        {
            var shot = shots[i % shots.Count];
            float dist = Mathf.Clamp(shot.size * 1.3f, 6f, 26f);
            float height = Mathf.Clamp(shot.size * 0.45f, 2.5f, 10f);
            var look = shot.center + Vector3.up * Mathf.Min(shot.size * 0.1f, 1.5f);
            float sign = Random.value < 0.5f ? -1f : 1f;
            // 回っている間ずっと物にさえぎられない向きを探す。だめならその分近づく
            float best = -1, start = 0;
            for (int k = 0; k < 12; k++)
            {
                float a = k * 30f + Random.Range(0f, 30f);
                float clear = float.MaxValue;
                for (int s = 0; s <= 4; s++) clear = Mathf.Min(clear, Clear(look, Place(look, a + sign * ShotTurn * s / 4f, dist, height)));
                if (clear > best) { best = clear; start = a; }
                if (clear >= 0.999f) break;
            }
            float useDist = dist * Mathf.Clamp(best, 0.35f, 1f);
            float useHeight = height * Mathf.Clamp(best, 0.5f, 1f);

            for (float t = 0; t < ShotSec; t += Time.deltaTime)
            {
                if (finished) yield break;
                float k = t / ShotSec;
                var pos = Place(look, start + sign * ShotTurn * k, useDist, useHeight);
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
                float fadeIn = i == 0 ? 0f : Mathf.Clamp01(1f - t / CutSec);
                float fadeOut = Mathf.Clamp01(1f - (ShotSec - t) / CutSec);
                cover = Mathf.Max(fadeIn, fadeOut);
                yield return null;
            }
        }
    }

    // look のまわりのカメラ位置。地面にはもぐらせない
    static Vector3 Place(Vector3 look, float deg, float dist, float height)
    {
        var pos = look + Quaternion.Euler(0f, deg, 0f) * Vector3.back * dist + Vector3.up * height;
        if (Physics.Raycast(pos + Vector3.up * 30f, Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore) && pos.y < hit.point.y + 1.5f)
            pos.y = hit.point.y + 1.5f;
        return pos;
    }

    // look から pos までの見通しのよさ（1 = 何もない）
    static float Clear(Vector3 look, Vector3 pos)
    {
        var dir = pos - look;
        if (Physics.SphereCast(look, 0.3f, dir.normalized, out var hit, dir.magnitude, ~0, QueryTriggerInteraction.Ignore))
            return hit.distance / dir.magnitude;
        return 1f;
    }

    // ---- 村人 ----

    void SpawnVillagers()
    {
        var model = Resources.Load<GameObject>("PlazaCharacter");
        if (model == null) return;
        // 半分は広場、残りは映す場所のまわり
        var centers = new List<Vector3>();
        foreach (var s in shots) centers.Add(s.center);
        for (int i = 0; i < VillagerCount; i++)
        {
            var around = i < VillagerCount / 2 || centers.Count < 2 ? centers[0] : centers[1 + i % (centers.Count - 1)];
            if (!Spawn(around, 12f, out var spot)) continue;
            var body = Instantiate(model, spot, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            var look = body.AddComponent<ShoutCharacter>();   // 色と顔を付けるためだけ
            if (ColorUtility.TryParseHtmlString(Colors[Random.Range(0, Colors.Length)], out var c)) look.Tint(c);
            look.SetFace(new Face { eye = Random.Range(0, Face.Eyes), brow = Random.Range(0, Face.Brows), mouth = Random.Range(0, Face.Mouths) });
            look.enabled = false;
            PlazaWalker.Attach(body, spot, WanderRadius);
            villagers.Add(new Villager { body = body.transform });
        }
    }

    // around のまわりで立てる地面を探す
    static bool Spawn(Vector3 around, float radius, out Vector3 point)
    {
        for (int k = 0; k < 20; k++)
        {
            var p = Random.insideUnitCircle * radius;
            if (PlazaWalker.Stand(around + new Vector3(p.x, 0f, p.y), around.y, 30f, out point)) return true;
        }
        point = around;
        return false;
    }

    // ---- 画面 ----

    void OnGUI()
    {
        if (finished) return;
        GUI.depth = -100;   // SceneFade の下、ほかの UI の上
        var safe = Screen.safeArea;
        float sw = Screen.width, sh = Screen.height;
        var screen = new Rect(0, 0, sw, sh);

        if (cover > 0.001f)
        {
            GUI.color = new Color(0, 0, 0, cover);
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // ロゴがぽんと出る
        float t = Mathf.Clamp01((since - LogoDelay) / LogoPopSec);
        if (logo != null && t > 0)
        {
            float pop = 1f + 0.12f * Mathf.Sin(t * Mathf.PI) * (1 - t);   // 少しはね返る
            float scale = Mathf.Lerp(0.6f, 1f, 1 - (1 - t) * (1 - t)) * pop;
            float w = Mathf.Min(safe.width * LogoWidth, safe.height * LogoMaxHeight * logo.width / logo.height) * scale;
            float h = w * logo.height / logo.width;
            float cx = safe.x + safe.width / 2f;
            float cy = (sh - safe.yMax) + safe.height * LogoCenterY;
            GUI.color = new Color(1, 1, 1, t);
            GUI.DrawTexture(new Rect(cx - w / 2, cy - h / 2, w, h), logo, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;
        }

        if (since > LogoDelay + LogoPopSec)
        {
            int size = Mathf.RoundToInt(safe.height * 0.065f);
            var text = status != "" ? status : "TAP TO START";
            var style = new GUIStyle { font = font, fontSize = size, alignment = TextAnchor.MiddleCenter };
            float blink = status != "" ? 1f : 0.55f + 0.45f * Mathf.Cos((since - LogoDelay - LogoPopSec) * 3.2f);
            var r = new Rect(safe.x + safe.width * 0.2f, (sh - safe.yMax) + safe.height * 0.8f, safe.width * 0.6f, size * 1.6f);
            float o = Mathf.Max(2f, size * 0.07f);
            style.normal.textColor = style.hover.textColor = style.active.textColor = new Color(Ink.r, Ink.g, Ink.b, blink);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4;
                GUI.Label(new Rect(r.x + Mathf.Cos(a) * o, r.y + Mathf.Sin(a) * o, r.width, r.height), text, style);
            }
            style.normal.textColor = style.hover.textColor = style.active.textColor = new Color(0.91f, 0.85f, 0.24f, blink);   // ロゴの黄色
            GUI.Label(r, text, style);
        }

        GUI.Button(screen, GUIContent.none, GUIStyle.none);   // 下のボタンを押させない
    }
}

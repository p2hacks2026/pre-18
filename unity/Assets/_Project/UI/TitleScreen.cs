using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// 担当：イハ。アプリを起動した時のオープニング（タイトル）。
// 広場（Forest）の上に重ねて出す：島の村人が歩き回る中、カメラが島のいろいろな場所を順に映し、ロゴが出る。
// 「TAP TO START」でタップすると：
//   ・初回（まだ登録していない）… 暗転してキャラメイク（名前などの登録）へ
//   ・登録済み … 暗転して、そのまま広場の操作にもどる（叫びをまだ録っていなければ録画画面へ）
// 暗転は SceneFade（ほかの画面の切りかえと同じ）。
// アプリを起動して最初に開いた画面が Forest の時だけ出る（シーンには置かない。2 回目以降は出ない）。
// 出ている間は、キャラの操作・カメラの操作・広場のメニューと一覧を止める（TitleScreen.Showing を見る）。
public class TitleScreen : MonoBehaviour
{
    // ===================================================================
    // 【変更ポイント】
    // ===================================================================
    const string SceneName = "Forest";
    const int VillagerCount = 10;         // 歩き回る村人の数
    const float WalkSpeed = 1.6f;         // 村人の歩く速さ（m/秒。歩く動きは 2 で 1 歩ぶん）
    const float WanderRadius = 7f;        // 村人が歩き回る広さ（出てきた場所からの半径 m）
    const float ShotSec = 6f;             // 1 か所を映す長さ（秒）
    const float ShotTurn = 28f;           // 1 か所を映す間に、カメラがまわりを回る角度（度）
    const float CutSec = 0.35f;           // 場所を変える時に、暗くなる・明るくなる長さ（秒）
    const float LogoDelay = 0.8f;         // ロゴが出るまで（秒）
    const float LogoPopSec = 0.6f;        // ロゴが出てくる動きの長さ（秒）
    const float LogoWidth = 0.62f;        // ロゴの幅（画面の幅に対して）
    const float LogoMaxHeight = 0.6f;     // ロゴの高さの上限（画面の高さに対して）
    const float LogoCenterY = 0.38f;      // ロゴのまん中の高さ（画面の上から）
    const float CameraFov = 45f;          // オープニング中のカメラの画角
    // 島の中で映す場所（シーンの中の名前）。上から順に映す。無い名前は飛ばす
    static readonly string[] Spots =
    {
        "Fountain", "ClockTower", "OutdoorStage", "BigTree", "ClarkStatue", "Stall", "SeaTorii", "SeaShrineHall", "LanternStand",
    };
    // 村人の色（キャラメイクと同じ 12 色）
    static readonly string[] Colors =
    {
        "#2E8FE6", "#F04A3F", "#8CD43A", "#FFDA2E", "#A050E0", "#FF6FAE",
        "#FF8C1F", "#2ED3DC", "#3A3A3A", "#E5CB98", "#E6A6E0", "#FFAE94",
    };
    static readonly Color Ink = new Color32(0x1A, 0x14, 0x10, 0xFF);
    // ===================================================================

    // オープニングを出している間 true。広場のメニュー・一覧はこれを見て、出ている間は何もしない
    public static bool Showing { get; private set; }
    static bool launched;   // アプリを起動して最初の画面を見たか

    class Villager
    {
        public Transform body;
        public Animator animator;
        public Vector3 home, target;
        public float wait;
    }

    struct Shot { public Vector3 center; public float size; }

    readonly List<Villager> villagers = new List<Villager>();
    readonly List<Shot> shots = new List<Shot>();
    PlayerController player;
    CameraFollow follow;
    Camera cam;
    float keepFov;
    Texture2D logo;
    AudioClip startClip;    // スタートの音（タップの音の代わりに鳴らす）
    Font font;
    float since;            // オープニングを出してからの秒
    float cover;            // 場所を変える時の暗さ 0〜1
    bool starting, finished;
    bool checkDone;
    string next = "";       // タップした後に行く画面（"" = このまま広場）
    string status = "";

    // エディタで Domain Reload がオフでも、Play のたびに最初から
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Showing = false;
        launched = false;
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
        // 別の画面へ移る時など、途中で消えても操作を元にもどす
        Showing = false;
        if (player != null) player.enabled = true;
        if (follow != null) follow.enabled = true;
        if (cam != null && keepFov > 0) cam.fieldOfView = keepFov;
        foreach (var v in villagers) if (v.body != null) Destroy(v.body.gameObject);
    }

    // ===================================================================
    //  タップした後の行き先（裏で先に調べておく）
    // ===================================================================

    IEnumerator Check()
    {
        var id = UserSession.UserId;
        if (id == "") { next = "CharacterMake"; checkDone = true; yield break; }   // 初回：登録へ
        if (UserSession.ServerUrl == "") { checkDone = true; yield break; }

        using (var user = Get($"/users/{id}"))
        {
            yield return user.SendWebRequest();
            // サーバーが「いない」と言った時だけ登録し直す（つながらないだけの時は、そのまま広場へ）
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
            if (CharacterMakeScreen.MediaMissing(media)) next = "Recording";   // 叫びがまだ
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

    // スタートの音：次の画面へ移っても最後まで鳴るよう、消えない入れものに入れて鳴らす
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
        foreach (var v in villagers) Walk(v);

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
        if (next != "") { SceneFade.Load(next); yield break; }   // 登録・録画の画面へ（ここは画面ごと消える）

        // 広場の操作へ：暗転している間に、カメラとキャラの操作を元にもどす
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

    // ===================================================================
    //  カメラ：島のいろいろな場所を、ゆっくり回りながら映す
    // ===================================================================

    void FindShots()
    {
        var center = player != null ? player.transform.position : Vector3.zero;
        shots.Add(new Shot { center = center, size = 16f });   // 最初は広場の全体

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
            // 回る間ずっと、間に物が入らない向きを選ぶ（入る時は、その分だけ近づける）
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
                // 場所の変わり目だけ、少し暗くする（最初の場所は暗くせずに見せる）
                float fadeIn = i == 0 ? 0f : Mathf.Clamp01(1f - t / CutSec);
                float fadeOut = Mathf.Clamp01(1f - (ShotSec - t) / CutSec);
                cover = Mathf.Max(fadeIn, fadeOut);
                yield return null;
            }
        }
    }

    // look を中心に、角度 deg・距離 dist・高さ height の所（地面より下にはしない）
    static Vector3 Place(Vector3 look, float deg, float dist, float height)
    {
        var pos = look + Quaternion.Euler(0f, deg, 0f) * Vector3.back * dist + Vector3.up * height;
        if (Physics.Raycast(pos + Vector3.up * 30f, Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore) && pos.y < hit.point.y + 1.5f)
            pos.y = hit.point.y + 1.5f;
        return pos;
    }

    // look から pos までのうち、物にぶつからずに見通せる割合（1 = 全部見える）
    static float Clear(Vector3 look, Vector3 pos)
    {
        var dir = pos - look;
        if (Physics.SphereCast(look, 0.3f, dir.normalized, out var hit, dir.magnitude, ~0, QueryTriggerInteraction.Ignore))
            return hit.distance / dir.magnitude;
        return 1f;
    }

    // ===================================================================
    //  村人：いろいろな色と顔で、島の中を歩き回る（オープニングの間だけ）
    // ===================================================================

    void SpawnVillagers()
    {
        var model = Resources.Load<GameObject>("PlazaCharacter");
        var controller = Resources.Load<RuntimeAnimatorController>("PlayerAnimator");
        if (model == null) return;
        // 半分は広場、残りは映す場所のまわりに出す
        var centers = new List<Vector3>();
        foreach (var s in shots) centers.Add(s.center);
        for (int i = 0; i < VillagerCount; i++)
        {
            var around = i < VillagerCount / 2 || centers.Count < 2 ? centers[0] : centers[1 + i % (centers.Count - 1)];
            if (!Ground(around, around.y, 12f, out var spot, true)) continue;
            var body = Instantiate(model, spot, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            var animator = body.GetComponent<Animator>();
            if (animator != null && controller != null)
            {
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.SetBool("Grounded", true);
                animator.SetFloat("MotionSpeed", 1f);
            }
            var look = body.AddComponent<ShoutCharacter>();   // 色と顔を付けるためだけに使う
            if (ColorUtility.TryParseHtmlString(Colors[Random.Range(0, Colors.Length)], out var c)) look.Tint(c);
            look.SetFace(new Face { eye = Random.Range(0, Face.Eyes), brow = Random.Range(0, Face.Brows), mouth = Random.Range(0, Face.Mouths) });
            look.enabled = false;
            var v = new Villager { body = body.transform, animator = animator, home = spot, target = spot, wait = Random.Range(0f, 2f) };
            villagers.Add(v);
        }
    }

    // around のまわり radius の中で、人が立てる地面を探す（高さが level から大きく変わる所・物がある所はだめ）
    bool Ground(Vector3 around, float level, float radius, out Vector3 point, bool anyHeight)
    {
        for (int k = 0; k < 20; k++)
        {
            var p = Random.insideUnitCircle * radius;
            if (Stand(around + new Vector3(p.x, 0f, p.y), level, anyHeight ? 30f : 1.2f, out point)) return true;
        }
        point = around;
        return false;
    }

    bool Stand(Vector3 at, float level, float maxStep, out Vector3 point)
    {
        point = at;
        float nearest = float.MaxValue; var normal = Vector3.zero; bool found = false;
        foreach (var hit in Physics.RaycastAll(new Ray(new Vector3(at.x, level + 6f, at.z), Vector3.down), 40f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= nearest || IsVillager(hit.transform) || (player != null && hit.transform.IsChildOf(player.transform))) continue;
            nearest = hit.distance; point = hit.point; normal = hit.normal; found = true;
        }
        return found && normal.y > 0.7f && Mathf.Abs(point.y - level) <= maxStep
            && !Physics.CheckCapsule(point + Vector3.up * 0.6f, point + Vector3.up * 1.6f, 0.35f, ~0, QueryTriggerInteraction.Ignore);
    }

    bool IsVillager(Transform t)
    {
        foreach (var v in villagers) if (v.body != null && t.IsChildOf(v.body)) return true;
        return false;
    }

    void Walk(Villager v)
    {
        if (v.body == null) return;
        if (v.wait > 0)
        {
            v.wait -= Time.deltaTime;
            if (v.animator != null) v.animator.SetFloat("Speed", 0f, 0.15f, Time.deltaTime);
            return;
        }
        var pos = v.body.position;
        var to = v.target - pos; to.y = 0;
        if (to.magnitude < 0.3f)
        {
            v.wait = Random.Range(0.8f, 3.5f);                        // ときどき立ち止まる
            Ground(v.home, v.home.y, WanderRadius, out v.target, false);
            return;
        }
        var dir = to.normalized;
        var step = pos + dir * WalkSpeed * Time.deltaTime;
        // 0.4m 先が歩けない（段差・物・水）なら、行き先を変える
        if (!Stand(pos + dir * 0.4f, pos.y, 0.5f, out _) || !Stand(step, pos.y, 0.5f, out var ground))
        {
            v.wait = 0.4f;
            Ground(v.home, v.home.y, WanderRadius, out v.target, false);
            return;
        }
        v.body.SetPositionAndRotation(ground,
            Quaternion.RotateTowards(v.body.rotation, Quaternion.LookRotation(dir), 360f * Time.deltaTime));
        if (v.animator != null) v.animator.SetFloat("Speed", WalkSpeed, 0.15f, Time.deltaTime);
    }

    // ===================================================================
    //  画面：ロゴ・TAP TO START
    // ===================================================================

    void OnGUI()
    {
        if (finished) return;
        GUI.depth = -100;                                  // 暗転（SceneFade）より下、ほかの画面より上
        var safe = Screen.safeArea;
        float sw = Screen.width, sh = Screen.height;
        var screen = new Rect(0, 0, sw, sh);

        // 場所を変える時の暗さ
        if (cover > 0.001f)
        {
            GUI.color = new Color(0, 0, 0, cover);
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // ロゴ：上のまん中に、ぽんと大きくなって出る。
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

        // TAP TO START：下のまん中で、ゆっくり点滅
        if (since > LogoDelay + LogoPopSec)
        {
            int size = Mathf.RoundToInt(safe.height * 0.065f);
            var text = status != "" ? status : "TAP TO START";
            var style = new GUIStyle { font = font, fontSize = size, alignment = TextAnchor.MiddleCenter };
            float blink = status != "" ? 1f : 0.55f + 0.45f * Mathf.Cos((since - LogoDelay - LogoPopSec) * 3.2f);
            // ロゴの下のまん中（後ろにわくは付けない。字の黒いふちだけで見せる）
            var r = new Rect(safe.x + safe.width * 0.2f, (sh - safe.yMax) + safe.height * 0.8f, safe.width * 0.6f, size * 1.6f);
            float o = Mathf.Max(2f, size * 0.07f);
            style.normal.textColor = new Color(Ink.r, Ink.g, Ink.b, blink);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4;
                GUI.Label(new Rect(r.x + Mathf.Cos(a) * o, r.y + Mathf.Sin(a) * o, r.width, r.height), text, style);
            }
            style.normal.textColor = new Color(0.91f, 0.85f, 0.24f, blink);   // ロゴと同じ、落ち着いた黄色
            GUI.Label(r, text, style);
        }

        GUI.Button(screen, GUIContent.none, GUIStyle.none);   // 下の画面のボタンを押せないようにする
    }
}

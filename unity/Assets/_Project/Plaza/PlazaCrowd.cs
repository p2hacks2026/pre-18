using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// 担当：らいと。広場：すれちがった人は画面の下の一覧に入り、ドラッグして好きな場所に置く。
// 置いた人のうち、画面に映っている人を順番に叫ばせる。置いた場所はこの端末に保存する。
// 広場のシーンを開くと自動で作られる（シーンには置かない）。
[DefaultExecutionOrder(-100)] // 移動操作より先に触った場所を調べる
public class PlazaCrowd : MonoBehaviour
{
    const string SceneName = "Forest";
    const int MaxPeople = 16;      // 広場に置ける人数。増やすと重くなる
    const float RefreshSec = 15f;  // 新しい人がいないか見に行く間隔
    const float ShoutGapSec = 3f;  // 叫び終わってから次の人までの間
    const float MaxDistance = 25f; // これより遠い人は叫ばせない

    [Serializable] class Passing_ { public string user_id, name; }
    [Serializable] class Passings { public Passing_[] passings; }
    [Serializable] class UserInfo { public string color; public Face avatar; }
    [Serializable] class MediaUrls { public string audio_url, motion_url; } // 自分の叫び（まっちゃん）
    [Serializable] class Spot { public string id; public Vector3 position; public float yaw; public bool locked; } // locked：タップで固定した（イハ）
    const float WanderRadius = 4f; // 置いた場所のまわりを歩き回る広さ（m。イハ：PlazaWalker）
    [Serializable] class Layout { public List<Spot> items = new List<Spot>(); }

    class Person
    {
        public string id, name;
        public Color color = Color.gray;
        public Face face;
        public ShoutCharacter body; // 広場に置いていなければ null
        public PlazaWalker walker;  // 歩き回る・会話する・固定（イハ）
        public bool looping;        // 叫びを繰り返している最中（人ごとに独立）
        public Texture2D portrait;  // 一覧に出す顔の絵（まっちゃん：Portrait）。撮れなければ null で、色の丸を出す
    }

    // 画面の下の一覧（高さを 400 とした座標）
    const float TrayHeight = 70f, ItemWidth = 96f, ArrowWidth = 40f;

    readonly List<Person> people = new List<Person>();
    Layout layout = new Layout();
    string me, notice = "";
    Vector3 center;          // 自分のキャラの出発点。地面の高さの基準
    PlayerController player; // 担当：イハ。ドラッグ中は止める
    int page;

    Person dragged;
    Vector2 pressedAt;
    bool movedFar, canPlace, holdingTray;
    ShoutCharacter myLook;          // 自分のキャラ（まっちゃん：タップで、録った動きと声で叫ぶ）
    bool pressingMe, myShouting, myLoaded, myLoading;
    Vector3 shoutFrom;              // 叫び始めた場所。ここから歩いたら、叫ぶのをやめる
    AudioSource myVoice;            // 自分の声は自分で鳴らす（ShoutPlayer の声は広場の全員で共有で、自分の分だけ止められないため）
    AudioClip myClip;
    MotionData myMotion;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Watch()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == SceneName) new GameObject(nameof(PlazaCrowd)).AddComponent<PlazaCrowd>();
    }

    IEnumerator Start()
    {
        me = UserSession.UserId;
        if (me == "" || UserSession.ServerUrl == "") yield break;
        Debug.Log($"[Plaza] 自分の user_id：{me}");
        player = FindFirstObjectByType<PlayerController>();
        if (player != null) center = player.transform.position;
        layout = JsonUtility.FromJson<Layout>(PlayerPrefs.GetString("Plaza." + me, "{}"));
        StartCoroutine(Shout());
        StartCoroutine(ShowMyLook());
        while (true)
        {
            yield return Refresh();
            yield return new WaitForSeconds(RefreshSec);
        }
    }

    // 画面を移る時は、叫び声を止める
    void OnDestroy()
    {
        if (player != null) player.enabled = true;
        ShoutPlayer.Stop();
    }

    IEnumerator Refresh()
    {
        string json = null;
        yield return Get($"/passings/{me}", text => json = text);
        if (json == null) yield break;
        foreach (var p in JsonUtility.FromJson<Passings>(json).passings)
        {
            if (people.Exists(x => x.id == p.user_id)) continue;
            var person = new Person { id = p.user_id, name = p.name };
            yield return Get($"/users/{p.user_id}", text =>
            {
                var info = JsonUtility.FromJson<UserInfo>(text);
                person.face = info.avatar;
                if (ColorUtility.TryParseHtmlString(info.color, out var c)) person.color = c;
            });
            person.portrait = Portrait.Take(person.color, person.face, Color.Lerp(person.color, Color.white, 0.55f));
            people.Add(person);
            // 前に置いた場所があれば、そこに立たせる（地図が変わって置けなくなっていたら一覧のまま）
            var saved = layout.items.Find(x => x.id == person.id);
            if (saved != null && Ground(new Ray(saved.position + Vector3.up * 0.5f, Vector3.down), out var ground))
            {
                Place(person, ground, saved.yaw);
                if (person.walker != null) person.walker.Locked = saved.locked;
            }
        }
    }

    // 自分のキャラを、登録した色と顔の姿にする（モデルは他の人と同じ PlazaCharacter。元のモデルは隠す）
    IEnumerator ShowMyLook()
    {
        if (player == null) yield break;
        UserInfo info = null;
        yield return Get($"/users/{me}", text => info = JsonUtility.FromJson<UserInfo>(text));
        var model = Resources.Load<GameObject>("PlazaCharacter");
        if (info == null || model == null || player == null) yield break;

        var old = player.GetComponentInChildren<Animator>();
        var body = Instantiate(model, player.transform);
        body.transform.localPosition = Vector3.zero;
        body.transform.localRotation = Quaternion.identity;
        var scale = player.transform.lossyScale; // 元のモデルの拡大率を打ち消して、他の人と同じ大きさにする
        body.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);

        // 元のキャラの動きは Humanoid ではなく使えないので、Humanoid 用の歩く・走る（Starter Assets と同じ）を使う
        var animator = body.GetComponent<Animator>();
        animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("PlayerAnimator");
        animator.applyRootMotion = false;
        animator.SetBool("Grounded", true);
        animator.SetFloat("MotionSpeed", 1f);
        player.UseAnimator(animator);
        foreach (var r in player.GetComponentsInChildren<Renderer>())
            if (!r.transform.IsChildOf(body.transform)) r.enabled = false;
        old.enabled = false;

        var look = body.AddComponent<ShoutCharacter>(); // 色と顔を付けるために使う。ふだんは止めておき、タップで叫ぶ間だけ動かす（ShoutMe）
        if (ColorUtility.TryParseHtmlString(info.color, out var c)) look.Tint(c);
        look.SetFace(info.avatar);
        look.userId = me;
        look.enabled = false;
        myLook = look;
    }

    // byHand：ドラッグで動かしている最中（その間は歩き回らせない）
    void Place(Person person, Vector3 position, float yaw, bool byHand = false)
    {
        if (person.body == null)
        {
            var model = Resources.Load<GameObject>("PlazaCharacter");
            if (model == null) { Debug.LogWarning("[Plaza] Plaza/Resources/PlazaCharacter がありません"); return; }
            person.body = Instantiate(model, position, Quaternion.Euler(0f, yaw, 0f), transform).AddComponent<ShoutCharacter>();
            person.body.userId = person.id;
            person.body.Tint(person.color);
            person.body.SetFace(person.face);
            person.walker = PlazaWalker.Attach(person.body.gameObject, position, WanderRadius);
        }
        person.body.gameObject.SetActive(true);
        person.body.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        if (person.walker != null) person.walker.enabled = !byHand;
    }

    // タップした人を、その場に固定する／また歩き回らせる（イハ）。固定したかどうかは置いた場所と一緒に保存する
    void ToggleLock(Person person)
    {
        var walker = person.walker;
        if (walker == null) return;
        walker.Locked = !walker.Locked;
        var t = person.body.transform;
        walker.SetHome(t.position);
        layout.items.RemoveAll(x => x.id == person.id);
        layout.items.Add(new Spot { id = person.id, position = t.position, yaw = t.eulerAngles.y, locked = walker.Locked });
        PlayerPrefs.SetString("Plaza." + me, JsonUtility.ToJson(layout));
        PlayerPrefs.Save();
        notice = walker.Locked ? $"{person.name} をその場に止めました（もう一度タップで歩きだします）" : $"{person.name} が歩きまわります";
    }

    // 線の先にある、キャラを置ける地面を探す（壁・川の底・屋根の上・噴水やベンチの所は置けない）
    bool Ground(Ray ray, out Vector3 point)
    {
        point = default;
        var nearest = float.MaxValue;
        var normal = Vector3.zero;
        foreach (var hit in Physics.RaycastAll(ray, 100f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= nearest || (player != null && hit.transform.IsChildOf(player.transform))) continue;
            nearest = hit.distance;
            point = hit.point;
            normal = hit.normal;
        }
        return normal.y > 0.7f && Mathf.Abs(point.y - center.y) <= 1f
            && !Physics.CheckCapsule(point + Vector3.up * 0.7f, point + Vector3.up * 1.7f, 0.4f, ~0, QueryTriggerInteraction.Ignore);
    }

    void Update()
    {
        if (TitleScreen.Showing) return;   // オープニング（イハ）の間は触らせない
        var pointer = Pointer.current;
        if (pointer == null) return;
        var at = pointer.position.ReadValue();
        if (pointer.press.wasPressedThisFrame) Press(at);
        if (pressingMe && !pointer.press.isPressed) ReleaseMe(at);
        // 叫んでいる途中でも歩き出したら、声も動きもやめて歩く方に戻す。両方終わったら止める
        if (myShouting && myLook != null && player != null)
        {
            var moved = player.transform.position - shoutFrom;
            moved.y = 0f;
            if (moved.magnitude > 0.05f || (!myLook.Playing && (myVoice == null || !myVoice.isPlaying))) StopMe();
        }
        if (dragged != null && pointer.press.isPressed) Drag(at);
        if (!pointer.press.isPressed && (dragged != null || holdingTray)) Release(at);
    }

    public void Press(Vector2 at)
    {
        if (player != null && player.StickActive) return;
        // holdingTray：ボタンや一覧の上（移動操作をさせない）
        holdingTray = people.Count > 0 && OverTray(at);
        dragged = holdingTray ? TrayPerson(at) : PlacedAt(at);
        if (!holdingTray && dragged == null)
        {
            // 自分のキャラを押した時は、離すまで移動させない（離した時に叫ぶ：ReleaseMe）
            if (MeAt(at)) { pressingMe = true; pressedAt = at; if (player != null) player.enabled = false; }
            return; // 何もない所は、今までどおり移動
        }
        pressedAt = at;
        movedFar = canPlace = false;
        notice = "";
        if (player != null) player.enabled = false;
    }

    public void Drag(Vector2 at)
    {
        movedFar |= Vector2.Distance(at, pressedAt) > Screen.height * 0.02f;
        if (!movedFar) return;
        var camera = Camera.main;
        canPlace = false;
        if (!OverTray(at) && camera != null && Ground(camera.ScreenPointToRay(at), out var point))
        {
            canPlace = true;
            var toCamera = camera.transform.position - point;
            Place(dragged, point, Mathf.Atan2(toCamera.x, toCamera.z) * Mathf.Rad2Deg, true); // こちらを向く
        }
        else if (dragged.body != null) dragged.body.gameObject.SetActive(false);
    }

    public void Release(Vector2 at)
    {
        if (player != null) player.enabled = true;
        bool fromTray = holdingTray;
        holdingTray = false;
        var person = dragged;
        dragged = null;
        if (person == null) return;
        if (!movedFar)
        {
            // 広場にいる人をタップしただけなら、固定する／また歩かせる（イハ）
            if (!fromTray && person.body != null) ToggleLock(person);
            return;
        }

        layout.items.RemoveAll(x => x.id == person.id);
        if (canPlace && Placed() <= MaxPeople)
        {
            var t = person.body.transform;
            bool locked = person.walker != null && person.walker.Locked;
            layout.items.Add(new Spot { id = person.id, position = t.position, yaw = t.eulerAngles.y, locked = locked });
            if (person.walker != null) { person.walker.enabled = true; person.walker.SetHome(t.position); } // 置いた所のまわりを歩く
        }
        else
        {
            if (canPlace) notice = $"広場に置けるのは {MaxPeople} 人までです";
            if (person.body != null) Destroy(person.body.gameObject);
            person.body = null;
        }
        PlayerPrefs.SetString("Plaza." + me, JsonUtility.ToJson(layout));
        PlayerPrefs.Save();
    }

    int Placed() => people.FindAll(x => x.body != null).Count;

    // 触った所にいる、置いたキャラ（手前の人を優先）
    // 自分のキャラをタップしたら、録った動きと声で叫ぶ（まっちゃん）。歩き出したらやめる
    bool MeAt(Vector2 at)
    {
        var camera = Camera.main;
        if (camera == null || myLook == null || player == null) return false;
        var bounds = new Bounds(player.transform.position + Vector3.up, new Vector3(0.8f, 2f, 0.8f)); // 置いた人と同じ大きさの箱
        return bounds.IntersectRay(camera.ScreenPointToRay(at));
    }

    void ReleaseMe(Vector2 at)
    {
        pressingMe = false;
        if (player != null) player.enabled = true; // 叫んでいる間も、すぐ歩ける
        if (Vector2.Distance(at, pressedAt) > Screen.height * 0.02f) return; // 指を動かした時は叫ばない
        StartCoroutine(ShoutMe());
    }

    // 叫んでいる途中でタップしても、最初からやり直す
    IEnumerator ShoutMe()
    {
        if (!myLoaded)
        {
            if (myLoading) yield break;
            myLoading = true;
            yield return LoadMine();
            myLoading = false;
            myLoaded = true;
        }
        if (myLook == null || player == null || (myClip == null && myMotion == null)) yield break;
        StopMe();
        if (myVoice == null) myVoice = myLook.gameObject.AddComponent<AudioSource>();
        if (myClip != null) { myVoice.clip = myClip; myVoice.Play(); }
        myLook.enabled = true;
        if (myMotion != null) myLook.PlayMotion(myMotion);
        shoutFrom = player.transform.position;
        myShouting = true;
    }

    void StopMe()
    {
        myShouting = false;
        if (myVoice != null) myVoice.Stop();
        if (myLook == null) return;
        myLook.PlayMotion(null);
        myLook.enabled = false; // 歩く動き（Animator）に戻す
    }

    // 自分の声と動きを、最初に1回だけ読む（撮り直すと広場を開き直すので、その時に読み直される）
    IEnumerator LoadMine()
    {
        MediaUrls media = null;
        yield return Get($"/media/{me}", text => media = JsonUtility.FromJson<MediaUrls>(text));
        if (media == null) yield break;
        if (!string.IsNullOrEmpty(media.audio_url))
        {
            var url = media.audio_url.StartsWith("http") ? media.audio_url : UserSession.ServerUrl + media.audio_url;
            using var request = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.WAV);
            request.SetRequestHeader("ngrok-skip-browser-warning", "true");
            yield return request.SendWebRequest();
            if (request.result == UnityWebRequest.Result.Success) myClip = DownloadHandlerAudioClip.GetContent(request);
        }
        if (!string.IsNullOrEmpty(media.motion_url) && !media.motion_url.StartsWith("http"))
            yield return Get(media.motion_url, text => myMotion = MotionData.Parse(text));
    }

    Person PlacedAt(Vector2 at)
    {
        var camera = Camera.main;
        if (camera == null) return null;
        var ray = camera.ScreenPointToRay(at);
        Person found = null;
        var nearest = float.MaxValue;
        foreach (var person in people)
        {
            if (person.body == null) continue;
            var bounds = new Bounds(person.body.transform.position + Vector3.up, new Vector3(0.8f, 2f, 0.8f));
            if (bounds.IntersectRay(ray, out var distance) && distance < nearest) { nearest = distance; found = person; }
        }
        return found;
    }

    static float Scale => Screen.safeArea.height / 400f;
    static float TrayWidth => Screen.safeArea.width / Scale;
    int PerPage => Mathf.Max(1, (int)((TrayWidth - ArrowWidth * 2f) / ItemWidth));

    static bool OverTray(Vector2 at) => at.y < Screen.safeArea.yMin + TrayHeight * Scale;

    // 一覧の i 番目（今のページの中）の枠
    static Rect Item(int i) => new Rect(ArrowWidth + i * ItemWidth + 3f, 400f - TrayHeight + 6f, ItemWidth - 6f, TrayHeight - 12f);

    List<Person> Waiting() => people.FindAll(x => x.body == null);

    Person TrayPerson(Vector2 at)
    {
        var local = Local(at);
        var waiting = Waiting();
        for (int i = 0; i < PerPage && page * PerPage + i < waiting.Count; i++)
            if (Item(i).Contains(local)) return waiting[page * PerPage + i];
        return null;
    }

    // 画面の座標（左下が原点）を、描く座標（左上が原点・高さ 400）に直す
    static Vector2 Local(Vector2 at) => new Vector2((at.x - Screen.safeArea.x) / Scale, (Screen.safeArea.yMax - at.y) / Scale);

    void OnGUI()
    {
        if (TitleScreen.Showing) return;   // オープニング（イハ）の間は一覧を出さない
        var safe = Screen.safeArea;
        GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax, 0), Quaternion.identity, new Vector3(Scale, Scale, 1));
        GUI.skin.label.fontSize = GUI.skin.button.fontSize = GUI.skin.box.fontSize = 16;
        if (people.Count == 0) return;

        var tray = new Rect(0, 400f - TrayHeight, TrayWidth, TrayHeight);
        GUI.Box(tray, GUIContent.none);
        var waiting = Waiting();
        var pages = Mathf.Max(1, Mathf.CeilToInt((float)waiting.Count / PerPage));
        page = Mathf.Clamp(page, 0, pages - 1);
        if (page > 0 && GUI.Button(new Rect(2, tray.y + 6, ArrowWidth - 4, TrayHeight - 12), "◀")) page--;
        if (page < pages - 1 && GUI.Button(new Rect(TrayWidth - ArrowWidth + 2, tray.y + 6, ArrowWidth - 4, TrayHeight - 12), "▶")) page++;
        for (int i = 0; i < PerPage && page * PerPage + i < waiting.Count; i++)
        {
            var person = waiting[page * PerPage + i];
            var area = Item(i);
            GUI.Box(area, GUIContent.none);
            if (person.portrait != null) GUI.DrawTexture(new Rect(area.center.x - 14, area.y + 3, 28, 28), person.portrait, ScaleMode.ScaleAndCrop, true, 0, Color.white, 0, 14); // 顔（まっちゃん）
            else GUI.DrawTexture(new Rect(area.center.x - 13, area.y + 4, 26, 26), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, person.color, 0, 13);
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, wordWrap = false, clipping = TextClipping.Clip };
            GUI.Label(new Rect(area.x, area.y + 32, area.width, 24), person.name, style);
        }
        var hint = notice != "" ? notice : waiting.Count == people.Count ? "ドラッグして広場に置こう" : "";
        if (hint != "") GUI.Label(new Rect(8, tray.y - 24, TrayWidth, 24), hint);

        if (dragged != null && movedFar && !canPlace)
        {
            var mouse = Event.current.mousePosition;
            var text = mouse.y > tray.y ? "一覧に戻す" : "ここには置けません";
            GUI.Box(new Rect(mouse.x - 80, mouse.y - 50, 160, 28), text);
        }
    }

    // 広場に置いた人は、全員がそれぞれ叫びを繰り返す。長さは人によって違い、待ち合わせもしない
    IEnumerator Shout()
    {
        while (true)
        {
            yield return new WaitForSeconds(0.5f);
            foreach (var person in people)
                if (person.body != null && person.body.gameObject.activeSelf && !person.looping)
                    StartCoroutine(ShoutLoop(person));
        }
    }

    IEnumerator ShoutLoop(Person person)
    {
        person.looping = true;
        yield return new WaitForSeconds(UnityEngine.Random.value * ShoutGapSec); // 全員がぴったり同時にならないよう、少しずらして始める
        while (person.body != null && person.body.gameObject.activeSelf)
        {
            var camera = Camera.main;
            if (camera != null && Visible(camera, person.body.transform.position + Vector3.up)) // 画面に映っている人だけ
            {
                bool done = false;
                ShoutPlayer.Play(person.id, () => done = true);
                while (!done) yield return null;
            }
            yield return new WaitForSeconds(ShoutGapSec);
        }
        person.looping = false;
    }

    public static bool Visible(Camera camera, Vector3 point)
    {
        var v = camera.WorldToViewportPoint(point);
        return v.z > 0f && v.z < MaxDistance && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;
    }

    IEnumerator Get(string path, Action<string> done)
    {
        using var request = UnityWebRequest.Get(UserSession.ServerUrl + path);
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 10;
        yield return request.SendWebRequest();
        if (request.result == UnityWebRequest.Result.Success) done(request.downloadHandler.text);
        else Debug.LogWarning($"[Plaza] 取得に失敗：{request.error}");
    }
}

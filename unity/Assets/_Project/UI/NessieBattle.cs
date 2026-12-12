using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// 担当：イハ。広場のネッシーをタップ（クリック）すると、ネッシーがしゃべり、ネッシーと戦える。
// ・ネッシーは 120 点（レベル 100 ＋ 気合 20）。運と演出の加点は、どちらにも無い。自分の点数が 120 以上なら勝ち
// ・自分の点数はサーバーの GET /media/{user_id}/judge から取る（数字は対戦結果の画面まで出さない。CLAUDE.md の決まり）
// ・勝って広場に戻ると、ネッシーがしゃべり、まん中の大きな木（BigTree）が桜になる（端末に保存して、ずっと桜のまま）
// ・負けて広場に戻ると、ネッシーはそのまま海にもぐって消える
// バトルの画面は BattleDirector.OpenLocal（サーバーを使わない対戦）を使う。
public class NessieBattle : MonoBehaviour
{
    // ===== 【変更ポイント】 =====================================================
    public const int Power = 120;                          // ネッシーの点数
    const string MoveName = "湖の主の大咆哮";                // ネッシーの技名
    const string Effect = "wave";                          // ネッシーの技の種類（bullet / beam / wave）
    static readonly Color NessieColor = new Color(0.35f, 0.75f, 0.55f);
    static readonly string[] Challenge = { "……ワシの眠りをさまたげるのは、だれじゃ。", "ワシは湖の主。叫びの力は 120。運にも頼らぬ。", "それでも挑むか？" };
    const string WinLine = "見事じゃ……。約束どおり、この広場に春をやろう。";
    const string WinStory = "{0} の叫びが湖をふるわせ、ネッシーは満足そうに海へ帰っていった。広場の大きな木に、桜が咲いた。";
    const string LoseStory = "ネッシーの「ボォォォ」のひと声で、{0} の叫びは波にかき消された。湖の主は、まだ遠い。";
    const float BattleHeight = 2.6f;                       // バトルの時のネッシーの高さ（m）
    static readonly Color[] Sakura = { new Color(1f, 0.72f, 0.82f), new Color(1f, 0.86f, 0.91f), new Color(0.93f, 0.56f, 0.71f) };   // 葉・明るい葉・暗い葉
    const string SakuraKey = "Plaza.Sakura";               // 桜になったか（端末に保存）
    // ===========================================================================

    /// <summary>ネッシーがしゃべっている間 true（広場のメニューを出さない）</summary>
    public static bool Talking => current != null && current.talk != null;
    static NessieBattle current;

    enum Result { None, Won, Lost }
    static Result pending;                                 // バトルから広場に戻った時に見せる結果
    static GameObject template;                            // バトルの画面に連れていく、ネッシーの見た目

    PlazaNessie nessie;
    PlayerController player;
    string[] talk;                                         // しゃべっている言葉（null なら、しゃべっていない）
    int talkIndex;
    bool asking, busy;                                     // 「たたかう／やめる」を聞いている
    string notice = "";
    Vector2 pressedAt;
    float pressedTime;
    ParticleSystem petals;
    Transform tree;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Watch()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Forest") return;
        new GameObject(nameof(NessieBattle)).AddComponent<NessieBattle>();
    }

    void Start()
    {
        current = this;
        nessie = FindFirstObjectByType<PlazaNessie>();
        player = FindFirstObjectByType<PlayerController>();
        tree = FindTree();
        if (PlayerPrefs.GetInt(SakuraKey, 0) == 1) Bloom(false);
        if (pending != Result.None) StartCoroutine(Aftermath(pending));
        pending = Result.None;
    }

    // ---- タップ ----

    void Update()
    {
        if (nessie == null || busy || talk != null || TitleScreen.Showing || CheerRecorder.Showing || SceneFade.Busy) return;
        var pointer = Pointer.current;
        if (pointer == null) return;
        var at = pointer.position.ReadValue();
        if (pointer.press.wasPressedThisFrame) { pressedAt = at; pressedTime = Time.unscaledTime; }
        if (!pointer.press.wasReleasedThisFrame) return;
        if (Vector2.Distance(at, pressedAt) > 15f || Time.unscaledTime - pressedTime > 0.5f) return;   // ドラッグ（移動・カメラ）は除く
        if (!Visible() || !Hit(at)) return;
        talk = Challenge;
        talkIndex = 0;
        asking = false;
        notice = "";
        if (player != null) player.enabled = false;
    }

    bool Visible()
    {
        foreach (var r in nessie.GetComponentsInChildren<Renderer>()) if (r.enabled) return true;
        return false;
    }

    bool Hit(Vector2 screen)
    {
        var view = Camera.main;
        if (view == null) return false;
        var ray = view.ScreenPointToRay(screen);
        foreach (var r in nessie.GetComponentsInChildren<Renderer>())
            if (r.enabled && r.bounds.IntersectRay(ray)) return true;
        return false;
    }

    // ---- しゃべる（画面の下に、名前つきの吹き出し）----

    static float Scale => Screen.safeArea.height / 400f;

    void OnGUI()
    {
        if (talk == null) return;
        GUI.depth = -40;   // 広場のメニューより手前
        var safe = Screen.safeArea;
        GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax, 0), Quaternion.identity, new Vector3(Scale, Scale, 1));
        float width = safe.width / Scale;
        var box = new Rect(width / 2f - 260f, 250f, 520f, 120f);
        Fill(new Rect(box.x - 3, box.y - 3, box.width + 6, box.height + 6), new Color(0.12f, 0.2f, 0.18f), 16);
        Fill(box, new Color(0.93f, 0.98f, 0.95f), 14);
        var tag = new Rect(box.x + 16, box.y - 16, 110, 28);
        Fill(tag, NessieColor, 10);
        Label(tag, "ネッシー", 16, Color.white, TextAnchor.MiddleCenter);
        Label(new Rect(box.x + 20, box.y + 18, box.width - 40, 50), talk[talkIndex], 18, new Color(0.12f, 0.2f, 0.18f), TextAnchor.UpperLeft);
        if (notice != "") Label(new Rect(box.x + 20, box.y + 54, box.width - 40, 24), notice, 13, new Color(0.7f, 0.2f, 0.15f), TextAnchor.UpperLeft);

        if (asking)
        {
            if (Button(new Rect(box.xMax - 250, box.yMax - 46, 110, 36), "たたかう", NessieColor, !busy)) StartCoroutine(Fight());
            if (Button(new Rect(box.xMax - 130, box.yMax - 46, 110, 36), "やめる", new Color(0.7f, 0.7f, 0.7f), !busy)) Close();
        }
        else if (pendingClose)
        {
            if (Button(new Rect(box.xMax - 130, box.yMax - 46, 110, 36), "とじる", new Color(0.7f, 0.7f, 0.7f), true)) Close();
        }
        else if (Button(new Rect(box.xMax - 130, box.yMax - 46, 110, 36), "つぎへ ▶", NessieColor, true))
        {
            talkIndex++;
            if (talkIndex >= talk.Length - 1) { talkIndex = talk.Length - 1; asking = interactive; pendingClose = !interactive; }
        }
        PressButton.Tapped(new Rect(-1000, -100, 20000, 600));   // 吹き出しの外を押しても、ほかが反応しないようにする（最後に置く）
    }

    bool interactive = true;   // false：勝った後のセリフ（たたかうは出さない）
    bool pendingClose;

    void Close()
    {
        talk = null;
        asking = pendingClose = false;
        interactive = true;
        if (player != null) player.enabled = true;
    }

    // 押している間は沈むボタン
    static bool Button(Rect area, string text, Color color, bool enabled)
    {
        GUI.enabled = enabled;
        bool held = PressButton.Held(area);
        Fill(new Rect(area.x, area.y + 3, area.width, area.height), new Color(0f, 0f, 0f, 0.3f), 10);
        var shown = held ? new Rect(area.x, area.y + 3, area.width, area.height) : area;
        Fill(shown, enabled ? color : new Color(0.8f, 0.8f, 0.8f), 10);
        Label(shown, text, 16, Color.white, TextAnchor.MiddleCenter);
        bool tapped = PressButton.Tapped(area);
        GUI.enabled = true;
        return tapped && enabled;
    }

    static void Fill(Rect area, Color color, float radius) =>
        GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);

    static void Label(Rect area, string text, int size, Color color, TextAnchor anchor)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, wordWrap = true, fontStyle = FontStyle.Bold };
        style.normal.textColor = style.hover.textColor = style.active.textColor = color;
        GUI.Label(area, text, style);
    }

    // ---- 戦う ----

    [System.Serializable] class Judge { public int level, spirit; public string move_name, effect, trait; }
    [System.Serializable] class UserInfo { public string name; }

    IEnumerator Fight()
    {
        busy = true;
        notice = "準備中…";
        var server = UserSession.ServerUrl;
        var id = UserSession.UserId;
        if (server == "" || id == "") { notice = "先にキャラを作ってください"; busy = false; yield break; }

        using var judge = UnityWebRequest.Get($"{server}/media/{id}/judge");
        judge.SetRequestHeader("ngrok-skip-browser-warning", "true");
        judge.timeout = 10;
        yield return judge.SendWebRequest();
        if (judge.result != UnityWebRequest.Result.Success)
        {
            notice = judge.responseCode == 404 ? "まだ叫びを登録していません。メニューの「叫び直す」から録ってください" : "サーバーにつながりません";
            busy = false;
            yield break;
        }
        var mine = JsonUtility.FromJson<Judge>(judge.downloadHandler.text);

        using var user = UnityWebRequest.Get($"{server}/users/{id}");
        user.SetRequestHeader("ngrok-skip-browser-warning", "true");
        user.timeout = 10;
        yield return user.SendWebRequest();
        var name = user.result == UnityWebRequest.Result.Success ? JsonUtility.FromJson<UserInfo>(user.downloadHandler.text).name : "あなた";

        int total = mine.level + mine.spirit;   // 運も加点もなし
        bool won = total >= Power;
        var battle = new BattleData
        {
            status = "ready",
            winner_id = won ? id : "nessie",
            story = string.Format(won ? WinStory : LoseStory, name),
            me = new BattleData.Fighter
            {
                user_id = id, name = name, move_name = mine.move_name, effect = mine.effect, trait = mine.trait,
                level = mine.level, spirit = mine.spirit, luck = 0, total = total, rank = Rank(mine.level),
            },
            opponent = new BattleData.Fighter
            {
                user_id = "", name = "ネッシー", move_name = MoveName, effect = Effect, trait = "low",
                level = 100, spirit = 20, luck = 0, total = Power, rank = "S",
            },
        };

        // ネッシーの見た目を、バトルの画面に連れていく
        if (template != null) Destroy(template);
        template = Instantiate(nessie.gameObject);
        Destroy(template.GetComponent<PlazaNessie>());
        foreach (var r in template.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
        template.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        template.SetActive(false);
        DontDestroyOnLoad(template);

        pending = won ? Result.Won : Result.Lost;
        Close();
        BattleDirector.OpenLocal(battle);
    }

    static string Rank(int level) => level >= 90 ? "S" : level >= 70 ? "A" : level >= 40 ? "B" : "C";

    // ---- バトルの画面から呼ばれる ----

    /// <summary>この対戦がネッシー戦なら true（演出の加点を出さない）</summary>
    public static bool IsNessie(BattleData battle) => battle != null && battle.opponent != null && battle.opponent.name == "ネッシー" && string.IsNullOrEmpty(battle.opponent.user_id);

    /// <summary>右のキャラを、ネッシーの見た目にする（人の体は見えなくする。動き・光の位置はそのまま使う）</summary>
    public static void Dress(ShoutCharacter fighter)
    {
        if (fighter == null || template == null) return;
        Undress(fighter);
        foreach (var r in fighter.GetComponentsInChildren<Renderer>()) r.enabled = false;
        var body = Instantiate(template, fighter.transform);
        body.name = "NessieBody";
        body.SetActive(true);
        body.transform.localPosition = Vector3.zero;
        body.transform.localRotation = Quaternion.identity;
        body.transform.localScale = Vector3.one;
        var renderers = body.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        var b = renderers[0].bounds;
        foreach (var r in renderers) { r.enabled = true; b.Encapsulate(r.bounds); }
        float k = BattleHeight / Mathf.Max(b.size.y, 0.01f);
        body.transform.localScale = Vector3.one * k / Mathf.Max(fighter.transform.lossyScale.y, 0.01f);
        // 大きさを変えた後で、足元（いちばん下）を床に、まん中をキャラの位置にそろえる
        b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        var feet = fighter.transform.position;
        body.transform.position += new Vector3(feet.x - b.center.x, feet.y - b.min.y, feet.z - b.center.z);
        body.AddComponent<Bob>();
    }

    /// <summary>ネッシーの見た目を外して、人の体を見せる（ふつうの対戦）</summary>
    public static void Undress(ShoutCharacter fighter)
    {
        if (fighter == null) return;
        var old = fighter.transform.Find("NessieBody");
        if (old == null) return;
        old.SetParent(null);
        Destroy(old.gameObject);
        foreach (var r in fighter.GetComponentsInChildren<Renderer>()) r.enabled = true;
    }

    /// <summary>ネッシーの番の「ボォォォ」</summary>
    public static void Roar(Transform at)
    {
        var go = new GameObject("NessieRoar");
        go.transform.position = at != null ? at.position : Vector3.zero;
        var source = go.AddComponent<AudioSource>();
        source.PlayOneShot(RoarClip(), 0.9f);
        Destroy(go, 3f);
    }

    // ゆらゆら浮きしずみ
    class Bob : MonoBehaviour
    {
        Vector3 home;
        void Start() => home = transform.localPosition;
        void Update() => transform.localPosition = home + Vector3.up * Mathf.Sin(Time.time * 1.4f) * 0.05f;
    }

    static AudioClip RoarClip()
    {
        const int Rate = 44100;
        float seconds = 2.2f;
        int n = (int)(Rate * seconds);
        var s = new float[n];
        var random = new System.Random(3);
        float smooth = 0f, phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate, k = t / seconds;
            float envelope = Mathf.Min(1f, t / 0.25f) * Mathf.Pow(1f - k, 0.6f);
            float pitch = 70f + 25f * Mathf.Sin(k * Mathf.PI) + 4f * Mathf.Sin(t * 30f);   // うなりながら上がって下がる
            phase += pitch / Rate;
            float saw = 2f * (phase - Mathf.Floor(phase)) - 1f;
            smooth += ((float)(random.NextDouble() * 2.0 - 1.0) - smooth) * 0.08f;
            s[i] = envelope * (0.55f * saw + 0.9f * smooth);
        }
        var clip = AudioClip.Create("NessieRoar", n, 1, Rate, false);
        clip.SetData(s, 0);
        return clip;
    }

    // ---- バトルから戻った後 ----

    IEnumerator Aftermath(Result result)
    {
        if (template != null) { Destroy(template); template = null; }
        if (nessie == null) yield break;
        while (SceneFade.Busy) yield return null;
        nessie.AppearNow();
        yield return new WaitForSeconds(3.2f);   // 海から顔を出すまで
        if (result == Result.Won)
        {
            interactive = false;
            pendingClose = true;
            talk = new[] { WinLine };
            talkIndex = 0;
            if (player != null) player.enabled = false;
            PlayerPrefs.SetInt(SakuraKey, 1);
            PlayerPrefs.Save();
            Bloom(true);
            while (talk != null) yield return null;
        }
        nessie.DiveNow();   // 負けた時は、そのままもぐって消える
    }

    // ---- 桜 ----

    // まん中の大きな木（名前が BigTree で始まる物のうち、広場のまん中＝原点にいちばん近い物）
    static Transform FindTree()
    {
        Transform best = null;
        float near = float.MaxValue;
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (!t.name.StartsWith("BigTree") || (t.parent != null && t.parent.name.StartsWith("BigTree"))) continue;
            float d = new Vector2(t.position.x, t.position.z).sqrMagnitude;
            if (d < near) { near = d; best = t; }
        }
        return best;
    }

    void Bloom(bool animate)
    {
        if (tree == null) return;
        var leaves = new System.Collections.Generic.List<(Material material, Color from, Color to)>();
        foreach (var r in tree.GetComponentsInChildren<Renderer>())
            foreach (var m in r.materials)   // この木だけ色を変える（ほかの木の材質は変えない）
            {
                if (!m.name.Contains("Leaf")) continue;
                var to = m.name.Contains("Light") ? Sakura[1] : m.name.Contains("Dark") ? Sakura[2] : Sakura[0];
                var key = m.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                if (!m.HasProperty(key)) continue;
                leaves.Add((m, m.GetColor(key), to));
            }
        StartCoroutine(Tint(leaves, animate ? 2.5f : 0f));
        Petals(animate);
    }

    static IEnumerator Tint(System.Collections.Generic.List<(Material material, Color from, Color to)> leaves, float seconds)
    {
        for (float t = 0; t < seconds; t += Time.deltaTime)
        {
            foreach (var l in leaves) Set(l.material, Color.Lerp(l.from, l.to, Mathf.SmoothStep(0f, 1f, t / seconds)));
            yield return null;
        }
        foreach (var l in leaves) Set(l.material, l.to);

        static void Set(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }
    }

    // 花びらが、木のまわりにひらひら落ちる（咲いた瞬間は、ぶわっと舞う）
    void Petals(bool burst)
    {
        var renderers = tree.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        var b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        if (petals == null)
        {
            petals = BattleFx.Particles(transform, false, 0f, 600, 0.03f, false);
            var main = petals.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
        }
        StartCoroutine(Fall(b, burst));
    }

    IEnumerator Fall(Bounds b, bool burst)
    {
        if (burst)
            for (int i = 0; i < 250; i++)
                BattleFx.Emit(petals, b.center + Vector3.Scale(Random.insideUnitSphere, b.extents), Random.insideUnitSphere * 2f + Vector3.up, Random.Range(0.08f, 0.16f), Random.Range(2f, 4f), Sakura[Random.Range(0, Sakura.Length)]);
        while (true)
        {
            var p = new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.center.y, b.max.y), Random.Range(b.min.z, b.max.z));
            var wind = new Vector3(Random.Range(0.2f, 0.6f), -Random.Range(0.3f, 0.6f), Random.Range(-0.2f, 0.2f));
            BattleFx.Emit(petals, p, wind, Random.Range(0.07f, 0.13f), Random.Range(4f, 7f), Sakura[Random.Range(0, Sakura.Length)]);
            yield return new WaitForSeconds(0.08f);
        }
    }
}

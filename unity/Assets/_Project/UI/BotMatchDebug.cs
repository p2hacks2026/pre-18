using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// 担当：イハ。デバッグ用。島でキーを押すとボットと対戦する（サーバーなし、エディタだけ）。
//   B：ふつうの試合
//   V：発表用デモ。数秒歩いてからマッチして、3倍の演出で勝つ
// 声と動きは unity/DebugBot/ の bot.wav（ボット）・me.wav（自分）・motion.json。Git には上げない。
public class BotMatchDebug : MonoBehaviour
{
    public const string BotName = "ベ〇ータ";

    public static bool IsBot(BattleData battle) =>
        battle?.opponent != null && battle.opponent.name == BotName && string.IsNullOrEmpty(battle.opponent.user_id);

    // ボット戦で叫ぶ番なら声と動きを流して、その長さを返す（BattleDirector から呼ぶ）
    public static float Shout(BattleData battle, BattleData.Fighter fighter, ShoutCharacter who)
    {
#if UNITY_EDITOR
        if (!IsBot(battle)) return 0f;

        AudioClip clip;
        if (fighter == battle.opponent) clip = botVoice;
        else if (fighter == battle.me && string.IsNullOrEmpty(fighter.user_id)) clip = myVoice;   // サーバーにつながっていれば、ふだんの叫び
        else return 0f;

        float length = 0f;
        if (clip != null)
        {
            var source = new GameObject("BotShout").AddComponent<AudioSource>();
            source.clip = clip;
            source.Play();
            Destroy(source.gameObject, clip.length + 0.5f);
            length = clip.length;
        }
        if (motion != null && who != null)
        {
            who.PlayMotion(motion);
            length = Mathf.Max(length, motion.Duration);
        }
        return length;
#else
        return 0f;
#endif
    }

#if UNITY_EDITOR
    const string Island = "Forest";
    const string BotMove = "ギャリッ〇砲";
    const string DemoMove = "全力の叫び";

    static AudioClip botVoice, myVoice;
    static MotionData motion;

    string message = "";
    float messageUntil;
    bool busy;

    [System.Serializable] class Judge { public int level, spirit; public string move_name, effect, trait; }
    [System.Serializable] class UserInfo { public string name; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject(nameof(BotMatchDebug));
        DontDestroyOnLoad(go);
        go.AddComponent<BotMatchDebug>();
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || busy || SceneManager.GetActiveScene().name != Island) return;
        if (keyboard.bKey.wasPressedThisFrame) StartCoroutine(Match(false));
        else if (keyboard.vKey.wasPressedThisFrame) StartCoroutine(Match(true));
    }

    IEnumerator Match(bool demo)
    {
        busy = true;
        if (!demo) Say($"{BotName} を呼んでいます…", 10f);   // デモは録画するので何も出さない

        if (botVoice == null) yield return LoadWav("bot.wav", clip => botVoice = clip);
        if (myVoice == null) yield return LoadWav("me.wav", clip => myVoice = clip);
        if (motion == null && File.Exists(BotFile("motion.json"))) motion = MotionData.Parse(File.ReadAllText(BotFile("motion.json")));
        if (botVoice == null && !demo) Say("bot.wav がないので、声なしで戦います", 4f);

        var me = new BattleData.Fighter
        {
            user_id = "", name = "あなた", move_name = demo ? DemoMove : "なぞの叫び", effect = "wave", trait = "normal",
            level = Random.Range(30, 91), spirit = Random.Range(0, 21),
        };
        if (!demo) yield return LoadMyJudge(me);
        me.luck = Random.Range(-5, 6);
        me.total = me.level + me.spirit + me.luck;
        me.rank = Rank(me.level);

        var bot = new BattleData.Fighter
        {
            user_id = "", name = BotName, move_name = BotMove, effect = "beam", trait = "loud",
            level = Random.Range(30, 96), spirit = Random.Range(0, 21), luck = Random.Range(-5, 6),
        };
        bot.total = bot.level + bot.spirit + bot.luck;
        bot.rank = Rank(bot.level);

        var (winner, loser) = me.total >= bot.total ? (me, bot) : (bot, me);
        var battle = new BattleData
        {
            status = "ready",
            winner_id = "",   // 空だと合計が大きい方の勝ち
            story = $"{winner.name} の {winner.move_name} が、{loser.name} の {loser.move_name} を押し切った。",
            me = me,
            opponent = bot,
        };

        if (demo)
        {
            yield return Walk();
            BattleSpecialBeam.ForceOnce = true;
            BattleStage.NextVenue = "鉄骨";
        }
        busy = false;
        if (botVoice != null) Say("", 0f);
        BattleNotice.Show(() => BattleDirector.OpenLocal(battle), BotName);
    }

    // サーバーにつながれば、自分の本当の判定と名前を使う
    IEnumerator LoadMyJudge(BattleData.Fighter me)
    {
        string id = UserSession.UserId;
        if (UserSession.ServerUrl == "" || id == "") yield break;

        using var judge = Get($"/media/{id}/judge");
        yield return judge.SendWebRequest();
        using var user = Get($"/users/{id}");
        yield return user.SendWebRequest();
        if (judge.result != UnityWebRequest.Result.Success || user.result != UnityWebRequest.Result.Success) yield break;

        var j = JsonUtility.FromJson<Judge>(judge.downloadHandler.text);
        me.user_id = id;
        me.name = JsonUtility.FromJson<UserInfo>(user.downloadHandler.text).name;
        me.move_name = j.move_name;
        me.effect = j.effect;
        me.trait = j.trait;
        me.level = j.level;
        me.spirit = j.spirit;
    }

    // W と D を押したことにして歩かせる。毎フレーム送るので、本物のキーを離しても止まらない
    static IEnumerator Walk()
    {
        var keyboard = Keyboard.current;
        (float sec, Key[] keys)[] route =
        {
            (0.6f, new Key[0]),
            (2.2f, new[] { Key.W }),
            (1.4f, new[] { Key.W, Key.D }),
            (1.2f, new[] { Key.W }),
            (0.8f, new Key[0]),
        };
        foreach (var (sec, keys) in route)
        {
            for (float t = 0f; t < sec; t += Time.deltaTime)
            {
                if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                yield return null;
            }
        }
        if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
    }

    static IEnumerator LoadWav(string file, System.Action<AudioClip> done)
    {
        string path = BotFile(file);
        if (!File.Exists(path)) yield break;

        using var request = UnityWebRequestMultimedia.GetAudioClip("file:///" + path.Replace('\\', '/'), AudioType.WAV);
        yield return request.SendWebRequest();
        if (request.result == UnityWebRequest.Result.Success) done(DownloadHandlerAudioClip.GetContent(request));
        else Debug.LogWarning($"[BotMatch] {file} が読めない：{request.error}");
    }

    static string BotFile(string name) => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "DebugBot", name));

    static string Rank(int level) => level >= 90 ? "S" : level >= 70 ? "A" : level >= 40 ? "B" : "C";

    static UnityWebRequest Get(string path)
    {
        var request = UnityWebRequest.Get(UserSession.ServerUrl + path);
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 3;
        return request;
    }

    void Say(string text, float sec)
    {
        message = text;
        messageUntil = Time.time + sec;
    }

    void OnGUI()
    {
        if (message == "" || Time.time > messageUntil) return;
        GUI.depth = -30;
        float scale = Screen.height / 400f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, wordWrap = true };
        style.normal.textColor = Color.white;
        float screenWidth = Screen.width / scale;
        float width = Mathf.Min(screenWidth - 20f, 640f);
        float height = Mathf.Max(30f, style.CalcHeight(new GUIContent(message), width - 20f) + 10f);
        var box = new Rect((screenWidth - width) / 2f, 8f, width, height);

        GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0f, 0f, 0f, 0.6f), 0, 10f);
        GUI.Label(box, message, style);
        GUI.matrix = Matrix4x4.identity;
    }
#endif
}

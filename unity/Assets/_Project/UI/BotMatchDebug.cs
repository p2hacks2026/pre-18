using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// 担当：イハ。デバッグ：島（Forest）にいる時に B キーを押すと、ボット「ベ〇ータ」と対戦する。サーバーは使わない。
// Unity の中で遊ぶ時だけ動く（ビルドしたアプリには入らない）。
// 流れはふだんのすれちがいと同じ見た目：「乱入者あらわる！」のお知らせ → 暗転してバトル → ふつうの試合。
// 点数は毎回サイコロで決める（ランダムの演出もふだんどおり出る）。ボットの番では unity/DebugBot/ の bot.wav の声と motion.json の動きを流す。
// 自分の点数は、サーバーにつながっていれば自分の判定、つながらなければ仮の点数。
// デモ（発表の動画用）：島で V キーを押すと、数秒ひとりで歩いた後、ベ〇ータとマッチして、3倍の演出（鉄骨のステージ）で勝つ。
// サーバーは使わない。自分の叫びは unity/DebugBot/ の me.wav の声と motion.json の動き。
public class BotMatchDebug : MonoBehaviour
{
    public const string BotName = "ベ〇ータ";

    // ボットとの対戦か（BattleDirector が、ボットの番で声を流すために見る）
    public static bool IsBot(BattleData battle) =>
        battle != null && battle.opponent != null && battle.opponent.name == BotName && string.IsNullOrEmpty(battle.opponent.user_id);

    // ボットの番なら声を流して、その長さ（秒）を返す。ちがえば 0
    public static float Shout(BattleData battle, BattleData.Fighter fighter, ShoutCharacter who)
    {
#if UNITY_EDITOR
        if (!IsBot(battle)) return 0f;
        // ボットの番は bot.wav。自分の番は、サーバーにつながっていない時だけ me.wav（つながっていれば、ふだんの自分の叫び）
        AudioClip clip;
        if (fighter == battle.opponent) clip = voice;
        else if (fighter == battle.me && string.IsNullOrEmpty(fighter.user_id)) clip = meVoice;
        else return 0f;
        float length = 0f;
        if (clip != null)
        {
            var src = new GameObject("BotShout").AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            src.clip = clip;
            src.Play();
            Destroy(src.gameObject, clip.length + 0.5f);
            length = clip.length;
        }
        if (motion != null && who != null)   // 動画から取り出した動き（motion.json）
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
    const string BotMove = "ギャリッ〇砲";   // ボットの技名
    const string Island = "Forest";
    static AudioClip voice, meVoice;
    const string DemoMove = "全力の叫び";   // デモの自分の技名
    static MotionData motion;

    string status = "";
    float statusUntil;
    bool busy;

    [System.Serializable] class Judge { public int level, spirit; public string move_name, effect, trait; }
    [System.Serializable] class UserInfo { public string name; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var go = new GameObject(nameof(BotMatchDebug));
        DontDestroyOnLoad(go);
        go.AddComponent<BotMatchDebug>();
    }

    static string BotFile(string name) => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "DebugBot", name));

    void Update()
    {
        var keys = Keyboard.current;
        if (keys == null || busy || SceneManager.GetActiveScene().name != Island) return;
        if (keys.bKey.wasPressedThisFrame) StartCoroutine(Match(false));
        else if (keys.vKey.wasPressedThisFrame) StartCoroutine(Match(true));
    }

    IEnumerator Match(bool demo)
    {
        busy = true;
        if (!demo) Say($"{BotName} を呼んでいます…", 10f);   // デモは録画するので、知らせを出さない

        // ボットの声（はじめの 1 回だけ読む）
        if (voice == null && File.Exists(BotFile("bot.wav")))
        {
            using var load = UnityWebRequestMultimedia.GetAudioClip("file:///" + BotFile("bot.wav").Replace('\\', '/'), AudioType.WAV);
            yield return load.SendWebRequest();
            if (load.result == UnityWebRequest.Result.Success) voice = DownloadHandlerAudioClip.GetContent(load);
            else Debug.LogWarning($"[BotMatch] 声を読めません：{load.error}");
        }
        if (meVoice == null) yield return LoadVoice("me.wav", c => meVoice = c);
        if (voice == null && !demo) Say("ボットの声がありません（unity/DebugBot/bot.wav）。声なしで戦います", 4f);
        // ボットの動き：動画からサーバーと同じしくみで取り出した motion.json（無ければ光のポーズだけ）
        if (motion == null && File.Exists(BotFile("motion.json"))) motion = MotionData.Parse(File.ReadAllText(BotFile("motion.json")));

        // 自分：サーバーにつながれば自分の判定。つながらなければ仮の点数（サーバーなしでも戦える）
        var me = new BattleData.Fighter { user_id = "", name = "あなた", move_name = "なぞの叫び", effect = "wave", trait = "normal",
                                          level = Random.Range(30, 91), spirit = Random.Range(0, 21) };
        var id = UserSession.UserId;
        if (demo) { me.name = "あなた"; me.move_name = DemoMove; }
        if (!demo && UserSession.ServerUrl != "" && id != "")
        {
            using var judge = Get($"/media/{id}/judge");
            yield return judge.SendWebRequest();
            using var user = Get($"/users/{id}");
            yield return user.SendWebRequest();
            if (judge.result == UnityWebRequest.Result.Success && user.result == UnityWebRequest.Result.Success)
            {
                var j = JsonUtility.FromJson<Judge>(judge.downloadHandler.text);
                me.user_id = id;   // 自分の見た目と叫びはサーバーから読む
                me.name = JsonUtility.FromJson<UserInfo>(user.downloadHandler.text).name;
                me.move_name = j.move_name; me.effect = j.effect; me.trait = j.trait;
                me.level = j.level; me.spirit = j.spirit;
            }
        }
        me.luck = Random.Range(-5, 6);
        me.total = me.level + me.spirit + me.luck;
        me.rank = Rank(me.level);

        var bot = new BattleData.Fighter { user_id = "", name = BotName, move_name = BotMove, effect = "beam", trait = "loud",
                                           level = Random.Range(30, 96), spirit = Random.Range(0, 21), luck = Random.Range(-5, 6) };
        bot.total = bot.level + bot.spirit + bot.luck;
        bot.rank = Rank(bot.level);

        var (winner, loser) = me.total >= bot.total ? (me, bot) : (bot, me);
        var battle = new BattleData
        {
            status = "ready",
            winner_id = "",   // 空なら、合計の大きい方が勝ち（BattleDirector）
            story = $"{winner.name} の {winner.move_name} が、{loser.name} の {loser.move_name} を押し切った。",
            me = me,
            opponent = bot,
        };

        if (demo)
        {
            yield return Walk();
            BattleSpecialBeam.ForceOnce = true;   // 3倍の演出で勝つ（決着は BattleSpecialBeam.Prepare が決める）
            BattleStage.NextVenue = "鉄骨";      // 会場は鉄骨のステージ
        }
        busy = false;
        if (voice != null) Say("", 0f);
        // ふだんのすれちがいと同じ：お知らせ → 暗転してバトルへ
        BattleNotice.Show(() => BattleDirector.OpenLocal(battle), BotName);
    }

    // デモ：島をひとりで数秒歩く（W・D キーを押したことにする。毎フレーム送るので、本物のキーをはなしても止まらない）
    static IEnumerator Walk()
    {
        var keyboard = Keyboard.current;
        (float sec, Key[] keys)[] path =
        {
            (0.6f, new Key[0]),             // V キーをはなす間、少し待つ
            (2.2f, new[] { Key.W }),        // まっすぐ
            (1.4f, new[] { Key.W, Key.D }), // 右へ曲がる
            (1.2f, new[] { Key.W }),        // まっすぐ
            (0.8f, new Key[0]),             // 立ち止まる（ここでお知らせ）
        };
        foreach (var (sec, keys) in path)
            for (float t = 0; t < sec; t += Time.deltaTime)
            {
                if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                yield return null;
            }
        if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
    }

    static IEnumerator LoadVoice(string file, System.Action<AudioClip> done)
    {
        if (!File.Exists(BotFile(file))) { Debug.LogWarning($"[BotMatch] {file} がありません"); yield break; }
        using var load = UnityWebRequestMultimedia.GetAudioClip("file:///" + BotFile(file).Replace('\\', '/'), AudioType.WAV);
        yield return load.SendWebRequest();
        if (load.result == UnityWebRequest.Result.Success) done(DownloadHandlerAudioClip.GetContent(load));
        else Debug.LogWarning($"[BotMatch] {file} を読めません：{load.error}");
    }

    static string Rank(int level) => level >= 90 ? "S" : level >= 70 ? "A" : level >= 40 ? "B" : "C";

    static UnityWebRequest Get(string path)
    {
        var request = UnityWebRequest.Get(UserSession.ServerUrl + path);
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 3;   // つながらない時は、すぐあきらめて仮の点数にする
        return request;
    }

    void Say(string text, float seconds) { status = text; statusUntil = Time.time + seconds; }

    // 知らせを、画面の上のまん中に小さく出す
    void OnGUI()
    {
        if (status == "" || Time.time > statusUntil) return;
        GUI.depth = -30;
        float s = Screen.height / 400f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float w = Screen.width / s;
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, wordWrap = true };
        style.normal.textColor = style.hover.textColor = style.active.textColor = Color.white;
        float boxWidth = Mathf.Min(w - 20f, 640f);
        float boxHeight = Mathf.Max(30f, style.CalcHeight(new GUIContent(status), boxWidth - 20f) + 10f);
        var area = new Rect(w * 0.5f - boxWidth * 0.5f, 8f, boxWidth, boxHeight);
        GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0f, 0f, 0f, 0.6f), 0, 10f);
        GUI.Label(area, status, style);
        GUI.matrix = Matrix4x4.identity;
    }
#endif
}

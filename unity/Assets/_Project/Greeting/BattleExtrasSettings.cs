using UnityEngine;

// 担当：イハ。バトルにランダムで入る演出（覚醒カットイン・観客・中継・がんばれコール・元気を送る）の設定。
// Assets/_Project/Greeting/Resources/BattleExtrasSettings を Project で選ぶと、Inspector で変えられる。
// 演出ごとに「使うか」「出る確率」「試す時は毎回出す」を決める。勝ち負けは変わらない（見た目だけ）。
[CreateAssetMenu(menuName = "XCLAIM/Battle Extras Settings", fileName = "BattleExtrasSettings")]
public class BattleExtrasSettings : ScriptableObject
{
    [System.Serializable]
    public class Extra
    {
        [Tooltip("オフにすると、この演出は出ない（元にもどす時はオフ）")] public bool enabled = true;
        [Tooltip("1 回のバトルで出る確率（0〜1）")][Range(0f, 1f)] public float chance = 0.5f;
        [Tooltip("試す時用：オンにすると毎回出る")] public bool always;

        /// <summary>今回のバトルで出すか。サイコロは、使わない設定でも必ず 1 回振る（端末ごとに設定が違っても、ほかの演出の結果がずれない）</summary>
        public bool Roll(System.Random dice)
        {
            float value = (float)dice.NextDouble();
            return enabled && (always || value < chance);
        }
    }

    /// <summary>
    /// この対戦だけのサイコロ。2 人の技名・点数などから決まるので、撮り直すまでは毎回同じ演出になる。
    /// 自分と相手を入れかえても同じ値になるので、相手のスマホでも同じ演出になる
    /// </summary>
    public static System.Random DiceFor(BattleData battle)
    {
        string a = Sign(battle.me), b = Sign(battle.opponent);
        string key = string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;
        uint hash = 2166136261;   // FNV-1a（どの端末でも同じ値になる）
        foreach (var c in System.Text.Encoding.UTF8.GetBytes(key)) hash = (hash ^ c) * 16777619;
        return new System.Random((int)hash);

        static string Sign(BattleData.Fighter f) =>
            $"{f.user_id}/{f.move_name}/{f.effect}/{f.level}/{f.spirit}/{f.luck}/{f.total}";
    }

    [Header("デバッグ：3倍の演出（発表用の試作）が、ふつうのバトルで出る確率。▶ Special Beam を開くと、使う・確率・毎回出す。ふだんは Enabled をオフ（K キーの時だけ出る）")]
    public Extra specialBeam = new Extra { enabled = false, chance = 0f };

    [Header("観客（今まで戦った人が会場の両わきで応援し、激突の衝撃で吹き飛ぶ。▶ Audience を開くと、使う・確率・毎回出す）")]
    public Extra audience = new Extra { chance = 0.2f };
    [Tooltip("観客の最大人数（すれちがった回数が多い人から）")][Range(1, 16)] public int audienceMax = 8;
    [Tooltip("ログに人がいない時（サーバーにつながらない時も）に出す、色ちがいのモブの人数。0 で出さない")][Range(0, 16)] public int audienceMob = 6;
    [Tooltip("会場のまん中から、観客までの左右の距離（近い列〜遠い列）")] public Vector2 audienceSide = new Vector2(4.2f, 5.8f);
    [Tooltip("足場が無い時（鉄骨のビルのふちの外など）に、まん中へずらして探す限り（m）。これより内側には立たせない")][Min(0f)] public float audienceInnerLimit = 2.6f;
    [Tooltip("オン：それでも足場が無い観客の下に、屋上が戦う床と同じ高さのビルを建てる（鉄骨のステージなどで、宙に浮かないように）")] public bool audienceRoof = true;
    [Tooltip("そのビルの色")] public Color audienceRoofColor = new Color(0.55f, 0.56f, 0.6f);
    [Tooltip("観客の前後の範囲（－が手前のカメラ側）")] public Vector2 audienceDepth = new Vector2(0f, 3f);
    [Tooltip("応援で跳ねる高さ")][Min(0f)] public float audienceHop = 0.12f;
    [Tooltip("この強さ以上の衝撃で吹き飛ぶ（それより弱いと、よろけるだけ）。激突の最後は 0.35")][Range(0f, 1f)] public float audienceFlyAt = 0.33f;
    [Tooltip("吹き飛ぶ勢い")][Min(0f)] public float audienceFlyPower = 6f;

    [Header("現地からの中継（がんばれコール・元気を送るの始めに、会場で応援している観客を映す。観客がいなければ bot。Relay Island をオンにすると、前の「島から」にもどる）")]
    [Tooltip("オン：現地からの中継とカメラ中継に、赤い「● LIVE」の帯を出す")] public bool liveTag = false;
    [Tooltip("オン：島で応援している人（広場で島に置いた人）を映す。オフ：会場の観客を映す")] public bool relayIsland = false;
    [Tooltip("オン：島からの中継を出す")] public bool islandShot = true;
    [Tooltip("中継を映す秒数")][Min(0.5f)] public float islandSec = 1.8f;
    [Tooltip("島に出す最大人数")][Range(1, 20)] public int islandMax = 10;
    [Tooltip("広場で島に誰も置いていない時に出す bot の人数。0 で出さない（中継もしない）")][Range(0, 12)] public int islandBots = 6;
    [Tooltip("bot を立たせる、会場のまん中からの距離（m。近い〜遠い）")] public Vector2 islandBotDistance = new Vector2(10f, 18f);
    [Tooltip("中継のカメラの、人のかたまりからのいちばん遠い距離（m）。人が少ない時は、かたまりの広さに合わせてもっと寄る")][Min(1f)] public float islandCameraDistance = 5f;
    [Tooltip("人が少ない時に寄る、いちばん近い距離（m）")][Min(0.8f)] public float islandCameraNear = 2.2f;
    [Tooltip("中継の時に左上に出す文字")] public string islandLabel = "LIVE　現地から応援中！";

    [Header("カメラ中継（激突の間、画面の上にテレビ中継のような小さな画面が出て、いろんな角度から映す。▶ Relay を開くと、使う・確率・毎回出す）")]
    public Extra relay = new Extra { chance = 0.2f };
    [Tooltip("映す角度を切りかえる秒数")][Min(0.5f)] public float relaySwitchSec = 1.6f;
    [Tooltip("小さな画面の幅（画面の高さを 400 とした値）")][Range(80f, 400f)] public float relayWidth = 190f;
    [Tooltip("小さな画面の、上からの位置（画面の高さを 400 とした値）")] public float relayTop = 12f;
    [Tooltip("左上に出す文字")] public string relayLabel = "LIVE";

    [Header("応援キャラのカットイン（がんばれコール・元気を送るの時に、観客が画面に割りこんで応援し、その人たちの応援の声を一斉に流す）")]
    [Tooltip("オン：観客のカットインを出す。オフ：前の、文字のふきだしだけ")] public bool fanCutIn = true;
    [Tooltip("カットインに出る人数（この間でランダム。観客が少なければ、いる人数まで）")] public Vector2Int fanCount = new Vector2Int(2, 4);
    [Tooltip("オン：がんばれコールの時、カットインといっしょに文字のふきだしも出す")] public bool cheerBubbles = false;
    [Tooltip("応援の声の大きさ（一斉に流すので、少し小さめ）")][Range(0f, 1f)] public float fanVoiceVolume = 0.7f;
    [Tooltip("オン：応援の声を録っていない人は、叫びの声の出だしを代わりに流す")] public bool shoutAsCheer = true;
    [Tooltip("叫びの声を代わりにする時に、流す長さ（秒）")][Min(0.3f)] public float shoutCheerSec = 1.5f;
    [Tooltip("元気を送るの時に、カットインを出しておく秒数（その後は、玉が大きくなるのを見せる）")][Min(0.5f)] public float genkiFanSec = 1.8f;

    [Header("がんばれコール（激突の「気合」の前に、みんなが押されている方を応援する。▶ Cheer を開くと、使う・確率・毎回出す）")]
    public Extra cheer = new Extra { chance = 0.2f };
    [Tooltip("がんばれコールを見せる秒数")][Min(0.5f)] public float cheerSec = 2.6f;
    [Tooltip("応援された人の合計に足す点数（覚醒と同じく、勝ち負けは変えない範囲で）")][Min(0)] public int cheerBonus = 3;
    [Tooltip("上に大きく出す文字")] public string cheerTitle = "みんなのがんばれコール！";
    [Tooltip("下に出す文字（{0} が名前、{1} が足した点数）")] public string cheerSub = "{0} に声援が届いた！ ＋{1}";
    [Tooltip("画面と観客のふきだしに出る声援（{0} が名前になる）")]
    public string[] cheerWords = { "がんばれー！", "いけー！", "まけるなー！", "{0}ー！", "ファイトー！", "まだいける！", "おしかえせー！", "ふんばれー！" };

    [Header("元気を送る（激突の「運」の前に、みんなの光が押されている方の頭の上に集まって大きな玉になり、激突に投げこむ。▶ Genki を開くと、使う・確率・毎回出す）")]
    public Extra genki = new Extra { chance = 0.09f };
    [Tooltip("光を集める秒数（この後、玉を投げる）")][Min(1f)] public float genkiSec = 3.5f;
    [Tooltip("元気を受けた人の合計に足す点数（覚醒と同じく、勝ち負けは変えない範囲で）")][Min(0)] public int genkiBonus = 7;
    [Tooltip("集まった玉の、いちばん大きい時の大きさ")][Min(0.2f)] public float genkiSize = 1.4f;
    [Tooltip("頭のてっぺんから、玉までの高さ（m）")][Min(0f)] public float genkiHeight = 1.1f;
    [Tooltip("画面のはしから飛んでくる光の数（観客の光とは別。みんなの分）")][Range(0, 120)] public int genkiLights = 60;
    [Tooltip("上に大きく出す文字")] public string genkiTitle = "みんな、元気を分けてくれ！";
    [Tooltip("下に出す文字（{0} が名前、{1} が足した点数）")] public string genkiSub = "{0} にみんなの元気が集まった！ ＋{1}";

    [Header("謎の封印（激突の「レベル」の前に、押されている方の体の魔法陣が割れ、カットインで封印が解けて大きなオーラをまとう。▶ Seal を開くと、使う・確率・毎回出す）")]
    public Extra seal = new Extra { chance = 0.09f };
    [Tooltip("魔法陣を見せて割れるまでの秒数")][Min(0.5f)] public float sealSec = 1.4f;
    [Tooltip("割れた後のカットインの秒数")][Min(0.5f)] public float sealCutSec = 1.6f;
    [Tooltip("封印が解けた人の合計に足す点数（覚醒と同じく、勝ち負けは変えない範囲で）")][Min(0)] public int sealBonus = 4;
    [Tooltip("カットインの大きな文字")] public string sealText = "封印解放！！";
    [Tooltip("カットインの小さな文字（{0} が名前、{1} が足した点数）")] public string sealSub = "{0} の謎の封印が解けた！ ＋{1}";
    [Header("オーラ（ふつうは無し。演出で点数を足した人だけが、体の周りにオーラをまとう。足した点数が多いほど大きい）")]
    [Tooltip("オン：演出で点数を足した人にオーラを出す。オフ：オーラを出さない")] public bool aura = true;
    [Tooltip("オーラの元の大きさ（これに、足した点数の分が足される）")][Min(0.2f)] public float auraBase = 0.6f;
    [Tooltip("足した点数 1 点ごとに大きくなる量（例：0.07 なら、＋5 で 0.35 大きくなる）")][Min(0f)] public float auraPerPoint = 0.07f;
    [Tooltip("オーラのいちばん大きい大きさ")][Min(0.2f)] public float auraMax = 2.2f;

    [Header("押し合いの効果（激突の間ずっと、ぶつかっている所に左右の色の光・火花・衝撃の輪・稲妻・舞い上がる石を出す）")]
    [Tooltip("オン：押し合いの効果を出す（オフで前の見た目）")] public bool clashFx = true;

    [Header("アニメ調の爆発（吹き飛ぶ時に、火の玉・煙・星の火花・集中線・「ドカーン！」を出す）")]
    [Tooltip("オン：吹き飛ぶ時に爆発を出す（観客・負けた人）")] public bool boom = true;
    [Tooltip("爆発の大きさの倍率")][Min(0.1f)] public float boomScale = 1f;
    [Tooltip("オン：「ドカーン！」などの文字も出す")] public bool boomWord = true;

    [Header("覚醒カットイン（激突の「運」の前に、押されている方が覚醒する。▶ Awaken を開くと、使う・確率・毎回出す）")]
    public Extra awaken = new Extra { chance = 0.2f };
    [Tooltip("顔に寄ってカットインを見せる秒数。そのあと全身を映して、叫びの続きを流す")][Min(0.3f)] public float awakenSec = 1.8f;
    [Tooltip("オン：覚醒の時に、その人の叫び（声と動き）をもう一度流す")] public bool awakenReplay = true;
    [Tooltip("大きく出す文字")] public string awakenText = "覚醒！！";
    [Tooltip("帯の下に小さく出す文字（{0} が名前になる）")] public string awakenSub = "{0} の叫びが限界を超えた！";
    [Tooltip("覚醒した後、ぶつかっている光が大きくなる倍率")][Min(1f)] public float awakenGlow = 1.6f;
    [Tooltip("覚醒した人の合計に足す点数。サーバーが決めた勝ち負け（戦いのキロクの文も）とずれないよう、負ける人には、勝つ人を超えない分だけ足す")]
    [Min(0)] public int awakenBonus = 5;

    static BattleExtrasSettings loaded;

    /// <summary>Resources の設定。無ければ、ここに書いた初めの値で動く</summary>
    public static BattleExtrasSettings Current
    {
        get
        {
            if (loaded == null) loaded = Resources.Load<BattleExtrasSettings>("BattleExtrasSettings");
            if (loaded == null) loaded = CreateInstance<BattleExtrasSettings>();
            return loaded;
        }
    }
}

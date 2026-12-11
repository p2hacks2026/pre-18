using UnityEngine;

// 担当：らいと。バトルの文字と暗転。
// shortcut: OnGUI の仮の見た目。全体UI（イハ）が決まったら、このファイルだけ差し替える
[RequireComponent(typeof(BattleDirector))]
public class BattleView : MonoBehaviour
{
    BattleDirector director;

    void Awake()
    {
        director = GetComponent<BattleDirector>();
        Screen.orientation = ScreenOrientation.LandscapeLeft;
    }

    void OnGUI()
    {
        // 暗転と光は、画面いっぱいに描く
        GUI.matrix = Matrix4x4.identity;
        var full = new Rect(0, 0, Screen.width, Screen.height);

        if (director.Black > 0f)
        {
            GUI.color = new Color(0, 0, 0, director.Black);
            GUI.DrawTexture(full, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        if (director.Flash > 0f)
        {
            GUI.color = new Color(1, 1, 1, director.Flash);
            GUI.DrawTexture(full, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // 文字とボタンは、切り欠きを避けた範囲に、高さを 400 として描く（safeArea は左下が原点）
        var safe = Screen.safeArea;
        float scale = safe.height / 400f;
        GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax, 0), Quaternion.identity, new Vector3(scale, scale, 1));
        float width = safe.width / scale;

        var title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        bool dark = director.Black > 0f;
        bool result = director.Step == 4;
        title.fontSize = dark ? 160 : 44;
        // 技名だけ、声の特徴に合わせたフォントにする
        var font = director.Shouting == null ? null : Resources.Load<Font>(MoveFont(director.Shouting.trait));
        if (font != null) { title.font = font; title.fontStyle = FontStyle.Normal; }
        var titleRect = dark ? new Rect(0, 100, width, 200) : new Rect(0, result ? 10 : 310, width, 70);
        GUI.Label(titleRect, director.Title, title);
        GUI.Label(new Rect(20, 15, 300, 40), director.Caption, new GUIStyle(GUI.skin.label) { fontSize = 26 });

        if (director.Step > 0)
        {
            Score(new Rect(20, 65, 170, 195), director.Battle.me);
            Score(new Rect(width - 190, 65, 170, 195), director.Battle.opponent);
        }
        if (result)
        {
            var story = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = 18 };
            GUI.Box(new Rect(20, 268, width - 40, 126), "戦いのキロク\n" + director.Battle.story, story);
        }

        if (!director.Finished) return;
        GUI.skin.button.fontSize = 20;
        if (GUI.Button(new Rect(width - 170, 15, 150, 45), "もう一度")) director.Replay();
        if (director.HasNext && GUI.Button(new Rect(20, 15, 150, 45), "次へ")) director.Next();
        else if (!director.HasNext && director.CanClose && GUI.Button(new Rect(20, 15, 150, 45), "とじる")) director.Close();
    }

    // CLAUDE.md の対応表。trait が無い・知らない値は normal（Potta One）
    public static string MoveFont(string trait) => "Fonts/" + (trait switch
    {
        "loud" => "DelaGothicOne",
        "quiet" => "HachiMaruPop",
        "high" => "MochiyPopOne",
        "low" => "ReggaeOne",
        _ => "PottaOne",
    }) + "-Regular";

    // レベルとランクは、ここ（対戦結果）で初めて見せる
    void Score(Rect area, BattleData.Fighter f)
    {
        int step = director.Step;
        var text = $"{f.name}\nレベル {f.level}（{f.rank}）";
        if (step >= 2) text += $"\n＋気合 {f.spirit}";
        if (step >= 3) text += $"\n運 {f.luck:+0;-0;0}\n<size=34><b>{f.total}</b></size>";
        GUI.Box(area, text, new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperCenter, fontSize = 22, richText = true });
    }
}

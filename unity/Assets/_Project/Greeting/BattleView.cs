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
        // 横向き：高さを 400 として描く
        float scale = Screen.height / 400f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        float width = Screen.width / scale;

        if (director.Black > 0f)
        {
            GUI.color = new Color(0, 0, 0, director.Black);
            GUI.DrawTexture(new Rect(0, 0, width, 400), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        if (director.Flash > 0f)
        {
            GUI.color = new Color(1, 1, 1, director.Flash);
            GUI.DrawTexture(new Rect(0, 0, width, 400), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        var title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        bool dark = director.Black > 0f;
        bool result = director.Step == 4;
        title.fontSize = dark ? 160 : 44;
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

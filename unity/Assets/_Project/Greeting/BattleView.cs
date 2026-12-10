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

        var title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        title.fontSize = director.Black > 0f ? 160 : 44;
        GUI.Label(director.Black > 0f ? new Rect(0, 100, width, 200) : new Rect(0, 310, width, 70), director.Title, title);
        GUI.Label(new Rect(20, 15, 300, 40), director.Caption, new GUIStyle(GUI.skin.label) { fontSize = 26 });

        GUI.skin.button.fontSize = 20;
        if (director.Finished && GUI.Button(new Rect(width - 170, 20, 150, 50), "もう一度")) director.Replay();
    }
}

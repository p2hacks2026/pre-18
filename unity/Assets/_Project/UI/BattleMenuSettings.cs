using UnityEngine;

// 担当：イハ。広場の丸いメニューボタンの「位置」と「大きさ」。
// Project の Assets/_Project/UI/Resources/BattleMenuSettings をクリックすると、右の Inspector で変えられる。
// 遊んでいる間に変えても、すぐ画面に出る（遊ぶのを止めても、ここで変えた数字は残る）。
// 座標は「画面の高さを 400、左上を (0, 0)」とした値（BattleMenu と同じ）。
[CreateAssetMenu(fileName = "BattleMenuSettings", menuName = "Battle/Menu Settings")]
public class BattleMenuSettings : ScriptableObject
{
    [Tooltip("丸ボタンの中心の位置（左上が 0,0。画面の高さ = 400）。x を大きくすると右へ、y を大きくすると下へ")]
    public Vector2 center = new Vector2(52, 52);

    [Tooltip("丸ボタンの直径（画面の高さ = 400 のときの大きさ）")]
    [Range(30, 160)] public float size = 72;

    [Tooltip("ボタンの絵（Resources フォルダの画像）。空なら、前の黒い丸に「≡」")]
    public Texture2D icon;
}
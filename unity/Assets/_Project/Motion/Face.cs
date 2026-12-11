using System;

// 担当：らいと。顔のパーツの番号と位置。サーバーには avatar(JSON) として保存する。
// 位置は「何回ずらしたか」。x は目・眉なら左右の間隔、口なら左右の位置。y は上下。
[Serializable]
public class Face
{
    public const int Eyes = 10, Brows = 5, Mouths = 13; // 画像の枚数
    public const int MaxStep = 4;      // ずらせる回数の上限
    public const float Step = 0.015f;   // 1回でずらす距離（キャラの中の長さ）

    public int eye = 8, brow = 0, mouth = 8; // 初期値はモデルに最初から付いている顔
    public int eyeX, eyeY, browX, browY, mouthX, mouthY;
}

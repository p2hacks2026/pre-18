using System.Collections.Generic;
using UnityEngine;

// 担当：イハ。画面が割れたように見せるガラスのひび（OnGUI 用）。BattleNotice で使う。
// Break でひびを作って、Draw で毎フレーム描く。座標は画面の高さを 400 にした値。
public class ScreenCrack
{
    const int Lines = 11;   // まん中から外へ走るひびの本数
    const int Steps = 7;    // 1 本が折れ曲がる回数

    struct Line
    {
        public Vector2 from, to;
        public float width;
    }

    readonly List<Line> lines = new List<Line>();
    readonly System.Random random = new System.Random();

    public void Break(float screenWidth)
    {
        lines.Clear();
        var center = new Vector2(screenWidth * 0.64f, 150f);

        for (int i = 0; i < Lines; i++)
        {
            float angle = (i + Rand() * 0.6f) / Lines * Mathf.PI * 2f;
            AddCrack(center, angle);
        }

        // 当たったところのまわりに、くもの巣みたいな輪を 2 つ
        for (int ring = 1; ring <= 2; ring++)
        {
            for (int i = 0; i < 9; i++)
            {
                float r = ring * 22f + Rand() * 8f;
                Add(center + Dir(i / 9f * Mathf.PI * 2f) * r, center + Dir((i + 1) / 9f * Mathf.PI * 2f) * r, 1.4f);
            }
        }
    }

    // 向きを少しずつずらしながら外へのばす。先にいくほど細く、たまに枝分かれ
    void AddCrack(Vector2 at, float angle)
    {
        float width = 3.2f;
        for (int i = 0; i < Steps; i++)
        {
            angle += (Rand() - 0.5f) * 0.6f;
            var next = at + Dir(angle) * (25f + Rand() * 45f);
            Add(at, next, width);

            if (Rand() < 0.35f)
            {
                float branch = angle + (Rand() < 0.5f ? 0.7f : -0.7f);
                Add(next, next + Dir(branch) * (20f + Rand() * 30f), width * 0.6f);
            }
            at = next;
            width = Mathf.Max(1f, width * 0.8f);
        }
    }

    public void Draw(float time, float endTime)
    {
        int count = Mathf.CeilToInt(lines.Count * Mathf.Clamp01(time / 0.12f));   // 0.12 秒で全部走る
        float alpha = Mathf.Clamp01((endTime - time) / 0.3f);                       // 最後に消える
        var matrix = GUI.matrix;

        for (int i = 0; i < count; i++)
        {
            var line = lines[i];
            Vector2 d = line.to - line.from;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

            // 線の始まりを原点にして回せば、横長の四角が斜めの線になる
            GUI.matrix = matrix * Matrix4x4.TRS(line.from, Quaternion.Euler(0, 0, angle), Vector3.one);
            BattleNotice.Fill(new Rect(0, -line.width, d.magnitude, line.width * 2), new Color(0, 0, 0, 0.55f * alpha));
            BattleNotice.Fill(new Rect(0, -line.width * 0.35f, d.magnitude, line.width * 0.7f), new Color(1, 1, 1, 0.95f * alpha));
        }
        GUI.matrix = matrix;
    }

    void Add(Vector2 from, Vector2 to, float width) => lines.Add(new Line { from = from, to = to, width = width });

    float Rand() => (float)random.NextDouble();

    static Vector2 Dir(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
}

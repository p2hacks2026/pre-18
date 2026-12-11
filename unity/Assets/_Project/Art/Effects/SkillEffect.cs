using UnityEngine;

// 担当：るか。技の見た目（弾 bullet・ビーム beam・衝撃波 wave）。
// 使い方は Greeting/BattleEffect と同じ：new して、毎フレーム Charge か Fire を呼び、終わったら Destroy。
// 中身は SkillEffectBody。調整は Art/Resources/Effects/SkillEffectSettings を Inspector で開く。
public class SkillEffect
{
    readonly SkillEffectBody body;

    // material は BattleEffect と引数をそろえるためだけに受け取る（見た目は自前の Shader を使う）
    public SkillEffect(string kind, Material material, Color color) => body = SkillEffectBody.Create(kind, color);

    // 手元の光（ためている間）。size が 0 なら何も出さない
    public void Charge(Vector3 at, float size)
    {
        if (body != null) body.Charge(at, size);
    }

    // from から先端 tip まで撃つ
    public void Fire(Vector3 from, Vector3 tip)
    {
        if (body != null) body.Fire(from, tip);
    }

    // すぐには消えず、薄れてから消える
    public void Destroy()
    {
        if (body != null) body.Release();
    }
}

using System;
using UnityEngine;

// 担当：るか。エフェクトの調整値。Play 中に Inspector で変えると、その場で反映されて保存も残る。
public class SkillEffectSettings : ScriptableObject
{
    [Serializable]
    public class Style
    {
        [Tooltip("太さ・大きさ")] [Range(0.3f, 2.5f)] public float thickness = 1f;
        [Tooltip("発光の強さ（大きいほど白く明るい）")] [Range(0.3f, 3f)] public float intensity = 1.2f;
        [Tooltip("模様が流れる速さ")] [Range(0f, 4f)] public float scrollSpeed = 1f;
        [Tooltip("粒の量（重いときは減らす）")] [Range(0f, 3f)] public float particleAmount = 1f;
        [Tooltip("粒の大きさ")] [Range(0.3f, 3f)] public float particleSize = 1f;
        [Tooltip("脈打ちの強さ")] [Range(0f, 3f)] public float pulse = 1f;
    }

    [Tooltip("弾")] public Style bullet = new Style();
    [Tooltip("ビーム")] public Style beam = new Style();
    [Tooltip("衝撃波")] public Style wave = new Style();
    [Tooltip("消えるまでの秒数")] [Range(0.05f, 1f)] public float fadeSeconds = 0.35f;
}

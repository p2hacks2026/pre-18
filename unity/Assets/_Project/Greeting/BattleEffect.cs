using System.Collections.Generic;
using UnityEngine;

// 担当：らいと。技の見た目。
// shortcut: 球と円柱の仮の形。るかの 弾・ビーム・衝撃波 ができたら、このファイルだけ差し替える
public class BattleEffect
{
    const int Pieces = 5;
    readonly string kind;   // "bullet" / "beam" / "wave"
    readonly GameObject root = new GameObject("Effect");
    readonly List<Transform> pieces = new List<Transform>();
    readonly Transform head;

    public BattleEffect(string kind, Material material, Color color)
    {
        this.kind = kind;
        head = Make(PrimitiveType.Sphere, material, Color.Lerp(color, Color.white, 0.5f));
        if (kind == "beam") pieces.Add(Make(PrimitiveType.Cylinder, material, color));
        else for (int i = 0; i < Pieces; i++) pieces.Add(Make(PrimitiveType.Sphere, material, color));
    }

    Transform Make(PrimitiveType type, Material material, Color color)
    {
        var go = GameObject.CreatePrimitive(type);
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(root.transform);
        var renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        renderer.SetPropertyBlock(block);
        return go.transform;
    }

    // 手元の光（ためている間）
    public void Charge(Vector3 at, float size)
    {
        head.position = at;
        head.localScale = Vector3.one * size * (1f + 0.15f * Mathf.Sin(Time.time * 30f));
        foreach (var p in pieces) p.localScale = Vector3.zero;
    }

    // from から先端 tip まで撃つ
    public void Fire(Vector3 from, Vector3 tip)
    {
        var path = tip - from;
        head.position = tip;
        head.localScale = Vector3.one * (0.4f + 0.06f * Mathf.Sin(Time.time * 40f));
        if (kind == "beam")
        {
            var beam = pieces[0];
            beam.position = from + path * 0.5f;
            beam.rotation = Quaternion.FromToRotation(Vector3.up, path);
            float width = 0.22f + 0.04f * Mathf.Sin(Time.time * 50f);
            beam.localScale = new Vector3(width, path.magnitude * 0.5f, width);
            return;
        }
        for (int i = 0; i < pieces.Count; i++)
        {
            float t = Mathf.Repeat(Time.time * 2f + (float)i / pieces.Count, 1f); // from → tip へ流れる
            pieces[i].position = from + path * t;
            pieces[i].localScale = kind == "wave"
                ? new Vector3(0.07f, 0.3f + 0.7f * t, 0.3f + 0.7f * t)   // 広がる輪
                : Vector3.one * 0.22f;                                    // 連射する弾
        }
    }

    public void Destroy() => Object.Destroy(root);
}

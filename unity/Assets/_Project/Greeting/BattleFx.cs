using UnityEngine;
using UnityEngine.Rendering;

// 担当：イハ。爆発・オーラで使う、光る球と粒の作り方（るかの技の見た目と同じシェーダーを借りる。シェーダーは変えない）。
public static class BattleFx
{
    static Mesh sphere;

    public static Mesh Sphere
    {
        get
        {
            if (sphere == null)
            {
                var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere = temp.GetComponent<MeshFilter>().sharedMesh;
                Object.Destroy(temp);
            }
            return sphere;
        }
    }

    /// <summary>光る球（SkillEffectGlow）。soft はふちのぼかし、noise は模様の量</summary>
    public static MeshRenderer Ball(Transform parent, Color c, bool additive, float soft, float noise, int order = 0)
    {
        var go = new GameObject("Ball", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = Sphere;
        var shader = Resources.Load<Shader>("Effects/SkillEffectGlow");
        var material = shader != null ? new Material(shader) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetColor("_Color", c);
        material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        material.SetFloat("_Soft", soft);
        material.SetFloat("_Noise", noise);
        material.renderQueue = 3000 + order;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return renderer;
    }

    public static void SetColor(MeshRenderer ball, Color c) => ball.sharedMaterial.SetColor("_Color", c);

    /// <summary>粒（SkillEffectParticle）。star が大きいほど星形。出すのは Emit だけ</summary>
    public static ParticleSystem Particles(Transform parent, bool additive, float star, int max, float gravity, bool stretch)
    {
        var go = new GameObject("Particles", typeof(ParticleSystem));
        go.transform.SetParent(parent, false);
        var system = go.GetComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        main.gravityModifier = gravity;
        main.playOnAwake = false;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;
        var overColor = system.colorOverLifetime;
        overColor.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        overColor.color = fade;
        var overSize = system.sizeOverLifetime;
        overSize.enabled = true;
        overSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        var shader = Resources.Load<Shader>("Effects/SkillEffectParticle");
        var material = shader != null ? new Material(shader) : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        material.SetFloat("_Star", star);
        material.renderQueue = 3100;
        renderer.sharedMaterial = material;
        if (stretch)
        {
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.08f;
            renderer.lengthScale = 1.5f;
        }
        system.Play();
        return system;
    }

    public static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float size, float life, Color c)
    {
        system.Emit(new ParticleSystem.EmitParams { position = position, velocity = velocity, startSize = size, startLifetime = life, startColor = c }, 1);
    }
}

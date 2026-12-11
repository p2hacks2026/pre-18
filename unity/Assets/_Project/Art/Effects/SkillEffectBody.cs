using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 担当：るか。SkillEffect の中身。直接は使わず、SkillEffect から呼ぶ。
// 流れ：ためる（光と粒が集まる）→ 発射の閃光 → 持続 → 届いた所で弾ける → 薄れて消える
public class SkillEffectBody : MonoBehaviour
{
    enum Mode { Idle, Charge, Fire }

    const int Shots = 6, Rings = 5, Domes = 3, HelixPoints = 48;

    // 1枚の光（メッシュか線）と、そのマテリアル
    class Layer
    {
        public Transform transform;
        public Material material;
        public float intensity = 1f;
        public Vector2 scroll;

        public void Show(Vector3 at, Quaternion rotation, Vector3 scale)
        {
            transform.SetPositionAndRotation(at, rotation);
            transform.localScale = scale;
            transform.gameObject.SetActive(true);
        }

        public void Show(Vector3 at, float size) => Show(at, Quaternion.identity, Vector3.one * size);
    }

    string kind;
    Color color, bright;
    SkillEffectSettings settings;
    SkillEffectSettings.Style style;

    readonly List<Layer> layers = new List<Layer>();
    readonly List<Material> particleMaterials = new List<Material>();
    Layer orbCore, orbGlow, flash, muzzleFlash, shock, tubeCore, tubeBody, tubeOuter;
    Layer[] shotCores, shotGlows, shotTails, rings, domes;
    LineRenderer[] helix;
    Layer[] helixLayers;
    ParticleSystem dust, sparks, chips;

    Mode mode;
    Vector3 from, tip, lastTip;
    float chargeSize, launchTime, impactTime = -10f, releaseTime = -1f;
    bool impacted;
    float chargeCount, pathCount, tipCount;

    static Mesh sphereMesh, tubeMesh, thinRing, thickRing;

    public static SkillEffectBody Create(string kind, Color color)
    {
        var body = new GameObject("SkillEffect").AddComponent<SkillEffectBody>();
        body.Build(kind == "beam" || kind == "wave" ? kind : "bullet", color);
        return body;
    }

    public void Charge(Vector3 at, float size)
    {
        mode = Mode.Charge;
        from = at;
        chargeSize = size;
    }

    public void Fire(Vector3 start, Vector3 end)
    {
        from = start;
        tip = end;
        if (mode == Mode.Fire) return;
        mode = Mode.Fire;
        launchTime = Time.time;
        impacted = false;
        lastTip = end;
        Burst(start, Direction(), 24, 3.5f); // 発射口の火花
    }

    public void Release()
    {
        if (releaseTime >= 0f) return;
        releaseTime = Time.time;
        Destroy(gameObject, settings.fadeSeconds + 1.2f); // 残った粒が消えるまで待つ
    }

    // ---- 組み立て ----

    void Build(string effectKind, Color effectColor)
    {
        kind = effectKind;
        color = effectColor;
        bright = Color.Lerp(effectColor, Color.white, 0.75f);
        settings = Resources.Load<SkillEffectSettings>("Effects/SkillEffectSettings");
        if (settings == null) settings = ScriptableObject.CreateInstance<SkillEffectSettings>();
        style = kind == "beam" ? settings.beam : kind == "wave" ? settings.wave : settings.bullet;
        BuildMeshes();

        // 引数：色, 濃さ, 加算か, ふちのぼかし, 模様の量
        orbCore = Glow(sphereMesh, bright, 1f, false, 0.4f, 0f);
        orbGlow = Glow(sphereMesh, color, 0.9f, false, 1.6f, 0.6f, new Vector2(1.5f, 2f));
        flash = Glow(sphereMesh, bright, 1f, true, 2.5f, 0f);
        muzzleFlash = Glow(sphereMesh, bright, 1f, true, 2f, 0f);
        shock = Glow(thinRing, bright, 1f, false, 0f, 0f);

        if (kind == "bullet")
        {
            shotCores = Many(Shots, () => Glow(sphereMesh, bright, 1f, false, 0.4f, 0f));
            shotGlows = Many(Shots, () => Glow(sphereMesh, color, 0.85f, false, 1.5f, 0f));
            shotTails = Many(Shots, () => Glow(sphereMesh, color, 0.8f, true, 1.5f, 0.7f, new Vector2(2f, 3f)));
        }
        else if (kind == "beam")
        {
            tubeOuter = Glow(tubeMesh, color, 0.6f, true, 2f, 0.7f, new Vector2(0f, 3f), 0.35f);
            tubeBody = Glow(tubeMesh, color, 0.95f, false, 0.7f, 0.55f, new Vector2(1f, 5f), 0.12f);
            tubeCore = Glow(tubeMesh, bright, 1f, false, 0.5f, 0.15f, new Vector2(0f, 7f));
            rings = Many(Rings, () => Glow(thinRing, bright, 0.9f, false, 0f, 0f));
            helix = new LineRenderer[2];
            helixLayers = new Layer[2];
            for (int i = 0; i < helix.Length; i++) helix[i] = Line(i == 0 ? bright : color, out helixLayers[i]);
        }
        else
        {
            rings = Many(Rings, () => Glow(thickRing, color, 0.95f, false, 0.5f, 0.35f, new Vector2(1f, 3f), 0.05f));
            domes = Many(Domes, () => Glow(sphereMesh, color, 0.9f, false, -1.8f, 0.45f, new Vector2(1f, 1f)));
        }

        var additive = Particle(true, 1f);
        var solid = Particle(false, 0.4f);
        dust = Particles("Dust", additive, 600, 0f, false);
        sparks = Particles("Sparks", solid, 300, 0f, true);
        chips = Particles("Chips", additive, 200, 0.7f, false);
        HideAll();
    }

    static Layer[] Many(int count, System.Func<Layer> make)
    {
        var result = new Layer[count];
        for (int i = 0; i < count; i++) result[i] = make();
        return result;
    }

    Material Glowing(Color c, float alpha, bool additive, float soft, float noise)
    {
        var material = new Material(Resources.Load<Shader>("Effects/SkillEffectGlow"));
        material.SetColor("_Color", new Color(c.r, c.g, c.b, alpha));
        material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        material.SetFloat("_Soft", soft);
        material.SetFloat("_Noise", noise);
        return material;
    }

    Layer Glow(Mesh mesh, Color c, float alpha, bool additive, float soft, float noise, Vector2 flow = default, float wobble = 0f)
    {
        var go = new GameObject("Layer", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(transform);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var material = Glowing(c, alpha, additive, soft, noise);
        material.SetFloat("_Wobble", wobble);
        material.renderQueue = 3000 + layers.Count; // 後から作った層を手前に描く
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        var layer = new Layer { transform = go.transform, material = material, scroll = flow };
        layers.Add(layer);
        return layer;
    }

    LineRenderer Line(Color c, out Layer layer)
    {
        var go = new GameObject("Helix", typeof(LineRenderer));
        go.transform.SetParent(transform);
        var line = go.GetComponent<LineRenderer>();
        var material = Glowing(c, 1f, false, 0f, 0f);
        material.SetFloat("_Edge", 0.6f);
        material.renderQueue = 3000 + layers.Count;
        line.sharedMaterial = material;
        line.positionCount = HelixPoints;
        layer = new Layer { transform = go.transform, material = material };
        layers.Add(layer);
        return line;
    }

    Material Particle(bool additive, float star)
    {
        var material = new Material(Resources.Load<Shader>("Effects/SkillEffectParticle"));
        material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        material.SetFloat("_Star", star);
        material.renderQueue = 3100;
        particleMaterials.Add(material);
        return material;
    }

    ParticleSystem Particles(string label, Material material, int max, float gravity, bool stretch)
    {
        var go = new GameObject(label, typeof(ParticleSystem));
        go.transform.SetParent(transform);
        var system = go.GetComponent<ParticleSystem>();

        var main = system.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        main.gravityModifier = gravity;
        var emission = system.emission;
        emission.enabled = false; // 出すのは Emit だけ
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

    // ---- 粒 ----

    static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float size, float life, Color c)
    {
        var p = new ParticleSystem.EmitParams
        {
            position = position,
            velocity = velocity,
            startSize = size,
            startLifetime = life,
            startColor = c,
        };
        system.Emit(p, 1);
    }

    // 毎秒 rate 個になるように、このフレームで出す数を返す
    int Count(ref float stock, float rate)
    {
        stock += rate * style.particleAmount * Time.deltaTime;
        int n = (int)stock;
        stock -= n;
        return n;
    }

    // 小さい粒が多く、たまに大きい粒
    float Grain() => style.particleSize * (Random.value < 0.12f ? Random.Range(0.14f, 0.24f) : Random.Range(0.03f, 0.08f));

    Color Tone() => Color.Lerp(color, Color.white, Random.value * Random.value);

    void Burst(Vector3 at, Vector3 forward, int count, float speed)
    {
        count = Mathf.RoundToInt(count * style.particleAmount);
        for (int i = 0; i < count; i++)
        {
            var v = (Random.onUnitSphere + forward * 0.4f) * speed * Random.Range(0.3f, 1f);
            Emit(sparks, at, v, Grain() * 0.8f, Random.Range(0.15f, 0.45f), Tone());
            Emit(dust, at, v * 0.35f, Grain(), Random.Range(0.3f, 0.8f), Tone());
            if (i % 3 == 0) Emit(chips, at, v * 0.6f + Vector3.up, Grain(), Random.Range(0.4f, 0.9f), Tone());
        }
    }

    // ---- 毎フレーム ----

    Vector3 Direction()
    {
        var path = tip - from;
        return path.sqrMagnitude > 0.0001f ? path.normalized : Vector3.right;
    }

    void HideAll()
    {
        foreach (var layer in layers) layer.transform.gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        // Play 中にスクリプトが読み直されると中身が消えるので、片付ける
        if (settings == null) { Destroy(gameObject); return; }

        float fade = releaseTime < 0f ? 1f : Mathf.Clamp01(1f - (Time.time - releaseTime) / settings.fadeSeconds);
        HideAll();
        if (fade > 0f)
        {
            bool alive = releaseTime < 0f;
            if (mode == Mode.Charge) DrawCharge(fade, alive);
            else if (mode == Mode.Fire) DrawFire(fade, alive);
        }

        foreach (var layer in layers)
        {
            layer.material.SetFloat("_Fade", fade);
            layer.material.SetFloat("_Intensity", layer.intensity * style.intensity);
            layer.material.SetVector("_Scroll", layer.scroll * style.scrollSpeed);
        }
    }

    float Pulse(float speed, float amount) => 1f + amount * style.pulse * Mathf.Sin(Time.time * speed);

    // 輪の穴の向きを axis に。真横から見ても線にならないよう、少しカメラ側に傾ける
    static Quaternion Facing(Vector3 axis)
    {
        var cam = Camera.main;
        if (cam != null)
        {
            var look = cam.transform.forward;
            axis = Vector3.Slerp(axis, Vector3.Dot(axis, look) < 0f ? -look : look, 0.3f);
        }
        return Quaternion.LookRotation(axis);
    }

    void Orb(Vector3 at, float size, float fade)
    {
        size *= style.thickness * fade;
        orbCore.Show(at, size * 0.65f);
        orbGlow.scroll = new Vector2(0.6f, 2.5f);
        orbGlow.Show(at, Quaternion.Euler(Time.time * 90f, Time.time * 140f, 0f), Vector3.one * size * 1.35f * Pulse(28f, 0.08f));
        flash.intensity = 0.8f;
        flash.Show(at, size * 2.4f * Pulse(17f, 0.1f));
    }

    void DrawCharge(float fade, bool alive)
    {
        if (chargeSize <= 0f) return;
        var at = from;
        if (kind == "beam") at += Random.insideUnitSphere * chargeSize * 0.05f * style.pulse;
        Orb(at, chargeSize * (kind == "wave" ? 0.7f : 1.1f) * Pulse(kind == "beam" ? 45f : 22f, 0.1f), fade);

        if (kind == "wave") // 輪が何重にも縮んで集まる
            for (int i = 0; i < 3; i++)
            {
                float t = Mathf.Repeat(Time.time * 1.4f + i / 3f, 1f);
                rings[i].Show(from, Facing(Vector3.right), Vector3.one * (1f - t) * (0.6f + chargeSize * 2.4f) * style.thickness);
            }

        if (!alive) return;
        // 周りから光が吸い込まれる
        int n = Count(ref chargeCount, (kind == "beam" ? 120f : 80f) * Mathf.Clamp01(chargeSize * 3f));
        for (int i = 0; i < n; i++)
        {
            var offset = Random.onUnitSphere * (0.35f + chargeSize * 1.6f) * Random.Range(0.6f, 1f);
            float life = Random.Range(0.2f, 0.45f);
            var system = kind == "beam" && i % 2 == 0 ? sparks : dust;
            Emit(system, from + offset, -offset / life, Grain(), life, Tone());
        }
    }

    void DrawFire(float fade, bool alive)
    {
        var dir = Direction();
        float length = Vector3.Distance(from, tip);
        float since = Time.time - launchTime;

        // 先端の動きが止まったら「届いた」
        float speed = Vector3.Distance(tip, lastTip) / Mathf.Max(Time.deltaTime, 0.0001f);
        lastTip = tip;
        if (alive && !impacted && since > 0.15f && length > 0.5f && speed < 1.6f)
        {
            impacted = true;
            impactTime = Time.time;
            Burst(tip, -dir, kind == "wave" ? 36 : 28, 3f);
        }

        if (kind == "bullet") DrawShots(dir, fade, alive);
        else if (kind == "beam") DrawBeam(dir, length, since, fade, alive);
        else DrawWave(dir, length, fade, alive);

        // 発射口の閃光（すぐ消える）。届いた後は先端で輪が広がる
        float muzzle = Mathf.Clamp01(1f - since / 0.25f);
        if (muzzle > 0f) muzzleFlash.Show(from, (0.5f + muzzle * 1.4f) * style.thickness * fade);
        float hit = (Time.time - impactTime) / 0.45f;
        if (hit >= 0f && hit < 1f)
        {
            float out01 = 1f - (1f - hit) * (1f - hit); // 速く開いて、ゆっくり止まる
            shock.material.SetColor("_Color", new Color(bright.r, bright.g, bright.b, 1f - hit));
            shock.Show(tip, Facing(dir), Vector3.one * (0.3f + 1.7f * out01) * style.thickness * fade);
        }

        if (impacted && alive)
        {
            int n = Count(ref tipCount, kind == "beam" ? 130f : 60f);
            for (int i = 0; i < n; i++)
            {
                var v = (Random.onUnitSphere - dir * 0.7f) * Random.Range(1f, 4f);
                Emit(i % 3 == 0 ? dust : sparks, tip, v, Grain() * 0.8f, Random.Range(0.15f, 0.5f), Tone());
            }
        }
    }

    // 弾：丸い玉と尾が、次々に飛ぶ
    void DrawShots(Vector3 dir, float fade, bool alive)
    {
        var side = Vector3.Cross(dir, Vector3.forward).normalized;
        var look = Quaternion.LookRotation(dir);
        for (int i = 0; i < Shots; i++)
        {
            float t = Mathf.Repeat(Time.time * 2.4f * Mathf.Max(0.2f, style.scrollSpeed) + (float)i / Shots, 1f);
            float spread = Mathf.Sin(t * Mathf.PI) * 0.16f;
            var at = Vector3.Lerp(from, tip, t) + (side * Mathf.Sin(i * 2.4f) + Vector3.forward * Mathf.Cos(i * 2.4f)) * spread;
            float size = (0.15f + 0.13f * t) * style.thickness * fade * Pulse(40f, 0.08f);
            float tail = Mathf.Min(size * 4f, Vector3.Distance(from, at));

            shotCores[i].Show(at, size * 0.8f);
            shotGlows[i].Show(at, size * 1.5f);
            shotTails[i].scroll = new Vector2(0f, 5f);
            shotTails[i].Show(at - dir * tail * 0.5f, look, new Vector3(size, size, tail));

            if (alive && Random.value < 0.35f * style.particleAmount)
                Emit(dust, at, -dir * Random.Range(0.3f, 1.2f) + Random.insideUnitSphere * 0.4f, Grain(), Random.Range(0.2f, 0.5f), Tone());
        }
        Orb(tip, 0.32f * Pulse(40f, 0.1f), fade);
    }

    // ビーム：太い柱と、らせん2本。撃った直後に太くなって落ち着く
    void DrawBeam(Vector3 dir, float length, float since, float fade, bool alive)
    {
        float punch = 1f + 0.8f * Mathf.Clamp01(1f - since / 0.3f);
        float width = 0.24f * style.thickness * punch * fade * Pulse(50f, 0.1f);
        var look = Quaternion.LookRotation(dir);
        tubeCore.Show(from, look, new Vector3(width * 0.6f, width * 0.6f, length));
        tubeBody.Show(from, look, new Vector3(width * 1.25f, width * 1.25f, length));
        tubeOuter.Show(from, look, new Vector3(width * 2.4f, width * 2.4f, length));
        tubeCore.scroll = new Vector2(0f, 14f);
        tubeBody.scroll = new Vector2(0.7f, 10f);
        tubeOuter.scroll = new Vector2(-0.4f, 6f);

        var side = Vector3.Cross(dir, Vector3.forward).normalized;
        var up = Vector3.Cross(dir, side);
        for (int h = 0; h < helix.Length; h++)
        {
            helixLayers[h].transform.gameObject.SetActive(true);
            helix[h].widthMultiplier = 0.07f * style.thickness * fade;
            for (int i = 0; i < HelixPoints; i++)
            {
                float t = (float)i / (HelixPoints - 1);
                float angle = t * length * 5f - Time.time * 18f * style.scrollSpeed + h * Mathf.PI;
                float radius = width * 1.1f * Mathf.Clamp01(t * 6f); // 手元はすぼめる
                helix[h].SetPosition(i, from + dir * length * t + (side * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius);
            }
        }

        for (int i = 0; i < Rings; i++)
        {
            float t = Mathf.Repeat(Time.time * 2.2f * style.scrollSpeed + (float)i / Rings, 1f);
            float size = (width * 2.2f + 0.25f * Mathf.Sin(t * Mathf.PI)) * fade;
            rings[i].Show(from + dir * length * t, Facing(dir), Vector3.one * size);
        }
        Orb(tip, 0.55f * Pulse(40f, 0.12f), fade);

        if (!alive) return;
        int n = Count(ref pathCount, 45f * length);
        for (int i = 0; i < n; i++)
        {
            var radial = Quaternion.AngleAxis(Random.value * 360f, dir) * side;
            var at = from + dir * length * Random.value + radial * width;
            var v = radial * Random.Range(0.2f, 1.4f) + dir * Random.Range(1f, 3f);
            Emit(i % 4 == 0 ? sparks : dust, at, v, Grain() * 0.8f, Random.Range(0.2f, 0.55f), Tone());
        }
    }

    // 衝撃波：大きな輪と半透明の壁が、広がりながら重く進む
    void DrawWave(Vector3 dir, float length, float fade, bool alive)
    {
        for (int i = 0; i < Rings; i++)
        {
            float t = Mathf.Repeat(Time.time * 1.3f * style.scrollSpeed + (float)i / Rings, 1f);
            float size = (0.3f + 1.1f * t) * style.thickness * fade;
            rings[i].material.SetColor("_Color", new Color(color.r, color.g, color.b, Mathf.Clamp01((1f - t) * 3f)));
            rings[i].Show(from + dir * length * t, Facing(dir), Vector3.one * size);

            if (alive && Random.value < 0.4f * style.particleAmount)
            {
                var radial = Quaternion.AngleAxis(Random.value * 360f, dir) * Vector3.Cross(dir, Vector3.forward).normalized;
                Emit(chips, from + dir * length * t + radial * size * 0.5f, radial * Random.Range(0.5f, 1.5f) + dir,
                     Grain(), Random.Range(0.3f, 0.7f), Tone());
            }
        }
        for (int i = 0; i < Domes; i++)
        {
            float behind = i * 0.28f; // 後ろの壁ほど小さく
            float size = (1.25f - i * 0.25f) * style.thickness * fade * Pulse(14f, 0.07f);
            if (behind > length) continue;
            domes[i].scroll = new Vector2(0.5f, 2f);
            domes[i].Show(tip - dir * behind, Quaternion.LookRotation(dir), new Vector3(size, size, size * 0.4f));
        }
        Orb(tip, 0.2f * Pulse(30f, 0.15f), fade);

        if (!alive) return;
        int n = Count(ref pathCount, 50f);
        for (int i = 0; i < n; i++)
        {
            var v = Random.onUnitSphere * Random.Range(0.3f, 1.2f);
            Emit(dust, tip + v * 0.5f * style.thickness, v, Grain(), Random.Range(0.3f, 0.8f), Tone());
        }
    }

    void OnDestroy()
    {
        foreach (var layer in layers) Destroy(layer.material);
        foreach (var material in particleMaterials) Destroy(material);
    }

    // ---- メッシュ（最初の1回だけ作る） ----

    static void BuildMeshes()
    {
        if (sphereMesh == null)
        {
            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphereMesh = temp.GetComponent<MeshFilter>().sharedMesh;
            temp.SetActive(false);
            Destroy(temp);
        }
        // 筒：+Z 向き、長さ1、直径1。両端は開いている
        if (tubeMesh == null) tubeMesh = Grid(24, 32, (u, v) =>
        {
            var normal = new Vector3(Mathf.Cos(u * Mathf.PI * 2f), Mathf.Sin(u * Mathf.PI * 2f), 0f);
            return (normal * 0.5f + Vector3.forward * v, normal);
        });
        if (thinRing == null) thinRing = Torus(0.025f);
        if (thickRing == null) thickRing = Torus(0.08f);
    }

    // 穴の軸が Z の輪。直径1
    static Mesh Torus(float tube) => Grid(48, 8, (u, v) =>
    {
        var outward = new Vector3(Mathf.Cos(u * Mathf.PI * 2f), Mathf.Sin(u * Mathf.PI * 2f), 0f);
        var normal = outward * Mathf.Cos(v * Mathf.PI * 2f) + Vector3.forward * Mathf.Sin(v * Mathf.PI * 2f);
        return (outward * 0.5f + normal * tube, normal);
    });

    static Mesh Grid(int around, int along, System.Func<float, float, (Vector3, Vector3)> point)
    {
        int row = along + 1;
        var vertices = new Vector3[(around + 1) * row];
        var normals = new Vector3[vertices.Length];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[around * along * 6];
        for (int i = 0; i <= around; i++)
            for (int j = 0; j <= along; j++)
            {
                float u = (float)i / around, v = (float)j / along;
                (vertices[i * row + j], normals[i * row + j]) = point(u, v);
                uv[i * row + j] = new Vector2(u, v);
            }
        int k = 0;
        for (int i = 0; i < around; i++)
            for (int j = 0; j < along; j++)
            {
                int p = i * row + j, q = p + row;
                triangles[k++] = p; triangles[k++] = q; triangles[k++] = p + 1;
                triangles[k++] = q; triangles[k++] = q + 1; triangles[k++] = p + 1;
            }
        var mesh = new Mesh { vertices = vertices, normals = normals, uv = uv, triangles = triangles };
        mesh.RecalculateBounds();
        return mesh;
    }
}

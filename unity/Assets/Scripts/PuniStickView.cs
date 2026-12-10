using UnityEngine;

/// <summary>
/// ぷにこんの見た目。触っている間、触り始めた点（土台）から指まで白い玉がお餅のように伸びる。
/// - 玉はバネで指を追いかけ（ぷるんと揺れる）、動く方向に伸びてつぶれる。引っぱった方向の先端につや（止まっているときは左上）。
/// - つなぎはしずく形のグラデーション（根元は細く薄い水色 → 玉の近くは太く白い）。真ん中が遅れて付いてくるので、速く動かすとしなる。
/// - 離すと根元へ縮みながら消える。
/// 付けていなければ PlayerController が自動で付ける（showStick がオンのとき）。
/// </summary>
public class PuniStickView : MonoBehaviour
{
    [SerializeField] Color knobColor = new Color(1f, 1f, 1f, 0.55f);  // A が中心の濃さ
    [SerializeField] float fadePower = 1.2f;    // 大きいほど外側が早く薄くなる
    [SerializeField] float knobScale = 0.6f;    // 玉の大きさ（スティック半径に対する割合）

    [Header("土台（触り始めた点）")]
    [SerializeField] Color baseColor = new Color(0.8f, 0.92f, 1f, 0.35f);  // ほんのり水色
    [SerializeField] float baseScale = 0.4f;    // 土台の大きさ（玉に対する割合）

    [Header("つなぎ")]
    [SerializeField, Range(0f, 1f)] float tailScale = 0.35f;   // 根元の太さ（玉に対する割合）
    [SerializeField, Range(0f, 1f)] float neckThin = 0.2f;     // 伸ばしたときの真ん中のくびれ
    [SerializeField, Range(0f, 1f)] float tailAlpha = 0.18f;   // 玉の近くの濃さ（玉に対する割合。円を重ねるので小さめ）
    [SerializeField, Range(0f, 1f)] float tailAlphaStart = 0.3f;  // 根元の濃さ（玉の近くに対する割合）
    [SerializeField, Range(0f, 1f)] float bendFollow = 0.4f;   // 真ん中の付いてくる速さ（小さいほど大きくしなる）

    [Header("ぷるぷる")]
    [SerializeField] float springStiffness = 400f;  // 大きいほど指にすぐ付いてくる
    [SerializeField, Range(0f, 1f)] float springDamping = 0.45f;  // 小さいほどぷるぷる揺れる（1で揺れない）
    [SerializeField] float releaseTime = 0.15f;     // 離してから消えるまでの秒数

    [Header("つぶれ（動く方向に伸びる）")]
    [SerializeField, Range(0f, 1f)] float squashMax = 0.35f;  // 最大の伸び（0.35 なら 1.35 倍に伸び、横はそのぶん細る）
    [SerializeField] float squashFullSpeed = 8f;    // 1秒に スティック半径×この値 動くと最大まで伸びる
    [SerializeField] float squashSmooth = 15f;      // 伸び縮みの追従の速さ

    [Header("つや")]
    [SerializeField] float highlightScale = 0.32f;  // つやの大きさ（玉に対する割合）
    [SerializeField] float highlightOffset = 0.5f;  // 中心から先端へずらす量（玉に対する割合）
    [SerializeField] Color highlightColor = new Color(1f, 1f, 1f, 0.9f);  // つやの色。A で濃さ

    PlayerController player;
    Texture2D disc, soft;

    Vector2 origin, knob, knobVel, mid, midVel;
    bool wasActive;
    float visible;      // 1=表示中、離すと 0 へ
    float squash;       // 0=丸、squashMax=最大まで伸びた
    float squashAngle;  // 伸びる向き（GUI の角度）

    void Awake()
    {
        player = GetComponent<PlayerController>();
        disc = MakeCircle(128, fadePower);
        soft = MakeCircle(64, 2.5f);  // つや用（ふちがもっとぼやけた円）
    }

    void OnDestroy()
    {
        Destroy(disc);
        Destroy(soft);
    }

    void Update()
    {
        if (player == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        bool active = player.StickActive;
        if (active && !wasActive)
        {
            // 触り始め：根元から伸び始める
            origin = player.StickOrigin;
            knob = mid = origin;
            knobVel = midVel = Vector2.zero;
        }
        wasActive = active;

        Vector2 target;
        if (active)
        {
            target = player.StickPosition;
            visible = 1f;
        }
        else
        {
            target = origin;  // 離したら根元へ戻る
            visible = releaseTime > 0f ? Mathf.MoveTowards(visible, 0f, dt / releaseTime) : 0f;
        }

        // 玉と、つなぎの真ん中をバネで追いかける（真ん中は遅れるので、つなぎがしなる）
        Spring(ref knob, ref knobVel, target, springStiffness, dt);
        Spring(ref mid, ref midVel, (origin + knob) * 0.5f, springStiffness * bendFollow, dt);

        // 速く動いているほど、その方向に伸ばす
        float speed = knobVel.magnitude;
        float maxR = Mathf.Max(player.StickRadiusPixels, 1f);
        float targetSquash = squashMax * Mathf.Clamp01(speed / (maxR * squashFullSpeed));
        squash = Mathf.Lerp(squash, targetSquash, 1f - Mathf.Exp(-squashSmooth * dt));
        if (speed > 1f) squashAngle = Mathf.Atan2(-knobVel.y, knobVel.x) * Mathf.Rad2Deg;  // 画面は上が +y、GUI は下が +y
    }

    void Spring(ref Vector2 pos, ref Vector2 vel, Vector2 target, float stiffness, float dt)
    {
        float damping = 2f * Mathf.Sqrt(stiffness) * springDamping;
        vel += ((target - pos) * stiffness - vel * damping) * dt;
        pos += vel * dt;
    }

    void OnGUI()
    {
        if (player == null || visible <= 0f || Event.current.type != EventType.Repaint) return;

        float maxR = Mathf.Max(player.StickRadiusPixels, 1f);
        float knobR = maxR * knobScale * Mathf.Lerp(0.6f, 1f, visible);  // 消えるときは少し縮む
        Color kc = knobColor;
        kc.a *= visible;
        Color bc = baseColor;
        bc.a *= visible;

        // 土台
        Draw(disc, origin, knobR * baseScale, bc);

        // つなぎ：根元 → 玉 の曲線に沿って円を細かく並べる（しずく形・水色→白のグラデーション）
        float dist = (knob - origin).magnitude;
        float stretch = Mathf.Clamp01(dist / maxR);
        if (dist > 1f)
        {
            float tailR = knobR * tailScale;
            int steps = Mathf.Clamp(Mathf.CeilToInt(dist / (knobR * 0.12f)), 4, 64);
            for (int i = 0; i < steps; i++)
            {
                float t = (float)i / steps;
                Vector2 p = Bezier(origin, mid, knob, t);
                float r = Mathf.Lerp(tailR, knobR * 0.9f, Mathf.SmoothStep(0f, 1f, t))
                          * (1f - neckThin * stretch * Mathf.Sin(t * Mathf.PI));
                Color tc = Color.Lerp(bc, kc, t);
                tc.a = kc.a * tailAlpha * Mathf.Lerp(tailAlphaStart, 1f, t);
                Draw(disc, p, r, tc);
            }
        }

        // 玉：本体 → つや の順に重ねる
        float sx = 1f + squash, sy = 1f / (1f + squash);  // 面積を保ったまま伸ばす
        DrawEllipse(disc, knob, knobR * sx, knobR * sy, squashAngle, kc);

        Color hc = highlightColor;
        hc.a *= visible;
        // 引っぱった方向の先端に置く。ほとんど引っぱっていないときは左上
        Vector2 pull = knob - origin;
        Vector2 upLeft = new Vector2(-1f, 1f).normalized;
        Vector2 hDir = Vector2.Lerp(upLeft, pull.normalized, Mathf.Clamp01(pull.magnitude / (knobR * 0.5f))).normalized;
        if (hDir == Vector2.zero) hDir = upLeft;
        Vector2 hp = knob + hDir * (knobR * highlightOffset);
        Draw(soft, hp, knobR * highlightScale, hc);
    }

    static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    /// <summary>angle 度だけ回した楕円を描く（rx が回した後の横方向の半径）。</summary>
    static void DrawEllipse(Texture tex, Vector2 screenPos, float rx, float ry, float angle, Color color)
    {
        var pivot = new Vector2(screenPos.x, Screen.height - screenPos.y);
        Matrix4x4 prevMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, pivot);
        Color prev = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(pivot.x - rx, pivot.y - ry, rx * 2f, ry * 2f), tex);
        GUI.color = prev;
        GUI.matrix = prevMatrix;
    }

    static void Draw(Texture tex, Vector2 screenPos, float radius, Color color)
    {
        // スクリーン座標(左下原点) → GUI 座標(左上原点)
        var rect = new Rect(screenPos.x - radius, Screen.height - screenPos.y - radius, radius * 2f, radius * 2f);
        Color prev = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, tex);
        GUI.color = prev;
    }

    /// <summary>白い円の画像を作る。中心が不透明で、ふちに向かって透明になる。</summary>
    static Texture2D MakeCircle(int size, float power)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = new Vector2(x - c, y - c).magnitude / c;  // 0=中心, 1=ふち
            float a = Mathf.Pow(Mathf.Clamp01(1f - d), power);   // 外に行くほど薄く
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }
}

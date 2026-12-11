using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

/// <summary>
/// 移動操作。カメラの向きを基準に動き、Animator の "Speed"(float) に現在速度を渡す。
/// - スマホ：1本目の指はどこを触ってもスティック（ぷにこん）。2本目の指はカメラ回転（CameraFollow が CameraDragPixels を読む）。
/// - PC：マウス左ドラッグがタッチと同じ操作。WASD / 矢印キー / ゲームパッド左スティックでも動く。
/// - 最大近くまで倒したまま dashDelay 秒動き続けるとダッシュ。Shift(または南ボタン)ですぐ走る。
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("移動")]
    [SerializeField] float walkSpeed = 1.8f;
    [SerializeField] float runSpeed = 4.0f;
    [SerializeField] float acceleration = 10f;   // 速度の変化の速さ
    [SerializeField] float turnSpeed = 720f;     // 度/秒
    [SerializeField] float gravity = -20f;

    [Header("ダッシュ")]
    [SerializeField] float dashDelay = 1.0f;          // この秒数、倒し続けるとダッシュ
    [SerializeField, Range(0f, 1f)] float dashInput = 0.9f;  // ダッシュまでの時間を数える倒し具合
    [SerializeField, Range(0f, 1f)] float keepDashInput = 0.3f; // ダッシュ中はこれ未満でやめる

    [Header("ぷにこん")]
    [SerializeField] float stickRadius = 0.1f;   // 最大まで倒れる距離（画面の短い辺に対する割合）
    [SerializeField] float deadZone = 0.15f;     // これ未満の倒し具合は 0 とみなす
    [SerializeField] bool showStick = true;      // 触っている間、丸を表示する

    [Header("参照(空なら自動取得)")]
    [SerializeField] Transform cameraTransform;
    [SerializeField] Animator animator;

    static readonly int SpeedHash = Animator.StringToHash("Speed");
    const int NoTouch = -1;
    const int MouseId = -2;

    // ぷにこんの状態（PuniStickView が表示に使う。座標はスクリーン座標・左下原点）
    public bool StickActive => moveId != NoTouch;
    public Vector2 StickOrigin { get; private set; }
    public Vector2 StickPosition { get; private set; }
    public float StickRadiusPixels => stickRadius * Mathf.Min(Screen.width, Screen.height);
    public bool IsDashing => dashing;

    /// <summary>2本目の指がこのフレームで動いた量（ピクセル）。CameraFollow がカメラ回転に使う。</summary>
    public Vector2 CameraDragPixels { get; private set; }

    CharacterController cc;
    Vector3 moveDir;
    float currentSpeed;
    float verticalVelocity;

    int moveId = NoTouch;    // 移動に使っている指（マウスなら MouseId）
    int cameraId = NoTouch;  // カメラに使っている指
    float dashTimer;
    bool dashing;

    /// <summary>見た目のモデルを差し替えた時に、歩く・走るの動きを渡す先を変える（PlazaCrowd が呼ぶ）。</summary>
    public void UseAnimator(Animator a) => animator = a;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (!animator) animator = GetComponentInChildren<Animator>();
        if (!cameraTransform && Camera.main) cameraTransform = Camera.main.transform;
        if (showStick && !GetComponent<PuniStickView>()) gameObject.AddComponent<PuniStickView>();
    }

    void Update()
    {
        Vector2 input = ReadMove();

        // カメラ基準の水平方向
        Vector3 fwd = cameraTransform ? cameraTransform.forward : Vector3.forward;
        Vector3 right = cameraTransform ? cameraTransform.right : Vector3.right;
        fwd.y = 0f; right.y = 0f;
        fwd.Normalize(); right.Normalize();

        Vector3 dir = fwd * input.y + right * input.x;
        float amount = Mathf.Clamp01(dir.magnitude);
        if (amount > 0.01f) moveDir = dir.normalized;

        UpdateDash(amount);
        bool run = dashing || ReadRun();
        float target = run ? (amount > 0.01f ? runSpeed : 0f) : amount * walkSpeed;
        currentSpeed = Mathf.MoveTowards(currentSpeed, target, acceleration * Time.deltaTime);

        // 向き
        if (amount > 0.01f)
        {
            Quaternion look = Quaternion.LookRotation(moveDir);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
        }

        // 重力
        if (cc.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = moveDir * currentSpeed + Vector3.up * verticalVelocity;
        cc.Move(velocity * Time.deltaTime);

        if (animator) animator.SetFloat(SpeedHash, currentSpeed, 0.1f, Time.deltaTime);
    }

    void UpdateDash(float amount)
    {
        if (dashing)
        {
            if (amount < keepDashInput) { dashing = false; dashTimer = 0f; }
            return;
        }
        dashTimer = amount >= dashInput ? dashTimer + Time.deltaTime : 0f;
        if (dashTimer >= dashDelay) dashing = true;
    }

    Vector2 ReadMove()
    {
#if ENABLE_INPUT_SYSTEM
        Vector2 v = ReadPointerStick();

        var k = Keyboard.current;
        if (k != null)
        {
            Vector2 kv = Vector2.zero;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) kv.y += 1;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) kv.y -= 1;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) kv.x += 1;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) kv.x -= 1;
            if (kv.sqrMagnitude > v.sqrMagnitude) v = kv;
        }
        var g = Gamepad.current;
        if (g != null)
        {
            Vector2 s = g.leftStick.ReadValue();
            if (s.sqrMagnitude > v.sqrMagnitude) v = s;
        }
        return Vector2.ClampMagnitude(v, 1f);
#else
        return Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
#endif
    }

#if ENABLE_INPUT_SYSTEM
    /// <summary>タッチ・マウスからぷにこんの入力を読む。指の割り当てもここで行う。</summary>
    Vector2 ReadPointerStick()
    {
        CameraDragPixels = Vector2.zero;

        var ts = Touchscreen.current;
        if (ts != null)
        {
            TouchControl moveTouch = null;
            bool cameraAlive = false;
            foreach (TouchControl t in ts.touches)
            {
                int id = t.touchId.ReadValue();
                if (t.press.wasPressedThisFrame)
                {
                    // 新しい指：UI の上なら無視、空いていれば 1本目=移動、2本目=カメラ
                    if (IsOverUI(t.position.ReadValue())) continue;
                    if (moveId == NoTouch || moveId == MouseId)
                    {
                        moveId = id;
                        StickOrigin = t.position.ReadValue();
                    }
                    else if (cameraId == NoTouch)
                    {
                        cameraId = id;
                    }
                }
                if (!t.press.isPressed) continue;
                if (id == moveId) moveTouch = t;
                else if (id == cameraId)
                {
                    cameraAlive = true;
                    CameraDragPixels += t.delta.ReadValue();
                }
            }
            if (moveId >= 0 && moveTouch == null) moveId = NoTouch;
            if (!cameraAlive) cameraId = NoTouch;

            if (moveTouch != null) return StickValue(moveTouch.position.ReadValue());
        }

        var m = Mouse.current;
        if (m != null)
        {
            if (m.leftButton.wasPressedThisFrame && moveId == NoTouch && !IsOverUI(m.position.ReadValue()))
            {
                moveId = MouseId;
                StickOrigin = m.position.ReadValue();
            }
            if (moveId == MouseId)
            {
                if (m.leftButton.isPressed) return StickValue(m.position.ReadValue());
                moveId = NoTouch;
            }
        }
        return Vector2.zero;
    }
#endif

    Vector2 StickValue(Vector2 pointer)
    {
        float r = Mathf.Max(StickRadiusPixels, 1f);
        Vector2 offset = Vector2.ClampMagnitude(pointer - StickOrigin, r);
        StickPosition = StickOrigin + offset;
        Vector2 v = offset / r;
        // デッドゾーンを除いて 0〜1 に引き伸ばす
        float mag = v.magnitude;
        if (mag < deadZone) return Vector2.zero;
        return v / mag * Mathf.InverseLerp(deadZone, 1f, mag);
    }

    static readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    static bool IsOverUI(Vector2 screenPos)
    {
        var es = EventSystem.current;
        if (es == null) return false;
        uiHits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = screenPos }, uiHits);
        return uiHits.Count > 0;
    }

    bool ReadRun()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        var g = Gamepad.current;
        return (k != null && k.leftShiftKey.isPressed) || (g != null && g.buttonSouth.isPressed);
#else
        return Input.GetKey(KeyCode.LeftShift);
#endif
    }
}

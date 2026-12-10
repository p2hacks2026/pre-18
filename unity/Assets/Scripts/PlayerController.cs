using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// WASD / 矢印キー / ゲームパッド左スティックで歩く。Shift(または南ボタン)で走る。
/// カメラの向きを基準に移動し、Animator の "Speed"(float) に現在速度を渡す。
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

    [Header("参照(空なら自動取得)")]
    [SerializeField] Transform cameraTransform;
    [SerializeField] Animator animator;

    static readonly int SpeedHash = Animator.StringToHash("Speed");

    CharacterController cc;
    Vector3 moveDir;
    float currentSpeed;
    float verticalVelocity;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (!animator) animator = GetComponentInChildren<Animator>();
        if (!cameraTransform && Camera.main) cameraTransform = Camera.main.transform;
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

        float target = amount * (ReadRun() ? runSpeed : walkSpeed);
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

    Vector2 ReadMove()
    {
#if ENABLE_INPUT_SYSTEM
        Vector2 v = Vector2.zero;
        var k = Keyboard.current;
        if (k != null)
        {
            if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1;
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

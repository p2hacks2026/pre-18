using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class CameraFollow : MonoBehaviour
{
    [SerializeField] Transform target;

    // 広場のカメラは、距離を固定する（拡大縮小はできない）。左右と上下に回すことはできる
    [Header("固定のカメラ位置")]
    [SerializeField] float fixedDistance = 7f;    // キャラからの距離
    [SerializeField] float fixedPitch = 30f;      // 最初の見下ろす角度（大きいほど高い所から見る）
    [SerializeField] float minPitch = 5f;         // 上下に回せる範囲（低い所から）
    [SerializeField] float maxPitch = 60f;        // 上下に回せる範囲（高い所から）
    [SerializeField] Vector3 lookOffset = new Vector3(0f, 0.9f, 0f); // キャラのどこを映すか（足もとからの高さ）

    [Header("向き")]
    [SerializeField] float yaw = 0f;
    float pitch;
    [SerializeField] float mouseSensitivity = 0.2f;
    [SerializeField] float stickSensitivity = 120f;
    [SerializeField] float touchDegreesPerScreen = 180f;  // 2本目の指で画面の幅ぶんなぞると何度回るか

    [Header("追従")]
    [SerializeField] float followSmooth = 10f;
    [SerializeField] LayerMask obstacleMask = ~0;
    [SerializeField] float collisionRadius = 0.2f;

    Vector3 focus;
    PlayerController player;

    void Start()
    {
        pitch = fixedPitch;
        if (target)
        {
            focus = target.position + lookOffset;
            player = target.GetComponent<PlayerController>();
        }
    }

    void LateUpdate()
    {
        if (!target) return;

        ReadInput(out Vector2 rotate);
        yaw += rotate.x;
        pitch = Mathf.Clamp(pitch - rotate.y, minPitch, maxPitch);

        float t = 1f - Mathf.Exp(-followSmooth * Time.deltaTime);
        focus = Vector3.Lerp(focus, target.position + lookOffset, t);

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 back = rot * Vector3.back;
        float d = fixedDistance;
        if (Physics.SphereCast(focus, collisionRadius, back, out RaycastHit hit, fixedDistance, obstacleMask, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(target))
        {
            d = Mathf.Max(hit.distance, 0.5f);
        }

        transform.SetPositionAndRotation(focus + back * d, rot);
    }

    void ReadInput(out Vector2 rotate)
    {
        rotate = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        var m = Mouse.current;
        if (m != null)
        {
            if (m.rightButton.isPressed) rotate += m.delta.ReadValue() * mouseSensitivity;
        }
        var g = Gamepad.current;
        if (g != null) rotate += g.rightStick.ReadValue() * stickSensitivity * Time.deltaTime;
        // スマホ：2本目の指（指の割り当ては PlayerController が行う）
        if (player) rotate += player.CameraDragPixels * (touchDegreesPerScreen / Mathf.Max(Screen.width, 1));
#else
        if (Input.GetMouseButton(1))
            rotate = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f * mouseSensitivity;
#endif
    }
}
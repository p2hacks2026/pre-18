using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class CameraFollow : MonoBehaviour
{
    [SerializeField] Transform target;
    [SerializeField] Vector3 targetOffset = new Vector3(0f, 0.8f, 0f);

    [Header("距離")]
    [SerializeField] float distance = 4.5f;
    [SerializeField] float minDistance = 2f;
    [SerializeField] float maxDistance = 10f;
    [SerializeField] float zoomStep = 0.6f;

    [Header("角度")]
    [SerializeField] float yaw = 0f;
    [SerializeField] float pitch = 20f;
    [SerializeField] float minPitch = -5f;
    [SerializeField] float maxPitch = 70f;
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
        if (target)
        {
            focus = target.position + targetOffset;
            player = target.GetComponent<PlayerController>();
        }
    }

    void LateUpdate()
    {
        if (!target) return;

        ReadInput(out Vector2 rotate, out float scroll);
        yaw += rotate.x;
        pitch = Mathf.Clamp(pitch - rotate.y, minPitch, maxPitch);
        if (scroll != 0f) distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * zoomStep, minDistance, maxDistance);

        float t = 1f - Mathf.Exp(-followSmooth * Time.deltaTime);
        focus = Vector3.Lerp(focus, target.position + targetOffset, t);

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 back = rot * Vector3.back;
        float d = distance;
        if (Physics.SphereCast(focus, collisionRadius, back, out RaycastHit hit, distance, obstacleMask, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(target))
        {
            d = Mathf.Max(hit.distance, 0.5f);
        }

        transform.SetPositionAndRotation(focus + back * d, rot);
    }

    void ReadInput(out Vector2 rotate, out float scroll)
    {
        rotate = Vector2.zero;
        scroll = 0f;
#if ENABLE_INPUT_SYSTEM
        var m = Mouse.current;
        if (m != null)
        {
            if (m.rightButton.isPressed) rotate += m.delta.ReadValue() * mouseSensitivity;
            scroll = m.scroll.ReadValue().y;
        }
        var g = Gamepad.current;
        if (g != null) rotate += g.rightStick.ReadValue() * stickSensitivity * Time.deltaTime;
        // スマホ：2本目の指（指の割り当ては PlayerController が行う）
        if (player) rotate += player.CameraDragPixels * (touchDegreesPerScreen / Mathf.Max(Screen.width, 1));
#else
        if (Input.GetMouseButton(1))
            rotate = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f * mouseSensitivity;
        scroll = Input.mouseScrollDelta.y;
#endif
    }
}
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using XRDevice = UnityEngine.XR.InputDevice;
using XRDevices = UnityEngine.XR.InputDevices;
using XRUsages = UnityEngine.XR.CommonUsages;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
public class VRPlayer : MonoBehaviour
{
    public Transform cameraOffset;
    public Camera playerCamera;
    public float moveSpeed = 1.6f;
    public float snapAngle = 30f;
    public float gravity = -9.81f;
    public float bodyRadius = 0.2f;
    public float minHeight = 1.0f;
    public float maxHeight = 2.1f;
    public float desktopEyeHeight = 1.65f;
    public float mouseSensitivity = 0.12f;

    CharacterController body;
    float verticalSpeed;
    float pitch;
    bool snapReady = true;
    bool floorOriginSet;
    readonly List<XRDevice> devices = new List<XRDevice>();
    readonly List<XRInputSubsystem> subsystems = new List<XRInputSubsystem>();

    static bool XRActive { get { return XRSettings.isDeviceActive; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToMainCamera()
    {
        if (FindAnyObjectByType<VRPlayer>() != null) return;
        var cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        if (cam == null) return;
        Vector3 start = cam.transform.position;
        RaycastHit hit;
        Vector3 feet = Physics.Raycast(start, Vector3.down, out hit, 50f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : start - Vector3.up * 1.65f;
        var rig = new GameObject("CameraRig");
        rig.transform.SetPositionAndRotation(feet + Vector3.up * 0.02f, Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f));
        var offset = new GameObject("CameraOffset").transform;
        offset.SetParent(rig.transform, false);
        cam.transform.SetParent(offset, false);
        cam.transform.localPosition = Vector3.zero;
        cam.transform.localRotation = Quaternion.identity;
        if (cam.nearClipPlane > 0.05f) cam.nearClipPlane = 0.05f;
        rig.AddComponent<VRPlayer>();
    }

    void Awake()
    {
        body = GetComponent<CharacterController>();
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        if (cameraOffset == null) cameraOffset = playerCamera.transform.parent;
        body.radius = bodyRadius;
        body.slopeLimit = 50f;
        body.stepOffset = 0.35f;
        body.minMoveDistance = 0f;
        SetBodyHeight(desktopEyeHeight + 0.1f);
    }

    void OnEnable()
    {
        Application.onBeforeRender += ApplyHeadPose;
    }

    void OnDisable()
    {
        Application.onBeforeRender -= ApplyHeadPose;
    }

    void Update()
    {
        if (XRActive)
        {
            SetFloorOrigin();
            ApplyHeadPose();
            FollowHead();
            SnapTurn();
        }
        else
        {
            DesktopLook();
        }
        Move(ReadMoveInput());
    }

    void SetBodyHeight(float h)
    {
        h = Mathf.Clamp(h, minHeight, maxHeight);
        body.height = h;
        body.center = new Vector3(0f, h * 0.5f + body.skinWidth, 0f);
    }

    void SetFloorOrigin()
    {
        if (floorOriginSet) return;
        SubsystemManager.GetSubsystems(subsystems);
        foreach (var s in subsystems)
        {
            if (s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor)) floorOriginSet = true;
        }
    }

    void ApplyHeadPose()
    {
        if (!XRActive || playerCamera == null) return;
        XRDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.HeadMounted, devices);
        if (devices.Count == 0) return;
        var hmd = devices[0];
        Vector3 p;
        Quaternion r;
        if (hmd.TryGetFeatureValue(XRUsages.centerEyePosition, out p) || hmd.TryGetFeatureValue(XRUsages.devicePosition, out p))
            playerCamera.transform.localPosition = p;
        if (hmd.TryGetFeatureValue(XRUsages.centerEyeRotation, out r) || hmd.TryGetFeatureValue(XRUsages.deviceRotation, out r))
            playerCamera.transform.localRotation = r;
    }

    void FollowHead()
    {
        Vector3 head = playerCamera.transform.position;
        SetBodyHeight(head.y - transform.position.y);
        Vector3 delta = head - transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude < 1e-8f) return;
        body.Move(delta);
        cameraOffset.position -= delta;
    }

    void SnapTurn()
    {
        Vector2 stick;
        var right = XRDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (!right.isValid || !right.TryGetFeatureValue(XRUsages.primary2DAxis, out stick)) return;
        if (snapReady && Mathf.Abs(stick.x) > 0.75f)
        {
            transform.RotateAround(playerCamera.transform.position, Vector3.up, Mathf.Sign(stick.x) * snapAngle);
            snapReady = false;
        }
        else if (Mathf.Abs(stick.x) < 0.35f)
        {
            snapReady = true;
        }
    }

    void DesktopLook()
    {
        playerCamera.transform.localPosition = new Vector3(0f, desktopEyeHeight, 0f);
        cameraOffset.localPosition = Vector3.zero;
        cameraOffset.localRotation = Quaternion.identity;
        Vector2 look = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
            if (Cursor.lockState == CursorLockMode.Locked) look = mouse.delta.ReadValue() * mouseSensitivity;
        }
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(0)) Cursor.lockState = CursorLockMode.Locked;
        if (Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState = CursorLockMode.None;
        if (Cursor.lockState == CursorLockMode.Locked) look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * mouseSensitivity * 20f;
#endif
        transform.Rotate(0f, look.x, 0f);
        pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
        playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    Vector2 ReadMoveInput()
    {
        Vector2 v = Vector2.zero;
        if (XRActive)
        {
            var left = XRDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (left.isValid) left.TryGetFeatureValue(XRUsages.primary2DAxis, out v);
        }
        else
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k != null)
            {
                v.x = (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f);
                v.y = (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f);
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
        }
        if (v.magnitude < 0.15f) return Vector2.zero;
        return Vector2.ClampMagnitude(v, 1f);
    }

    void Move(Vector2 input)
    {
        Vector3 forward = playerCamera.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 1e-4f) forward = transform.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 velocity = (forward * input.y + right * input.x) * moveSpeed;
        if (body.isGrounded && verticalSpeed < 0f) verticalSpeed = -1f;
        else verticalSpeed = Mathf.Max(verticalSpeed + gravity * Time.deltaTime, -20f);
        body.Move((velocity + Vector3.up * verticalSpeed) * Time.deltaTime);
    }
}

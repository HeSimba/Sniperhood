using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCamera : MonoBehaviour
{
    [Header("Input System")]
    [SerializeField] private InputAction lookAction;

    [Header("Настройки мыши")]
    [SerializeField] private float sensX = 0.15f;
    [SerializeField] private float sensY = 0.15f;

    [Header("Ссылки")]
    [SerializeField] private Transform orientation;
    [SerializeField] private Transform cameraPos;
    [SerializeField] private Camera cam;

    [Header("Плавность эффектов")]
    [SerializeField] private float tiltSpeed = 8f;
    [SerializeField] private float fovSpeed = 8f;

    private float xRotation;
    private float yRotation;

    private float currentTilt;
    private float targetTilt;
    private float targetFov;

    private void Reset()
    {
        lookAction = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
    }

    private void Awake()
    {
        if (lookAction == null || lookAction.bindings.Count == 0)
            Reset();
    }

    private void OnEnable()
    {
        lookAction.Enable();
    }

    private void OnDisable()
    {
        lookAction.Disable();
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (cam == null) cam = GetComponentInChildren<Camera>();
        if (cam != null) targetFov = cam.fieldOfView;
    }

    private void Update()
    {
        Vector2 lookDelta = lookAction.ReadValue<Vector2>();

        yRotation += lookDelta.x * sensX;
        xRotation -= lookDelta.y * sensY;
        xRotation = Mathf.Clamp(xRotation, -89f, 89f);

        currentTilt = Mathf.Lerp(currentTilt, targetTilt, Time.deltaTime * tiltSpeed);

        transform.rotation = Quaternion.Euler(xRotation, yRotation, currentTilt);
        orientation.rotation = Quaternion.Euler(0f, yRotation, 0f);

        if (cam != null)
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Time.deltaTime * fovSpeed);
    }

    private void LateUpdate()
    {
        if (cameraPos != null)
            transform.position = cameraPos.position;
    }

    public void DoTilt(float zTilt) => targetTilt = zTilt;
    public void DoFov(float endFov) => targetFov = endFov;
}
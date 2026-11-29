using UnityEngine;
using UnityEngine.InputSystem;

public class MouseLook : MonoBehaviour
{
    [Header("Input (Input Actions)")]
    [SerializeField] private InputActionReference lookAction; // Value, Vector2

    [Header("Look")]
    [SerializeField] private Transform cameraTransform;       // child camera
    [SerializeField] private float sensitivity = 0.1f;
    [SerializeField] private float minPitch = -85f;           // look down limit
    [SerializeField] private float maxPitch = 85f;            // look up limit
    [SerializeField] private bool lockCursor = true;

    private float pitch;
    private bool inputReady;

    private void Awake()
    {
        inputReady = lookAction != null && cameraTransform != null;
        if (!inputReady)
            Debug.LogError("Assign the Look Action and Camera Transform in the Inspector.", this);

        if (lockCursor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void OnEnable()
    {
        if (!inputReady) return;
        lookAction.action.Enable();
    }

    private void OnDisable()
    {
        if (!inputReady) return;
        lookAction.action.Disable();
    }

    private void Update()
    {
        if (!inputReady) return;

        // Mouse delta is already "per frame", so we don't multiply it by Time.deltaTime
        Vector2 look = lookAction.action.ReadValue<Vector2>() * sensitivity;

        // Horizontal: rotate the whole player around the Y axis
        transform.Rotate(Vector3.up * look.x);

        // Vertical: tilt only the camera and clamp the angle
        pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
        cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }
}
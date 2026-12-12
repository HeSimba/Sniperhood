using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// Character movement using CharacterController and the new Input System
[RequireComponent(typeof(CharacterController))]
public class PersonController : MonoBehaviour
{
    [Header("Input Actions")]
    [SerializeField] private InputActionReference moveAction;   // Value, Vector2
    [SerializeField] private InputActionReference jumpAction;   // Button
    [SerializeField] private InputActionReference sprintAction; // Button (optional)
    [SerializeField] private InputActionReference crouchAction;


    [Header("Movement")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float sprintSpeed = 8f;
    [SerializeField] private float crouchSpeed = 2.5f;
    [SerializeField] private float rotationSpeed = 720f;
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;

    [Header("Crouch")]
    [SerializeField] private float crouchHeight = 1f;
    [SerializeField] private float crouchTransitionSpeed = 6f; // units per second
    [SerializeField] private LayerMask obstacleMask = ~0;      // what blocks standing up

    private CharacterController controller;
    private float verticalVelocity;
    private bool inputReady;

    private bool isCrouching;
    private float standingHeight;
    private float feetLocalY;          // local Y of the capsule bottom, kept constant
    private float standingCameraY;     // camera local Y while standing

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        inputReady = moveAction != null && jumpAction != null;
        if (!inputReady)
            Debug.LogError("Assign the Move Action and Jump Action in the Inspector.", this);

        standingHeight = controller.height;
        feetLocalY = controller.center.y - standingHeight / 2f;

        crouchHeight = Mathf.Max(crouchHeight, controller.radius * 2f);
        
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        
        if (cameraTransform != null)
            standingCameraY = cameraTransform.localPosition.y;
    }

    // Actions must be enabled, otherwise they don't read any input
    private void OnEnable()
    {
        if (!inputReady) return;

        moveAction.action.Enable();
        jumpAction.action.Enable();
        if (sprintAction != null) sprintAction.action.Enable();
        if (crouchAction != null) crouchAction.action.Enable();
    }

    private void OnDisable()
    {
        if (!inputReady) return;

        moveAction.action.Disable();
        jumpAction.action.Disable();
        if (sprintAction != null) sprintAction.action.Disable();
        if (crouchAction != null) crouchAction.action.Disable();
    }

    private void Update()
    {
        if (!inputReady) return;

        HandleCrouch();

        bool isGrounded = controller.isGrounded;

        // Small downward force keeps isGrounded stable while standing on the ground
        if (isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        // 1. Horizontal movement (relative to the object's rotation)
        Vector2 moveInput = moveAction.action.ReadValue<Vector2>();

        Vector3 camForward = cameraTransform.forward;
        Vector3 camRight = cameraTransform.right;
        camForward.y = 0f;
        camRight.y = 0f;
        camForward.Normalize();
        camRight.Normalize();

        Vector3 direction = camRight * moveInput.x + camForward * moveInput.y;
        direction = Vector3.ClampMagnitude(direction, 1f);

        // Поворачиваем рыцаря лицом туда, куда он бежит
        if (direction.magnitude > 0.01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }

        bool isSprinting = sprintAction != null && sprintAction.action.IsPressed();
        float speed = isCrouching ? crouchSpeed : (isSprinting ? sprintSpeed : walkSpeed);

        // 2. Jump: this formula gives the initial speed needed to reach jumpHeight
        if (isGrounded && !isCrouching && jumpAction.action.WasPressedThisFrame())
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);

        // 3. Gravity (CharacterController doesn't apply it on its own)
        verticalVelocity += gravity * Time.deltaTime;

        // 4. Call Move once per frame with the combined velocity
        Vector3 velocity = direction * speed;
        velocity.y = verticalVelocity;
        controller.Move(velocity * Time.deltaTime);
    }

    private void HandleCrouch()
    {
        bool wantsCrouch = crouchAction != null && crouchAction.action.IsPressed();

        // Stay crouched while something is blocking the way up
        isCrouching = wantsCrouch || (isCrouching && !CanStandUp());

        float targetHeight = isCrouching ? crouchHeight : standingHeight;
        if (Mathf.Approximately(controller.height, targetHeight)) return;

        // Smoothly change the capsule height
        float newHeight = Mathf.MoveTowards(
            controller.height, targetHeight, crouchTransitionSpeed * Time.deltaTime);

        // Keep the feet in place: only the top of the capsule moves
        controller.height = newHeight;
        controller.center = new Vector3(
            controller.center.x, feetLocalY + newHeight / 2f, controller.center.z);

        // Lower the camera together with the top of the capsule
        if (cameraTransform != null)
        {
            Vector3 camPos = cameraTransform.localPosition;
            camPos.y = standingCameraY - (standingHeight - newHeight);
            cameraTransform.localPosition = camPos;
        }
    }

    private bool CanStandUp()
    {
        // Sweep a sphere upward from the top of the current capsule by the height we'd gain.
        // Our own collider is ignored because the sphere starts inside it.
        float radius = controller.radius * 0.95f; // slightly smaller to avoid touching side walls
        Vector3 origin = transform.TransformPoint(controller.center)
                         + Vector3.up * (controller.height / 2f - radius);
        float distance = standingHeight - controller.height;

        return !Physics.SphereCast(origin, radius, Vector3.up, out _, distance,
                                   obstacleMask, QueryTriggerInteraction.Ignore);
    }
}
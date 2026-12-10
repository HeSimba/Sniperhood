using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class PlayerMovement : MonoBehaviour
{
    public enum MovementState
    {
        Walking,
        Sprinting,
        Crouching,
        Sliding,
        WallRunning,
        Air
    }

    [Header("Input System")]
    [SerializeField] private InputAction moveAction;
    [SerializeField] private InputAction jumpAction;
    [SerializeField] private InputAction sprintAction;
    [SerializeField] private InputAction crouchAction;

    [Header("Ссылки")]
    [SerializeField] private Transform orientation;
    [SerializeField] private Transform cameraPos;
    [SerializeField] private PlayerCamera playerCamera;

    [Header("Скорости")]
    [SerializeField] private float walkSpeed = 6f;
    [SerializeField] private float sprintSpeed = 10f;
    [SerializeField] private float crouchSpeed = 3.5f;
    [SerializeField] private float slideSpeed = 16f;
    [SerializeField] private float wallRunSpeed = 11f;
    [SerializeField] private float groundDrag = 5f;

    [Header("Прыжки")]
    [SerializeField] private float jumpForce = 13.5f;
    [SerializeField] private float jumpCooldown = 0.25f;
    [SerializeField] private float airMultiplier = 0.4f;
    [SerializeField] private float gravityMultiplier = 2.2f; // тяжесть при взлёте вверх
    [SerializeField] private float fallMultiplier = 3.2f;    // тяжесть при падении вниз

    [Header("Приседание и скольжение")]
    [SerializeField] private float crouchHeight = 1f;
    [SerializeField] private float crouchCameraY = -0.1f;
    [SerializeField] private float cameraLerpSpeed = 10f;
    [SerializeField] private float slideForce = 12f;
    [SerializeField] private float slideInitialImpulse = 6f;
    [SerializeField] private float maxSlideTime = 0.75f;
    [SerializeField] private float slideDrag = 1f;

    [Header("Бег по стенам (WallRun)")]
    [SerializeField] private LayerMask whatIsWall;
    [SerializeField] private float wallRunForce = 120f;
    [SerializeField] private float wallJumpUpForce = 8f;
    [SerializeField] private float wallJumpSideForce = 11f;
    [SerializeField] private float wallCheckDistance = 0.75f;
    [SerializeField] private float minJumpHeight = 0.8f;
    [SerializeField] private float exitWallTime = 0.25f;
    [SerializeField] private float wallCameraTilt = 14f;

    [Header("Земля и склоны")]
    [SerializeField] private LayerMask whatIsGround;
    [SerializeField] private float maxSlopeAngle = 45f;

    [Header("FOV эффекты")]
    [SerializeField] private float normalFov = 75f;
    [SerializeField] private float sprintFov = 82f;
    [SerializeField] private float slideFov = 88f;
    [SerializeField] private float wallRunFov = 86f;

    [SerializeField] private MovementState state;

    private Rigidbody rb;
    private CapsuleCollider col;

    private float moveSpeed;
    private float horizontalInput;
    private float verticalInput;
    private Vector3 moveDirection;

    // Параметры коллайдера и камеры по умолчанию
    private float startHeight;
    private Vector3 startCenter;
    private float standCameraY;

    // Состояния и таймеры
    private bool grounded;
    private bool readyToJump = true;
    private bool exitingSlope;
    private bool isCrouching;
    private bool isSliding;
    private float slideTimer;
    private Vector3 slideDirection;

    // Склоны
    private RaycastHit slopeHit;

    // Стены
    private RaycastHit leftWallHit;
    private RaycastHit rightWallHit;
    private bool wallLeft;
    private bool wallRight;
    private bool isWallRunning;
    private bool exitingWall;
    private float exitWallTimer;

    private void Reset()
    {
        moveAction = new InputAction("Move", InputActionType.Value);
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");

        jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
        sprintAction = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
        crouchAction = new InputAction("Crouch", InputActionType.Button, "<Keyboard>/leftCtrl");
    }

    private void Awake()
    {
        if (moveAction == null || moveAction.bindings.Count == 0)
            Reset();
    }

    private void OnEnable()
    {
        moveAction.Enable();
        jumpAction.Enable();
        sprintAction.Enable();
        crouchAction.Enable();
    }

    private void OnDisable()
    {
        moveAction.Disable();
        jumpAction.Disable();
        sprintAction.Disable();
        crouchAction.Disable();
    }

    private void Start()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<CapsuleCollider>();

        rb.freezeRotation = true;

        startHeight = col.height;
        startCenter = col.center;
        if (cameraPos != null) standCameraY = cameraPos.localPosition.y;
    }

    private void Update()
    {
        GroundCheck();
        CheckForWall();
        MyInput();
        StateHandler();
        UpdateCameraHeightAndEffects();
        SpeedControl();
        HandleDrag();
    }

    private void FixedUpdate()
    {
        if (isWallRunning)
            WallRunningMovement();
        else if (isSliding)
            SlidingMovement();
        else
            MovePlayer();
    }

    private void GroundCheck()
    {
        float rayLength = startHeight * 0.5f + 0.2f;
        grounded = Physics.Raycast(transform.position, Vector3.down, rayLength, whatIsGround);
    }

    private void MyInput()
    {
        Vector2 moveInput = moveAction.ReadValue<Vector2>();
        horizontalInput = moveInput.x;
        verticalInput = moveInput.y;

        // Прыжок
        if (jumpAction.WasPressedThisFrame())
        {
            if (isWallRunning)
            {
                WallJump();
            }
            else if (readyToJump && grounded)
            {
                if (isSliding) StopSlide();
                if (isCrouching && CanStandUp()) StopCrouch();

                readyToJump = false;
                Jump();
                Invoke(nameof(ResetJump), jumpCooldown);
            }
        }

        // Начало приседания или скольжения
        if (crouchAction.WasPressedThisFrame() && !isWallRunning)
        {
            Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            bool movingFastEnough = sprintAction.IsPressed() || flatVel.magnitude > walkSpeed + 0.5f;

            if (grounded && movingFastEnough && (horizontalInput != 0f || verticalInput != 0f))
                StartSlide();
            else
                StartCrouch();
        }

        // Отпускание кнопки приседания
        if (crouchAction.WasReleasedThisFrame())
        {
            if (isSliding) StopSlide();
            if (isCrouching && CanStandUp()) StopCrouch();
        }

        // Если игрок отпустил кнопку под потолком, встаем автоматически, как только выйдет
        if (isCrouching && !crouchAction.IsPressed() && !isSliding && CanStandUp())
        {
            StopCrouch();
        }
    }

    private void StateHandler()
    {
        // Логика входа/выхода из WallRun
        if ((wallLeft || wallRight) && verticalInput > 0f && AboveGround() && !exitingWall)
        {
            if (!isWallRunning) StartWallRun();
        }
        else if (exitingWall)
        {
            if (isWallRunning) StopWallRun();

            exitWallTimer -= Time.deltaTime;
            if (exitWallTimer <= 0f) exitingWall = false;
        }
        else
        {
            if (isWallRunning) StopWallRun();
        }

        // Определение текущего состояния
        if (isWallRunning)
        {
            state = MovementState.WallRunning;
            moveSpeed = wallRunSpeed;
        }
        else if (isSliding)
        {
            state = MovementState.Sliding;
            moveSpeed = slideSpeed;
        }
        else if (isCrouching)
        {
            state = MovementState.Crouching;
            moveSpeed = crouchSpeed;
        }
        else if (grounded && sprintAction.IsPressed())
        {
            state = MovementState.Sprinting;
            moveSpeed = sprintSpeed;
        }
        else if (grounded)
        {
            state = MovementState.Walking;
            moveSpeed = walkSpeed;
        }
        else
        {
            state = MovementState.Air;
        }
    }

    private void HandleDrag()
    {
        if (isWallRunning)
            rb.linearDamping = 0f;
        else if (isSliding && grounded)
            rb.linearDamping = slideDrag;
        else if (grounded)
            rb.linearDamping = groundDrag;
        else
            rb.linearDamping = 0f;
    }

    private void MovePlayer()
    {
        moveDirection = orientation.forward * verticalInput + orientation.right * horizontalInput;

        // Движение по склону
        if (OnSlope() && !exitingSlope)
        {
            rb.AddForce(GetSlopeMoveDirection(moveDirection) * moveSpeed * 15f, ForceMode.Force);

            // Прижимаем к склону, чтобы не подпрыгивать при подъеме
            if (rb.linearVelocity.y > 0f)
                rb.AddForce(Vector3.down * 60f, ForceMode.Force);
        }
        else if (grounded)
        {
            rb.AddForce(moveDirection.normalized * moveSpeed * 10f, ForceMode.Force);
        }
        else
        {
            rb.AddForce(moveDirection.normalized * moveSpeed * 10f * airMultiplier, ForceMode.Force);
        }

        // Отключаем гравитацию на склоне, чтобы не сползать стоя на месте
        if (!isWallRunning)
            rb.useGravity = !OnSlope();

        // Усиливаем гравитацию на всём протяжении прыжка (и вверх, и вниз)
        if (!grounded && !isWallRunning)
        {
            float currentGravityMult = rb.linearVelocity.y < 0f ? fallMultiplier : gravityMultiplier;
            rb.AddForce(Physics.gravity * (currentGravityMult - 1f), ForceMode.Acceleration);
        }
    }

    private void SpeedControl()
    {
        if (isWallRunning) return;

        if (OnSlope() && !exitingSlope)
        {
            if (rb.linearVelocity.magnitude > moveSpeed)
                rb.linearVelocity = rb.linearVelocity.normalized * moveSpeed;
        }
        else
        {
            Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            if (flatVel.magnitude > moveSpeed)
            {
                Vector3 limitedVel = flatVel.normalized * moveSpeed;
                rb.linearVelocity = new Vector3(limitedVel.x, rb.linearVelocity.y, limitedVel.z);
            }
        }
    }

    private void Jump()
    {
        exitingSlope = true;
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        rb.AddForce(transform.up * jumpForce, ForceMode.Impulse);
    }

    private void ResetJump()
    {
        readyToJump = true;
        exitingSlope = false;
    }

    // ================= ПРИСЕДАНИЕ И СКОЛЬЖЕНИЕ =================

    private void SetCrouchCollider(bool crouch)
    {
        if (crouch)
        {
            col.height = crouchHeight;
            col.center = new Vector3(startCenter.x, startCenter.y - (startHeight - crouchHeight) * 0.5f, startCenter.z);
        }
        else
        {
            col.height = startHeight;
            col.center = startCenter;
        }
    }

    private bool CanStandUp()
    {
        Vector3 bottom = transform.position + Vector3.up * (startCenter.y - startHeight * 0.5f);
        Vector3 castOrigin = bottom + Vector3.up * col.radius;
        float castDistance = startHeight - col.radius * 2f;

        return !Physics.SphereCast(castOrigin, col.radius * 0.9f, Vector3.up, out _, castDistance, whatIsGround);
    }

    private void StartCrouch()
    {
        isCrouching = true;
        SetCrouchCollider(true);
    }

    private void StopCrouch()
    {
        isCrouching = false;
        SetCrouchCollider(false);
    }

    private void StartSlide()
    {
        isSliding = true;
        isCrouching = true;
        slideTimer = maxSlideTime;
        SetCrouchCollider(true);

        slideDirection = (orientation.forward * verticalInput + orientation.right * horizontalInput).normalized;
        if (slideDirection == Vector3.zero) slideDirection = orientation.forward;

        rb.AddForce(slideDirection * slideInitialImpulse, ForceMode.Impulse);
        rb.AddForce(Vector3.down * 5f, ForceMode.Impulse);
    }

    private void SlidingMovement()
    {
        // На ровной поверхности или при подъеме — таймер тикает
        if (!OnSlope() || rb.linearVelocity.y > -0.1f)
        {
            rb.AddForce(slideDirection * slideForce, ForceMode.Force);
            slideTimer -= Time.fixedDeltaTime;
        }
        else
        {
            // При скольжении вниз по склону — ускоряемся и не тратим таймер
            rb.AddForce(GetSlopeMoveDirection(slideDirection) * slideForce * 1.5f, ForceMode.Force);
        }

        if (slideTimer <= 0f || !grounded)
            StopSlide();
    }

    private void StopSlide()
    {
        isSliding = false;

        if (!crouchAction.IsPressed() && CanStandUp())
            StopCrouch();
    }

    // ================= БЕГ ПО СТЕНАМ =================

    private void CheckForWall()
    {
        wallRight = Physics.Raycast(transform.position, orientation.right, out rightWallHit, wallCheckDistance, whatIsWall);
        wallLeft = Physics.Raycast(transform.position, -orientation.right, out leftWallHit, wallCheckDistance, whatIsWall);
    }

    private bool AboveGround()
    {
        return !Physics.Raycast(transform.position, Vector3.down, startHeight * 0.5f + minJumpHeight, whatIsGround);
    }

    private void StartWallRun()
    {
        if (isSliding) StopSlide();
        if (isCrouching && CanStandUp()) StopCrouch();

        isWallRunning = true;
        rb.useGravity = false;
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
    }

    private void WallRunningMovement()
    {
        rb.useGravity = false;
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

        Vector3 wallNormal = wallRight ? rightWallHit.normal : leftWallHit.normal;
        Vector3 wallForward = Vector3.Cross(wallNormal, transform.up);

        // Разворачиваем вектор вдоль стены в ту сторону, куда смотрит игрок
        if ((orientation.forward - wallForward).magnitude > (orientation.forward - -wallForward).magnitude)
            wallForward = -wallForward;

        // Толкаем вперед вдоль стены
        rb.AddForce(wallForward * wallRunForce, ForceMode.Force);

        // Ограничиваем скорость на стене
        Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        if (flatVel.magnitude > wallRunSpeed)
            rb.linearVelocity = flatVel.normalized * wallRunSpeed;

        // Прижимаем к стене, если игрок сам не тянет в противоположную сторону
        if (!(wallLeft && horizontalInput > 0f) && !(wallRight && horizontalInput < 0f))
            rb.AddForce(-wallNormal * 100f, ForceMode.Force);
    }

    private void StopWallRun()
    {
        isWallRunning = false;
        rb.useGravity = true;
    }

    private void WallJump()
    {
        exitingWall = true;
        exitWallTimer = exitWallTime;
        StopWallRun();

        Vector3 wallNormal = wallRight ? rightWallHit.normal : leftWallHit.normal;
        Vector3 forceToApply = transform.up * wallJumpUpForce + wallNormal * wallJumpSideForce;

        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        rb.AddForce(forceToApply, ForceMode.Impulse);
    }

    // ================= СКЛОНЫ И ЭФФЕКТЫ КАМЕРЫ =================

    private bool OnSlope()
    {
        if (Physics.Raycast(transform.position, Vector3.down, out slopeHit, startHeight * 0.5f + 0.35f, whatIsGround))
        {
            float angle = Vector3.Angle(Vector3.up, slopeHit.normal);
            return angle < maxSlopeAngle && angle != 0f;
        }
        return false;
    }

    private Vector3 GetSlopeMoveDirection(Vector3 direction)
    {
        return Vector3.ProjectOnPlane(direction, slopeHit.normal).normalized;
    }

    private void UpdateCameraHeightAndEffects()
    {
        // Плавная высота глаз при приседании/слайде
        if (cameraPos != null)
        {
            float targetY = (isCrouching || isSliding) ? crouchCameraY : standCameraY;
            Vector3 pos = cameraPos.localPosition;
            pos.y = Mathf.Lerp(pos.y, targetY, Time.deltaTime * cameraLerpSpeed);
            cameraPos.localPosition = pos;
        }

        if (playerCamera == null) return;

        // Наклон камеры на стенах
        if (isWallRunning)
            playerCamera.DoTilt(wallLeft ? -wallCameraTilt : wallCameraTilt);
        else
            playerCamera.DoTilt(0f);

        // Изменение FOV
        if (isWallRunning)
            playerCamera.DoFov(wallRunFov);
        else if (isSliding)
            playerCamera.DoFov(slideFov);
        else if (state == MovementState.Sprinting)
            playerCamera.DoFov(sprintFov);
        else
            playerCamera.DoFov(normalFov);
    }
}
using UnityEngine;

/// <summary>
/// Поворот камеры мышкой с ограничениями (влево/вправо/вверх/вниз) и зумом колёсиком.
/// Общий для снайпера и бинокльщика: у каждого свои значения в инспекторе.
/// Повесь на объект, который должен вращаться (камеру или её родителя).
/// Ограничения считаются от того направления, куда объект смотрит в сцене до старта игры.
/// </summary>
public class LimitedLook : MonoBehaviour
{
    [Header("Камера")]
    [Tooltip("Если пусто - возьмётся камера из этого объекта или его детей")]
    [SerializeField] Camera cam;

    [Header("Поворот")]
    [SerializeField] float sensitivity = 2f;
    [Tooltip("На сколько градусов можно повернуть влево и вправо от начального направления")]
    [SerializeField] float yawLimit = 40f;
    [SerializeField] float pitchUpLimit = 20f;
    [SerializeField] float pitchDownLimit = 15f;
    [Tooltip("0 = без сглаживания. 10-20 = плавное движение")]
    [SerializeField] float smoothing = 0f;
    [SerializeField] bool invertY = false;

    [Header("Зум (колёсико мыши)")]
    [SerializeField] bool allowZoom = true;
    [Tooltip("Самое широкое поле зрения (камера отдалена)")]
    [SerializeField] float maxFov = 70f;
    [Tooltip("Самое узкое поле зрения (максимальное приближение)")]
    [SerializeField] float minFov = 20f;
    [Tooltip("Стартовое поле зрения. 0 = взять то, что стоит у самой камеры")]
    [SerializeField] float startFov = 0f;
    [SerializeField] float zoomStep = 5f;
    [SerializeField] float zoomSmoothing = 12f;
    [Tooltip("При приближении поворот мыши становится медленнее. Выключи, если нужна одинаковая чувствительность")]
    [SerializeField] bool slowerWhenZoomedIn = true;

    [Header("Курсор")]
    [Tooltip("Прятать и блокировать курсор. Esc - отпустить, клик - снова захватить")]
    [SerializeField] bool lockCursor = true;

    Quaternion baseLocalRotation;
    float yaw, pitch;
    float smoothYaw, smoothPitch;
    float targetFov;
    bool baseSynced;
    int skipLookFrames;

    public bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;
    /// <summary>Кадр, когда курсор был захвачен (чтобы клик захвата не считался выстрелом).</summary>
    public int LockedAtFrame { get; private set; } = -1;

    void Awake()
    {
        if (cam == null) cam = GetComponentInChildren<Camera>();
        baseLocalRotation = transform.localRotation;

        if (cam != null)
        {
            float start = startFov > 0f ? startFov : cam.fieldOfView;
            targetFov = Mathf.Clamp(start, minFov, maxFov);
            cam.fieldOfView = targetFov;
        }
    }

    void OnEnable()
    {
        skipLookFrames = 4;
        if (lockCursor) LockCursor();
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
            skipLookFrames = 4;
    }

    /// <summary>
    /// Call after Netcode finishes syncing the spawn transform so yaw/pitch limits
    /// center on the park instead of the prefab's default (0,0,0) orientation.
    /// </summary>
    public void SyncBaseRotation(bool aimAtParkCenter = true)
    {
        if (aimAtParkCenter && transform.position.sqrMagnitude > 1f)
        {
            Vector3 toPark = Vector3.zero - transform.position;
            if (toPark.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(toPark.normalized, Vector3.up);
        }

        baseLocalRotation = transform.localRotation;
        yaw = 0f;
        pitch = 0f;
        smoothYaw = 0f;
        smoothPitch = 0f;
        baseSynced = true;
        skipLookFrames = 4;
    }

    void Update()
    {
        if (!baseSynced)
            SyncBaseRotation(true);

        if (lockCursor)
        {
            if (GameInput.KeyDown(KeyCode.Escape))
            {
                ReleaseCursor();
                return;
            }

            if (!CursorLocked)
            {
                if (GameInput.LeftClickDown()) LockCursor();
                return;
            }
        }

        if (skipLookFrames > 0)
        {
            skipLookFrames--;
            HandleZoom();
            return;
        }

        // чем сильнее приближение, тем медленнее поворот - так точнее целиться
        float zoomFactor = (slowerWhenZoomedIn && cam != null) ? cam.fieldOfView / maxFov : 1f;
        float sens = sensitivity * GameSettings.MouseSensitivity;
        Vector2 delta = GameInput.MouseDelta;
        // Clamp single-frame spikes (5.0 here = 50px raw mouse delta since GameInput scales by 0.1)
        delta.x = Mathf.Clamp(delta.x, -5f, 5f);
        delta.y = Mathf.Clamp(delta.y, -5f, 5f);
        float mouseX = delta.x * sens * zoomFactor;
        float mouseY = delta.y * sens * zoomFactor * (invertY ? -1f : 1f);

        yaw = Mathf.Clamp(yaw + mouseX, -yawLimit, yawLimit);
        pitch = Mathf.Clamp(pitch - mouseY, -pitchUpLimit, pitchDownLimit);

        if (smoothing > 0f)
        {
            float t = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
            smoothYaw = Mathf.Lerp(smoothYaw, yaw, t);
            smoothPitch = Mathf.Lerp(smoothPitch, pitch, t);
        }
        else
        {
            smoothYaw = yaw;
            smoothPitch = pitch;
        }

        transform.localRotation = baseLocalRotation * Quaternion.Euler(smoothPitch, smoothYaw, 0f);

        HandleZoom();
    }

    void HandleZoom()
    {
        if (!allowZoom || cam == null) return;

        float scroll = GameInput.Scroll;
        if (scroll != 0f)
            targetFov = Mathf.Clamp(targetFov - scroll * zoomStep, minFov, maxFov);

        float t = 1f - Mathf.Exp(-zoomSmoothing * Time.deltaTime);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, t);
    }

    public void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        LockedAtFrame = Time.frameCount;
        skipLookFrames = 4;
    }

    /// <summary>Отпустить курсор (например, чтобы нажимать кнопки на win/lose панели).</summary>
    public void ReleaseCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // Показывает границы поворота в редакторе, когда объект выделен (до запуска игры)
    void OnDrawGizmosSelected()
    {
        if (Application.isPlaying) return;

        Vector3 p = transform.position;
        const float length = 30f;

        Vector3 upLeft = p + Dir(-pitchUpLimit, -yawLimit) * length;
        Vector3 upRight = p + Dir(-pitchUpLimit, yawLimit) * length;
        Vector3 downLeft = p + Dir(pitchDownLimit, -yawLimit) * length;
        Vector3 downRight = p + Dir(pitchDownLimit, yawLimit) * length;

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(p, upLeft);
        Gizmos.DrawLine(p, upRight);
        Gizmos.DrawLine(p, downLeft);
        Gizmos.DrawLine(p, downRight);
        Gizmos.DrawLine(upLeft, upRight);
        Gizmos.DrawLine(upRight, downRight);
        Gizmos.DrawLine(downRight, downLeft);
        Gizmos.DrawLine(downLeft, upLeft);
    }

    Vector3 Dir(float pitchDeg, float yawDeg)
    {
        return transform.rotation * Quaternion.Euler(pitchDeg, yawDeg, 0f) * Vector3.forward;
    }
}
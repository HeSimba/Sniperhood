using UnityEngine;

/// <summary>
/// Управление снайпера: ЛКМ = выстрел (один за уровень).
/// Луч идёт из центра прицела. Если попали в человека из толпы - передаём его в CrowdManager.
/// Повесь рядом с LimitedLook на объект снайпера.
/// </summary>
public class SniperController : MonoBehaviour
{
    [SerializeField] Camera scopeCamera;
    [SerializeField] LimitedLook look;
    [SerializeField] CrowdManager crowd;

    [Header("Выстрел")]
    [SerializeField] float maxDistance = 500f;
    [Tooltip("Какие слои пуля может задеть. Здания тоже должны тут быть, чтобы блокировать пулю")]
    [SerializeField] LayerMask hitMask = ~0;
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip shotClip;

    bool hasShot;
    float lastFocusTime;

    void Awake()
    {
        if (scopeCamera == null) scopeCamera = GetComponentInChildren<Camera>();
        if (look == null) look = GetComponent<LimitedLook>();
        lastFocusTime = Time.unscaledTime;
    }

    // Клик, которым игрок вернул фокус окну игры, не должен считаться выстрелом
    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus) lastFocusTime = Time.unscaledTime;
    }

    void Start()
    {
        // когда паника закончится, отпускаем курсор, чтобы можно было нажимать кнопки на панели
        if (crowd != null && crowd.onPanicFinished != null)
            crowd.onPanicFinished.AddListener(HandlePanicFinished);
    }

    void OnDestroy()
    {
        if (crowd != null && crowd.onPanicFinished != null)
            crowd.onPanicFinished.RemoveListener(HandlePanicFinished);
    }

    void Update()
    {
        if (hasShot || crowd == null || crowd.PanicStarted) return;
        if (Time.unscaledTime - lastFocusTime < 0.3f) return; // только что вернули фокус окну
        if (look != null && (!look.CursorLocked || Time.frameCount <= look.LockedAtFrame)) return;

        if (GameInput.LeftClickDown())
            Shoot();
    }

    void Shoot()
    {
        hasShot = true;

        CrowdAgent victim = null;
        Transform origin = scopeCamera.transform;

        if (Physics.Raycast(origin.position, origin.forward, out RaycastHit hit, maxDistance, hitMask, QueryTriggerInteraction.Ignore))
            victim = hit.collider.GetComponentInParent<CrowdAgent>(); // null, если попали в землю/здание

        if (audioSource != null && shotClip != null)
            audioSource.PlayOneShot(shotClip);

        crowd.OnShot(victim);

        // после выстрела прицел больше не двигается
        if (look != null) look.enabled = false;
    }

    void HandlePanicFinished(bool win)
    {
        if (look != null) look.ReleaseCursor();
    }
}
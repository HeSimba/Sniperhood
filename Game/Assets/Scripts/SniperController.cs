using UnityEngine;

/// <summary>
/// Sniper controls: LMB = shot (one per level).
/// The ray starts at the center of the scope. If it hits a person from the crowd, we pass them to CrowdManager.
/// Attach it next to LimitedLook on the sniper object.
/// </summary>
public class SniperController : MonoBehaviour
{
    [SerializeField] Camera scopeCamera;
    [SerializeField] LimitedLook look;
    [SerializeField] CrowdManager crowd;

    [Header("Shot")]
    [SerializeField] float maxDistance = 500f;
    [Tooltip("Which layers the bullet can hit. Buildings must be included here too, so they block the bullet")]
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

    // The click that returned focus to the game window must not count as a shot
    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus) lastFocusTime = Time.unscaledTime;
    }

    void Start()
    {
        // when the panic is over, release the cursor so the buttons on the panel can be clicked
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
        if (Time.unscaledTime - lastFocusTime < 0.3f) return;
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
            victim = hit.collider.GetComponentInParent<CrowdAgent>(); // null if we hit the ground/a building

        if (audioSource != null && shotClip != null)
            audioSource.PlayOneShot(shotClip);

        crowd.OnShot(victim);
        if (look != null) look.enabled = false;
    }

    void HandlePanicFinished(bool win)
    {
        if (look != null) look.ReleaseCursor();
    }
}
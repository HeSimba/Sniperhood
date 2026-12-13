using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Right-click hold zoom with Mouse Scroll FOV adjustment for Sniper and Spotter.
/// Also ensures only the local owner's Camera, AudioListener, and LimitedLook are active.
/// Attach to the root of SniperPrefab and SpotterPrefab (next to NetworkObject).
/// </summary>
public class ScopeZoom : NetworkBehaviour
{
    [SerializeField] Camera targetCamera;
    [SerializeField] float normalFov = 60f;
    [SerializeField] float defaultZoomFov = 20f;
    [SerializeField] float minFov = 6f;
    [SerializeField] float maxFov = 35f;
    [SerializeField] float scrollStep = 4f;
    [SerializeField] float zoomSpeed = 12f;

    public bool IsZoomed { get; private set; }

    float currentZoomFov;

    void Awake()
    {
        if (targetCamera == null)
            targetCamera = GetComponentInChildren<Camera>(true);

        currentZoomFov = Mathf.Clamp(defaultZoomFov, minFov, maxFov);
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (targetCamera == null)
            targetCamera = GetComponentInChildren<Camera>(true);

        // Only the local owner should render from this camera or control LimitedLook.
        if (targetCamera != null)
            targetCamera.enabled = IsOwner;

        var listener = GetComponentInChildren<AudioListener>(true);
        if (listener != null)
            listener.enabled = IsOwner;

        var look = GetComponentInChildren<LimitedLook>(true);
        if (look != null)
        {
            look.enabled = IsOwner;
            if (IsOwner)
            {
                look.SyncBaseRotation(true);
                look.LockCursor();
            }
        }

        var bino = GetComponentInChildren<BinocularsController>(true);
        if (bino != null)
            bino.enabled = IsOwner;
    }

    void Update()
    {
        if (!IsOwner) return;
        if (targetCamera == null || Mouse.current == null) return;

        if (TargetManager.Instance != null && TargetManager.Instance.gameEnded.Value)
        {
            IsZoomed = false;
            return;
        }

        IsZoomed = Mouse.current.rightButton.isPressed;

        if (IsZoomed)
        {
            float scrollY = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                currentZoomFov = Mathf.Clamp(
                    currentZoomFov - Mathf.Sign(scrollY) * scrollStep,
                    minFov,
                    maxFov);
            }
        }

        float desiredFov = IsZoomed ? currentZoomFov : normalFov;
        float t = 1f - Mathf.Exp(-zoomSpeed * Time.deltaTime);
        targetCamera.fieldOfView = Mathf.Lerp(targetCamera.fieldOfView, desiredFov, t);
    }
}

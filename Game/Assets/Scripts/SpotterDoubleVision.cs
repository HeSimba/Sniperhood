using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Creates a slightly offset secondary GhostCamera rendering to a half-res RenderTexture
/// strictly for the local owner of SpotterPrefab, producing a strabismus / double-vision effect.
/// Displayed behind the binoculars mask and briefing paper by GameHUD.
/// </summary>
public class SpotterDoubleVision : NetworkBehaviour
{
    [SerializeField] private float eyeOffsetDegrees = 1.8f;
    [SerializeField, Range(0f, 1f)] private float ghostOpacity = 0.38f;
    [SerializeField] private int renderWidth = 960;
    [SerializeField] private int renderHeight = 540;

    public RenderTexture GhostTexture { get; private set; }
    public float GhostOpacity => ghostOpacity;

    private Camera mainCamera;
    private Camera ghostCamera;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner) return;

        mainCamera = GetComponentInChildren<Camera>(true);
        if (mainCamera == null)
        {
            Debug.LogWarning("[SpotterDoubleVision] No main Camera found on SpotterPrefab.");
            return;
        }

        int w = Mathf.Max(256, renderWidth);
        int h = Mathf.Max(144, renderHeight);
        GhostTexture = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32)
        {
            name = "SpotterGhostRT",
            filterMode = FilterMode.Bilinear
        };
        GhostTexture.Create();

        var ghostGo = new GameObject("GhostCamera");
        ghostGo.transform.SetParent(mainCamera.transform, false);
        ghostGo.transform.localPosition = Vector3.zero;
        ghostGo.transform.localEulerAngles = new Vector3(0f, eyeOffsetDegrees, 0f);
        ghostGo.transform.localScale = Vector3.one;

        ghostCamera = ghostGo.AddComponent<Camera>();
        ghostCamera.CopyFrom(mainCamera);
        ghostCamera.targetTexture = GhostTexture;
        ghostCamera.depth = mainCamera.depth - 1f;
        ghostCamera.enabled = true;
    }

    private void LateUpdate()
    {
        if (!IsOwner) return;
        if (mainCamera == null || ghostCamera == null) return;

        ghostCamera.fieldOfView = mainCamera.fieldOfView;
        ghostCamera.transform.localEulerAngles = new Vector3(0f, eyeOffsetDegrees, 0f);
    }

    public override void OnDestroy()
    {
        base.OnDestroy();

        if (ghostCamera != null)
            ghostCamera.targetTexture = null;

        if (GhostTexture != null)
        {
            GhostTexture.Release();
            Destroy(GhostTexture);
            GhostTexture = null;
        }
    }
}

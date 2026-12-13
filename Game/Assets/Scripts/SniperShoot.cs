using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class SniperShoot : NetworkBehaviour
{
    [SerializeField] private Camera sniperCamera;
    [SerializeField] private float maxDistance = 2000f;
    [SerializeField] private float hitRadius = 0.25f;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip shotClip;

    private AudioClip generatedClip;

    private void Start()
    {
        if (sniperCamera == null)
            sniperCamera = GetComponentInChildren<Camera>(true);

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        if (shotClip == null)
        {
            generatedClip = CreateProceduralGunshot();
            shotClip = generatedClip;
        }
    }

    private void Update()
    {
        if (!IsOwner) return;
        if (GameHUD.IsSettingsOpen) return;

        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        if (TargetManager.Instance == null)
        {
            Debug.LogWarning("[SniperShoot] TargetManager.Instance is NULL!");
            return;
        }

        if (TargetManager.Instance.gameEnded.Value)
            return;

        if (sniperCamera == null)
        {
            sniperCamera = GetComponentInChildren<Camera>(true);
            if (sniperCamera == null)
            {
                Debug.LogWarning("[SniperShoot] Sniper Camera tapılmadı!");
                return;
            }
        }

        PlayGunshot();

        Ray ray = sniperCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (Physics.SphereCast(ray, hitRadius, out RaycastHit hit, maxDistance))
        {
            NPCIdentity npc = hit.collider.GetComponentInParent<NPCIdentity>();
            if (npc != null)
            {
                Debug.Log($"[SniperShoot] VURULDU: {npc.name} (ID: {npc.npcId})");
                TargetManager.Instance.SubmitShotServerRpc(npc.npcId);
            }
            else
            {
                Debug.Log($"[SniperShoot] NPC olmayan obyektə dəydi: {hit.collider.name}");
                TargetManager.Instance.NotifyShotFiredServerRpc();
            }
        }
        else
        {
            Debug.Log("[SniperShoot] Boşluğa atəş açıldı.");
            TargetManager.Instance.NotifyShotFiredServerRpc();
        }
    }

    private void PlayGunshot()
    {
        if (audioSource != null && shotClip != null)
            audioSource.PlayOneShot(shotClip, 0.9f);
    }

    private static AudioClip CreateProceduralGunshot()
    {
        const int sampleRate = 44100;
        const float duration = 0.42f;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        var rng = new System.Random(1337);
        float lpNoise = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;

            // Sharp initial supersonic crack + decaying white noise tail
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float crackEnv = Mathf.Exp(-t * 28f);
            float tailEnv = Mathf.Exp(-t * 9.5f);

            // Simple one-pole low-pass for body/reverb tail
            lpNoise = Mathf.Lerp(lpNoise, white, 0.25f);

            // Punchy low-frequency pitch-dropping thump (150 Hz -> 42 Hz)
            float freq = 42f + 108f * Mathf.Exp(-t * 24f);
            float thump = Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * 18f);

            float s = (white * crackEnv * 0.85f) + (lpNoise * tailEnv * 0.45f) + (thump * 0.9f);
            // Soft saturation for punch
            samples[i] = Mathf.Clamp((float)System.Math.Tanh(s * 1.4), -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("ProceduralSniperShot", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    public override void OnDestroy()
    {
        base.OnDestroy();
        if (generatedClip != null)
        {
            Destroy(generatedClip);
            generatedClip = null;
        }
    }
}

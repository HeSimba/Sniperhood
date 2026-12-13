using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Applies Deuteranopia (red-green color blindness) via a URP Global Volume Channel Mixer
/// strictly for the local owner of SniperPrefab.
/// </summary>
public class SniperColorBlindness : NetworkBehaviour
{
    [SerializeField] private float volumePriority = 10f;

    private Volume globalVolume;
    private VolumeProfile runtimeProfile;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        var cam = GetComponentInChildren<Camera>(true);
        if (cam != null)
        {
            var camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null)
                camData.renderPostProcessing = true;
        }

        if (!IsOwner)
        {
            // Ensure no color-blindness volume is active on non-owner machines (e.g. Spotter).
            var existing = GetComponentInChildren<Volume>(true);
            if (existing != null) existing.enabled = false;
            return;
        }

        SetupDeuteranopiaVolume();
    }

    private void SetupDeuteranopiaVolume()
    {
        var volObj = new GameObject("DeuteranopiaVolume");
        volObj.transform.SetParent(transform, false);

        globalVolume = volObj.AddComponent<Volume>();
        globalVolume.isGlobal = true;
        globalVolume.priority = volumePriority;
        globalVolume.weight = 1f;

        runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        var mixer = runtimeProfile.Add<ChannelMixer>(true);

        // Deuteranopia (red-green color blindness)
        mixer.redOutRedIn.Override(62.5f);
        mixer.redOutGreenIn.Override(37.5f);
        mixer.redOutBlueIn.Override(0f);

        mixer.greenOutRedIn.Override(70f);
        mixer.greenOutGreenIn.Override(30f);
        mixer.greenOutBlueIn.Override(0f);

        mixer.blueOutRedIn.Override(0f);
        mixer.blueOutGreenIn.Override(30f);
        mixer.blueOutBlueIn.Override(70f);

        globalVolume.profile = runtimeProfile;
    }

    public override void OnDestroy()
    {
        base.OnDestroy();
        if (runtimeProfile != null)
        {
            Destroy(runtimeProfile);
            runtimeProfile = null;
        }
    }
}

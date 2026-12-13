using System;
using UnityEngine;

/// <summary>
/// PlayerPrefs-backed language, mouse sensitivity, and master volume settings.
/// </summary>
public static class GameSettings
{
    public enum Language { AZ, EN }

    private const string KeyLanguage = "GameLanguage";
    private const string KeySensitivity = "MouseSensitivity";
    private const string KeyVolume = "MasterVolume";

    public static event Action OnSettingsChanged;

    private static bool loaded;
    private static Language currentLanguage = Language.AZ;
    private static float mouseSensitivity = 1.0f;
    private static float masterVolume = 1.0f;

    public static Language CurrentLanguage
    {
        get { EnsureLoaded(); return currentLanguage; }
        set
        {
            EnsureLoaded();
            if (currentLanguage == value) return;
            currentLanguage = value;
            PlayerPrefs.SetInt(KeyLanguage, (int)value);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }
    }

    public static float MouseSensitivity
    {
        get { EnsureLoaded(); return mouseSensitivity; }
        set
        {
            EnsureLoaded();
            float clamped = Mathf.Clamp(value, 0.3f, 2.5f);
            if (Mathf.Approximately(mouseSensitivity, clamped)) return;
            mouseSensitivity = clamped;
            PlayerPrefs.SetFloat(KeySensitivity, clamped);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }
    }

    public static float MasterVolume
    {
        get { EnsureLoaded(); return masterVolume; }
        set
        {
            EnsureLoaded();
            float clamped = Mathf.Clamp01(value);
            if (Mathf.Approximately(masterVolume, clamped)) return;
            masterVolume = clamped;
            AudioListener.volume = clamped;
            PlayerPrefs.SetFloat(KeyVolume, clamped);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitOnLoad()
    {
        loaded = false;
        EnsureLoaded();
    }

    private static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        int langInt = PlayerPrefs.GetInt(KeyLanguage, (int)Language.AZ);
        currentLanguage = langInt == (int)Language.EN ? Language.EN : Language.AZ;
        mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KeySensitivity, 1.0f), 0.3f, 2.5f);
        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyVolume, 1.0f));
        AudioListener.volume = masterVolume;
    }
}

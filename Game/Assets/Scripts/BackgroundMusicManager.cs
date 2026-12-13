using UnityEngine;

/// <summary>
/// Plays a random background music track from musicTracks in 2D loop mode.
/// Picks a fresh random track at Start and whenever a new round resets.
/// Respects GameSettings.MasterVolume automatically via AudioListener.volume.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class BackgroundMusicManager : MonoBehaviour
{
    [SerializeField] private AudioClip[] musicTracks;
    [SerializeField, Range(0f, 1f)] private float baseVolume = 0.25f;

    private AudioSource audioSource;
    private int lastTrackIndex = -1;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.spatialBlend = 0f;
        audioSource.loop = true;
        audioSource.playOnAwake = false;
        audioSource.volume = baseVolume;
    }

    private void OnEnable()
    {
        TargetManager.OnRoundReset += HandleRoundReset;
    }

    private void OnDisable()
    {
        TargetManager.OnRoundReset -= HandleRoundReset;
    }

    private void Start()
    {
        PlayRandomTrack();
    }

    private void HandleRoundReset()
    {
        PlayRandomTrack();
    }

    public void PlayRandomTrack()
    {
        if (audioSource == null || musicTracks == null || musicTracks.Length == 0)
            return;

        int chosen = Random.Range(0, musicTracks.Length);
        if (musicTracks.Length > 1 && chosen == lastTrackIndex)
        {
            chosen = (chosen + Random.Range(1, musicTracks.Length)) % musicTracks.Length;
        }

        AudioClip clip = musicTracks[chosen];
        if (clip == null) return;

        lastTrackIndex = chosen;
        audioSource.volume = baseVolume;
        audioSource.clip = clip;
        audioSource.Play();
        Debug.Log("[BackgroundMusicManager] Playing track: " + clip.name);
    }
}

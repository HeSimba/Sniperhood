using UnityEngine;

/// <summary>
/// Spotter controller: looks through binoculars (rotation and zoom are handled by LimitedLook),
/// and lowers the binoculars on key press to look at the target description paper.
/// Attach next to LimitedLook on the spotter object.
/// </summary>
public class BinocularsController : MonoBehaviour
{
    [SerializeField] LimitedLook look;

    [Header("Target Description Paper")]
    [Tooltip("UI object for the paper (optional)")]
    [SerializeField] GameObject paperUI;
    [Tooltip("Binoculars UI overlay that hides while looking at the paper (optional)")]
    [SerializeField] GameObject binocularsOverlay;
    [SerializeField] KeyCode paperKey = KeyCode.Q;
    [Tooltip("true = paper is visible while holding the key. false = press to show, press again to hide")]
    [SerializeField] bool holdToShow = true;

    bool showingPaper;

    void Awake()
    {
        if (look == null) look = GetComponent<LimitedLook>();
    }

    void Start()
    {
        SetPaper(false);
    }

    void Update()
    {
        bool wantPaper = showingPaper;

        if (holdToShow)
            wantPaper = GameInput.KeyHeld(paperKey);
        else if (GameInput.KeyDown(paperKey))
            wantPaper = !showingPaper;

        if (wantPaper != showingPaper)
            SetPaper(wantPaper);
    }

    void SetPaper(bool show)
    {
        showingPaper = show;

        if (paperUI != null) paperUI.SetActive(show);
        if (binocularsOverlay != null) binocularsOverlay.SetActive(!show);

        // disable binoculars movement while looking at the paper
        if (look != null) look.enabled = !show;
    }
}
using UnityEngine;

/// <summary>
/// Управление бинокльщика: смотрит в бинокль (поворот и зум делает LimitedLook),
/// а по клавише опускает бинокль и смотрит на бумагу с приметами.
/// Повесь рядом с LimitedLook на объект бинокльщика.
/// </summary>
public class BinocularsController : MonoBehaviour
{
    [SerializeField] LimitedLook look;

    [Header("Бумага с приметами")]
    [Tooltip("UI-объект с бумагой (необязательно)")]
    [SerializeField] GameObject paperUI;
    [Tooltip("UI-оверлей бинокля, который прячется, пока смотрим на бумагу (необязательно)")]
    [SerializeField] GameObject binocularsOverlay;
    [SerializeField] KeyCode paperKey = KeyCode.Q;
    [Tooltip("true = бумага видна, пока держишь клавишу. false = нажал - показал, нажал - убрал")]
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

        // пока смотрим на бумагу, бинокль не двигается
        if (look != null) look.enabled = !show;
    }
}
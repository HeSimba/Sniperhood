using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// In-game HUD: Sniper crosshair/scope, Spotter binoculars, double-vision ghost layer,
/// briefing paper (Q), Settings menu (ESC) with AZ/EN localization, and Win/Lose + Restart screen.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class GameHUD : MonoBehaviour
{
    public static bool IsSettingsOpen { get; private set; }

    [SerializeField] private Sprite sniperScopeSprite;
    [SerializeField] private Sprite binocularsSprite;

    UIDocument doc;
    VisualElement boundRoot;
    VisualElement sniperCrosshair, sniperScope, binocularsOverlay;
    Image scopeImage, binocularsImage, doubleVisionImage;
    Label panicBanner, paperHint, paperTitle, paperTarget, paperNote;
    VisualElement paper;

    VisualElement settingsOverlay;
    Label settingsTitle, langLabel, sensLabel, volLabel;
    Button langAzBtn, langEnBtn, resumeBtn, settingsExitBtn;
    Slider sensSlider, volSlider;

    VisualElement resultOverlay;
    Label resultTitle, resultSubtitle;
    Button restartBtn, resultExitBtn;

    bool paperOpen;
    bool settingsOpen;
    bool panicBannerVisible;
    bool gameEnded;
    bool lastWon;
    TargetManager.EndReason lastReason;
    bool isSpotter;
    bool isSniper;
    ScopeZoom localScopeZoom;
    SpotterDoubleVision localDoubleVision;
    float nextRoleCheck;

    void Awake()
    {
        doc = GetComponent<UIDocument>();
    }

    void OnEnable()
    {
        TargetManager.OnGameEnded += HandleGameEnded;
        TargetManager.OnPanicStarted += HandlePanicStarted;
        TargetManager.OnRoundReset += HandleRoundReset;
        GameSettings.OnSettingsChanged += RefreshLocalizedTexts;
        TryBind();
    }

    void OnDisable()
    {
        TargetManager.OnGameEnded -= HandleGameEnded;
        TargetManager.OnPanicStarted -= HandlePanicStarted;
        TargetManager.OnRoundReset -= HandleRoundReset;
        GameSettings.OnSettingsChanged -= RefreshLocalizedTexts;
        IsSettingsOpen = false;
    }

    bool TryBind()
    {
        var root = doc != null ? doc.rootVisualElement : null;
        if (root == null) return false;
        if (root == boundRoot && paperHint != null) return true;

        doubleVisionImage = root.Q<Image>("double-vision-overlay");
        sniperCrosshair = root.Q<VisualElement>("sniper-crosshair");
        sniperScope = root.Q<VisualElement>("sniper-scope");
        scopeImage = root.Q<Image>("scope-image");
        binocularsOverlay = root.Q<VisualElement>("binoculars-overlay");
        binocularsImage = root.Q<Image>("binoculars-image");

        panicBanner = root.Q<Label>("panic-banner");
        paperHint = root.Q<Label>("paper-hint");
        paper = root.Q<VisualElement>("paper");
        paperTitle = root.Q<Label>("paper-title");
        paperTarget = root.Q<Label>("paper-target");
        paperNote = root.Q<Label>("paper-note");

        settingsOverlay = root.Q<VisualElement>("settings-overlay");
        settingsTitle = root.Q<Label>("settings-title");
        langLabel = root.Q<Label>("lang-label");
        sensLabel = root.Q<Label>("sens-label");
        volLabel = root.Q<Label>("vol-label");
        langAzBtn = root.Q<Button>("lang-az-btn");
        langEnBtn = root.Q<Button>("lang-en-btn");
        resumeBtn = root.Q<Button>("resume-btn");
        settingsExitBtn = root.Q<Button>("settings-exit-btn");
        sensSlider = root.Q<Slider>("sens-slider");
        volSlider = root.Q<Slider>("vol-slider");

        resultOverlay = root.Q<VisualElement>("result-overlay");
        resultTitle = root.Q<Label>("result-title");
        resultSubtitle = root.Q<Label>("result-subtitle");
        restartBtn = root.Q<Button>("restart-btn");
        resultExitBtn = root.Q<Button>("result-exit-btn");

        boundRoot = root;

        if (doubleVisionImage != null)
        {
            doubleVisionImage.scaleMode = ScaleMode.StretchToFill;
            doubleVisionImage.pickingMode = PickingMode.Ignore;
        }

        if (scopeImage != null)
        {
            scopeImage.sprite = sniperScopeSprite;
            scopeImage.scaleMode = ScaleMode.ScaleToFit;
            scopeImage.pickingMode = PickingMode.Ignore;
        }

        if (binocularsImage != null)
        {
            binocularsImage.sprite = binocularsSprite;
            binocularsImage.scaleMode = ScaleMode.ScaleAndCrop;
            binocularsImage.pickingMode = PickingMode.Ignore;
        }

        if (langAzBtn != null)
            langAzBtn.clicked += () => GameSettings.CurrentLanguage = GameSettings.Language.AZ;
        if (langEnBtn != null)
            langEnBtn.clicked += () => GameSettings.CurrentLanguage = GameSettings.Language.EN;
        if (resumeBtn != null)
            resumeBtn.clicked += () => SetSettingsOpen(false);
        if (settingsExitBtn != null)
            settingsExitBtn.clicked += OnExitClicked;
        if (restartBtn != null)
            restartBtn.clicked += OnRestartClicked;
        if (resultExitBtn != null)
            resultExitBtn.clicked += OnExitClicked;

        if (sensSlider != null)
        {
            sensSlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
            sensSlider.RegisterValueChangedCallback(evt => GameSettings.MouseSensitivity = evt.newValue);
        }
        if (volSlider != null)
        {
            volSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
            volSlider.RegisterValueChangedCallback(evt => GameSettings.MasterVolume = evt.newValue);
        }

        RefreshLocalizedTexts();

        if (paperHint == null)
        {
            Debug.LogWarning("[GameHUD] UI elements not found in GameHUD.uxml (is the UIDocument using GameHUD.uxml?).");
            return false;
        }
        return true;
    }

    void Update()
    {
        if (!TryBind()) return;

        // Re-check local role, ScopeZoom, and DoubleVision twice a second (role prefabs spawn after Start).
        if (Time.unscaledTime >= nextRoleCheck || (localScopeZoom == null && (isSniper || isSpotter)))
        {
            nextRoleCheck = Time.unscaledTime + 0.5f;
            bool nowSniper = DetectLocalSniper();
            bool nowSpotter = !nowSniper && DetectLocalSpotter();
            localScopeZoom = FindLocalScopeZoom();
            localDoubleVision = FindLocalDoubleVision();

            if (nowSniper != isSniper || nowSpotter != isSpotter)
            {
                string role = nowSniper ? "Sniper" : (nowSpotter ? "Spotter" : "None");
                Debug.Log("[GameHUD] Local role detected: " + role);
                isSniper = nowSniper;
                isSpotter = nowSpotter;
                RefreshLocalizedTexts();
            }
            else
            {
                isSniper = nowSniper;
                isSpotter = nowSpotter;
            }

            bool inGame = (isSniper || isSpotter) && !gameEnded;
            paperHint.EnableInClassList("hidden", !inGame);
            if (!isSpotter && paperOpen) SetPaper(false);
        }

        if (gameEnded) return;

        // ESC toggles Settings during active gameplay
        if ((isSniper || isSpotter) && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            SetSettingsOpen(!settingsOpen);

        if (settingsOpen) return;

        // Spotter briefing paper toggle
        if (isSpotter)
        {
            if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame)
            {
                SetPaper(!paperOpen);
                Debug.Log("[GameHUD] Q pressed, paper " + (paperOpen ? "opened" : "closed"));
            }

            if (paperOpen)
            {
                paperTarget.text = TargetManager.Instance != null
                    ? TargetManager.Instance.GetTargetDescription()
                    : GetLoadingText();
            }
        }

        // Scope / Crosshair / Binoculars / Double Vision overlays
        bool zoomed = localScopeZoom != null && localScopeZoom.IsZoomed;

        if (scopeImage != null)
        {
            if (scopeImage.sprite != sniperScopeSprite)
                scopeImage.sprite = sniperScopeSprite;

            float h = sniperScope != null ? sniperScope.resolvedStyle.height : 0f;
            if (h > 1f)
                scopeImage.style.width = h;
        }

        if (binocularsImage != null && binocularsImage.sprite != binocularsSprite)
            binocularsImage.sprite = binocularsSprite;

        if (doubleVisionImage != null)
        {
            bool showGhost = isSpotter && localDoubleVision != null && localDoubleVision.GhostTexture != null;
            if (showGhost)
            {
                if (doubleVisionImage.image != localDoubleVision.GhostTexture)
                    doubleVisionImage.image = localDoubleVision.GhostTexture;
                doubleVisionImage.style.opacity = localDoubleVision.GhostOpacity;
            }
            doubleVisionImage.EnableInClassList("hidden", !showGhost);
        }

        if (sniperCrosshair != null)
            sniperCrosshair.EnableInClassList("hidden", !(isSniper && !zoomed));

        if (sniperScope != null)
            sniperScope.EnableInClassList("hidden", !(isSniper && zoomed));

        if (binocularsOverlay != null)
            binocularsOverlay.EnableInClassList("hidden", !(isSpotter && zoomed));
    }

    void SetSettingsOpen(bool open)
    {
        settingsOpen = open;
        IsSettingsOpen = open;

        if (settingsOverlay != null)
            settingsOverlay.EnableInClassList("hidden", !open);

        if (open)
        {
            SetPaper(false);
            if (sniperCrosshair != null) sniperCrosshair.AddToClassList("hidden");
            if (sniperScope != null) sniperScope.AddToClassList("hidden");
            if (binocularsOverlay != null) binocularsOverlay.AddToClassList("hidden");

            SetLocalLookEnabled(false);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            RefreshLocalizedTexts();
        }
        else if (!gameEnded)
        {
            SetLocalLookEnabled(true);
            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            UnityEngine.Cursor.visible = false;
        }
    }

    void OnRestartClicked()
    {
        if (TargetManager.Instance != null)
            TargetManager.Instance.RestartRoundServerRpc();
    }

    void OnExitClicked()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            NetworkManager.Singleton.Shutdown();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void RefreshLocalizedTexts()
    {
        bool en = GameSettings.CurrentLanguage == GameSettings.Language.EN;

        if (panicBanner != null)
            panicBanner.text = en ? "PANIC! The target is escaping!" : "TƏLAŞ! Hədəf qaçır!";

        if (paperHint != null)
        {
            if (isSpotter)
                paperHint.text = en ? "[Q] Target Brief | [ESC] Settings" : "[Q] Hədəf Kağızı | [ESC] Tənzimləmələr";
            else
                paperHint.text = en ? "[ESC] Settings" : "[ESC] Tənzimləmələr";
        }

        if (paperTitle != null)
            paperTitle.text = en ? "TARGET BRIEFING" : "HƏDƏF MƏLUMATI";

        if (paperNote != null)
            paperNote.text = en
                ? "Note: The Sniper is color-blind — red and olive/green tones may look similar."
                : "Qeyd: Snayper rəng korudur — qırmızı və zeytuni/yaşıl tonları qarışdıra bilər.";

        if (paperTarget != null)
            paperTarget.text = TargetManager.Instance != null
                ? TargetManager.Instance.GetTargetDescription()
                : GetLoadingText();

        if (settingsTitle != null)
            settingsTitle.text = en ? "Settings" : "Tənzimləmələr";

        if (langLabel != null)
            langLabel.text = en ? "Language" : "Dil";

        if (sensLabel != null)
            sensLabel.text = (en ? "Mouse Sensitivity: " : "Siçan Həssaslığı: ") + GameSettings.MouseSensitivity.ToString("0.0") + "x";

        if (volLabel != null)
            volLabel.text = (en ? "Master Volume: " : "Səs Səviyyəsi: ") + Mathf.RoundToInt(GameSettings.MasterVolume * 100f) + "%";

        if (resumeBtn != null)
            resumeBtn.text = en ? "Resume" : "Davam et";

        if (restartBtn != null)
            restartBtn.text = en ? "Play Again" : "Yenidən Başla";

        string exitText = en ? "Exit" : "Çıxış";
        if (settingsExitBtn != null)
            settingsExitBtn.text = exitText;
        if (resultExitBtn != null)
            resultExitBtn.text = exitText;

        if (langAzBtn != null) langAzBtn.EnableInClassList("lang-active", !en);
        if (langEnBtn != null) langEnBtn.EnableInClassList("lang-active", en);

        if (sensSlider != null) sensSlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
        if (volSlider != null) volSlider.SetValueWithoutNotify(GameSettings.MasterVolume);

        if (gameEnded)
            ApplyResultTexts(lastWon, lastReason);
    }

    string GetLoadingText()
    {
        return GameSettings.CurrentLanguage == GameSettings.Language.EN ? "Loading target..." : "Hədəf yüklənir...";
    }

    void ApplyResultTexts(bool won, TargetManager.EndReason reason)
    {
        bool en = GameSettings.CurrentLanguage == GameSettings.Language.EN;
        if (won)
        {
            resultTitle.text = en ? "VICTORY!" : "QƏLƏBƏ!";
            resultSubtitle.text = en ? "Target eliminated successfully." : "Hədəf uğurla məhv edildi.";
        }
        else if (reason == TargetManager.EndReason.TargetEscaped)
        {
            resultTitle.text = en ? "DEFEAT!" : "MƏĞLUBİYYƏT!";
            resultSubtitle.text = en ? "The target escaped!" : "Hədəf qaçdı!";
        }
        else
        {
            resultTitle.text = en ? "DEFEAT!" : "MƏĞLUBİYYƏT!";
            resultSubtitle.text = en ? "You shot the wrong person." : "Səhv adamı vurdunuz.";
        }
    }

    static bool DetectLocalSniper()
    {
        foreach (var s in FindObjectsByType<SniperShoot>(FindObjectsSortMode.None))
        {
            var no = s.GetComponentInParent<NetworkObject>();
            if (no != null && no.IsSpawned && no.IsOwner) return true;
        }
        foreach (var s in FindObjectsByType<SniperController>(FindObjectsSortMode.None))
        {
            var no = s.GetComponentInParent<NetworkObject>();
            if (no != null && no.IsSpawned && no.IsOwner) return true;
        }
        return false;
    }

    static bool DetectLocalSpotter()
    {
        foreach (var b in FindObjectsByType<BinocularsController>(FindObjectsSortMode.None))
        {
            var no = b.GetComponentInParent<NetworkObject>();
            if (no != null && no.IsSpawned && no.IsOwner) return true;
        }
        return false;
    }

    static ScopeZoom FindLocalScopeZoom()
    {
        foreach (var sz in FindObjectsByType<ScopeZoom>(FindObjectsSortMode.None))
        {
            if (sz.IsSpawned && sz.IsOwner) return sz;
        }
        return null;
    }

    static SpotterDoubleVision FindLocalDoubleVision()
    {
        foreach (var dv in FindObjectsByType<SpotterDoubleVision>(FindObjectsSortMode.None))
        {
            if (dv.IsSpawned && dv.IsOwner) return dv;
        }
        return null;
    }

    static void SetLocalLookEnabled(bool enabled)
    {
        foreach (var l in FindObjectsByType<LimitedLook>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var no = l.GetComponentInParent<NetworkObject>();
            if (no != null && no.IsSpawned && no.IsOwner)
            {
                l.enabled = enabled;
                if (enabled) l.LockCursor();
            }
        }
    }

    void SetPaper(bool open)
    {
        paperOpen = open;
        paper.EnableInClassList("hidden", !open);
        if (open)
            paperTarget.text = TargetManager.Instance != null
                ? TargetManager.Instance.GetTargetDescription()
                : GetLoadingText();
    }

    void HandlePanicStarted()
    {
        if (gameEnded) return;
        panicBannerVisible = true;
        if (!TryBind()) return;
        RefreshLocalizedTexts();
        if (panicBanner != null)
            panicBanner.RemoveFromClassList("hidden");
    }

    void HandleGameEnded(bool won, TargetManager.EndReason reason)
    {
        gameEnded = true;
        lastWon = won;
        lastReason = reason;
        panicBannerVisible = false;
        if (!TryBind()) return;

        if (settingsOpen) SetSettingsOpen(false);
        SetPaper(false);
        paperHint.AddToClassList("hidden");
        if (panicBanner != null) panicBanner.AddToClassList("hidden");
        if (doubleVisionImage != null) doubleVisionImage.AddToClassList("hidden");
        if (sniperCrosshair != null) sniperCrosshair.AddToClassList("hidden");
        if (sniperScope != null) sniperScope.AddToClassList("hidden");
        if (binocularsOverlay != null) binocularsOverlay.AddToClassList("hidden");

        resultOverlay.RemoveFromClassList("result-win");
        resultOverlay.RemoveFromClassList("result-lose");
        resultOverlay.AddToClassList(won ? "result-win" : "result-lose");
        ApplyResultTexts(won, reason);
        RefreshLocalizedTexts();

        resultOverlay.RemoveFromClassList("hidden");

        SetLocalLookEnabled(false);
        UnityEngine.Cursor.lockState = CursorLockMode.None;
        UnityEngine.Cursor.visible = true;
    }

    void HandleRoundReset()
    {
        gameEnded = false;
        panicBannerVisible = false;
        if (!TryBind()) return;

        SetSettingsOpen(false);
        SetPaper(false);
        if (panicBanner != null) panicBanner.AddToClassList("hidden");
        resultOverlay.AddToClassList("hidden");

        bool inGame = isSniper || isSpotter;
        paperHint.EnableInClassList("hidden", !inGame);
        RefreshLocalizedTexts();

        SetLocalLookEnabled(true);
        UnityEngine.Cursor.lockState = CursorLockMode.Locked;
        UnityEngine.Cursor.visible = false;
    }
}

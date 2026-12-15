using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro; // Add TextMeshPro namespace

public partial class UIManager : MonoBehaviour
{
  [Header("UI Elements")]
  public Text scoreText;
  public Text highScoreText;
  public GameObject gameOverPanel;
  public Text finalScoreText;
  public Button restartButton;
  public Text placementTimerText; // Text at the bottom for catcher placement timer

  [Header("Gem Speedup Timer")]
  public TextMeshProUGUI gemSpeedupTimerText; // TextMeshPro component for the countdown
  public float fadeOutDuration = 0.5f; // Duration of the fade out animation in seconds

  [Header("HUD (auto-created if not assigned)")]
  [Tooltip("Top-center score tracker. Auto-created on a screen-space canvas if left blank.")]
  public TextMeshProUGUI scoreDisplay;
  [Tooltip("Top-left lives tracker. Auto-created on a screen-space canvas if left blank.")]
  public TextMeshProUGUI livesDisplay;
  [Tooltip("Screen-space canvas used for the score tracker and floating score pop-ups. " +
           "Auto-created if left blank and no other canvas is in the scene.")]
  public Canvas hudCanvas;

  // RectTransform that fills Screen.safeArea (sized by SafeAreaFitter). All UI we
  // build at runtime is parented to this so it never sits under the notch / camera
  // cutout / gesture region. Falls back to hudCanvas.transform if not yet built.
  private RectTransform safeAreaRoot;
  private Transform UiRoot => safeAreaRoot != null ? safeAreaRoot.transform : (hudCanvas != null ? hudCanvas.transform : null);

  [Header("Game Settings")]
  public float gameOverDelay = 1.0f;

  private int highScore = 0;
  private int highScoreAtRoundStart = 0;
  private long totalPoints = 0;
  private bool gameIsOver = false;
  private int scoreCreditedThisRun;
  private bool isFadingOut = false;
  private float fadeTimer = 0f;
  private Color originalTextColor;

  // The "real" score we're tweening toward (set by UpdateScore from the GemCatcher event)
  // and the value currently being rendered. Update() interpolates displayedScore toward
  // targetScore and rewrites the score text once the displayed integer changes.
  private int targetScore = 0;
  private float displayedScoreFloat = 0f;
  private int lastRenderedScore = -1;

  // Active panel fades — each panel transitions from fromAlpha to toAlpha over duration
  // seconds, then is optionally deactivated. We use unscaled time so menu transitions
  // are unaffected by the game-over hit-stop.
  private struct PanelFade
  {
    public CanvasGroup group;
    public GameObject panelObject;
    public float duration, age, fromAlpha, toAlpha;
    public bool deactivateOnEnd;
  }
  private readonly List<PanelFade> activeFades = new List<PanelFade>();

  // TMP-equivalent of `finalScoreText` for the auto-built game over panel. Now only
  // shows the headline "Final Score: X" line; the gem breakdown lives in the icon list.
  private TextMeshProUGUI autoFinalScoreText;

  // Container that holds one `[icon][× N]` row per caught gem on the auto-built panel.
  // Rebuilt every time we show the game-over screen.
  private RectTransform autoGemIconsContainer;
  private readonly List<GameObject> spawnedIconRows = new List<GameObject>();

  [Header("Menu Panels (auto-created if not assigned)")]
  [Tooltip("Main menu shown at scene load. Hosts Play / Daily Challenge / Help buttons.")]
  public GameObject mainMenuPanel;
  [Tooltip("How-to-play panel reached from the main menu.")]
  public GameObject helpPanel;

  // Auto-created in EnsureSettingsPanel, opened from a small gear button on
  // the main menu. Hosts Music / SFX volume sliders and Haptics toggle.
  private GameObject settingsPanel;
  private RectTransform settingsStackRect;
  private GameObject privacyOptionsRow;
  private Button privacyOptionsButton;
  private TextMeshProUGUI privacyOptionsButtonLabel;
  private TextMeshProUGUI privacyOptionsStatusTmp;

  // Blocks first-run menu interaction until a neutral age band is selected
  // and, for adults, UMP has finished its launch-time consent flow.
  private GameObject agePrivacyPanel;
  private GameObject agePrivacyChoiceButtons;
  private TextMeshProUGUI agePrivacyStatusTmp;
  private string agePrivacyLoadingMessage = "";

  // Level select panel — auto-created, opened from the Levels button.
  private GameObject levelSelectPanel;

  // Shop panel — auto-created, opened from the Shop button.
  private GameObject shopPanel;
  // Shop preview objects (cleaned up when shop closes).
  private GameObject shopPreviewRoot;
  private Camera shopPreviewCamera;
  private RenderTexture shopPreviewRT;
  private GameObject shopPreviewCatchy;
  private string shopPreviewWearableId; // currently previewing
  private string shopSelectedId;        // currently selected card
  private string shopActiveTab = "wearables"; // "wearables" or "skins"
  private TextMeshProUGUI shopBalanceText;
  private Transform shopGridContainer;
  private GameObject shopActionArea;    // buy/equip bar at bottom
  private Transform shopTabContainer;
  // Premium gem-skin tiles use live previews of their source materials.
  private readonly Dictionary<string, RenderTexture> shopSkinTileRenderTextures =
      new Dictionary<string, RenderTexture>();
  private GameObject shopSkinTilePreviewRoot;

  // Auto-created on first request. Shown when the OS backgrounds the app
  // (incoming call, home button, app switcher) so the player can resume on
  // their own terms. Time.timeScale is forced to 0 while it's visible.
  private GameObject pausePanel;

  // Full-screen colored Image used by FlashVignette to play a brief tinted
  // wash on power-up activation. Single shared Image (no GC churn between
  // pickups) modulated via Color.a in Update.
  private Image vignetteOverlay;
  private Color vignetteColor;
  private float vignetteAge;
  private float vignetteDuration;
  private float vignettePeakAlpha;

  // Tween state for the count-up number on the game-over panel. Avoids
  // depending on a tween library; lerped in Update each frame.
  private float finalScoreTweenAge;
  private float finalScoreTweenDuration;
  private int finalScoreTweenTarget;
  private bool finalScoreTweenActive;

  // ---- Continue offer and rewarded refill --------------------------------
  // Shown once over the first eligible game-over screen. The ad service only
  // reports success after Google grants the reward and the ad closes.
  private GameObject rewardedContinuePanel;
  private Button rewardedContinueAcceptButton;
  private Button rewardedContinueDeclineButton;
  private TextMeshProUGUI rewardedContinueStatusTmp;
  private Image rewardedContinueCardImage;
  private TextMeshProUGUI rewardedContinueFallbackTitleTmp;
  private RectTransform rewardedContinueCardRect;
  private bool rewardedContinueInProgress;
  private bool rewardedContinueLostFocus;
  private int rewardedContinueAttemptId;
  private Coroutine rewardedAdTimeoutCoroutine;
  private bool sceneTransitionPending;
  private const float ContinueCardReferenceWidth = 860f;
  private const float ContinueCardScreenWidth = 0.9f;

  // ---- Daily Challenge UI references --------------------------------------
  // Cached so we can refresh the menu button label, hide retry on daily
  // game-over, and tick the live countdown on the cooldown screen.
  private Button dailyChallengeMenuButton;
  private TextMeshProUGUI dailyChallengeButtonLabel;
  private Image dailyChallengeButtonBg;
  private const bool ShowMainMenuHighScore = false;
  private TextMeshProUGUI bestScoreMenuTmp;
  private GameObject bestScoreMenuGo;
  private TextMeshProUGUI totalPointsMenuTmp;
  private GameObject totalPointsMenuGo;
  private Button removeAdsMenuButton;
  private const float SettingsContentWidth = 940f;
  private const float SettingsRowHeight = 116f;
  private const float SettingsActionButtonWidth = 380f;
  private const float SettingsPrivacyRowHeight = 178f;
  private const string PrivacyPolicyUrl = "https://gemcatch.app/privacy-policy/";
  private const float SubpageBackArrowFontSize = 128f;
  private static readonly Dictionary<int, Sprite> ResourceSpriteCache =
      new Dictionary<int, Sprite>();

  // Cooldown panel — shown when the player taps Daily Challenge but has
  // already played today.
  private GameObject dailyCooldownPanel;
  private TextMeshProUGUI dailyCooldownDayTmp;
  private TextMeshProUGUI dailyCooldownStreakTmp;
  private TextMeshProUGUI dailyCooldownScoreTmp;
  private TextMeshProUGUI dailyCooldownBestTmp;
  private TextMeshProUGUI dailyCooldownTimerTmp;

  // Daily-mode flavor for the shared game-over panel — title swap and a
  // subtitle that shows "Day N · Streak X". Cached at panel-build time.
  private TextMeshProUGUI gameOverTitleTmp;
  private GameObject gameOverNewHighScoreGo;
  private TextMeshProUGUI gameOverDailySubtitleTmp;

  // ---- Power-up HUD ------------------------------------------------------
  // Vertical stack of slot rows on the upper-left, one per PowerUpType. Each
  // row is a colored background + a TMP label like "WIDE  5.2s". Active slots
  // show their full color; inactive slots are hidden. Built lazily.
  private RectTransform powerUpHudContainer;
  private GameObject[] powerUpSlotRoots;
  private TextMeshProUGUI[] powerUpSlotLabels;
  private Image[] powerUpSlotBgs;

  // ---- Test-mode overlay -------------------------------------------------
  // DEV-ONLY top-of-screen banner that announces "TEST MODE • NEXT: <label>"
  // while ObjectPooler.powerUpOnlyTestMode is on. The label portion is tinted
  // to the upcoming power-up's theme color so the developer can preview the
  // pickup's hue before it drops. Built lazily the first time test mode is
  // detected; toggled visible via TickTestModeOverlay each frame.
  private GameObject testModeOverlayRoot;
  private TextMeshProUGUI testModeOverlayLabel;

  // ---- Combo HUD ---------------------------------------------------------
  // Lives directly below the score, top-right. Hidden when combo == 0; shows
  // "COMBO ×N" otherwise, with color/scale escalation as the multiplier grows.
  private RectTransform comboDisplayRoot;
  private TextMeshProUGUI comboDisplayTmp;
  private RectTransform comboProgressFill;
  private Image comboProgressImage;
  // Smoothed scale target so OnComboChanged can pop the HUD without us writing
  // an animation system — Update() interpolates current scale toward this value
  // every frame using unscaled time.
  private float comboTargetScale = 1f;
  // Set by OnComboTierUp; Update() pulses the HUD on the frame after.
  private bool comboTierUpPending = false;

  private ObjectPooler objectPooler;

  /// <summary>
  /// Singleton handle other systems use to drive the UI (pause overlay,
  /// vignette flashes, etc.). Assigned in Awake so it's available as soon
  /// as auto-bootstrapped managers come online.
  /// </summary>
  public static UIManager Instance { get; private set; }

  void Awake()
  {
    if (Instance != null && Instance != this) return;
    Instance = this;

    // Redirect legacy or non-gameplay entry points to the unified gameplay scene.
    string currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
    if (currentScene != "Tutorial")
    {
      string expectedScene = LevelManager.GameplaySceneName;
      if (currentScene != expectedScene)
      {
        UnityEngine.SceneManagement.SceneManager.LoadScene(expectedScene);
        return;
      }
    }

    // Load high score early so the menu panel can display it.
    highScore = PlayerPrefs.GetInt(HighScoreKey(), 0);
    totalPoints = long.Parse(PlayerPrefs.GetString("TotalPoints", "0"));

    // Build the menu overlay early so it's visible on the very first frame,
    // avoiding a flash of the bare scene on level 2/3 relaunch.
    EnsureHudCanvas();
    EnsureMainMenuPanel();
    if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
  }

  void Start()
  {
    levelAtSceneLoad = LevelManager.SelectedLevel;

    // If the app started/restarted and the loaded scene doesn't match the
    // player's last selected level, redirect to the correct scene immediately.
    // Skip this check for the Tutorial scene (it's a special standalone scene).
    string currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
    if (currentScene == "Tutorial")
    {
      // Bootstrap tutorial: set white background, spawn TutorialManager, hide menu
      GameState.IsTutorial = true;
      Camera.main.backgroundColor = Color.white;
      Camera.main.clearFlags = CameraClearFlags.SolidColor;
      // Hide the background plane if present
      GameObject bgPlane = GameObject.Find("BackgroundPlane");
      if (bgPlane != null) bgPlane.SetActive(false);
      GameObject midPlane = GameObject.Find("MidgroundPlane");
      if (midPlane != null) midPlane.SetActive(false);
      // Hide the main Plane (cave background) so it doesn't show behind white
      GameObject mainPlane = GameObject.Find("Plane");
      if (mainPlane != null) mainPlane.SetActive(false);
      // Hide decorative rocks and gems from the standalone tutorial scene.
      foreach (string objName in new[] {
          "Rock2", "Rock5A",
          "Magic_Gem_9", "Magic_Gem_9 (1)",
          "Magic_Gem_13", "Magic_Gem_13 (1)", "Magic_Gem_13 (2)",
          "Magic_Gem_14", "Magic_Gem_14 (1)" })
      {
        GameObject obj = GameObject.Find(objName);
        if (obj != null) obj.SetActive(false);
      }
      // Disable CaveBackgroundFit so it doesn't overwrite the white camera bg
      CaveBackgroundFit cbf = FindObjectOfType<CaveBackgroundFit>();
      if (cbf != null) cbf.enabled = false;
      // Create TutorialManager
      if (TutorialManager.Instance == null)
      {
        new GameObject("TutorialManager").AddComponent<TutorialManager>();
      }
    }
    else
    {
      // Scene redirect now happens in Awake(); no need to check here.
    }

    // Initialize UI
    if (gameOverPanel != null)
    {
      gameOverPanel.SetActive(false);
    }

    // Load high score from PlayerPrefs (per-level)
    highScore = PlayerPrefs.GetInt(HighScoreKey(), 0);
    totalPoints = long.Parse(PlayerPrefs.GetString("TotalPoints", "0"));
    UpdateHighScoreText();

    // Subscribe to score change events
    GemCatcher.OnScoreChanged += UpdateScore;
    GemCatcher.OnLivesChanged += UpdateLives;
    GemCatcher.OnGameOver += HandleGameOverEvent;
    GemCatcher.OnGameWon += HandleGameWonEvent;
    GemCatcher.OnGemCaught += HandleGemCaught;
    GemCatcher.OnGemMissed += HandleGemMissed;
    GemCatcher.OnBonusLifeAwarded += HandleBonusLifeAwarded;

    // Power-up events: banner + HUD slot reveal on activate, slot hide on
    // expire, special "SHIELDED!" floating text when a miss is absorbed.
    PowerUpManager.OnActivated += HandlePowerUpActivated;
    PowerUpManager.OnExpired += HandlePowerUpExpired;
    PowerUpManager.OnShieldConsumed += HandleShieldConsumed;

    // Combo / streak — live HUD updates plus a celebratory "tier up" pulse.
    ComboManager.OnComboChanged += HandleComboChanged;
    ComboManager.OnComboTierUp += HandleComboTierUp;
    ComboManager.OnComboBroken += HandleComboBroken;


    // Bomb special-gem events — distinct floating text +
    // extra fx beyond the standard catch / miss visuals.
    GemCatcher.OnBombHit += HandleBombHit;

    if (IAPManager.RemoveAdsPurchaseEnabled)
    {
      IAPManager.OnAdsRemoved += HandleAdsRemoved;
    }
    AdsManager.OnRewardedAvailabilityChanged += HandleRewardedAvailabilityChanged;
    AdsManager.OnPrivacyStateChanged += HandlePrivacyStateChanged;
    AdsManager.OnPrivacyOptionsStateChanged += HandlePrivacyOptionsStateChanged;

    // Make sure we have a top-right score tracker, top-left lives tracker, and
    // a game-over panel even if nothing was wired up in the Inspector.
    EnsureHudCanvas();
    EnsureScoreDisplay();
    EnsureLivesDisplay();
    EnsurePowerUpHud();
    EnsureComboDisplay();
    EnsureGameOverPanel();
    EnsureMainMenuPanel();
    EnsureHelpPanel();
    UpdateLives(GemCatcher.Lives);

    // Subscribe to placement-phase events from the pooler.
    objectPooler = FindObjectOfType<ObjectPooler>();
    if (objectPooler != null)
    {
      objectPooler.PlacementPhaseStarted += OnPlacementPhaseStarted;
      objectPooler.PlacementTimerUpdated += OnPlacementTimerUpdated;
      objectPooler.PlacementPhaseEnded += OnPlacementPhaseEnded;
    }

    // Add listener to restart button
    if (restartButton != null)
    {
      restartButton.onClick.AddListener(RestartGame);
    }

    // Initialize the gem speedup timer text
    InitializeGemSpeedupTimer();

    // "Try Again" reloads the scene and sets SkipMainMenuOnLoad=true so the player
    // jumps straight into a new round; "Main Menu" reloads without that flag and we
    // land here.
    if (GameState.SkipMainMenuOnLoad)
    {
      GameState.SkipMainMenuOnLoad = false;
      if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
      ShowGameplay();
    }
    else if (s_returnToLevelSelect)
    {
      s_returnToLevelSelect = false;
      ShowMainMenu();
      OnLevelsClicked();
    }
    else
    {
      ShowMainMenu();
    }

    RefreshAgePrivacyGate();
    RefreshPrivacySettingsRow();
  }

  void InitializeGemSpeedupTimer()
  {
    // Auto-build a big top-center countdown number on the safe-area-aware HUD if the
    // developer didn't wire one up in the Inspector. This lets the placement-phase
    // countdown work zero-config and avoids the every-frame error spam we used to
    // emit when the field was null.
    if (gemSpeedupTimerText == null)
    {
      EnsureHudCanvas();
      if (UiRoot == null) return;

      GameObject go = new GameObject("PlacementCountdown (auto)", typeof(RectTransform));
      go.transform.SetParent(UiRoot, false);
      RectTransform rt = go.GetComponent<RectTransform>();
      rt.anchorMin = new Vector2(0.5f, 1f);
      rt.anchorMax = new Vector2(0.5f, 1f);
      rt.pivot = new Vector2(0.5f, 1f);
      rt.anchoredPosition = new Vector2(0f, -180f);
      rt.sizeDelta = new Vector2(400f, 220f);

      gemSpeedupTimerText = go.AddComponent<TextMeshProUGUI>();
      gemSpeedupTimerText.alignment = TextAlignmentOptions.Center;
      gemSpeedupTimerText.fontSize = 200f;
      gemSpeedupTimerText.fontStyle = FontStyles.Bold;
      gemSpeedupTimerText.color = new Color(1f, 0.92f, 0.5f);
      gemSpeedupTimerText.text = "";
      gemSpeedupTimerText.gameObject.SetActive(false);
    }
    else if (UiRoot != null && gemSpeedupTimerText.transform.parent != UiRoot)
    {
      // Scene-placed timer — reparent under safe area so it isn't blocked
      // by the camera island / Dynamic Island on any phone.
      gemSpeedupTimerText.transform.SetParent(UiRoot, false);
    }

    // Hide the countdown until the placement phase actually starts.
    gemSpeedupTimerText.text = "";
    gemSpeedupTimerText.gameObject.SetActive(false);

    originalTextColor = gemSpeedupTimerText.color;
  }

  void Update()
  {
    TickScoreCountUp();
    TickMenuFades();
    TickDailyCooldown();
    RefreshPowerUpHud();
    TickComboDisplay();
    TickLevelProgress();
    TickVignetteFlash();
    TickFinalScoreCountUp();
    TickTestModeOverlay();
    TickAgePrivacyLoading();
    if (rewardedContinuePanel != null
        && rewardedContinuePanel.activeInHierarchy)
    {
      UpdateRewardedContinueScale();
    }

    // Handle fade out animation if active
    if (isFadingOut && gemSpeedupTimerText != null)
    {
      fadeTimer += Time.deltaTime;
      float normalizedTime = Mathf.Clamp01(fadeTimer / fadeOutDuration);

      // Update alpha based on time
      Color newColor = originalTextColor;
      newColor.a = Mathf.Lerp(1f, 0f, normalizedTime);
      gemSpeedupTimerText.color = newColor;

      // When fade is complete, hide the text and reset
      if (normalizedTime >= 1f)
      {
        gemSpeedupTimerText.gameObject.SetActive(false);
        isFadingOut = false;
        fadeTimer = 0f;

        // Reset the color for next time
        newColor.a = 1f;
        gemSpeedupTimerText.color = newColor;
      }
    }
  }

  void UpdateScore(int newScore)
  {
    // Tween toward the new score instead of snapping — Update() drives the display.
    targetScore = newScore;

    // Check for new high score immediately (the tween is just visual flavour).
    if (newScore > highScore)
    {
      highScore = newScore;
      PlayerPrefs.SetInt(HighScoreKey(), highScore);
      UpdateHighScoreText();
    }
  }

  // Drives the visual tween of the score display each frame. Slow on small deltas, fast
  // on large ones so a "+20" pops a bit but a "+100" doesn't take seconds to roll.
  void TickScoreCountUp()
  {
    bool atRest = Mathf.Approximately(displayedScoreFloat, targetScore) && lastRenderedScore == targetScore;

    if (!atRest)
    {
      float diff = targetScore - displayedScoreFloat;
      // Scale rate by the magnitude of the gap so big jumps catch up fast.
      float rate = Mathf.Max(40f, Mathf.Abs(diff) * 6f);
      if (diff > 0) displayedScoreFloat = Mathf.Min(targetScore, displayedScoreFloat + rate * Time.unscaledDeltaTime);
      else if (diff < 0) displayedScoreFloat = Mathf.Max(targetScore, displayedScoreFloat - rate * Time.unscaledDeltaTime);

      int rendered = Mathf.RoundToInt(displayedScoreFloat);
      if (rendered != lastRenderedScore)
      {
        lastRenderedScore = rendered;
        if (scoreText != null) scoreText.text = rendered.ToString("N0");
        if (scoreDisplay != null) scoreDisplay.text = rendered.ToString("N0");

        // Quick scale pop on the score display when the number changes — a tiny detail
        // that makes the HUD feel alive. The ease-back below pulls it to 1.0 again.
        if (scoreDisplay != null)
        {
          scoreDisplay.transform.localScale = Vector3.one * 1.18f;
        }
      }
    }

    // Always ease the score display's scale back to 1.0 — even when "at rest" we may
    // still be recovering from a prior pop.
    if (scoreDisplay != null && scoreDisplay.transform.localScale != Vector3.one)
    {
      scoreDisplay.transform.localScale = Vector3.Lerp(
          scoreDisplay.transform.localScale, Vector3.one,
          Mathf.Clamp01(12f * Time.unscaledDeltaTime));
    }

    // Same ease-back for the lives display. HandleBonusLifeAwarded pops it up to 1.4x;
    // this brings it back to rest over ~6 frames at 60fps.
    if (livesDisplay != null && livesDisplay.transform.localScale != Vector3.one)
    {
      livesDisplay.transform.localScale = Vector3.Lerp(
          livesDisplay.transform.localScale, Vector3.one,
          Mathf.Clamp01(10f * Time.unscaledDeltaTime));
    }
  }

  // ---------------------------------------------------------------------------
  // Panel fade transitions — replaces raw SetActive() so menus glide in/out.
  // ---------------------------------------------------------------------------

  void TickMenuFades()
  {
    if (activeFades.Count == 0) return;
    float dt = Time.unscaledDeltaTime;
    for (int i = activeFades.Count - 1; i >= 0; i--)
    {
      PanelFade f = activeFades[i];
      f.age += dt;
      float t = f.duration > 0f ? Mathf.Clamp01(f.age / f.duration) : 1f;
      // Smoothstep for a softer ease-in / ease-out feel.
      float eased = t * t * (3f - 2f * t);
      if (f.group != null) f.group.alpha = Mathf.Lerp(f.fromAlpha, f.toAlpha, eased);

      if (t >= 1f)
      {
        if (f.deactivateOnEnd && f.panelObject != null) f.panelObject.SetActive(false);
        activeFades.RemoveAt(i);
      }
      else
      {
        activeFades[i] = f;
      }
    }
  }

  // Fade `panel` in or out via its CanvasGroup. Adds the CanvasGroup if missing. While
  // hiding, the panel's CanvasGroup is set non-interactable immediately so users can't
  // click a fading-out button.
  void FadePanel(GameObject panel, bool show, float duration = 0.18f)
  {
    if (panel == null) return;
    CanvasGroup cg = panel.GetComponent<CanvasGroup>();
    if (cg == null) cg = panel.AddComponent<CanvasGroup>();

    // Cancel any in-flight fade for this group so we don't double-tween.
    for (int i = activeFades.Count - 1; i >= 0; i--)
    {
      if (activeFades[i].group == cg) activeFades.RemoveAt(i);
    }

    if (show)
    {
      if (!panel.activeSelf)
      {
        cg.alpha = 0f;
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
      }
      cg.interactable = true;
      cg.blocksRaycasts = true;
      activeFades.Add(new PanelFade
      {
        group = cg,
        panelObject = panel,
        duration = duration,
        age = 0f,
        fromAlpha = cg.alpha,
        toAlpha = 1f,
        deactivateOnEnd = false,
      });
    }
    else
    {
      // Block interaction immediately on hide.
      cg.interactable = false;
      cg.blocksRaycasts = false;
      if (!panel.activeSelf) return;
      activeFades.Add(new PanelFade
      {
        group = cg,
        panelObject = panel,
        duration = duration,
        age = 0f,
        fromAlpha = cg.alpha,
        toAlpha = 0f,
        deactivateOnEnd = true,
      });
    }
  }

  // Green "+20" pop-up at the catch location.
  void HandleGemCaught(int amount, Vector3 worldPosition)
  {
    SpawnFloatingScore(amount, worldPosition);
  }

  // Red "-1 ♥" pop-up at the miss location. Misses no longer deduct points; the
  // pop-up indicates that a life was lost instead.
  void HandleGemMissed(int amount, Vector3 worldPosition)
  {
    SpawnFloatingText("-1 \u2665", new Color(1.00f, 0.45f, 0.45f), worldPosition);
  }

  // Build a screen-space overlay canvas if there isn't one assigned and none exists in
  // the scene. This lets the score tracker + floating text work with zero setup.
  void EnsureHudCanvas()
  {
    if (hudCanvas == null)
    {
      Canvas existing = null;
      Canvas[] sceneCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
      foreach (Canvas candidate in sceneCanvases)
      {
        if (candidate.renderMode == RenderMode.ScreenSpaceOverlay
            && candidate.gameObject.scene.handle == gameObject.scene.handle)
        {
          existing = candidate;
          break;
        }
      }

      if (existing != null)
      {
        hudCanvas = existing;
      }
      else
      {
        GameObject canvasGo = new GameObject("HUD Canvas (auto)",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        hudCanvas = canvasGo.GetComponent<Canvas>();
        hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hudCanvas.sortingOrder = 100;
      }
    }

    ConfigureHudCanvasScaler();
    EnsureSafeAreaRoot();
  }

  void ConfigureHudCanvasScaler()
  {
    if (hudCanvas == null) return;

    CanvasScaler scaler = hudCanvas.GetComponent<CanvasScaler>();
    if (scaler == null)
    {
      scaler = hudCanvas.gameObject.AddComponent<CanvasScaler>();
    }

    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
    scaler.referenceResolution = new Vector2(1080f, 1920f);
    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
    scaler.matchWidthOrHeight = 0.5f;
  }

  // Builds a full-bleed RectTransform inside the HUD canvas that the SafeAreaFitter
  // resizes every frame to match Screen.safeArea. All HUD/menu elements parent to it
  // (via UiRoot) so they automatically dodge phone notches and gesture regions.
  void EnsureSafeAreaRoot()
  {
    if (safeAreaRoot != null || hudCanvas == null) return;

    GameObject go = new GameObject("SafeAreaContent (auto)",
        typeof(RectTransform), typeof(SafeAreaFitter));
    go.transform.SetParent(hudCanvas.transform, false);
    safeAreaRoot = go.GetComponent<RectTransform>();
    safeAreaRoot.anchorMin = Vector2.zero;
    safeAreaRoot.anchorMax = Vector2.one;
    safeAreaRoot.offsetMin = Vector2.zero;
    safeAreaRoot.offsetMax = Vector2.zero;

    // Many Android phones place the front camera lens INSIDE the safe area
    // that the OS reports — Unity has no way to detect this and our top-
    // anchored UI (Game Over title, Daily Done banner, etc.) ends up overlapping
    // the lens. Add an extra top inset so anything anchored to the top of the
    // safe area is pushed below the camera bezel.
    SafeAreaFitter fitter = go.GetComponent<SafeAreaFitter>();
    if (fitter != null)
    {
#if UNITY_ANDROID
      fitter.extraTopPixels = 60f;
#elif UNITY_IOS
      // iPhone Dynamic Island / camera pill extends into the safe area on some
      // models (e.g. iPhone 16 E, 17 E). Add a small extra inset so HUD text
      // doesn't sit directly against the island boundary.
      fitter.extraTopPixels = 30f;
#endif
    }
  }

  // Auto-create a TMP score display anchored to the top center if none is wired up.
  void EnsureScoreDisplay()
  {
    if (scoreDisplay != null || hudCanvas == null) return;

    GameObject go = new GameObject("ScoreDisplay (auto)", typeof(RectTransform));
    go.transform.SetParent(UiRoot, false);

    RectTransform rect = go.GetComponent<RectTransform>();
    rect.anchorMin = new Vector2(0.5f, 1f);
    rect.anchorMax = new Vector2(0.5f, 1f);
    rect.pivot = new Vector2(0.5f, 1f);
    rect.anchoredPosition = new Vector2(0f, -20f);
    rect.anchorMin = new Vector2(0.28f, 1f);
    rect.anchorMax = new Vector2(0.72f, 1f);
    rect.sizeDelta = new Vector2(0f, 90f);

    scoreDisplay = go.AddComponent<TextMeshProUGUI>();
    scoreDisplay.alignment = TextAlignmentOptions.Center;
    scoreDisplay.fontSize = 64f;
    scoreDisplay.enableAutoSizing = true;
    scoreDisplay.fontSizeMin = 42f;
    scoreDisplay.fontSizeMax = 64f;
    scoreDisplay.raycastTarget = false;
    scoreDisplay.fontStyle = FontStyles.Bold;
    scoreDisplay.color = Color.white;
    scoreDisplay.text = GemCatcher.Score.ToString("N0");
  }

  // Auto-create a TMP lives display anchored to the top left if none is wired up.
  void EnsureLivesDisplay()
  {
    if (livesDisplay != null || hudCanvas == null) return;

    GameObject go = new GameObject("LivesDisplay (auto)", typeof(RectTransform));
    go.transform.SetParent(UiRoot, false);

    RectTransform rect = go.GetComponent<RectTransform>();
    rect.anchorMin = new Vector2(0f, 1f);
    rect.anchorMax = new Vector2(0f, 1f);
    rect.pivot = new Vector2(0f, 1f);
    rect.anchoredPosition = new Vector2(32f, -36f);
    rect.sizeDelta = new Vector2(240f, 80f);

    livesDisplay = go.AddComponent<TextMeshProUGUI>();
    livesDisplay.alignment = TextAlignmentOptions.TopLeft;
    livesDisplay.fontSize = 52f;
    livesDisplay.raycastTarget = false;
    livesDisplay.fontStyle = FontStyles.Bold;
    livesDisplay.color = Color.white;
  }

  void UpdateLives(int newLives)
  {
    if (livesDisplay == null) return;
    // Use the standard Black Heart Suit char so we don't depend on emoji fonts.
    livesDisplay.text = new string('\u2665', Mathf.Max(0, newLives));
    // Tint red when only one life is left for a bit of urgency.
    livesDisplay.color = newLives <= 1 ? new Color(1f, 0.45f, 0.45f) : Color.white;
  }

  // -------------------------------------------------------------------------
  // Power-up HUD — vertical stack of slot rows on the upper-left, below the
  // lives display. Each PowerUpType gets one slot; visible only while the
  // power-up is active.
  // -------------------------------------------------------------------------

  void EnsurePowerUpHud()
  {
    if (powerUpHudContainer != null || hudCanvas == null) return;
    if (UiRoot == null) return;

    // Container anchored top-left, dropped below the lives display (which
    // ends around y = -140). Width sized so it never crowds the score on
    // narrower devices; rows stack vertically inside.
    GameObject container = new GameObject("PowerUpHud (auto)", typeof(RectTransform));
    container.transform.SetParent(UiRoot, false);
    powerUpHudContainer = container.GetComponent<RectTransform>();
    powerUpHudContainer.anchorMin = new Vector2(0f, 1f);
    powerUpHudContainer.anchorMax = new Vector2(0f, 1f);
    powerUpHudContainer.pivot = new Vector2(0f, 1f);
    powerUpHudContainer.anchoredPosition = new Vector2(40f, -140f);
    powerUpHudContainer.sizeDelta = new Vector2(280f, 230f);

    PowerUpType[] order = new[]
    {
      PowerUpType.WiderCatcher,
      PowerUpType.DoubleScore,
    };
    powerUpSlotRoots = new GameObject[order.Length];
    powerUpSlotLabels = new TextMeshProUGUI[order.Length];
    powerUpSlotBgs = new Image[order.Length];

    const float rowHeight = 50f;
    const float rowSpacing = 8f;

    for (int i = 0; i < order.Length; i++)
    {
      GameObject row = new GameObject(
          "PowerUpSlot_" + order[i],
          typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
      row.transform.SetParent(container.transform, false);
      RectTransform rect = row.GetComponent<RectTransform>();
      rect.anchorMin = new Vector2(0f, 1f);
      rect.anchorMax = new Vector2(1f, 1f);
      rect.pivot = new Vector2(0.5f, 1f);
      rect.anchoredPosition = new Vector2(0f, -i * (rowHeight + rowSpacing));
      rect.sizeDelta = new Vector2(0f, rowHeight);

      Image bg = row.GetComponent<Image>();
      Color tint = PowerUpPickup.ColorForType(order[i]);
      // Slightly darker, semi-transparent backdrop so the white label pops on
      // any in-game background.
      bg.color = new Color(tint.r * 0.55f, tint.g * 0.55f, tint.b * 0.55f, 0.85f);

      GameObject labelGo = new GameObject("Label", typeof(RectTransform));
      labelGo.transform.SetParent(row.transform, false);
      RectTransform labelRect = labelGo.GetComponent<RectTransform>();
      labelRect.anchorMin = Vector2.zero;
      labelRect.anchorMax = Vector2.one;
      labelRect.offsetMin = new Vector2(16f, 0f);
      labelRect.offsetMax = new Vector2(-16f, 0f);

      TextMeshProUGUI label = labelGo.AddComponent<TextMeshProUGUI>();
      label.alignment = TextAlignmentOptions.MidlineLeft;
      label.fontStyle = FontStyles.Bold;
      label.color = Color.white;
      label.enableAutoSizing = true;
      label.fontSizeMin = 18f;
      label.fontSizeMax = 32f;
      label.enableWordWrapping = false;

      powerUpSlotRoots[i] = row;
      powerUpSlotLabels[i] = label;
      powerUpSlotBgs[i] = bg;

      // Hidden by default; revealed by RefreshPowerUpHud once a timer is set.
      row.SetActive(false);
    }
  }

  // Refreshes the visible / hidden state of each slot. Power-ups don't tick
  // down anymore (they're held until the first unshielded miss), so each slot
  // just shows its label while the corresponding state flag is true.
  void RefreshPowerUpHud()
  {
    if (powerUpSlotRoots == null) return;

    UpdatePowerUpSlot(0, PowerUpType.WiderCatcher, PowerUpManager.WiderCatcherActive);
    UpdatePowerUpSlot(1, PowerUpType.DoubleScore, PowerUpManager.DoubleScoreActive);
  }

  void UpdatePowerUpSlot(int idx, PowerUpType type, bool active)
  {
    if (powerUpSlotRoots == null || idx >= powerUpSlotRoots.Length) return;
    GameObject root = powerUpSlotRoots[idx];
    if (root == null) return;

    if (root.activeSelf != active) root.SetActive(active);
    if (!active) return;

    string text = PowerUpPickup.LabelForType(type);
    if (powerUpSlotLabels[idx] != null && powerUpSlotLabels[idx].text != text)
    {
      powerUpSlotLabels[idx].text = text;
    }
  }

  // -------------------------------------------------------------------------
  // Test-mode overlay (DEV-ONLY)
  // -------------------------------------------------------------------------
  // Displayed only while ObjectPooler.powerUpOnlyTestMode is on. Auto-creates
  // a top-center TMP label that reads "TEST MODE • NEXT: <upcoming type>"
  // with the type label tinted to that power-up's theme color so you can
  // preview the magenta-fire ExtraLife / blue Wide / yellow Shield / green
  // 2× look before the pickup actually drops. Polled in Update so the
  // overlay reacts immediately when the dev toggles the field at runtime.
  void TickTestModeOverlay()
  {
    if (objectPooler == null) return;

    bool active = objectPooler.powerUpOnlyTestMode;

    // Lazy-build the overlay only when test mode actually flips on, so a
    // shipping build with the toggle off never instantiates the GameObject.
    if (active && testModeOverlayLabel == null)
    {
      EnsureTestModeOverlay();
    }
    if (testModeOverlayRoot == null) return;

    if (testModeOverlayRoot.activeSelf != active)
    {
      testModeOverlayRoot.SetActive(active);
    }
    if (!active) return;

    PowerUpType nextType = objectPooler.TestModeNextPowerUp;
    string label = PowerUpPickup.LabelForType(nextType);
    Color tint = PowerUpPickup.ColorForType(nextType);
    string hex = ColorUtility.ToHtmlStringRGB(tint);
    // Two-tone rich-text: muted gray prefix + theme-colored label so the
    // upcoming power-up's HUE is visible at a glance, not just its name.
    testModeOverlayLabel.text =
        "<color=#888888>TEST MODE \u2022 NEXT:</color> " +
        "<color=#" + hex + ">" + label + "</color>";
  }

  void EnsureTestModeOverlay()
  {
    if (testModeOverlayRoot != null || hudCanvas == null) return;
    if (UiRoot == null) return;

    // Anchor TOP-CENTER, hugging the very top of the screen so it tucks
    // into the empty horizontal band between the top-left lives display
    // and the top-right score display. Kept thin (50px high) so it doesn't
    // crowd the play area, and centered so it never overlaps either of
    // those text rows even on narrow phones.
    testModeOverlayRoot = new GameObject(
        "TestModeOverlay (auto)",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    testModeOverlayRoot.transform.SetParent(UiRoot, false);

    RectTransform rect = testModeOverlayRoot.GetComponent<RectTransform>();
    rect.anchorMin = new Vector2(0.5f, 1f);
    rect.anchorMax = new Vector2(0.5f, 1f);
    rect.pivot = new Vector2(0.5f, 1f);
    rect.anchoredPosition = new Vector2(0f, -10f);
    rect.sizeDelta = new Vector2(560f, 50f);

    // Subtle dark backdrop so the rich-text colors stay legible against any
    // in-game background. Alpha low enough that it doesn't obscure the
    // catcher / falling gems behind it. raycastTarget=false on both the
    // backdrop AND the label so touch input passes straight through to the
    // catcher / drag handlers — the dev overlay never steals taps.
    Image bg = testModeOverlayRoot.GetComponent<Image>();
    bg.color = new Color(0f, 0f, 0f, 0.55f);
    bg.raycastTarget = false;

    GameObject labelGo = new GameObject("Label", typeof(RectTransform));
    labelGo.transform.SetParent(testModeOverlayRoot.transform, false);
    RectTransform labelRect = labelGo.GetComponent<RectTransform>();
    labelRect.anchorMin = Vector2.zero;
    labelRect.anchorMax = Vector2.one;
    labelRect.offsetMin = new Vector2(20f, 4f);
    labelRect.offsetMax = new Vector2(-20f, -4f);

    testModeOverlayLabel = labelGo.AddComponent<TextMeshProUGUI>();
    testModeOverlayLabel.alignment = TextAlignmentOptions.Center;
    testModeOverlayLabel.fontSize = 28f;
    testModeOverlayLabel.fontStyle = FontStyles.Bold;
    testModeOverlayLabel.color = Color.white;
    testModeOverlayLabel.richText = true;
    testModeOverlayLabel.enableWordWrapping = false;
    testModeOverlayLabel.raycastTarget = false;
    testModeOverlayLabel.text = "<color=#888888>TEST MODE</color>";

    // Hidden by default — TickTestModeOverlay flips it on the first frame
    // it observes the toggle as true.
    testModeOverlayRoot.SetActive(false);
  }

  void HandlePowerUpActivated(PowerUpType type, float duration)
  {
    EnsurePowerUpHud();
    string banner;
    Color color = PowerUpPickup.ColorForType(type);
    switch (type)
    {
      case PowerUpType.WiderCatcher: banner = "WIDER CATCHER!"; break;
      case PowerUpType.Shield: banner = "SHIELD UP!"; break;
      case PowerUpType.DoubleScore: banner = "DOUBLE SCORE!"; break;
      case PowerUpType.Swap: banner = "PROBABILITY FLIPPED!"; break;
      case PowerUpType.Invincibility: banner = "INVINCIBLE!"; break;
      default: return;
    }
    SpawnBannerNotification(banner, color);

    // Brief screen-wide tint in the power-up's color. Sells the activation as
    // a real "moment" instead of just another banner. Peak alpha is kept low
    // so it never obscures the falling gems.
    FlashVignette(color, duration: 0.55f, peakAlpha: 0.30f);
  }

  void HandlePowerUpExpired(PowerUpType type)
  {
    // Swap gets an expiry banner since the gameplay change is dramatic.
    if (type == PowerUpType.Swap)
    {
      SpawnBannerNotification("PROBABILITY FLIPPED BACK", new Color(0.2f, 0.5f, 1f));
    }
    if (type == PowerUpType.Invincibility)
    {
      SpawnBannerNotification("INVINCIBILITY ENDED", new Color(1f, 0.85f, 0.2f));
    }
    // No banner on other expires — the HUD slot fading away is feedback enough, and
    // expiry can fire several at once (game-over) which would stack banners.
    RefreshPowerUpHud();
  }

  // Floating "SHIELDED!" pop-up at the would-have-been miss site. Keeps the
  // visual focus where the gem fell so the player connects the absorption to
  // that specific gem.
  void HandleShieldConsumed(Vector3 worldPosition)
  {
    SpawnFloatingText("SHIELDED!", new Color(1f, 0.85f, 0.35f), worldPosition);
  }

  void HandleGameOverEvent()
  {
    if (GameState.IsTutorial) return; // Can't die in tutorial
    GameOver();
  }

  void HandleGameWonEvent()
  {
    // Pause the game — player can choose to continue or quit.
    Time.timeScale = 0f;

    // Record the score for level progression.
    LevelManager.RecordLevelScore(LevelManager.SelectedLevel, GemCatcher.Score);

    StartCoroutine(ShowVictorySequence());
  }

  System.Collections.IEnumerator ShowVictorySequence()
  {
    // Brief dramatic pause.
    yield return new WaitForSecondsRealtime(0.3f);

    // Spawn confetti.
    StartCoroutine(SpawnConfetti());

    // Show victory panel after confetti starts.
    yield return new WaitForSecondsRealtime(0.5f);
    ShowVictoryPanel();
  }

  void ShowVictoryPanel()
  {
    EnsureHudCanvas();
    if (hudCanvas == null) return;

    // Full-screen overlay.
    GameObject panel = new GameObject("VictoryPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    panel.transform.SetParent(hudCanvas.transform, false);
    RectTransform panelRect = panel.GetComponent<RectTransform>();
    panelRect.anchorMin = Vector2.zero;
    panelRect.anchorMax = Vector2.one;
    panelRect.offsetMin = Vector2.zero;
    panelRect.offsetMax = Vector2.zero;
    panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

    // Title
    GameObject titleGo = new GameObject("Title", typeof(RectTransform));
    titleGo.transform.SetParent(panel.transform, false);
    RectTransform titleRect = titleGo.GetComponent<RectTransform>();
    titleRect.anchorMin = new Vector2(0.5f, 0.65f);
    titleRect.anchorMax = new Vector2(0.5f, 0.65f);
    titleRect.pivot = new Vector2(0.5f, 0.5f);
    titleRect.sizeDelta = new Vector2(800f, 200f);
    TextMeshProUGUI titleTmp = titleGo.AddComponent<TextMeshProUGUI>();
    titleTmp.text = "YOU FOUND THE\nMASTER GEM!";
    titleTmp.fontSize = 72f;
    titleTmp.fontStyle = FontStyles.Bold;
    titleTmp.alignment = TextAlignmentOptions.Center;
    titleTmp.color = new Color(1f, 0.85f, 0.35f);

    // Subtitle
    GameObject subGo = new GameObject("Subtitle", typeof(RectTransform));
    subGo.transform.SetParent(panel.transform, false);
    RectTransform subRect = subGo.GetComponent<RectTransform>();
    subRect.anchorMin = new Vector2(0.5f, 0.50f);
    subRect.anchorMax = new Vector2(0.5f, 0.50f);
    subRect.pivot = new Vector2(0.5f, 0.5f);
    subRect.sizeDelta = new Vector2(700f, 100f);
    TextMeshProUGUI subTmp = subGo.AddComponent<TextMeshProUGUI>();
    subTmp.text = "Congratulations, gem catcher!";
    subTmp.fontSize = 40f;
    subTmp.alignment = TextAlignmentOptions.Center;
    subTmp.color = Color.white;

    // "Keep Playing" button
    GameObject keepBtnGo = new GameObject("KeepPlayingButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
    keepBtnGo.transform.SetParent(panel.transform, false);
    RectTransform keepRect = keepBtnGo.GetComponent<RectTransform>();
    keepRect.anchorMin = new Vector2(0.5f, 0.36f);
    keepRect.anchorMax = new Vector2(0.5f, 0.36f);
    keepRect.pivot = new Vector2(0.5f, 0.5f);
    keepRect.sizeDelta = new Vector2(400f, 100f);
    keepBtnGo.GetComponent<Image>().color = new Color(0.20f, 0.55f, 0.35f);
    GameObject keepTextGo = new GameObject("Text", typeof(RectTransform));
    keepTextGo.transform.SetParent(keepBtnGo.transform, false);
    RectTransform keepTextRect = keepTextGo.GetComponent<RectTransform>();
    keepTextRect.anchorMin = Vector2.zero;
    keepTextRect.anchorMax = Vector2.one;
    keepTextRect.offsetMin = Vector2.zero;
    keepTextRect.offsetMax = Vector2.zero;
    TextMeshProUGUI keepTmp = keepTextGo.AddComponent<TextMeshProUGUI>();
    keepTmp.text = "Keep Playing";
    keepTmp.fontSize = 44f;
    keepTmp.fontStyle = FontStyles.Bold;
    keepTmp.alignment = TextAlignmentOptions.Center;
    keepTmp.color = Color.white;
    CrystalButtonStyle.Apply(keepBtnGo, new Color(0.20f, 0.55f, 0.35f));
    keepBtnGo.GetComponent<Button>().onClick.AddListener(() =>
    {
      Destroy(panel);
      Time.timeScale = 1f;
    });

    // "Main Menu" button
    GameObject menuBtnGo = new GameObject("MenuButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
    menuBtnGo.transform.SetParent(panel.transform, false);
    RectTransform menuRect = menuBtnGo.GetComponent<RectTransform>();
    menuRect.anchorMin = new Vector2(0.5f, 0.24f);
    menuRect.anchorMax = new Vector2(0.5f, 0.24f);
    menuRect.pivot = new Vector2(0.5f, 0.5f);
    menuRect.sizeDelta = new Vector2(400f, 100f);
    menuBtnGo.GetComponent<Image>().color = new Color(0.15f, 0.45f, 0.65f);
    GameObject menuTextGo = new GameObject("Text", typeof(RectTransform));
    menuTextGo.transform.SetParent(menuBtnGo.transform, false);
    RectTransform menuTextRect = menuTextGo.GetComponent<RectTransform>();
    menuTextRect.anchorMin = Vector2.zero;
    menuTextRect.anchorMax = Vector2.one;
    menuTextRect.offsetMin = Vector2.zero;
    menuTextRect.offsetMax = Vector2.zero;
    TextMeshProUGUI menuTmp = menuTextGo.AddComponent<TextMeshProUGUI>();
    menuTmp.text = "Main Menu";
    menuTmp.fontSize = 44f;
    menuTmp.fontStyle = FontStyles.Bold;
    menuTmp.alignment = TextAlignmentOptions.Center;
    menuTmp.color = Color.white;
    CrystalButtonStyle.Apply(menuBtnGo, new Color(0.15f, 0.45f, 0.65f));
    menuBtnGo.GetComponent<Button>().onClick.AddListener(() =>
    {
      Destroy(panel);
      Time.timeScale = 1f;
      GemCatcher.ResetLives();
      GemCatcher.ResetScore();
      GameState.SkipMainMenuOnLoad = false;
      SceneManager.LoadScene(LevelManager.GameplaySceneName);
    });
  }

  /// <summary>
  /// Procedural confetti that rains down from the top of the screen.
  /// Uses simple UI Images with random colors, rotations and fall speeds.
  /// </summary>
  System.Collections.IEnumerator SpawnConfetti()
  {
    EnsureHudCanvas();
    if (hudCanvas == null) yield break;

    // A dedicated overlay keeps confetti above modal panels without blocking taps.
    GameObject container = new GameObject("Confetti", typeof(RectTransform), typeof(Canvas));
    container.transform.SetParent(hudCanvas.transform, false);
    Canvas confettiCanvas = container.GetComponent<Canvas>();
    confettiCanvas.overrideSorting = true;
    confettiCanvas.sortingOrder = hudCanvas.sortingOrder + 10;
    RectTransform cRect = container.GetComponent<RectTransform>();
    cRect.anchorMin = Vector2.zero;
    cRect.anchorMax = Vector2.one;
    cRect.offsetMin = Vector2.zero;
    cRect.offsetMax = Vector2.zero;

    Color[] colors = new[]
    {
      new Color(1f, 0.3f, 0.3f),  // red
      new Color(0.3f, 1f, 0.4f),  // green
      new Color(0.3f, 0.6f, 1f),  // blue
      new Color(1f, 0.85f, 0.2f), // gold
      new Color(0.9f, 0.4f, 1f),  // purple
      new Color(1f, 0.6f, 0.1f),  // orange
      Color.white,
    };

    float duration = 8f;
    float elapsed = 0f;
    float spawnInterval = 0.03f;
    float nextSpawn = 0f;

    while (elapsed < duration)
    {
      elapsed += Time.unscaledDeltaTime;
      nextSpawn -= Time.unscaledDeltaTime;
      if (nextSpawn <= 0f)
      {
        nextSpawn = spawnInterval;
        // Spawn a confetti piece.
        GameObject piece = new GameObject("C", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        piece.transform.SetParent(container.transform, false);
        RectTransform pRect = piece.GetComponent<RectTransform>();
        float halfWidth = ((RectTransform)hudCanvas.transform).rect.width * 0.5f;
        float x = UnityEngine.Random.Range(-halfWidth, halfWidth);
        pRect.anchorMin = new Vector2(0.5f, 1f);
        pRect.anchorMax = new Vector2(0.5f, 1f);
        pRect.pivot = new Vector2(0.5f, 0.5f);
        pRect.anchoredPosition = new Vector2(x, 50f);
        float w = UnityEngine.Random.Range(12f, 28f);
        float h = UnityEngine.Random.Range(8f, 20f);
        pRect.sizeDelta = new Vector2(w, h);
        pRect.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
        Image img = piece.GetComponent<Image>();
        img.color = colors[UnityEngine.Random.Range(0, colors.Length)];
        img.raycastTarget = false;
        // Animate via a coroutine.
        StartCoroutine(AnimateConfettiPiece(pRect, UnityEngine.Random.Range(400f, 900f), UnityEngine.Random.Range(-120f, 120f)));
      }
      yield return null;
    }

    // Let remaining pieces finish falling.
    float screenHeight = ((RectTransform)hudCanvas.transform).rect.height;
    yield return new WaitForSecondsRealtime((screenHeight + 120f) / 400f);
    if (container != null) Destroy(container);
  }

  System.Collections.IEnumerator AnimateConfettiPiece(RectTransform rt, float fallSpeed, float drift)
  {
    float height = hudCanvas != null ? ((RectTransform)hudCanvas.transform).rect.height : 1920f;
    float life = (height + 120f) / fallSpeed;
    float t = 0f;
    float rotSpeed = UnityEngine.Random.Range(-360f, 360f);
    while (t < life && rt != null)
    {
      t += Time.unscaledDeltaTime;
      Vector2 pos = rt.anchoredPosition;
      pos.y -= fallSpeed * Time.unscaledDeltaTime;
      pos.x += drift * Time.unscaledDeltaTime;
      rt.anchoredPosition = pos;
      rt.Rotate(0f, 0f, rotSpeed * Time.unscaledDeltaTime);
      yield return null;
    }
    if (rt != null) Destroy(rt.gameObject);
  }

  // Builds a basic dimmed-overlay game-over panel with a "Try Again" button if the developer
  // hasn't wired one up in the Inspector. The panel starts deactivated; ShowGameOverPanel
  // toggles it on after the delay.
  void EnsureGameOverPanel()
  {
    if (gameOverPanel != null)
    {
      gameOverPanel.SetActive(false);
      return;
    }

    EnsureHudCanvas();
    if (hudCanvas == null) return;

    // Full-screen dim overlay. Parented to the canvas root (NOT UiRoot/safe area)
    // so it extends behind notch / Dynamic Island — entire screen darkens.
    GameObject panel = new GameObject("GameOverPanel (auto)", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    panel.transform.SetParent(hudCanvas.transform, false);
    RectTransform panelRect = panel.GetComponent<RectTransform>();
    panelRect.anchorMin = Vector2.zero;
    panelRect.anchorMax = Vector2.one;
    panelRect.offsetMin = Vector2.zero;
    panelRect.offsetMax = Vector2.zero;
    Image bg = panel.GetComponent<Image>();
    bg.color = new Color(0f, 0f, 0f, 0.65f);

    // Safe-area inset wrapper. All readable content (title, score, buttons)
    // hangs off this so its top/bottom anchors land BELOW the Dynamic Island
    // / front-camera lens (top) and ABOVE the home-indicator gesture bar
    // (bottom), on every iPhone and iPad. SafeAreaFitter recomputes anchors
    // each frame from Screen.safeArea, so this also adapts to device rotation
    // and to runtime safe-area changes (split-view on iPad, etc.).
    GameObject safeAreaGo = new GameObject("SafeArea", typeof(RectTransform));
    safeAreaGo.transform.SetParent(panel.transform, false);
    RectTransform safeRect = safeAreaGo.GetComponent<RectTransform>();
    safeRect.anchorMin = Vector2.zero;
    safeRect.anchorMax = Vector2.one;
    safeRect.offsetMin = Vector2.zero;
    safeRect.offsetMax = Vector2.zero;
    safeAreaGo.AddComponent<SafeAreaFitter>();
    Transform contentParent = safeAreaGo.transform;

    // Title — centered on screen.
    GameObject titleGo = new GameObject("Title", typeof(RectTransform));
    titleGo.transform.SetParent(contentParent, false);
    RectTransform titleRect = titleGo.GetComponent<RectTransform>();
    titleRect.anchorMin = new Vector2(0.5f, 0.85f);
    titleRect.anchorMax = new Vector2(0.5f, 0.85f);
    titleRect.pivot = new Vector2(0.5f, 0.5f);
    titleRect.anchoredPosition = Vector2.zero;
    titleRect.sizeDelta = new Vector2(900f, 130f);
    TextMeshProUGUI title = titleGo.AddComponent<TextMeshProUGUI>();
    title.text = "Game Over";
    title.fontSize = 110f;
    title.fontStyle = FontStyles.Bold;
    title.alignment = TextAlignmentOptions.Center;
    title.color = Color.white;
    gameOverTitleTmp = title;

    // "NEW HIGH SCORE!" subtitle — shown below title only when a record is set.
    GameObject newHsGo = new GameObject("NewHighScore", typeof(RectTransform));
    newHsGo.transform.SetParent(contentParent, false);
    RectTransform newHsRect = newHsGo.GetComponent<RectTransform>();
    newHsRect.anchorMin = new Vector2(0.5f, 0.85f);
    newHsRect.anchorMax = new Vector2(0.5f, 0.85f);
    newHsRect.pivot = new Vector2(0.5f, 0.5f);
    newHsRect.anchoredPosition = new Vector2(0f, -80f);
    newHsRect.sizeDelta = new Vector2(800f, 60f);
    TextMeshProUGUI newHsTmp = newHsGo.AddComponent<TextMeshProUGUI>();
    newHsTmp.text = "NEW HIGH SCORE!";
    newHsTmp.fontSize = 48f;
    newHsTmp.fontStyle = FontStyles.Bold;
    newHsTmp.alignment = TextAlignmentOptions.Center;
    newHsTmp.color = new Color(1f, 0.85f, 0.35f);
    newHsTmp.enableWordWrapping = false;
    gameOverNewHighScoreGo = newHsGo;
    newHsGo.SetActive(false);

    // Daily-mode subtitle — empty / hidden when ShowGameOverPanel runs in
    // Normal mode. Sits between the title and "Final Score" line. Stretches
    // to the panel width so the streak text doesn't overflow on narrow screens.
    GameObject dailySubGo = new GameObject("DailySubtitle", typeof(RectTransform));
    dailySubGo.transform.SetParent(contentParent, false);
    RectTransform dailySubRect = dailySubGo.GetComponent<RectTransform>();
    dailySubRect.anchorMin = new Vector2(0f, 1f);
    dailySubRect.anchorMax = new Vector2(1f, 1f);
    dailySubRect.pivot = new Vector2(0.5f, 1f);
    dailySubRect.sizeDelta = new Vector2(-120f, 50f);
    dailySubRect.anchoredPosition = new Vector2(0f, -130f);
    gameOverDailySubtitleTmp = dailySubGo.AddComponent<TextMeshProUGUI>();
    gameOverDailySubtitleTmp.text = "";
    gameOverDailySubtitleTmp.fontStyle = FontStyles.Bold;
    gameOverDailySubtitleTmp.alignment = TextAlignmentOptions.Center;
    gameOverDailySubtitleTmp.color = new Color(1f, 0.85f, 0.35f);
    gameOverDailySubtitleTmp.enableAutoSizing = true;
    gameOverDailySubtitleTmp.fontSizeMin = 22f;
    gameOverDailySubtitleTmp.fontSizeMax = 38f;
    gameOverDailySubtitleTmp.enableWordWrapping = false;
    dailySubGo.SetActive(false);

    // Headline "Final Score: X" — centered below title.
    GameObject scoreGo = new GameObject("FinalScore", typeof(RectTransform));
    scoreGo.transform.SetParent(contentParent, false);
    RectTransform scoreRect = scoreGo.GetComponent<RectTransform>();
    scoreRect.anchorMin = new Vector2(0.5f, 0.85f);
    scoreRect.anchorMax = new Vector2(0.5f, 0.85f);
    scoreRect.pivot = new Vector2(0.5f, 0.5f);
    scoreRect.anchoredPosition = new Vector2(0f, -150f);
    scoreRect.sizeDelta = new Vector2(900f, 80f);
    autoFinalScoreText = scoreGo.AddComponent<TextMeshProUGUI>();
    autoFinalScoreText.text = "Final Score: 0";
    autoFinalScoreText.fontSize = 58f;
    autoFinalScoreText.fontStyle = FontStyles.Bold;
    autoFinalScoreText.alignment = TextAlignmentOptions.Center;
    autoFinalScoreText.color = Color.white;

    // "Gems Caught" subhead.
    GameObject labelGo = new GameObject("GemsCaughtLabel", typeof(RectTransform));
    labelGo.transform.SetParent(contentParent, false);
    RectTransform labelRect = labelGo.GetComponent<RectTransform>();
    labelRect.anchorMin = new Vector2(0.5f, 0.85f);
    labelRect.anchorMax = new Vector2(0.5f, 0.85f);
    labelRect.pivot = new Vector2(0.5f, 0.5f);
    labelRect.anchoredPosition = new Vector2(0f, -220f);
    labelRect.sizeDelta = new Vector2(900f, 50f);
    TextMeshProUGUI gemsCaughtLabel = labelGo.AddComponent<TextMeshProUGUI>();
    gemsCaughtLabel.text = "Gems Caught";
    gemsCaughtLabel.fontSize = 40f;
    gemsCaughtLabel.fontStyle = FontStyles.Bold;
    gemsCaughtLabel.alignment = TextAlignmentOptions.Center;
    gemsCaughtLabel.color = new Color(0.85f, 0.85f, 0.85f);

    // Vertical icon list — one row per gem type, centered below "Gems Caught".
    GameObject iconsGo = new GameObject("GemIconsContainer",
        typeof(RectTransform), typeof(VerticalLayoutGroup));
    iconsGo.transform.SetParent(contentParent, false);
    autoGemIconsContainer = iconsGo.GetComponent<RectTransform>();
    autoGemIconsContainer.anchorMin = new Vector2(0.5f, 0.85f);
    autoGemIconsContainer.anchorMax = new Vector2(0.5f, 0.85f);
    autoGemIconsContainer.pivot = new Vector2(0.5f, 1f);
    autoGemIconsContainer.anchoredPosition = new Vector2(0f, -250f);
    autoGemIconsContainer.sizeDelta = new Vector2(760f, 200f);
    VerticalLayoutGroup vlg = iconsGo.GetComponent<VerticalLayoutGroup>();
    vlg.childAlignment = TextAnchor.UpperCenter;
    vlg.spacing = 12f;
    vlg.childControlWidth = false;
    vlg.childControlHeight = false;
    vlg.childForceExpandWidth = false;
    vlg.childForceExpandHeight = false;

    // "Try Again" + "Main Menu" stacked at the bottom of the panel. Try Again is
    // primary (blue), Main Menu is secondary (gray).
    Button retryBtn = BuildPanelButton(
        contentParent, "RetryButton", "Try Again",
        new Color(0.20f, 0.55f, 0.85f), new Vector2(0f, 195f), new Vector2(480f, 130f),
        null);
    restartButton = retryBtn;

    BuildPanelButton(
        contentParent, "MainMenuButton", "Main Menu",
        new Color(0.35f, 0.35f, 0.40f), new Vector2(0f, 45f), new Vector2(480f, 130f),
        ReturnToMainMenu);

    gameOverPanel = panel;
    gameOverPanel.SetActive(false);
  }

  // Reusable factory for a labeled, anchored-to-bottom-center button on a panel.
  // anchoredPosition is measured from the bottom-center of the parent.
  Button BuildPanelButton(Transform parent, string name, string label, Color bgColor,
      Vector2 anchoredPosition, Vector2 size, UnityAction onClick)
  {
    GameObject btnGo = new GameObject(name,
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
    btnGo.transform.SetParent(parent, false);
    RectTransform rect = btnGo.GetComponent<RectTransform>();
    rect.anchorMin = new Vector2(0.5f, 0f);
    rect.anchorMax = new Vector2(0.5f, 0f);
    rect.pivot = new Vector2(0.5f, 0f);
    rect.anchoredPosition = anchoredPosition;
    rect.sizeDelta = size;
    Image bg = btnGo.GetComponent<Image>();
    bg.color = bgColor;

    GameObject lblGo = new GameObject("Label", typeof(RectTransform));
    lblGo.transform.SetParent(btnGo.transform, false);
    RectTransform lblRect = lblGo.GetComponent<RectTransform>();
    lblRect.anchorMin = Vector2.zero;
    lblRect.anchorMax = Vector2.one;
    lblRect.offsetMin = Vector2.zero;
    lblRect.offsetMax = Vector2.zero;
    TextMeshProUGUI tmp = lblGo.AddComponent<TextMeshProUGUI>();
    tmp.text = label;
    tmp.fontSize = 44f;
    tmp.fontStyle = FontStyles.Bold;
    tmp.alignment = TextAlignmentOptions.Center;
    tmp.color = Color.white;

    Button btn = btnGo.GetComponent<Button>();
    btn.targetGraphic = bg;
    if (onClick != null)
    {
      btn.onClick.AddListener(onClick);
    }

    CrystalButtonStyle.Apply(btnGo, bgColor);
    return btn;
  }

  // ---------------------------------------------------------------------------
  // Menu panels (main menu + help)
  // ---------------------------------------------------------------------------

  void EnsureAgePrivacyPanel()
  {
    if (agePrivacyPanel != null) return;
    EnsureHudCanvas();
    if (hudCanvas == null) return;

    GameObject panel = BuildFullScreenPanel(
        "AgePrivacyPanel (auto)",
        new Color(0.025f, 0.035f, 0.055f, 0.995f),
        out Transform contentParent);

    GameObject card = new GameObject(
        "AgePrivacyCard",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Shadow));
    card.transform.SetParent(contentParent, false);
    RectTransform cardRect = card.GetComponent<RectTransform>();
    cardRect.anchorMin = new Vector2(0.5f, 0.5f);
    cardRect.anchorMax = new Vector2(0.5f, 0.5f);
    cardRect.pivot = new Vector2(0.5f, 0.5f);
    cardRect.sizeDelta = new Vector2(980f, 700f);

    Image cardImage = card.GetComponent<Image>();
    cardImage.sprite = CreateUiRoundedSprite();
    cardImage.type = Image.Type.Sliced;
    cardImage.color = new Color(0.075f, 0.105f, 0.15f, 0.98f);

    Shadow cardShadow = card.GetComponent<Shadow>();
    cardShadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
    cardShadow.effectDistance = new Vector2(0f, -12f);

    GameObject accent = new GameObject(
        "Accent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    accent.transform.SetParent(card.transform, false);
    RectTransform accentRect = accent.GetComponent<RectTransform>();
    accentRect.anchorMin = new Vector2(0.5f, 1f);
    accentRect.anchorMax = new Vector2(0.5f, 1f);
    accentRect.pivot = new Vector2(0.5f, 1f);
    accentRect.anchoredPosition = new Vector2(0f, -34f);
    accentRect.sizeDelta = new Vector2(180f, 8f);
    Image accentImage = accent.GetComponent<Image>();
    accentImage.sprite = CreateUiSliderTrackSprite();
    accentImage.type = Image.Type.Sliced;
    accentImage.color = new Color(0.30f, 0.72f, 1f);
    accentImage.raycastTarget = false;

    GameObject titleGo = new GameObject("Title", typeof(RectTransform));
    titleGo.transform.SetParent(card.transform, false);
    RectTransform titleRect = titleGo.GetComponent<RectTransform>();
    titleRect.anchorMin = new Vector2(0.5f, 1f);
    titleRect.anchorMax = new Vector2(0.5f, 1f);
    titleRect.pivot = new Vector2(0.5f, 1f);
    titleRect.anchoredPosition = new Vector2(0f, -72f);
    titleRect.sizeDelta = new Vector2(820f, 100f);
    TextMeshProUGUI titleTmp = titleGo.AddComponent<TextMeshProUGUI>();
    titleTmp.text = "BEFORE YOU PLAY";
    titleTmp.fontStyle = FontStyles.Bold;
    titleTmp.alignment = TextAlignmentOptions.Center;
    titleTmp.color = new Color(1f, 0.86f, 0.38f);
    titleTmp.fontSize = 64f;
    titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
    GameTextStyle.Apply(titleTmp);

    GameObject bodyGo = new GameObject("Body", typeof(RectTransform));
    bodyGo.transform.SetParent(card.transform, false);
    RectTransform bodyRect = bodyGo.GetComponent<RectTransform>();
    bodyRect.anchorMin = new Vector2(0.5f, 1f);
    bodyRect.anchorMax = new Vector2(0.5f, 1f);
    bodyRect.pivot = new Vector2(0.5f, 1f);
    bodyRect.anchoredPosition = new Vector2(0f, -190f);
    bodyRect.sizeDelta = new Vector2(800f, 220f);
    TextMeshProUGUI bodyTmp = bodyGo.AddComponent<TextMeshProUGUI>();
    bodyTmp.text =
        "Please select your age group. This helps us show age-appropriate ads. "
        + "We do not store your birth date.";
    bodyTmp.alignment = TextAlignmentOptions.Top;
    bodyTmp.color = new Color(0.90f, 0.92f, 0.96f);
    bodyTmp.enableAutoSizing = true;
    bodyTmp.fontSizeMin = 30f;
    bodyTmp.fontSizeMax = 43f;
    bodyTmp.textWrappingMode = TextWrappingModes.Normal;
    bodyTmp.lineSpacing = 7f;

    agePrivacyChoiceButtons = new GameObject("AgeChoices", typeof(RectTransform));
    agePrivacyChoiceButtons.transform.SetParent(card.transform, false);
    RectTransform choicesRect = agePrivacyChoiceButtons.GetComponent<RectTransform>();
    choicesRect.anchorMin = Vector2.zero;
    choicesRect.anchorMax = Vector2.one;
    choicesRect.offsetMin = Vector2.zero;
    choicesRect.offsetMax = Vector2.zero;

    Color choiceColor = new Color(0.18f, 0.52f, 0.78f);
    BuildPanelButton(
        agePrivacyChoiceButtons.transform,
        "Under16Button",
        "UNDER 16",
        choiceColor,
        new Vector2(-218f, 82f),
        new Vector2(400f, 132f),
        () => OnAgeBandSelected(AdsManager.AgeBand.Under16));
    BuildPanelButton(
        agePrivacyChoiceButtons.transform,
        "Adult16PlusButton",
        "16 OR OLDER",
        choiceColor,
        new Vector2(218f, 82f),
        new Vector2(400f, 132f),
        () => OnAgeBandSelected(AdsManager.AgeBand.Adult16Plus));

    GameObject statusGo = new GameObject("PrivacyStatus", typeof(RectTransform));
    statusGo.transform.SetParent(card.transform, false);
    RectTransform statusRect = statusGo.GetComponent<RectTransform>();
    statusRect.anchorMin = new Vector2(0.5f, 0f);
    statusRect.anchorMax = new Vector2(0.5f, 0f);
    statusRect.pivot = new Vector2(0.5f, 0f);
    statusRect.anchoredPosition = new Vector2(0f, 105f);
    statusRect.sizeDelta = new Vector2(780f, 100f);
    agePrivacyStatusTmp = statusGo.AddComponent<TextMeshProUGUI>();
    agePrivacyStatusTmp.alignment = TextAlignmentOptions.Center;
    agePrivacyStatusTmp.color = new Color(0.65f, 0.84f, 1f);
    agePrivacyStatusTmp.fontStyle = FontStyles.Bold;
    agePrivacyStatusTmp.fontSize = 40f;
    agePrivacyStatusTmp.textWrappingMode = TextWrappingModes.NoWrap;
    statusGo.SetActive(false);

    agePrivacyPanel = panel;
    agePrivacyPanel.SetActive(false);
  }

  void OnAgeBandSelected(AdsManager.AgeBand ageBand)
  {
    if (AdsManager.Instance == null)
    {
      Debug.LogError("[UIManager] AdsManager is unavailable; age selection cannot continue.");
      return;
    }

    if (!AdsManager.Instance.SelectAgeBand(ageBand))
    {
      Debug.LogWarning("[UIManager] Age selection was ignored because privacy setup already started.");
    }
    RefreshAgePrivacyGate();
  }

  void HandlePrivacyStateChanged()
  {
    RefreshAgePrivacyGate();
    RefreshPrivacySettingsRow();
  }

  void HandlePrivacyOptionsStateChanged()
  {
    RefreshPrivacySettingsRow();
  }

  void RefreshAgePrivacyGate()
  {
    EnsureAgePrivacyPanel();
    if (agePrivacyPanel == null) return;

    if (!AdsManager.IsPrivacyFlowBlocking)
    {
      SetMainMenuPrivacyBlocked(false);
      if (agePrivacyPanel.activeSelf)
      {
        FadePanel(agePrivacyPanel, false, 0.18f);
      }
      return;
    }

    SetMainMenuPrivacyBlocked(true);
    bool awaitingSelection =
        AdsManager.CurrentPrivacyFlowState
        == AdsManager.PrivacyFlowState.AwaitingAgeSelection;
    agePrivacyChoiceButtons.SetActive(awaitingSelection);
    agePrivacyStatusTmp.gameObject.SetActive(!awaitingSelection);

    if (!awaitingSelection)
    {
      agePrivacyLoadingMessage =
          AdsManager.SelectedAgeBand == AdsManager.AgeBand.Adult16Plus
              ? "Checking your privacy choices"
              : "Preparing age-appropriate ads";
      agePrivacyStatusTmp.text = agePrivacyLoadingMessage + "...";
    }

    CanvasGroup group = agePrivacyPanel.GetComponent<CanvasGroup>();
    if (group == null) group = agePrivacyPanel.AddComponent<CanvasGroup>();
    group.alpha = 1f;
    group.interactable = true;
    group.blocksRaycasts = true;
    agePrivacyPanel.SetActive(true);
    agePrivacyPanel.transform.SetAsLastSibling();
  }

  void SetMainMenuPrivacyBlocked(bool blocked)
  {
    if (mainMenuPanel == null) return;
    CanvasGroup group = mainMenuPanel.GetComponent<CanvasGroup>();
    if (group == null) group = mainMenuPanel.AddComponent<CanvasGroup>();
    group.interactable = !blocked;
    group.blocksRaycasts = !blocked;
  }

  void TickAgePrivacyLoading()
  {
    if (agePrivacyStatusTmp == null || !agePrivacyStatusTmp.gameObject.activeSelf
        || string.IsNullOrEmpty(agePrivacyLoadingMessage))
    {
      return;
    }

    int dotCount = 1 + Mathf.FloorToInt(Time.unscaledTime * 2f) % 3;
    agePrivacyStatusTmp.text = agePrivacyLoadingMessage + new string('.', dotCount);
  }

  // Builds the main menu — title + three buttons (Play / Daily / Help) —
  // if no panel was wired up in the Inspector. The panel starts hidden; ShowMainMenu
  // toggles it on.
  void EnsureMainMenuPanel()
  {
    if (mainMenuPanel != null) return;
    EnsureHudCanvas();
    if (hudCanvas == null) return;

    GameObject panel = BuildFullScreenPanel("MainMenuPanel (auto)", new Color(0.05f, 0.07f, 0.10f, 0.95f), out Transform contentParent);

    // ---- Logo --------------------------------------------------------------
    // Wrapper so the pulse animation scales/rotates the inner title without
    // moving the layout-anchored RectTransform. Layered structure:
    //   TitleAnchor (full-width strip, fixed top-anchor)
    //     └─ TitleLogo (pulses; pivot center)
    //          ├─ TitleShadow (back-rendered black silhouette, soft blur)
    //          └─ TitleFace   (gradient + outline + glow)
    // The shadow is a separate TMP object instead of using TMP's underlay so
    // we don't depend on the project's font asset having underlay configured.
    GameObject anchor = new GameObject("TitleAnchor", typeof(RectTransform));
    anchor.transform.SetParent(contentParent, false);
    RectTransform anchorRect = anchor.GetComponent<RectTransform>();
    // Title fills the top 55% of the screen. The image is portrait (1024×1536)
    // and AspectRatioFitter keeps exact proportions within this zone.
    anchorRect.anchorMin = new Vector2(0f, 0.45f);
    anchorRect.anchorMax = new Vector2(1f, 1f);
    anchorRect.pivot = new Vector2(0.5f, 1f);
    anchorRect.sizeDelta = Vector2.zero;
    anchorRect.offsetMin = new Vector2(0f, anchorRect.offsetMin.y);
    anchorRect.offsetMax = new Vector2(0f, -20f);

    // TitleLogo stretches to fill the anchor; the Image component's
    // preserveAspect keeps the original 2:3 ratio without distortion.
    GameObject logo = new GameObject("TitleLogo", typeof(RectTransform));
    logo.transform.SetParent(anchor.transform, false);
    RectTransform logoRect = logo.GetComponent<RectTransform>();
    logoRect.anchorMin = Vector2.zero;
    logoRect.anchorMax = Vector2.one;
    logoRect.offsetMin = Vector2.zero;
    logoRect.offsetMax = Vector2.zero;
    logoRect.pivot = new Vector2(0.5f, 0.5f);

    BuildLogoTitle(logo.transform);

    // Title is static — no pulse animation.

    // Centered button stack — pushed lower to make room for title.
    GameObject stackGo = new GameObject("ButtonStack",
        typeof(RectTransform), typeof(VerticalLayoutGroup));
    stackGo.transform.SetParent(contentParent, false);
    RectTransform stackRect = stackGo.GetComponent<RectTransform>();
    stackRect.anchorMin = new Vector2(0.5f, 0.5f);
    stackRect.anchorMax = new Vector2(0.5f, 0.5f);
    stackRect.pivot = new Vector2(0.5f, 0.5f);
    stackRect.anchoredPosition = new Vector2(0f, -250f);
    stackRect.sizeDelta =
        new Vector2(620f, IAPManager.RemoveAdsPurchaseEnabled ? 720f : 620f);
    VerticalLayoutGroup vlg = stackGo.GetComponent<VerticalLayoutGroup>();
    vlg.childAlignment = TextAnchor.MiddleCenter;
    vlg.spacing = 26f;
    vlg.childControlWidth = false;
    vlg.childControlHeight = false;
    vlg.childForceExpandWidth = false;
    vlg.childForceExpandHeight = false;

    BuildImageMenuButton(stackGo.transform, "PlayButton", "Play", "UI/PlayButton",
        new Color(0.20f, 0.60f, 0.35f), OnPlayClicked);
    BuildImageMenuButton(stackGo.transform, "EndlessButton", "Endless", "UI/EndlessButton", new Color(0.85f, 0.15f, 0.25f), OnEndlessClicked);
    BuildImageMenuButton(stackGo.transform, "LevelsButton", "Levels", "UI/LevelsButton",
        new Color(0.15f, 0.45f, 0.65f), OnLevelsClicked);
    BuildImageMenuButton(stackGo.transform, "ShopButton", "Shop", "UI/ShopButton",
        new Color(0.55f, 0.25f, 0.55f), OnShopClicked);
    BuildImageMenuButton(stackGo.transform, "SettingsButton", "Settings", "UI/SettingsButton",
        new Color(0.20f, 0.22f, 0.28f), OnSettingsButtonClicked);
    if (IAPManager.RemoveAdsPurchaseEnabled)
    {
      removeAdsMenuButton = BuildImageMenuButton(
          stackGo.transform, "RemoveAdsButton", "Remove Ads - $2", "UI/RemoveAdsButton",
          new Color(0.75f, 0.55f, 0.15f), OnRemoveAdsClicked);
      RefreshRemoveAdsButton();
    }

    // High Score — per-level, below buttons.
    {
      GameObject bestGo = new GameObject("BestScore", typeof(RectTransform));
      bestGo.transform.SetParent(contentParent, false);
      RectTransform bestRect = bestGo.GetComponent<RectTransform>();
      bestRect.anchorMin = new Vector2(0.5f, 0.12f);
      bestRect.anchorMax = new Vector2(0.5f, 0.12f);
      bestRect.pivot = new Vector2(0.5f, 0.5f);
      bestRect.anchoredPosition = Vector2.zero;
      bestRect.sizeDelta = new Vector2(600f, 60f);
      TextMeshProUGUI best = bestGo.AddComponent<TextMeshProUGUI>();
      best.text = "High Score  " + highScore;
      best.fontStyle = FontStyles.Bold;
      best.alignment = TextAlignmentOptions.Center;
      best.color = new Color(1f, 0.85f, 0.35f);
      best.characterSpacing = 4f;
      best.fontSize = 42f;
      best.enableWordWrapping = false;
      bestScoreMenuTmp = best;
      bestScoreMenuGo = bestGo;
      bestGo.SetActive(ShowMainMenuHighScore && highScore > 0);
    }

    // Total Points — lifetime currency across all levels.
    {
      GameObject totalGo = new GameObject("TotalPoints", typeof(RectTransform));
      totalGo.transform.SetParent(contentParent, false);
      RectTransform totalRect = totalGo.GetComponent<RectTransform>();
      totalRect.anchorMin = new Vector2(0.5f, 0.05f);
      totalRect.anchorMax = new Vector2(0.5f, 0.05f);
      totalRect.pivot = new Vector2(0.5f, 0.5f);
      totalRect.anchoredPosition = Vector2.zero;
      totalRect.sizeDelta = new Vector2(600f, 50f);
      TextMeshProUGUI totalTmp = totalGo.AddComponent<TextMeshProUGUI>();
      totalTmp.text = "Total Points  " + totalPoints.ToString("N0");
      totalTmp.fontStyle = FontStyles.Bold;
      totalTmp.alignment = TextAlignmentOptions.Center;
      totalTmp.color = new Color(0.7f, 0.85f, 1f);
      totalTmp.characterSpacing = 4f;
      totalTmp.fontSize = 36f;
      totalTmp.enableWordWrapping = false;
      totalPointsMenuTmp = totalTmp;
      totalPointsMenuGo = totalGo;
      totalGo.SetActive(totalPoints > 0);
    }

    mainMenuPanel = panel;
    mainMenuPanel.SetActive(false);
  }

  // Builds the styled main-menu logo. Layered TMP setup that produces a "real
  // game logo" look without depending on a custom font / underlay-enabled
  // material:
  //   1. A back-rendered TitleShadow TMP draws a slightly larger, soft,
  //      semi-transparent black silhouette behind the face — a fake drop
  //      shadow that works on every default TMP font asset.
  //   2. A TitleFace TMP renders the actual letters with a top-to-bottom
  //      gold→amber→deep-orange vertex gradient and a dark outline / face
  //      dilate where the font asset supports it.
  //   3. The shared parent rect stretches to fill its TitleAnchor strip and
  //      uses TMP auto-sizing so the logo scales gracefully on portrait
  //      phones the same way the old single-line title did.
  // Returns null — the image-based logo doesn't need a TMP reference.
  TextMeshProUGUI BuildLogoTitle(Transform parent)
  {
    Texture2D titleTex = Resources.Load<Texture2D>("UI/GemCatchTitle");
    if (titleTex == null)
    {
      // Fallback: simple text if image not found.
      GameObject fallback = new GameObject("TitleFallback", typeof(RectTransform));
      fallback.transform.SetParent(parent, false);
      RectTransform fbRect = fallback.GetComponent<RectTransform>();
      fbRect.anchorMin = Vector2.zero;
      fbRect.anchorMax = Vector2.one;
      fbRect.offsetMin = Vector2.zero;
      fbRect.offsetMax = Vector2.zero;
      TextMeshProUGUI tmp = fallback.AddComponent<TextMeshProUGUI>();
      tmp.text = "GEM CATCH";
      tmp.fontSize = 120f;
      tmp.fontStyle = FontStyles.Bold;
      tmp.alignment = TextAlignmentOptions.Center;
      tmp.color = new Color(1f, 0.85f, 0.3f);
      tmp.enableAutoSizing = true;
      tmp.fontSizeMin = 64f;
      tmp.fontSizeMax = 168f;
      tmp.raycastTarget = false;
      return tmp;
    }

    // Image-based title logo. Uses AspectRatioFitter to guarantee the
    // native 1024×1536 ratio is preserved — more reliable than
    // Image.preserveAspect which can misbehave with stretched parents.
    GameObject imgGo = new GameObject("TitleImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    imgGo.transform.SetParent(parent, false);
    RectTransform rt = imgGo.GetComponent<RectTransform>();
    rt.anchorMin = Vector2.zero;
    rt.anchorMax = Vector2.one;
    rt.offsetMin = Vector2.zero;
    rt.offsetMax = Vector2.zero;
    rt.pivot = new Vector2(0.5f, 0.5f);
    rt.localScale = new Vector3(1.6f, 1.4f, 1f);

    Image img = imgGo.GetComponent<Image>();
    img.sprite = CreateSprite(titleTex);
    img.type = Image.Type.Simple;
    img.preserveAspect = true;
    img.raycastTarget = false;

    // Sparkle effect around the title.
    imgGo.AddComponent<TitleSparkle>();

    return null;
  }

  // Builds the help sub-panel: Catchy slideshow with chat bubbles + Menu button.
  // Builds the help sub-panel: title + instructions text + Back button.
  void EnsureHelpPanel()
  {
    if (helpPanel != null)
    {
      helpPanel.SetActive(false);
      return;
    }
    EnsureHudCanvas();
    if (hudCanvas == null) return;

    GameObject panel = BuildFullScreenPanel("HelpPanel (auto)", new Color(0.05f, 0.07f, 0.10f, 0.97f), out Transform contentParent);

    AddPanelTitle(contentParent, "HOW TO PLAY", new Color(1f, 0.85f, 0.35f), 90f);

    string helpText =
        "<b><color=#FFD86A><size=54>THE GOAL</size></color></b>\n" +
        "<size=44>Catch falling gems with your crystal catcher.\nDon\u2019t let them slip past!</size>\n\n\n" +

        "<b><color=#6FD9FF><size=54>CONTROLS</size></color></b>\n" +
        "<size=44><b>Tap</b> a slot to place your catcher.\n" +
        "<b>Drag</b> left or right to slide it.\n" +
        "Reposition freely while the gem is blinking.</size>\n\n\n" +

        "<b><color=#7FE787><size=54>SCORING</size></color></b>\n" +
        "<size=44>Catch a gem = <color=#7FE787>+20 pts</color>\n" +
        "Miss a gem = <color=#FF7373>\u22121 life</color>\n" +
        "Every <b>100 pts</b> = bonus life (max 10)</size>\n\n\n" +

        "<b><color=#FFC065><size=54>COMBO STREAK</size></color></b>\n" +
        "<size=44>Catch gems in a row to build a multiplier!\n\n" +
        "  <color=#FFE885>\u00d71.5</color> at 3 catches\n" +
        "  <color=#FFC065>\u00d72</color> at 5 catches\n" +
        "  <color=#FF8B40>\u00d73</color> at 7 catches\n" +
        "  <color=#FF4F4F>\u00d75</color> at 10 catches\n\n" +
        "A miss or bomb breaks the streak.</size>\n\n\n" +

        "<b><color=#FF8FB8><size=54>SPECIAL GEMS</size></color></b>\n" +
        "<size=44><color=#FFD86A>Golden</color> \u2014 rare, worth <color=#7FE787>+100 pts</color>\n" +
        "<color=#FF6B5B>Bomb</color> \u2014 avoid! Costs a life + breaks streak\n" +
        "<color=#FF8FB8>Heart</color> \u2014 very rare, grants <color=#7FE787>+1 life</color></size>\n\n\n" +

        "<b><color=#6FD9FF><size=54>POWER-UPS</size></color></b>\n" +
        "<size=44>A glowing pickup arrives every 10 drops.\n\n" +
        "<color=#6FD9FF>Wide Catcher</color> \u2014 wider catch zone\n" +
        "<color=#FFD86A>Shield</color> \u2014 absorbs your next miss\n" +
        "<color=#7FE787>2\u00d7 Score</color> \u2014 double points per catch</size>\n\n\n" +

        "<b><color=#FF7373><size=54>DIFFICULTY</size></color></b>\n" +
        "<size=44>Gems speed up as your score rises.\n" +
        "At <b>1000 pts</b> gems shrink to half size.\n" +
        "At <b>2000 pts</b> the catcher shrinks too.</size>\n\n\n" +

        "<b><color=#B89CFF><size=54>DAILY CHALLENGE</size></color></b>\n" +
        "<size=44>One run per day \u2014 same gems for everyone.\n" +
        "3 lives, no bonuses, 30 gems total.</size>\n\n\n" +

        "<size=40><color=#AAAAAA>You start with 3 lives (max 10).\nWhen they\u2019re gone, it\u2019s game over.</color></size>\n\n" +

        "<b><color=#FFD86A><size=48>Good luck, gem catcher!</size></color></b>";

    BuildScrollableTextBlock(
        contentParent, "HelpScroll", helpText,
        offsetMin: new Vector2(-560f, 260f),
        offsetMax: new Vector2(560f, -320f),
        fontSize: 44f,
        lineSpacing: 12f);

    // Back button — matches main menu style.
    BuildStackedBackButton(contentParent, OnHelpBackClicked);

    helpPanel = panel;
    helpPanel.SetActive(false);
  }

  // Builds a vertically-scrollable text block: ScrollRect → Viewport (with RectMask2D
  // for clipping) → Content (with ContentSizeFitter and a TMP child sized by the
  // layout). The text content can be any length — if it's taller than the viewport,
  // the user can scroll (mouse wheel / touch drag) to see the rest. If it fits, the
  // ScrollRect just sits there inert.
  void BuildScrollableTextBlock(Transform parent, string name, string text,
      Vector2 offsetMin, Vector2 offsetMax, float fontSize = 32f, float lineSpacing = 0f)
  {
    // Outer ScrollRect — anchored stretch between top/bottom of the parent.
    GameObject scrollGo = new GameObject(name, typeof(RectTransform), typeof(ScrollRect));
    scrollGo.transform.SetParent(parent, false);
    RectTransform scrollRect = scrollGo.GetComponent<RectTransform>();
    scrollRect.anchorMin = new Vector2(0.5f, 0f);
    scrollRect.anchorMax = new Vector2(0.5f, 1f);
    scrollRect.pivot = new Vector2(0.5f, 0.5f);
    scrollRect.anchoredPosition = Vector2.zero;
    scrollRect.offsetMin = offsetMin;
    scrollRect.offsetMax = offsetMax;

    // Viewport — clips content via RectMask2D (rectangular scissor clip; doesn't care
    // about alpha, unlike Mask which would hide everything when paired with a
    // transparent graphic). A transparent Image is added purely so the viewport area
    // catches mouse-wheel raycasts and forwards them to the ScrollRect.
    GameObject viewportGo = new GameObject("Viewport",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
    viewportGo.transform.SetParent(scrollGo.transform, false);
    RectTransform viewportRect = viewportGo.GetComponent<RectTransform>();
    viewportRect.anchorMin = Vector2.zero;
    viewportRect.anchorMax = Vector2.one;
    viewportRect.pivot = new Vector2(0.5f, 0.5f);
    // Small inner padding so text doesn't kiss the edges of the scroll area.
    viewportRect.offsetMin = new Vector2(20f, 10f);
    viewportRect.offsetMax = new Vector2(-20f, -10f);
    Image viewportImg = viewportGo.GetComponent<Image>();
    viewportImg.color = new Color(0f, 0f, 0f, 0f);
    viewportImg.raycastTarget = true;

    // Content — anchored to the top of the viewport so it grows downward; the
    // ContentSizeFitter gives it the height TMP says the wrapped text needs.
    GameObject contentGo = new GameObject("Content",
        typeof(RectTransform), typeof(ContentSizeFitter));
    contentGo.transform.SetParent(viewportGo.transform, false);
    RectTransform contentRect = contentGo.GetComponent<RectTransform>();
    contentRect.anchorMin = new Vector2(0f, 1f);
    contentRect.anchorMax = new Vector2(1f, 1f);
    contentRect.pivot = new Vector2(0.5f, 1f);
    contentRect.anchoredPosition = Vector2.zero;
    contentRect.sizeDelta = Vector2.zero;
    ContentSizeFitter csf = contentGo.GetComponent<ContentSizeFitter>();
    csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
    csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

    // The TMP component lives on the Content itself — TMP implements ILayoutElement
    // so the ContentSizeFitter can read its preferred height directly.
    TextMeshProUGUI body = contentGo.AddComponent<TextMeshProUGUI>();
    body.alignment = TextAlignmentOptions.Center;
    body.fontSize = fontSize;
    body.lineSpacing = lineSpacing;
    body.color = new Color(0.92f, 0.90f, 0.85f);
    body.enableWordWrapping = true;
    body.richText = true;
    body.text = text;

    GameTextStyle.Apply(body);

    ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
    sr.viewport = viewportRect;
    sr.content = contentRect;
    sr.horizontal = false;
    sr.vertical = true;
    sr.movementType = ScrollRect.MovementType.Elastic;
    sr.elasticity = 0.1f;
    sr.scrollSensitivity = 40f;

    // Vertical scrollbar — thin, semi-transparent bar on the right edge so
    // users know the content is scrollable.
    GameObject scrollbarGo = new GameObject("Scrollbar",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Scrollbar));
    scrollbarGo.transform.SetParent(scrollGo.transform, false);
    RectTransform sbRect = scrollbarGo.GetComponent<RectTransform>();
    sbRect.anchorMin = new Vector2(1f, 0f);
    sbRect.anchorMax = new Vector2(1f, 1f);
    sbRect.pivot = new Vector2(1f, 0.5f);
    sbRect.offsetMin = new Vector2(-28f, 0f);
    sbRect.offsetMax = Vector2.zero;
    Image sbBg = scrollbarGo.GetComponent<Image>();
    sbBg.color = new Color(0.3f, 0.3f, 0.3f, 0.6f);

    // Sliding area
    GameObject slideArea = new GameObject("Sliding Area", typeof(RectTransform));
    slideArea.transform.SetParent(scrollbarGo.transform, false);
    RectTransform slideRect = slideArea.GetComponent<RectTransform>();
    slideRect.anchorMin = Vector2.zero;
    slideRect.anchorMax = Vector2.one;
    slideRect.offsetMin = Vector2.zero;
    slideRect.offsetMax = Vector2.zero;

    // Handle
    GameObject handleGo = new GameObject("Handle",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    handleGo.transform.SetParent(slideArea.transform, false);
    RectTransform handleRect = handleGo.GetComponent<RectTransform>();
    handleRect.anchorMin = Vector2.zero;
    handleRect.anchorMax = Vector2.one;
    handleRect.offsetMin = Vector2.zero;
    handleRect.offsetMax = Vector2.zero;
    Image handleImg = handleGo.GetComponent<Image>();
    handleImg.color = new Color(1f, 1f, 1f, 0.9f);

    Scrollbar sb = scrollbarGo.GetComponent<Scrollbar>();
    sb.handleRect = handleRect;
    sb.direction = Scrollbar.Direction.BottomToTop;
    sb.targetGraphic = handleImg;

    sr.verticalScrollbar = sb;
    sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
    sr.verticalScrollbarSpacing = -4f;
  }

  // Builds a crystal-styled "Back" button anchored to the bottom-center of a panel.
  void BuildStackedBackButton(Transform parent, UnityEngine.Events.UnityAction onClick)
  {
    GameObject container = new GameObject("BackButtonContainer",
        typeof(RectTransform));
    container.transform.SetParent(parent, false);
    RectTransform cRect = container.GetComponent<RectTransform>();
    cRect.anchorMin = new Vector2(0.5f, 0f);
    cRect.anchorMax = new Vector2(0.5f, 0f);
    cRect.pivot = new Vector2(0.5f, 0f);
    cRect.anchoredPosition = new Vector2(0f, 40f);
    cRect.sizeDelta = new Vector2(560f, 130f);

    BuildStackedMenuButton(container.transform, "BackButton", "Back",
        new Color(0.35f, 0.35f, 0.40f), onClick);
  }

  /// <summary>
  /// Compact top bar with a back arrow on the left and a title.
  /// Matches the shop screen style.
  /// </summary>
  void BuildTopBarBackArrow(Transform parent, string title, UnityEngine.Events.UnityAction onClick)
  {
    GameObject topBar = new GameObject("TopBar", typeof(RectTransform));
    topBar.transform.SetParent(parent, false);
    RectTransform topBarR = topBar.GetComponent<RectTransform>();
    topBarR.anchorMin = new Vector2(0f, 0.93f);
    topBarR.anchorMax = new Vector2(1f, 0.99f);
    topBarR.offsetMin = Vector2.zero;
    topBarR.offsetMax = Vector2.zero;

    // Back arrow button
    GameObject backGo = new GameObject("BackBtn", typeof(RectTransform), typeof(Button));
    backGo.transform.SetParent(topBar.transform, false);
    RectTransform backR = backGo.GetComponent<RectTransform>();
    backR.anchorMin = new Vector2(0f, 0f);
    backR.anchorMax = new Vector2(0.15f, 1f);
    backR.offsetMin = Vector2.zero;
    backR.offsetMax = Vector2.zero;
    Image backHit = backGo.AddComponent<Image>();
    backHit.color = new Color(0, 0, 0, 0);
    Button backBtn = backGo.GetComponent<Button>();
    backBtn.targetGraphic = backHit;
    backBtn.onClick.AddListener(onClick);

    TextMeshProUGUI arrowTmp = new GameObject("Arrow", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
    arrowTmp.transform.SetParent(backGo.transform, false);
    RectTransform arrowR = arrowTmp.GetComponent<RectTransform>();
    arrowR.anchorMin = Vector2.zero; arrowR.anchorMax = Vector2.one;
    arrowR.offsetMin = new Vector2(15f, 0f); arrowR.offsetMax = Vector2.zero;
    arrowTmp.text = "\u2190";
    arrowTmp.fontSize = SubpageBackArrowFontSize;
    arrowTmp.fontStyle = FontStyles.Bold;
    arrowTmp.alignment = TextAlignmentOptions.MidlineLeft;
    arrowTmp.color = Color.white;
    GameTextStyle.ApplyWithoutOutline(arrowTmp);

    // Title
    TextMeshProUGUI titleTmp = new GameObject("Title", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
    titleTmp.transform.SetParent(topBar.transform, false);
    RectTransform titleR = titleTmp.GetComponent<RectTransform>();
    titleR.anchorMin = new Vector2(0.15f, 0f);
    titleR.anchorMax = new Vector2(0.85f, 1f);
    titleR.offsetMin = Vector2.zero; titleR.offsetMax = Vector2.zero;
    titleTmp.text = title;
    titleTmp.fontSize = 36;
    titleTmp.fontStyle = FontStyles.Bold;
    titleTmp.alignment = TextAlignmentOptions.MidlineLeft;
    titleTmp.color = Color.white;
  }

  // Builds a full-screen, near-opaque panel that hosts a single menu screen.
  // The returned panel's RectTransform fills the WHOLE screen (so background
  // dim/color extends behind the Dynamic Island, notch, home indicator, etc.),
  // but a SafeArea child is automatically created and returned via
  // <paramref name="contentParent"/>. Callers MUST parent readable content
  // (titles, buttons, text blocks) to <paramref name="contentParent"/> — not
  // to the panel directly — or that content will sit under the device's
  // hardware cutouts on iPhone (and modern iPad in some split views).
  GameObject BuildFullScreenPanel(string name, Color bgColor, out Transform contentParent)
  {
    // The panel background MUST cover the ENTIRE screen (including behind the
    // notch / Dynamic Island / rounded corners) so no gameplay peeks through.
    // Parent it to the canvas root — NOT UiRoot (which is the safe area).
    Transform fullScreenParent = hudCanvas != null ? hudCanvas.transform : UiRoot;

    GameObject panel = new GameObject(name,
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    panel.transform.SetParent(fullScreenParent, false);
    RectTransform rect = panel.GetComponent<RectTransform>();
    rect.anchorMin = Vector2.zero;
    rect.anchorMax = Vector2.one;
    rect.offsetMin = Vector2.zero;
    rect.offsetMax = Vector2.zero;
    Image bg = panel.GetComponent<Image>();
    bg.color = bgColor;

    // Safe-area inset wrapper. SafeAreaFitter rewrites anchorMin/Max each
    // frame to match Screen.safeArea — so a child anchored to anchorMax=(.5,1)
    // ends up at the top edge of the SAFE AREA, not the top of the screen,
    // keeping titles out from under the Dynamic Island / notch / camera lens.
    GameObject safeAreaGo = new GameObject("SafeArea", typeof(RectTransform));
    safeAreaGo.transform.SetParent(panel.transform, false);
    RectTransform safeRect = safeAreaGo.GetComponent<RectTransform>();
    safeRect.anchorMin = Vector2.zero;
    safeRect.anchorMax = Vector2.one;
    safeRect.offsetMin = Vector2.zero;
    safeRect.offsetMax = Vector2.zero;
    safeAreaGo.AddComponent<SafeAreaFitter>();
    contentParent = safeAreaGo.transform;

    return panel;
  }

  // Helper used by sub-panels (help, daily cooldown) for their headline text. Stretches
  // horizontally with 60px side margins (sizeDelta.x = -120 in stretched mode) and uses
  // TMP auto-sizing so the font shrinks on narrow screens.
  void AddPanelTitle(Transform parent, string text, Color color, float topOffset)
  {
    GameObject titleGo = new GameObject("Title", typeof(RectTransform));
    titleGo.transform.SetParent(parent, false);
    RectTransform rect = titleGo.GetComponent<RectTransform>();
    rect.anchorMin = new Vector2(0f, 1f);
    rect.anchorMax = new Vector2(1f, 1f);
    rect.pivot = new Vector2(0.5f, 1f);
    rect.sizeDelta = new Vector2(-120f, 140f);
    rect.anchoredPosition = new Vector2(0f, -topOffset);
    TextMeshProUGUI tmp = titleGo.AddComponent<TextMeshProUGUI>();
    tmp.text = text;
    tmp.fontStyle = FontStyles.Bold;
    tmp.alignment = TextAlignmentOptions.Center;
    tmp.color = color;
    tmp.enableAutoSizing = true;
    tmp.fontSizeMin = 48f;
    tmp.fontSizeMax = 96f;
    tmp.enableWordWrapping = false;

    GameTextStyle.Apply(tmp);
  }

  // Stacked menu buttons share width/height so they line up nicely under VerticalLayoutGroup.
  // VerticalLayoutGroup ignores anchoredPosition (it positions children itself), so we just
  // give each child a fixed sizeDelta and let the group handle stacking.
  Button BuildStackedMenuButton(Transform parent, string name, string label, Color bgColor, UnityAction onClick)
  {
    GameObject btnGo = new GameObject(name,
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
    btnGo.transform.SetParent(parent, false);
    RectTransform rect = btnGo.GetComponent<RectTransform>();
    rect.sizeDelta = new Vector2(560f, 130f);
    LayoutElement le = btnGo.GetComponent<LayoutElement>();
    le.preferredWidth = 560f;
    le.preferredHeight = 130f;

    Image bg = btnGo.GetComponent<Image>();
    bg.color = bgColor;

    GameObject lblGo = new GameObject("Label", typeof(RectTransform));
    lblGo.transform.SetParent(btnGo.transform, false);
    RectTransform lblRect = lblGo.GetComponent<RectTransform>();
    lblRect.anchorMin = Vector2.zero;
    lblRect.anchorMax = Vector2.one;
    lblRect.offsetMin = Vector2.zero;
    lblRect.offsetMax = Vector2.zero;
    TextMeshProUGUI tmp = lblGo.AddComponent<TextMeshProUGUI>();
    tmp.text = label;
    tmp.fontSize = 54f;
    tmp.fontStyle = FontStyles.Bold;
    tmp.alignment = TextAlignmentOptions.Center;
    tmp.color = Color.white;

    Button btn = btnGo.GetComponent<Button>();
    btn.targetGraphic = bg;
    btn.onClick.AddListener(onClick);

    CrystalButtonStyle.Apply(btnGo, bgColor);
    return btn;
  }

  Button BuildImageMenuButton(
      Transform parent,
      string name,
      string fallbackLabel,
      string resourcePath,
      Color fallbackColor,
      UnityAction onClick)
  {
    Texture2D texture = Resources.Load<Texture2D>(resourcePath);
    if (texture == null)
    {
      Debug.LogError(
          $"{fallbackLabel} button artwork is missing at Resources/{resourcePath}.");
      return BuildStackedMenuButton(
          parent, name, fallbackLabel, fallbackColor, onClick);
    }

    const float width = 560f;
    float height = width * texture.height / texture.width;

    GameObject buttonGo = new GameObject(name,
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
        typeof(Button), typeof(LayoutElement));
    buttonGo.transform.SetParent(parent, false);

    RectTransform rect = buttonGo.GetComponent<RectTransform>();
    rect.sizeDelta = new Vector2(width, height);

    LayoutElement layout = buttonGo.GetComponent<LayoutElement>();
    layout.preferredWidth = width;
    layout.preferredHeight = height;
    layout.minWidth = width;
    layout.minHeight = height;

    Image image = buttonGo.GetComponent<Image>();
    image.sprite = CreateSprite(texture);
    image.type = Image.Type.Simple;
    image.preserveAspect = true;
    image.color = Color.white;

    Button button = buttonGo.GetComponent<Button>();
    button.targetGraphic = image;
    ColorBlock colors = button.colors;
    colors.normalColor = Color.white;
    colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
    colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
    colors.selectedColor = Color.white;
    colors.disabledColor = new Color(1f, 1f, 1f, 0.65f);
    colors.fadeDuration = 0.1f;
    button.colors = colors;
    button.onClick.AddListener(onClick);

    return button;
  }

  // ---------------------------------------------------------------------------
  // Menu navigation
  // ---------------------------------------------------------------------------

  void ShowMainMenu()
  {
    GameState.IsPlaying = false;
    SetGameplayHudVisible(false);
    // Ensure the old countdown label is hidden (could linger from tutorial/scene transition)
    if (gemSpeedupTimerText != null)
    {
      gemSpeedupTimerText.text = "";
      gemSpeedupTimerText.gameObject.SetActive(false);
      isFadingOut = false;
    }
    FadePanel(gameOverPanel, false);
    FadePanel(rewardedContinuePanel, false);
    FadePanel(helpPanel, false);
    FadePanel(dailyCooldownPanel, false);
    FadePanel(settingsPanel, false);
    FadePanel(levelSelectPanel, false);
    // Refresh best score display in case it changed after a game.
    if (bestScoreMenuTmp != null)
    {
      bestScoreMenuTmp.text = "High Score  " + highScore;
      bestScoreMenuGo.SetActive(ShowMainMenuHighScore && highScore > 0);
    }
    if (totalPointsMenuTmp != null)
    {
      totalPointsMenuTmp.text = "Total Points  " + totalPoints.ToString("N0");
      totalPointsMenuGo.SetActive(totalPoints > 0);
    }
    RefreshRemoveAdsButton();
    FadePanel(mainMenuPanel, true, 0.25f);

    // Check if a new level was just unlocked and announce it.
    var newUnlock = LevelManager.CheckNewUnlock();
    if (newUnlock.HasValue)
    {
      var cfg = LevelManager.GetConfig(newUnlock.Value);
      SpawnBannerNotification($"NEW LEVEL UNLOCKED: {cfg.displayName.ToUpper()}!", new Color(0.2f, 0.8f, 1f));
    }
  }

  void ShowGameplay()
  {
    FadePanel(mainMenuPanel, false);
    FadePanel(helpPanel, false);
    FadePanel(gameOverPanel, false);
    FadePanel(rewardedContinuePanel, false);
    FadePanel(dailyCooldownPanel, false);

    SetGameplayHudVisible(true);
    GameState.IsPlaying = true;
    HandleComboChanged(ComboManager.CurrentCombo, ComboManager.CurrentMultiplier);
    gameIsOver = false;
    rewardedContinueInProgress = false;
    scoreCreditedThisRun = 0;
    highScoreAtRoundStart = highScore;

    if (AdsManager.Instance != null)
    {
      AdsManager.Instance.NotifyRoundStarted();
      AdsManager.Instance.PrepareRewardedContinue();
    }
  }

  // Toggles the score/lives HUD so they don't bleed through the menu panels.
  void SetGameplayHudVisible(bool visible)
  {
    if (scoreDisplay != null) scoreDisplay.gameObject.SetActive(visible);
    if (livesDisplay != null) livesDisplay.gameObject.SetActive(visible);
    if (comboDisplayRoot != null)
      comboDisplayRoot.gameObject.SetActive(visible
          && (GameState.UsesRushGameplay || ComboManager.CurrentCombo > 0));
  }

  // Track which level was active when this scene instance loaded.
  private LevelManager.LevelId levelAtSceneLoad;

  void OnEndlessClicked()
  {
    GameState.Mode = GameState.GameMode.Endless;
    GameState.SkipMainMenuOnLoad = true;
    SceneManager.LoadScene(LevelManager.GameplaySceneName);
  }

  void OnPlayClicked()
  {
    GameState.Mode = GameState.GameMode.Rush;
    GameState.SkipMainMenuOnLoad = true;
    // Reload so ObjectPooler.Start() builds the hazard pool with Rush active.
    SceneManager.LoadScene(LevelManager.GameplaySceneName);
  }

  void OnTutorialClicked()
  {
    GameState.IsTutorial = true;
    GameState.SkipMainMenuOnLoad = true;
    SceneManager.LoadScene("Tutorial");
  }

  void OnHelpBackClicked()
  {
    FadePanel(helpPanel, false);
    ShowMainMenu();
  }

  // ---------------------------------------------------------------------------
  // Level Select
  // ---------------------------------------------------------------------------

  void OnLevelsClicked()
  {
    EnsureLevelSelectPanel();
    FadePanel(mainMenuPanel, false);
    FadePanel(levelSelectPanel, true);
  }

  void OnLevelSelectBackClicked()
  {
    FadePanel(levelSelectPanel, false);
    ShowMainMenu();
  }

  void EnsureLevelSelectPanel()
  {
    if (levelSelectPanel != null)
    {
      // Destroy and rebuild to reflect current unlock/selection state.
      Destroy(levelSelectPanel);
      levelSelectPanel = null;
    }

    levelSelectPanel = BuildFullScreenPanel("LevelSelectPanel (auto)",
        new Color(0.05f, 0.07f, 0.10f, 0.97f), out Transform contentParent);

    // Title
    BuildTopBarBackArrow(contentParent, "LEVELS", OnLevelSelectBackClicked);

    // Level cards container
    GameObject cardsGo = new GameObject("LevelCards", typeof(RectTransform), typeof(VerticalLayoutGroup));
    cardsGo.transform.SetParent(contentParent, false);
    RectTransform cardsRect = cardsGo.GetComponent<RectTransform>();
    cardsRect.anchorMin = new Vector2(0.5f, 0.5f);
    cardsRect.anchorMax = new Vector2(0.5f, 0.5f);
    cardsRect.pivot = new Vector2(0.5f, 0.5f);
    cardsRect.anchoredPosition = new Vector2(0f, -50f);
    float cardsHeight = LevelManager.AllLevels.Length * 170f - 30f;
    cardsRect.sizeDelta = new Vector2(700f, cardsHeight);
    RectTransform cardsParent = contentParent as RectTransform;
    if (cardsParent != null && cardsParent.rect.height > 0f)
      cardsRect.localScale = Vector3.one * Mathf.Min(1f,
          cardsParent.rect.height * 0.72f / cardsHeight, cardsParent.rect.width * 0.92f / 700f);
    VerticalLayoutGroup vlg = cardsGo.GetComponent<VerticalLayoutGroup>();
    vlg.childAlignment = TextAnchor.MiddleCenter;
    vlg.spacing = 30f;
    vlg.childControlWidth = false;
    vlg.childControlHeight = false;
    vlg.childForceExpandWidth = false;
    vlg.childForceExpandHeight = false;

    foreach (var level in LevelManager.AllLevels)
    {
      BuildLevelCard(cardsGo.transform, level);
    }

    // Back button at bottom
    // Back arrow is in the top bar now.

    levelSelectPanel.SetActive(false);
  }

  void BuildLevelCard(Transform parent, LevelManager.LevelConfig config)
  {
    bool unlocked = LevelManager.IsUnlocked(config.id);
    bool selected = LevelManager.SelectedLevel == config.id;

    Color bgColor = unlocked
        ? (selected ? new Color(0.20f, 0.55f, 0.35f) : new Color(0.18f, 0.22f, 0.30f))
        : new Color(0.12f, 0.12f, 0.15f);

    GameObject cardGo = new GameObject(config.displayName + "Card", typeof(RectTransform));
    cardGo.transform.SetParent(parent, false);
    RectTransform cardRect = cardGo.GetComponent<RectTransform>();
    cardRect.sizeDelta = new Vector2(650f, 140f);

    Image cardBg = cardGo.AddComponent<Image>();
    cardBg.color = bgColor;
    // Rounded corners are not natively available without a sprite; use a solid rect.

    // Level name
    GameObject nameGo = new GameObject("Name", typeof(RectTransform));
    nameGo.transform.SetParent(cardGo.transform, false);
    RectTransform nameRect = nameGo.GetComponent<RectTransform>();
    nameRect.anchorMin = new Vector2(0f, 0.5f);
    nameRect.anchorMax = new Vector2(0.7f, 0.5f);
    nameRect.pivot = new Vector2(0f, 0.5f);
    nameRect.anchoredPosition = new Vector2(40f, 10f);
    nameRect.sizeDelta = new Vector2(0f, 60f);
    TextMeshProUGUI nameTmp = nameGo.AddComponent<TextMeshProUGUI>();
    nameTmp.text = config.displayName;
    nameTmp.fontSize = 42f;
    nameTmp.fontStyle = FontStyles.Bold;
    nameTmp.alignment = TextAlignmentOptions.MidlineLeft;
    nameTmp.color = unlocked ? Color.white : new Color(0.5f, 0.5f, 0.5f);

    // Status text
    GameObject statusGo = new GameObject("Status", typeof(RectTransform));
    statusGo.transform.SetParent(cardGo.transform, false);
    RectTransform statusRect = statusGo.GetComponent<RectTransform>();
    statusRect.anchorMin = new Vector2(0f, 0f);
    statusRect.anchorMax = new Vector2(0.7f, 0.5f);
    statusRect.pivot = new Vector2(0f, 0.5f);
    statusRect.anchoredPosition = new Vector2(40f, -5f);
    statusRect.sizeDelta = new Vector2(0f, 40f);
    TextMeshProUGUI statusTmp = statusGo.AddComponent<TextMeshProUGUI>();
    statusTmp.fontSize = 30f;
    statusTmp.alignment = TextAlignmentOptions.MidlineLeft;

    if (!unlocked)
    {
      statusTmp.text = $"Beat previous level ({config.unlockScore:N0} pts)";
      statusTmp.color = new Color(0.6f, 0.4f, 0.3f);
    }
    else if (selected)
    {
      statusTmp.text = "SELECTED";
      statusTmp.color = new Color(0.7f, 1f, 0.8f);
    }
    else
    {
      statusTmp.text = "Tap to select";
      statusTmp.color = new Color(0.7f, 0.7f, 0.8f);
    }

    // Difficulty badge on right
    GameObject diffGo = new GameObject("Difficulty", typeof(RectTransform));
    diffGo.transform.SetParent(cardGo.transform, false);
    RectTransform diffRect = diffGo.GetComponent<RectTransform>();
    diffRect.anchorMin = new Vector2(0.7f, 0f);
    diffRect.anchorMax = new Vector2(1f, 1f);
    diffRect.pivot = new Vector2(0.5f, 0.5f);
    diffRect.anchoredPosition = Vector2.zero;
    diffRect.sizeDelta = Vector2.zero;
    TextMeshProUGUI diffTmp = diffGo.AddComponent<TextMeshProUGUI>();
    diffTmp.fontSize = 28f;
    diffTmp.alignment = TextAlignmentOptions.Center;
    diffTmp.color = new Color(1f, 0.85f, 0.35f);
    diffTmp.text = config.id == LevelManager.LevelId.Cave ? "Easy"
                 : config.id == LevelManager.LevelId.Jungle ? "Hard"
                 : config.id == LevelManager.LevelId.Space ? "Expert"
                 : "Brutal";

    // Show persistent mastery below the difficulty label without changing card height.
    diffRect.anchoredPosition = new Vector2(0f, 24f);
    diffRect.anchorMin = new Vector2(0.7f, 0.5f);
    diffRect.anchorMax = new Vector2(1f, 0.5f);
    diffRect.sizeDelta = new Vector2(0f, 40f);
    GameObject masteryGo = new GameObject("MasteryStars", typeof(RectTransform));
    masteryGo.transform.SetParent(cardGo.transform, false);
    RectTransform masteryRect = masteryGo.GetComponent<RectTransform>();
    masteryRect.anchorMin = masteryRect.anchorMax = new Vector2(0.85f, 0.5f);
    masteryRect.sizeDelta = new Vector2(180f, 48f);
    masteryRect.anchoredPosition = new Vector2(0f, -25f);
    masteryRect.localScale = Vector3.one * 0.85f;
    BuildMasteryStars(masteryRect, unlocked ? LevelManager.GetMastery(config.id) : 0, 0f);

    // Button interaction
    if (unlocked && !selected)
    {
      Button btn = cardGo.AddComponent<Button>();
      var levelId = config.id;
      btn.onClick.AddListener(() => SelectLevel(levelId));
    }
  }

  // When true, show level select panel instead of main menu after scene reload.
  private static bool s_returnToLevelSelect;

  void SelectLevel(LevelManager.LevelId id)
  {
    LevelManager.SelectedLevel = id;
    s_returnToLevelSelect = true;
    StartCoroutine(FadeAndLoadScene(LevelManager.GameplaySceneName));
  }

  // ---------------------------------------------------------------------------
  // Shop (Wearables)
  // ---------------------------------------------------------------------------

  // ═══════════════════════════════════════════════════════════════════════
  //  SHOP — Character Customization Store
  //
  //  ┌─────────────────────────────────┐
  //  │  ←  SHOP              💎 1,200  │  Top bar
  //  │  ┌───────────────────────────┐  │
  //  │  │                           │  │
  //  │  │     🧊 Catchy Preview     │  │  Large RenderTexture
  //  │  │        (rotating)         │  │
  //  │  │                           │  │
  //  │  └───────────────────────────┘  │
  //  │  ┌──────┐  ┌──────┐  ┌──────┐  │
  //  │  │  🎩  │  │  ◐   │  │  🕶  │  │  2-col grid
  //  │  │Sungls│  │ Patch │  │Cowboy│  │
  //  │  │  1M  │  │  1M   │  │  2M  │  │
  //  │  └──────┘  └──────┘  └──────┘  │
  //  │  ┌───────────────────────────┐  │
  //  │  │   BUY — 1,000,000 PTS      │  │  Action bar
  //  │  └───────────────────────────┘  │
  //  └─────────────────────────────────┘
  // ═══════════════════════════════════════════════════════════════════════

  void OnShopClicked()
  {
    SetupShopPreview();
    shopSelectedId = null;
    shopActiveTab = "wearables";
    EnsureShopPanel();
    FadePanel(mainMenuPanel, false);
    FadePanel(shopPanel, true);
  }

  void OnShopBackClicked()
  {
    FadePanel(shopPanel, false);
    CleanupShopPreview();
    ShowMainMenu();
  }

  void CleanupShopPreview()
  {
    if (shopPreviewRoot != null) { Destroy(shopPreviewRoot); shopPreviewRoot = null; }
    if (shopPreviewRT != null) { shopPreviewRT.Release(); Destroy(shopPreviewRT); shopPreviewRT = null; }
    if (shopSkinTilePreviewRoot != null)
    {
      Destroy(shopSkinTilePreviewRoot);
      shopSkinTilePreviewRoot = null;
    }
    foreach (RenderTexture texture in shopSkinTileRenderTextures.Values)
    {
      if (texture == null) continue;
      texture.Release();
      Destroy(texture);
    }
    shopSkinTileRenderTextures.Clear();
    shopPreviewCamera = null;
    shopPreviewCatchy = null;
    shopPreviewWearableId = null;
    shopSelectedId = null;
    shopBalanceText = null;
    shopGridContainer = null;
    shopActionArea = null;
    shopTabContainer = null;
  }

  void SetupShopPreview()
  {
    CleanupShopPreview();

    shopPreviewRT = new RenderTexture(512, 512, 16);
    shopPreviewRT.Create();

    shopPreviewRoot = new GameObject("ShopPreview");
    shopPreviewRoot.transform.position = new Vector3(0f, 100f, 0f);

    // Camera
    GameObject camGo = new GameObject("PreviewCam");
    camGo.transform.SetParent(shopPreviewRoot.transform, false);
    camGo.transform.localPosition = new Vector3(0f, 0f, 2.5f);
    camGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
    shopPreviewCamera = camGo.AddComponent<Camera>();
    shopPreviewCamera.targetTexture = shopPreviewRT;
    shopPreviewCamera.clearFlags = CameraClearFlags.SolidColor;
    shopPreviewCamera.backgroundColor = new Color(0, 0, 0, 0);
    shopPreviewCamera.fieldOfView = 50f;
    shopPreviewCamera.nearClipPlane = 0.1f;
    shopPreviewCamera.farClipPlane = 10f;

    // Key light
    GameObject lightGo = new GameObject("PreviewLight");
    lightGo.transform.SetParent(shopPreviewRoot.transform, false);
    lightGo.transform.localPosition = new Vector3(1f, 2f, 2f);
    lightGo.transform.LookAt(shopPreviewRoot.transform);
    Light previewLight = lightGo.AddComponent<Light>();
    previewLight.type = LightType.Directional;
    previewLight.intensity = 1.2f;
    previewLight.color = Color.white;

    // Fill light
    GameObject fillGo = new GameObject("FillLight");
    fillGo.transform.SetParent(shopPreviewRoot.transform, false);
    fillGo.transform.localPosition = new Vector3(-1f, -0.5f, 1.5f);
    fillGo.transform.LookAt(shopPreviewRoot.transform);
    Light fillLight = fillGo.AddComponent<Light>();
    fillLight.type = LightType.Directional;
    fillLight.intensity = 0.4f;
    fillLight.color = new Color(0.7f, 0.8f, 1f);

    // Catchy clone
    GameObject catcherPrefab = null;
    if (CatcherManager.Instance != null)
      catcherPrefab = CatcherManager.Instance.catcherPrefab;
    if (catcherPrefab != null)
    {
      shopPreviewCatchy = Instantiate(catcherPrefab, shopPreviewRoot.transform);
      shopPreviewCatchy.transform.localPosition = Vector3.zero;
      shopPreviewCatchy.transform.localRotation = Quaternion.identity;
      shopPreviewCatchy.name = "PreviewCatchy";

      foreach (var c in shopPreviewCatchy.GetComponents<MonoBehaviour>())
        Destroy(c);
      foreach (var col in shopPreviewCatchy.GetComponentsInChildren<Collider>())
        Destroy(col);
      var rb = shopPreviewCatchy.GetComponent<Rigidbody>();
      if (rb != null) Destroy(rb);

      CatcherManager.Instance.ApplyGlassAppearance(shopPreviewCatchy);
      SkinManager.ApplyEquippedSkin(shopPreviewCatchy);
      shopPreviewCatchy.AddComponent<CatchyFace>();
      var spinner = shopPreviewCatchy.AddComponent<SimpleSpinner>();
      spinner.speed = new Vector3(0f, 30f, 0f);
      ApplyShopPreviewWearables(null);
    }

    SetupMaterialSkinTilePreviews();
  }

  void ApplyShopPreviewWearables(string previewId)
  {
    if (shopPreviewCatchy == null) return;

    // Collect then destroy to avoid modifying during iteration.
    var toDestroy = new System.Collections.Generic.List<GameObject>();
    foreach (Transform child in shopPreviewCatchy.transform)
    {
      if (child.name.StartsWith("Wearable_"))
        toDestroy.Add(child.gameObject);
    }
    foreach (var go in toDestroy) Destroy(go);

    shopPreviewWearableId = previewId;

    foreach (var def in WearableManager.Catalog)
    {
      bool shouldShow = WearableManager.IsEquipped(def.id) || def.id == previewId;
      if (!shouldShow) continue;
      if (def.id == "sunglasses" || def.id == "eyepatch") continue; // handled below via CatchyFace

      if (previewId != null && def.id != previewId)
      {
        var previewDef = WearableManager.GetDef(previewId);
        if (previewDef != null && previewDef.Value.attach == def.attach)
          continue;
      }

      GameObject prefab = Resources.Load<GameObject>(def.prefabPath);
      GameObject instance;
      if (prefab != null)
      {
        instance = Instantiate(prefab, shopPreviewCatchy.transform);
      }
      else
      {
        instance = ProceduralWearableFactory.Create(def.id);
        if (instance == null) continue;
        instance.transform.SetParent(shopPreviewCatchy.transform, false);
      }
      instance.name = $"Wearable_{def.id}";
      instance.transform.localPosition = def.localOffset;
      instance.transform.localRotation = Quaternion.Euler(def.localRotation);
      instance.transform.localScale = Vector3.one * def.scale;
      foreach (var col in instance.GetComponentsInChildren<Collider>())
        Destroy(col);
    }

    // Face overlay wearables: apply/remove via CatchyFace
    // Mutually exclusive — previewing one face wearable hides the other
    var face = shopPreviewCatchy.GetComponent<CatchyFace>();
    if (face != null)
    {
      bool previewIsFace = previewId == "sunglasses" || previewId == "eyepatch";
      bool showSunglasses = previewId == "sunglasses"
          || (!previewIsFace && WearableManager.IsEquipped("sunglasses"));
      bool showEyepatch = previewId == "eyepatch"
          || (!previewIsFace && WearableManager.IsEquipped("eyepatch"));

      if (showSunglasses) face.ApplySunglasses(); else face.RemoveSunglasses();
      if (showEyepatch) face.ApplyEyepatch(); else face.RemoveEyepatch();
    }
  }

  void SetupMaterialSkinTilePreviews()
  {
    shopSkinTilePreviewRoot = new GameObject("MaterialSkinTilePreviews");
    shopSkinTilePreviewRoot.transform.position = new Vector3(50f, 100f, 0f);

    GameObject lightGo = new GameObject("MaterialPreviewLight");
    lightGo.transform.SetParent(shopSkinTilePreviewRoot.transform, false);
    lightGo.transform.localRotation = Quaternion.Euler(35f, 145f, 0f);
    Light light = lightGo.AddComponent<Light>();
    light.type = LightType.Directional;
    light.intensity = 1.5f;
    light.color = Color.white;

    int previewIndex = 0;
    foreach (SkinManager.SkinDef skin in SkinManager.Catalog)
    {
      if (skin.type != SkinManager.SkinType.PrefabMaterial) continue;

      Material material = SkinManager.GetPrefabMaterial(skin);
      if (material == null) continue;

      RenderTexture texture = new RenderTexture(128, 128, 16)
      {
        name = $"{skin.id} Skin Tile"
      };
      texture.Create();
      shopSkinTileRenderTextures[skin.id] = texture;

      GameObject preview = new GameObject($"{skin.id}TilePreview");
      preview.transform.SetParent(shopSkinTilePreviewRoot.transform, false);
      preview.transform.localPosition = new Vector3(previewIndex * 10f, 0f, 0f);

      GameObject sample = GameObject.CreatePrimitive(PrimitiveType.Quad);
      sample.name = $"{skin.id}MaterialSample";
      sample.transform.SetParent(preview.transform, false);
      sample.transform.localPosition = Vector3.zero;
      sample.transform.localRotation = Quaternion.identity;
      sample.transform.localScale = new Vector3(2f, 2f, 1f);
      Collider collider = sample.GetComponent<Collider>();
      if (collider != null) Destroy(collider);
      sample.GetComponent<Renderer>().sharedMaterial = material;

      GameObject cameraGo = new GameObject($"{skin.id}TileCamera");
      cameraGo.transform.SetParent(preview.transform, false);
      cameraGo.transform.localPosition = new Vector3(0f, 0f, 1.5f);
      cameraGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
      Camera camera = cameraGo.AddComponent<Camera>();
      camera.targetTexture = texture;
      camera.clearFlags = CameraClearFlags.SolidColor;
      camera.backgroundColor = new Color(0.15f, 0.15f, 0.2f);
      camera.orthographic = true;
      camera.orthographicSize = 1f;
      camera.nearClipPlane = 0.1f;
      camera.farClipPlane = 5f;

      previewIndex++;
    }
  }

  void EnsureShopPanel()
  {
    if (shopPanel != null)
    {
      Destroy(shopPanel);
      shopPanel = null;
    }

    shopPanel = BuildFullScreenPanel("ShopPanel (auto)",
        new Color(0.04f, 0.05f, 0.08f, 0.97f), out Transform content);

    // ════════════════════════════════════════════════════════════════════
    //  TOP BAR  ←  SHOP                         💎 1,200
    // ════════════════════════════════════════════════════════════════════
    GameObject topBar = new GameObject("TopBar", typeof(RectTransform));
    topBar.transform.SetParent(content, false);
    RectTransform topBarR = topBar.GetComponent<RectTransform>();
    topBarR.anchorMin = new Vector2(0f, 0.93f);
    topBarR.anchorMax = new Vector2(1f, 0.99f);
    topBarR.offsetMin = Vector2.zero;
    topBarR.offsetMax = Vector2.zero;

    // Back arrow button (left)
    {
      GameObject backGo = new GameObject("BackBtn", typeof(RectTransform), typeof(Button));
      backGo.transform.SetParent(topBar.transform, false);
      RectTransform backR = backGo.GetComponent<RectTransform>();
      backR.anchorMin = new Vector2(0f, 0f);
      backR.anchorMax = new Vector2(0.15f, 1f);
      backR.offsetMin = Vector2.zero;
      backR.offsetMax = Vector2.zero;
      // Invisible hit area
      Image backHit = backGo.AddComponent<Image>();
      backHit.color = new Color(0, 0, 0, 0);
      Button backBtn = backGo.GetComponent<Button>();
      backBtn.targetGraphic = backHit;
      backBtn.onClick.AddListener(OnShopBackClicked);

      TextMeshProUGUI backTmp = new GameObject("Arrow", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
      backTmp.transform.SetParent(backGo.transform, false);
      RectTransform arrowR = backTmp.GetComponent<RectTransform>();
      arrowR.anchorMin = Vector2.zero; arrowR.anchorMax = Vector2.one;
      arrowR.offsetMin = new Vector2(15f, 0f); arrowR.offsetMax = Vector2.zero;
      backTmp.text = "\u2190";
      backTmp.fontSize = SubpageBackArrowFontSize;
      backTmp.fontStyle = FontStyles.Bold;
      backTmp.alignment = TextAlignmentOptions.MidlineLeft;
      backTmp.color = Color.white;
      GameTextStyle.ApplyWithoutOutline(backTmp);
    }

    // SHOP title (left of center)
    {
      TextMeshProUGUI titleTmp = new GameObject("Title", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
      titleTmp.transform.SetParent(topBar.transform, false);
      RectTransform titleR = titleTmp.GetComponent<RectTransform>();
      titleR.anchorMin = new Vector2(0.15f, 0f);
      titleR.anchorMax = new Vector2(0.5f, 1f);
      titleR.offsetMin = Vector2.zero; titleR.offsetMax = Vector2.zero;
      titleTmp.text = "SHOP";
      titleTmp.fontSize = 36;
      titleTmp.fontStyle = FontStyles.Bold;
      titleTmp.alignment = TextAlignmentOptions.MidlineLeft;
      titleTmp.color = Color.white;
    }

    // Balance pill (right side)
    {
      GameObject pillGo = new GameObject("BalancePill", typeof(RectTransform));      pillGo.transform.SetParent(topBar.transform, false);
      RectTransform pillR = pillGo.GetComponent<RectTransform>();
      pillR.anchorMin = new Vector2(0.52f, 0.15f);
      pillR.anchorMax = new Vector2(0.97f, 0.85f);
      pillR.offsetMin = Vector2.zero;
      pillR.offsetMax = Vector2.zero;
      // No background — just text

      TextMeshProUGUI balTmp = new GameObject("BalText", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
      balTmp.transform.SetParent(pillGo.transform, false);
      RectTransform balR = balTmp.GetComponent<RectTransform>();
      balR.anchorMin = Vector2.zero; balR.anchorMax = Vector2.one;
      balR.offsetMin = new Vector2(8f, 0f); balR.offsetMax = new Vector2(-8f, 0f);
      balTmp.text = $"\u2666 {WearableManager.Balance:N0}";
      balTmp.fontSize = 28;
      balTmp.fontStyle = FontStyles.Bold;
      balTmp.alignment = TextAlignmentOptions.MidlineRight;
      balTmp.color = new Color(1f, 0.85f, 0.35f);
      shopBalanceText = balTmp;
    }

    // ════════════════════════════════════════════════════════════════════
    //  CHARACTER PREVIEW — large RenderTexture of spinning Catchy
    // ════════════════════════════════════════════════════════════════════
    GameObject previewGo = new GameObject("Preview", typeof(RectTransform));
    previewGo.transform.SetParent(content, false);
    RectTransform previewR = previewGo.GetComponent<RectTransform>();
    previewR.anchorMin = new Vector2(0.08f, 0.55f);
    previewR.anchorMax = new Vector2(0.92f, 0.92f);
    previewR.offsetMin = Vector2.zero;
    previewR.offsetMax = Vector2.zero;

    // Subtle background behind preview
    // No background — catchy floats over the panel

    // RawImage for the render texture
    GameObject rawGo = new GameObject("RawPreview", typeof(RectTransform));
    rawGo.transform.SetParent(previewGo.transform, false);
    RectTransform rawR = rawGo.GetComponent<RectTransform>();
    rawR.anchorMin = new Vector2(0.05f, 0.03f);
    rawR.anchorMax = new Vector2(0.95f, 0.97f);
    rawR.offsetMin = Vector2.zero;
    rawR.offsetMax = Vector2.zero;
    UnityEngine.UI.RawImage rawImg = rawGo.AddComponent<UnityEngine.UI.RawImage>();
    rawImg.raycastTarget = false;
    if (shopPreviewRT != null)
      rawImg.texture = shopPreviewRT;

    // ════════════════════════════════════════════════════════════════════
    //  CATEGORY TABS — Wearables | Skins
    // ════════════════════════════════════════════════════════════════════
    GameObject tabRow = new GameObject("TabRow", typeof(RectTransform));
    tabRow.transform.SetParent(content, false);
    RectTransform tabRowR = tabRow.GetComponent<RectTransform>();
    tabRowR.anchorMin = new Vector2(0.08f, 0.485f);
    tabRowR.anchorMax = new Vector2(0.92f, 0.545f);
    tabRowR.offsetMin = Vector2.zero;
    tabRowR.offsetMax = Vector2.zero;

    HorizontalLayoutGroup tabHlg = tabRow.AddComponent<HorizontalLayoutGroup>();
    tabHlg.childAlignment = TextAnchor.MiddleCenter;
    tabHlg.spacing = 14f;
    tabHlg.childControlWidth = true;
    tabHlg.childControlHeight = true;
    tabHlg.childForceExpandWidth = true;
    tabHlg.childForceExpandHeight = true;
    tabHlg.padding = new RectOffset(8, 8, 0, 0);
    shopTabContainer = tabRow.transform;

    BuildShopTab(tabRow.transform, "Wearables", "wearables");
    BuildShopTab(tabRow.transform, "Skins", "skins");
    BuildUpgradeTab(tabRow.transform);

    // ════════════════════════════════════════════════════════════════════
    //  ITEM GRID — 2-column grid in a ScrollRect
    // ════════════════════════════════════════════════════════════════════
    // ScrollRect viewport
    GameObject scrollGo = new GameObject("ItemScroll", typeof(RectTransform));
    scrollGo.transform.SetParent(content, false);
    RectTransform scrollR = scrollGo.GetComponent<RectTransform>();
    scrollR.anchorMin = new Vector2(0.05f, 0.14f);
    scrollR.anchorMax = new Vector2(0.95f, 0.47f);
    scrollR.offsetMin = Vector2.zero;
    scrollR.offsetMax = Vector2.zero;

    // Viewport (masks overflow)
    GameObject viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer),
        typeof(Image), typeof(UnityEngine.UI.Mask));
    viewportGo.transform.SetParent(scrollGo.transform, false);
    RectTransform viewportR = viewportGo.GetComponent<RectTransform>();
    viewportR.anchorMin = Vector2.zero; viewportR.anchorMax = Vector2.one;
    viewportR.offsetMin = Vector2.zero; viewportR.offsetMax = Vector2.zero;
    Image viewportImg = viewportGo.GetComponent<Image>();
    viewportImg.color = new Color(1, 1, 1, 0.005f); // nearly invisible but needed for Mask
    var mask = viewportGo.GetComponent<UnityEngine.UI.Mask>();
    mask.showMaskGraphic = false;

    // Grid content
    GameObject gridGo = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup),
        typeof(ContentSizeFitter));
    gridGo.transform.SetParent(viewportGo.transform, false);
    RectTransform gridR = gridGo.GetComponent<RectTransform>();
    gridR.anchorMin = new Vector2(0f, 1f);
    gridR.anchorMax = new Vector2(1f, 1f);
    gridR.pivot = new Vector2(0.5f, 1f);
    gridR.anchoredPosition = Vector2.zero;
    gridR.sizeDelta = new Vector2(0f, 0f);

    GridLayoutGroup glg = gridGo.GetComponent<GridLayoutGroup>();
    glg.cellSize = new Vector2(258f, 176f);
    glg.spacing = new Vector2(18f, 18f);
    glg.startCorner = GridLayoutGroup.Corner.UpperLeft;
    glg.startAxis = GridLayoutGroup.Axis.Horizontal;
    glg.childAlignment = TextAnchor.UpperCenter;
    glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
    glg.constraintCount = 2;
    glg.padding = new RectOffset(12, 12, 12, 12);

    ContentSizeFitter csf = gridGo.GetComponent<ContentSizeFitter>();
    csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

    shopGridContainer = gridGo.transform;

    // ScrollRect component
    UnityEngine.UI.ScrollRect sr = scrollGo.AddComponent<UnityEngine.UI.ScrollRect>();
    sr.content = gridR;
    sr.viewport = viewportR;
    sr.horizontal = false;
    sr.vertical = true;
    sr.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
    sr.scrollSensitivity = 30f;

    // Populate grid based on active tab
    PopulateShopGrid(gridGo.transform);

    // ════════════════════════════════════════════════════════════════════
    //  ACTION BAR — centralized Buy/Equip button for selected item
    // ════════════════════════════════════════════════════════════════════
    shopActionArea = new GameObject("ActionBar", typeof(RectTransform));
    shopActionArea.transform.SetParent(content, false);
    RectTransform actionR = shopActionArea.GetComponent<RectTransform>();
    actionR.anchorMin = new Vector2(0.08f, 0.035f);
    actionR.anchorMax = new Vector2(0.92f, 0.115f);
    actionR.offsetMin = Vector2.zero;
    actionR.offsetMax = Vector2.zero;

    RefreshShopActionBar();

    shopPanel.SetActive(false);
  }

  // ─── Cosmetic Card ──────────────────────────────────────────────────

  void BuildCosmeticCard(Transform parent, WearableManager.WearableDef def)
  {
    bool owned = WearableManager.IsOwned(def.id);
    bool equipped = WearableManager.IsEquipped(def.id);
    bool selected = shopSelectedId == def.id;

    // Card container
    GameObject card = new GameObject(def.id + "_card",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
        typeof(Button), typeof(LayoutElement));
    card.transform.SetParent(parent, false);

    Image cardBg = card.GetComponent<Image>();
    Color baseColor;
    if (selected)         baseColor = new Color(0.16f, 0.20f, 0.35f);
    else if (equipped)    baseColor = new Color(0.10f, 0.22f, 0.15f);
    else if (owned)       baseColor = new Color(0.10f, 0.11f, 0.16f);
    else                  baseColor = new Color(0.07f, 0.07f, 0.10f);
    cardBg.color = baseColor;

    // Make the button invisible (no highlight/press color changes) — acts like a tappable image
    Button btn = card.GetComponent<Button>();
    btn.targetGraphic = cardBg;
    btn.transition = UnityEngine.UI.Selectable.Transition.None;
    var nav = btn.navigation;
    nav.mode = UnityEngine.UI.Navigation.Mode.None;
    btn.navigation = nav;

    // Selected glow border
    if (selected)
    {
      GameObject glow = new GameObject("SelectGlow", typeof(RectTransform));
      glow.transform.SetParent(card.transform, false);
      RectTransform glowR = glow.GetComponent<RectTransform>();
      glowR.anchorMin = Vector2.zero; glowR.anchorMax = Vector2.one;
      glowR.offsetMin = new Vector2(-3f, -3f); glowR.offsetMax = new Vector2(3f, 3f);
      Image glowImg = glow.AddComponent<Image>();
      glowImg.color = new Color(0.4f, 0.55f, 1f, 0.35f);
      glowImg.raycastTarget = false;
      glow.transform.SetAsFirstSibling();
    }

    // Item name (centered, no icon)
    TextMeshProUGUI nameTmp = new GameObject("Name", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
    nameTmp.transform.SetParent(card.transform, false);
    RectTransform nameR = nameTmp.GetComponent<RectTransform>();
    nameR.anchorMin = new Vector2(0.05f, 0.25f);
    nameR.anchorMax = new Vector2(0.95f, 0.65f);
    nameR.offsetMin = Vector2.zero; nameR.offsetMax = Vector2.zero;
    nameTmp.text = def.displayName.ToUpperInvariant();
    nameTmp.fontSize = 24;
    nameTmp.fontStyle = FontStyles.Bold;
    nameTmp.alignment = TextAlignmentOptions.Center;
    nameTmp.color = Color.white;
    nameTmp.raycastTarget = false;

    // Price / status (bottom)
    TextMeshProUGUI priceTmp = new GameObject("Price", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
    priceTmp.transform.SetParent(card.transform, false);
    RectTransform priceR = priceTmp.GetComponent<RectTransform>();
    priceR.anchorMin = new Vector2(0.05f, 0.02f);
    priceR.anchorMax = new Vector2(0.95f, 0.20f);
    priceR.offsetMin = Vector2.zero; priceR.offsetMax = Vector2.zero;
    priceTmp.fontSize = 18;
    priceTmp.alignment = TextAlignmentOptions.Center;
    priceTmp.raycastTarget = false;

    if (equipped)
    {
      priceTmp.text = "(EQUIPPED)";
      priceTmp.color = new Color(0.5f, 1f, 0.7f);
    }
    else if (owned)
    {
      priceTmp.text = "(OWNED)";
      priceTmp.color = new Color(0.6f, 0.7f, 0.85f);
    }
    else
    {
      bool canAfford = WearableManager.Balance >= def.price;
      priceTmp.text = $"\u2666 {def.price:N0}";
      priceTmp.color = canAfford ? new Color(1f, 0.85f, 0.35f) : new Color(0.5f, 0.35f, 0.25f);
    }

    // Tap to select → preview on catchy
    var itemId = def.id;
    btn.onClick.AddListener(() => OnShopItemSelected(itemId));
  }

  // ─── Item Selection ─────────────────────────────────────────────────

  void OnShopItemSelected(string itemId)
  {
    shopSelectedId = itemId;
    if (shopActiveTab == "wearables")
      ApplyShopPreviewWearables(itemId);
    else
      ApplyShopPreviewSkin(itemId);
    RefreshShopGrid();
    RefreshShopActionBar();
  }

  void RefreshShopGrid()
  {
    if (shopGridContainer == null) return;
    for (int i = shopGridContainer.childCount - 1; i >= 0; i--)
      Destroy(shopGridContainer.GetChild(i).gameObject);
    PopulateShopGrid(shopGridContainer);
  }

  void PopulateShopGrid(Transform parent)
  {
    if (shopActiveTab == "wearables")
    {
      foreach (var def in WearableManager.Catalog)
        BuildCosmeticCard(parent, def);
    }
    else
    {
      foreach (var skin in SkinManager.Catalog)
        BuildSkinCard(parent, skin);
    }
  }

  // ─── Action Bar ─────────────────────────────────────────────────────

  void RefreshShopActionBar()
  {
    if (shopActionArea == null) return;

    for (int i = shopActionArea.transform.childCount - 1; i >= 0; i--)
      Destroy(shopActionArea.transform.GetChild(i).gameObject);

    if (shopSelectedId == null)
    {
      TextMeshProUGUI hintTmp = new GameObject("Hint", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
      hintTmp.transform.SetParent(shopActionArea.transform, false);
      RectTransform hintR = hintTmp.GetComponent<RectTransform>();
      hintR.anchorMin = Vector2.zero; hintR.anchorMax = Vector2.one;
      hintR.offsetMin = Vector2.zero; hintR.offsetMax = Vector2.zero;
      hintTmp.text = "TAP AN ITEM TO PREVIEW";
      hintTmp.fontSize = 26;
      hintTmp.fontStyle = FontStyles.Italic;
      hintTmp.alignment = TextAlignmentOptions.Center;
      hintTmp.color = new Color(0.45f, 0.45f, 0.55f);
      return;
    }

    long itemPrice;
    bool owned, equipped, canAfford;

    if (shopActiveTab == "wearables")
    {
      var defN = WearableManager.GetDef(shopSelectedId);
      if (defN == null) return;
      var def = defN.Value;
      itemPrice = def.price;
      owned = WearableManager.IsOwned(def.id);
      equipped = WearableManager.IsEquipped(def.id);
      canAfford = WearableManager.Balance >= def.price;
    }
    else
    {
      var skinN = SkinManager.GetDef(shopSelectedId);
      if (skinN == null) return;
      var skin = skinN.Value;
      itemPrice = skin.price;
      owned = SkinManager.IsOwned(skin.id);
      equipped = SkinManager.IsEquipped(skin.id);
      canAfford = WearableManager.Balance >= skin.price;
    }

    GameObject btnGo = new GameObject("ActionBtn",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
    btnGo.transform.SetParent(shopActionArea.transform, false);
    RectTransform btnR = btnGo.GetComponent<RectTransform>();
    btnR.anchorMin = new Vector2(0.05f, 0.1f);
    btnR.anchorMax = new Vector2(0.95f, 0.9f);
    btnR.offsetMin = Vector2.zero;
    btnR.offsetMax = Vector2.zero;

    Image btnBg = btnGo.GetComponent<Image>();
    Button btn = btnGo.GetComponent<Button>();
    btn.targetGraphic = btnBg;

    TextMeshProUGUI btnTmp = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
    btnTmp.transform.SetParent(btnGo.transform, false);
    RectTransform lblR = btnTmp.GetComponent<RectTransform>();
    lblR.anchorMin = Vector2.zero; lblR.anchorMax = Vector2.one;
    lblR.offsetMin = Vector2.zero; lblR.offsetMax = Vector2.zero;
    btnTmp.fontSize = 30;
    btnTmp.fontStyle = FontStyles.Bold;
    btnTmp.alignment = TextAlignmentOptions.Center;

    Color actionColor;
    if (equipped)
    {
      if (shopActiveTab == "wearables")
      {
        actionColor = new Color(0.55f, 0.28f, 0.15f);
        btnTmp.text = "UNEQUIP";
        btnTmp.color = Color.white;
        var selId = shopSelectedId;
        btn.onClick.AddListener(() =>
        {
          WearableManager.Unequip(selId);
          RefreshShopAfterAction(selId);
        });
      }
      else
      {
        actionColor = new Color(0.18f, 0.22f, 0.30f);
        btnTmp.text = "EQUIPPED";
        btnTmp.color = new Color(0.55f, 0.65f, 0.75f);
        btn.interactable = false;
      }
    }
    else if (owned)
    {
      actionColor = new Color(0.15f, 0.45f, 0.65f);
      btnTmp.text = "EQUIP";
      btnTmp.color = Color.white;
      var selId = shopSelectedId;
      var tab = shopActiveTab;
      btn.onClick.AddListener(() =>
      {
        if (tab == "wearables") WearableManager.Equip(selId);
        else SkinManager.Equip(selId);
        RefreshShopAfterAction(selId);
      });
    }
    else if (canAfford)
    {
      actionColor = new Color(0.18f, 0.55f, 0.28f);
      btnTmp.text = $"BUY \u2014 {itemPrice:N0} PTS";
      btnTmp.color = Color.white;
      var selId = shopSelectedId;
      var tab = shopActiveTab;
      btn.onClick.AddListener(() =>
      {
        if (tab == "wearables") WearableManager.Purchase(selId);
        else SkinManager.Purchase(selId);
        RefreshShopAfterAction(selId);
      });
    }
    else
    {
      actionColor = new Color(0.10f, 0.10f, 0.13f);
      btnTmp.text = $"BUY \u2014 {itemPrice:N0} PTS";
      btnTmp.color = new Color(0.4f, 0.35f, 0.3f);
      btn.interactable = false;
    }

    btnBg.color = actionColor;
    CrystalButtonStyle.Apply(btnGo, actionColor);
  }

  void RefreshShopAfterAction(string keepSelectedId)
  {
    shopSelectedId = keepSelectedId;
    if (shopBalanceText != null)
      shopBalanceText.text = $"\u2666 {WearableManager.Balance:N0}";
    if (shopActiveTab == "wearables")
      ApplyShopPreviewWearables(null);
    else
      ApplyShopPreviewSkin(shopSelectedId);
    RefreshShopGrid();
    RefreshShopActionBar();
  }

  // ─── Shop Tab Button ──────────────────────────────────────────────
  void BuildShopTab(Transform parent, string label, string tabId)
  {
    GameObject go = new GameObject($"Tab_{tabId}",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
    go.transform.SetParent(parent, false);

    Image bg = go.GetComponent<Image>();
    Button btn = go.GetComponent<Button>();
    btn.targetGraphic = bg;
    btn.transition = Selectable.Transition.None;

    bool active = string.Equals(shopActiveTab, tabId, System.StringComparison.OrdinalIgnoreCase);
    bg.color = active
        ? new Color(0.20f, 0.42f, 0.80f, 0.95f)
        : new Color(0.14f, 0.15f, 0.22f, 0.75f);

    TextMeshProUGUI tmp = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
    tmp.transform.SetParent(go.transform, false);
    RectTransform lblR = tmp.GetComponent<RectTransform>();
    lblR.anchorMin = Vector2.zero; lblR.anchorMax = Vector2.one;
    lblR.offsetMin = Vector2.zero; lblR.offsetMax = Vector2.zero;
    tmp.text = label.ToUpperInvariant();
    tmp.fontSize = 36;
    tmp.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
    tmp.alignment = TextAlignmentOptions.Center;
    tmp.color = active ? Color.white : new Color(0.64f, 0.68f, 0.78f);

    var capturedTab = tabId;
    btn.onClick.AddListener(() => OnShopTabSelected(capturedTab));
  }

  void OnShopTabSelected(string tabId)
  {
    if (string.Equals(shopActiveTab, tabId, System.StringComparison.OrdinalIgnoreCase)) return;
    shopActiveTab = tabId;
    shopSelectedId = null;

    // Reset preview to default appearance
    if (shopActiveTab == "wearables")
      ApplyShopPreviewWearables(null);
    else
      ApplyShopPreviewSkin(null);

    // Rebuild tabs, grid, and action bar
    if (shopTabContainer != null)
    {
      for (int i = shopTabContainer.childCount - 1; i >= 0; i--)
        Destroy(shopTabContainer.GetChild(i).gameObject);
      BuildShopTab(shopTabContainer, "Wearables", "wearables");
      BuildShopTab(shopTabContainer, "Skins", "skins");
      BuildUpgradeTab(shopTabContainer);
    }

    RefreshShopGrid();
    RefreshShopActionBar();
  }

  // ─── Skin Card ──────────────────────────────────────────────────────
  void BuildSkinCard(Transform parent, SkinManager.SkinDef skin)
  {
    bool owned = SkinManager.IsOwned(skin.id);
    bool equipped = SkinManager.IsEquipped(skin.id);
    bool selected = shopSelectedId == skin.id;

    GameObject card = new GameObject($"Skin_{skin.id}",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
    card.transform.SetParent(parent, false);

    Image cardBg = card.GetComponent<Image>();

    // Set the entire tile to the skin color
    if (skin.type == SkinManager.SkinType.PrefabMaterial)
    {
      cardBg.color = skin.primaryColor;
      if (shopSkinTileRenderTextures.TryGetValue(skin.id, out RenderTexture texture))
      {
        GameObject rawGo = new GameObject(
            "MaterialPreview", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        rawGo.transform.SetParent(card.transform, false);
        RectTransform rawR = rawGo.GetComponent<RectTransform>();
        rawR.anchorMin = Vector2.zero;
        rawR.anchorMax = Vector2.one;
        rawR.offsetMin = Vector2.zero;
        rawR.offsetMax = Vector2.zero;
        rawGo.GetComponent<RawImage>().texture = texture;
        rawGo.GetComponent<RawImage>().raycastTarget = false;
      }
    }
    else if (skin.type == SkinManager.SkinType.MaterialResource)
    {
      cardBg.color = skin.primaryColor;
    }
    else if (skin.type == SkinManager.SkinType.Camo)
    {
      // Solid green for camo
      cardBg.color = skin.primaryColor;
    }
    else if (skin.id == "default")
    {
      cardBg.color = Color.white;
    }
    else
    {
      // Solid color skin — fill the whole tile
      cardBg.color = skin.primaryColor;
    }

    // Selected border glow
    if (selected)
    {
      GameObject glow = new GameObject("SelectGlow", typeof(RectTransform));
      glow.transform.SetParent(card.transform, false);
      RectTransform glowR = glow.GetComponent<RectTransform>();
      glowR.anchorMin = Vector2.zero; glowR.anchorMax = Vector2.one;
      glowR.offsetMin = new Vector2(-4f, -4f); glowR.offsetMax = new Vector2(4f, 4f);
      Image glowImg = glow.AddComponent<Image>();
      glowImg.color = new Color(1f, 1f, 1f, 0.5f);
      glowImg.raycastTarget = false;
      glow.transform.SetAsFirstSibling();
    }

    Button cardBtn = card.GetComponent<Button>();
    cardBtn.targetGraphic = cardBg;
    cardBtn.transition = Selectable.Transition.None;
    var skinId = skin.id;
    cardBtn.onClick.AddListener(() => OnShopItemSelected(skinId));

    // Name + price label overlaid at the bottom
    TextMeshProUGUI nameTmp = new GameObject("Name", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
    nameTmp.transform.SetParent(card.transform, false);
    RectTransform nameR = nameTmp.GetComponent<RectTransform>();
    nameR.anchorMin = new Vector2(0.05f, 0.02f);
    nameR.anchorMax = new Vector2(0.95f, 0.40f);
    nameR.offsetMin = Vector2.zero;
    nameR.offsetMax = Vector2.zero;
    nameTmp.raycastTarget = false;
    nameTmp.alignment = TextAlignmentOptions.Center;
    nameTmp.fontSize = 20;
    nameTmp.fontStyle = FontStyles.Bold;
    // Use dark text on light backgrounds, light text on dark backgrounds
    bool isLightBg = (cardBg.color.r + cardBg.color.g + cardBg.color.b) / 3f > 0.5f;
    Color textColor = isLightBg ? new Color(0.1f, 0.1f, 0.15f) : Color.white;

    string displayName = skin.displayName.ToUpperInvariant();
    if (equipped)
    {
      nameTmp.text = $"{displayName}\n<size=16>(EQUIPPED)</size>";
      nameTmp.color = isLightBg ? new Color(0.05f, 0.3f, 0.05f) : new Color(0.5f, 1f, 0.7f);
    }
    else if (skin.price == 0)
    {
      nameTmp.text = displayName;
      nameTmp.color = textColor;
    }
    else if (owned)
    {
      nameTmp.text = $"{displayName}\n<size=16>(OWNED)</size>";
      nameTmp.color = isLightBg ? new Color(0.1f, 0.35f, 0.15f) : new Color(0.5f, 0.75f, 0.55f);
    }
    else
    {
      nameTmp.text = $"{displayName}\n<size=16>\u2666 {skin.price:N0}</size>";
      nameTmp.color = textColor;
    }
  }

  // ─── Skin Preview ───────────────────────────────────────────────────
  void ApplyShopPreviewSkin(string skinId)
  {
    if (shopPreviewCatchy == null) return;

    var attach = shopPreviewCatchy.GetComponent<WearableAttachment>();
    if (attach != null) attach.Rebuild();

    // Always reset to glass first so material-replacement skins (diamond)
    // don't stick when switching to a different skin.
    ResetPreviewSkinToDefault();

    if (skinId != null)
    {
      var skinN = SkinManager.GetDef(skinId);
      if (skinN != null && skinN.Value.id != "default")
        SkinManager.ApplySkin(shopPreviewCatchy, skinN.Value);
    }
    else
    {
      var equippedSkin = SkinManager.GetEquippedDef();
      if (equippedSkin != null && equippedSkin.Value.id != "default")
        SkinManager.ApplySkin(shopPreviewCatchy, equippedSkin.Value);
    }

    // Re-apply face wearable overlays (destroyed by ResetPreviewSkinToDefault)
    var face = shopPreviewCatchy.GetComponent<CatchyFace>();
    if (face != null)
    {
      string wId = shopPreviewWearableId;
      bool previewIsFace = wId == "sunglasses" || wId == "eyepatch";
      if (wId == "sunglasses" || (!previewIsFace && WearableManager.IsEquipped("sunglasses")))
        face.ApplySunglasses();
      if (wId == "eyepatch" || (!previewIsFace && WearableManager.IsEquipped("eyepatch")))
        face.ApplyEyepatch();
    }
  }

  void ResetPreviewSkinToDefault()
  {
    if (shopPreviewCatchy == null) return;
    // Re-create glass material and apply only to body renderers (not face parts)
    var cm = FindObjectOfType<CatcherManager>();
    if (cm == null) return;

    // Use reflection-free approach: create glass via ApplyGlassAppearance on a
    // temp clone, grab its material, then apply to body renderers only.
    // Simpler: just call ApplyGlassAppearance but protect face parts after.
    cm.ApplyGlassAppearance(shopPreviewCatchy);

    // Face quads now have glass material — destroy and re-create them
    DestroyPreviewFaceParts();
    shopPreviewCatchy.AddComponent<CatchyFace>();
  }

  /// <summary>
  /// Destroys all face-part child objects (eyes, smile, mouth, tears)
  /// so CatchyFace can recreate them with proper materials.
  /// </summary>
  void DestroyPreviewFaceParts()
  {
    if (shopPreviewCatchy == null) return;
    var oldFace = shopPreviewCatchy.GetComponent<CatchyFace>();
    if (oldFace != null) DestroyImmediate(oldFace);

    var toDestroy = new System.Collections.Generic.List<GameObject>();
    foreach (Transform child in shopPreviewCatchy.transform)
    {
      string n = child.gameObject.name;
      if (n.Contains("Eye") || n.Contains("Smile") || n.Contains("Mouth")
          || n.Contains("Happy") || n.Contains("Tear") || n.Contains("Sad")
          || n.Contains("Sunglass") || n.Contains("Strap") || n.Contains("Eyepatch")
          || n.StartsWith("Wearable_"))
        toDestroy.Add(child.gameObject);
    }
    foreach (var go in toDestroy)
      Destroy(go);
  }

  /// <summary>
  /// Forces all CatchyFace parts (eyes, smile, mouth, tears) back to their
  /// correct colors after ApplyGlassAppearance or ApplySkin overwrites them.
  /// </summary>
  void RestorePreviewFaceColors()
  {
    if (shopPreviewCatchy == null) return;

    Color dark = new Color(0.1f, 0.1f, 0.15f, 1f);
    Color tear = new Color(0.3f, 0.6f, 1f, 1f);

    foreach (Transform child in shopPreviewCatchy.transform)
    {
      string n = child.gameObject.name;
      Renderer rend = child.GetComponent<Renderer>();
      if (rend == null) continue;

      Color? targetColor = null;
      if (n.Contains("Sunglass") || n.Contains("Strap") || n.Contains("Eyepatch")
          || n.StartsWith("Wearable_"))
        continue; // skip wearable overlays
      if (n.Contains("Eye") || n.Contains("Smile") || n.Contains("Mouth") || n.Contains("Happy") || n.Contains("Sad"))
        targetColor = dark;
      else if (n.Contains("Tear"))
        targetColor = tear;

      if (targetColor.HasValue)
      {
        // Replace with Unlit material so face parts render as solid, not glass
        Material mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor", targetColor.Value);
        rend.material = mat;
      }
    }
  }

  System.Collections.IEnumerator FadeAndLoadScene(string sceneName)
  {
    Time.timeScale = 1f;
    SceneTransitionCurtain.LoadScene(sceneName);
    yield break;
  }

  // ---------------------------------------------------------------------------
  // Daily Challenge
  // ---------------------------------------------------------------------------

  // Updates the menu button label/color based on whether the player has
  // already played today. Called every time the main menu is shown so the
  // badge always reflects the current streak / status.
  void RefreshDailyChallengeButton()
  {
    if (dailyChallengeButtonLabel == null) return;

    if (DailyChallenge.HasPlayedToday)
    {
      // Already played — neutral green color, label shows the streak.
      int streak = DailyChallenge.CurrentStreak;
      dailyChallengeButtonLabel.text = streak > 0
          ? "Daily \u2022 Streak " + streak
          : "Daily \u2022 Done";
      if (dailyChallengeButtonBg != null)
      {
        dailyChallengeButtonBg.color = new Color(0.25f, 0.55f, 0.30f);
      }
    }
    else
    {
      // Available — bright orange "play me" call-to-action.
      dailyChallengeButtonLabel.text = "Daily \u2022 Day " + DailyChallenge.DayNumber;
      if (dailyChallengeButtonBg != null)
      {
        dailyChallengeButtonBg.color = new Color(0.85f, 0.55f, 0.15f);
      }
    }
  }

  // Click handler for the Daily Challenge menu button.
  // Already played today → cooldown panel.
  // First play of the day → commit the attempt and reload into Daily mode.
  void OnDailyChallengeClicked()
  {
    if (DailyChallenge.HasPlayedToday)
    {
      ShowDailyCooldownPanel();
      return;
    }

    // Commit the daily attempt up front. From this moment on the player can't
    // retry today even if they force-quit mid-round (the strict-Wordle rule).
    DailyChallenge.MarkStarted();

    // Reset score & lives, set Daily mode, and reload the scene. ObjectPooler.Start
    // reads GameState.Mode to seed its RNG deterministically, so we MUST reload
    // (we can't just flip the flag mid-session — the pooler already initialized).
    GemCatcher.ResetScore();
    GemCatcher.ResetLives();
    GameState.Mode = GameState.GameMode.Daily;
    GameState.SkipMainMenuOnLoad = true;
    SceneManager.LoadScene(LevelManager.GameplaySceneName);
  }

  // Show the "come back tomorrow" panel (built lazily on first show).
  void ShowDailyCooldownPanel()
  {
    EnsureDailyCooldownPanel();
    if (dailyCooldownPanel == null) return;
    RefreshDailyCooldownPanel();
    FadePanel(mainMenuPanel, false);
    FadePanel(dailyCooldownPanel, true);
  }

  void OnDailyCooldownBackClicked()
  {
    FadePanel(dailyCooldownPanel, false);
    ShowMainMenu();
  }

  // Builds the cooldown panel: streak / day / today's score / countdown.
  // Layout mirrors the help panel so the visual feel is consistent.
  void EnsureDailyCooldownPanel()
  {
    if (dailyCooldownPanel != null) return;
    EnsureHudCanvas();
    if (hudCanvas == null) return;

    GameObject panel = BuildFullScreenPanel("DailyCooldownPanel (auto)", new Color(0.05f, 0.07f, 0.10f, 0.97f), out Transform contentParent);
    AddPanelTitle(contentParent, "DAILY DONE", new Color(0.55f, 0.85f, 0.55f), 100f);

    // "Day 217" subtitle.
    dailyCooldownDayTmp = AddCooldownLine(contentParent, "DayTmp",
        anchoredY: -260f, fontSizeMin: 28f, fontSizeMax: 44f,
        color: new Color(0.85f, 0.85f, 0.9f), bold: false);

    // Big streak number — the hero element of this screen.
    dailyCooldownStreakTmp = AddCooldownLine(contentParent, "StreakTmp",
        anchoredY: -360f, fontSizeMin: 48f, fontSizeMax: 96f,
        color: new Color(1f, 0.85f, 0.35f), bold: true);

    // Today's score and best streak — two smaller secondary lines.
    dailyCooldownScoreTmp = AddCooldownLine(contentParent, "ScoreTmp",
        anchoredY: -490f, fontSizeMin: 24f, fontSizeMax: 40f,
        color: Color.white, bold: false);
    dailyCooldownBestTmp = AddCooldownLine(contentParent, "BestTmp",
        anchoredY: -550f, fontSizeMin: 22f, fontSizeMax: 36f,
        color: new Color(0.7f, 0.7f, 0.75f), bold: false);

    // Live countdown to next reset — UPDATED EVERY FRAME by TickDailyCooldown.
    dailyCooldownTimerTmp = AddCooldownLine(contentParent, "TimerTmp",
        anchoredY: -680f, fontSizeMin: 24f, fontSizeMax: 40f,
        color: new Color(0.6f, 0.85f, 1f), bold: true);

    BuildPanelButton(contentParent, "BackButton", "Back",
        new Color(0.35f, 0.35f, 0.40f), new Vector2(0f, 80f), new Vector2(280f, 90f),
        OnDailyCooldownBackClicked);

    dailyCooldownPanel = panel;
    dailyCooldownPanel.SetActive(false);
  }

  // Helper for the cooldown panel: stretches a TMP line full-width with side
  // margins, anchored from the top edge of the panel.
  TextMeshProUGUI AddCooldownLine(Transform parent, string name, float anchoredY,
      float fontSizeMin, float fontSizeMax, Color color, bool bold)
  {
    GameObject go = new GameObject(name, typeof(RectTransform));
    go.transform.SetParent(parent, false);
    RectTransform rt = go.GetComponent<RectTransform>();
    rt.anchorMin = new Vector2(0f, 1f);
    rt.anchorMax = new Vector2(1f, 1f);
    rt.pivot = new Vector2(0.5f, 1f);
    rt.sizeDelta = new Vector2(-120f, fontSizeMax * 1.4f);
    rt.anchoredPosition = new Vector2(0f, anchoredY);
    TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
    tmp.alignment = TextAlignmentOptions.Center;
    tmp.color = color;
    if (bold) tmp.fontStyle = FontStyles.Bold;
    tmp.enableAutoSizing = true;
    tmp.fontSizeMin = fontSizeMin;
    tmp.fontSizeMax = fontSizeMax;
    tmp.enableWordWrapping = false;
    return tmp;
  }

  // Pulls the latest values from DailyChallenge into the cooldown panel TMPs.
  // Called once when the panel opens; the live timer is then updated each frame
  // by TickDailyCooldown.
  void RefreshDailyCooldownPanel()
  {
    if (dailyCooldownPanel == null) return;

    if (dailyCooldownDayTmp != null)
    {
      dailyCooldownDayTmp.text = "Day " + DailyChallenge.DayNumber;
    }
    if (dailyCooldownStreakTmp != null)
    {
      int streak = DailyChallenge.CurrentStreak;
      dailyCooldownStreakTmp.text = streak > 0
          ? "STREAK  " + streak
          : "STREAK  --";
    }
    if (dailyCooldownScoreTmp != null)
    {
      int last = DailyChallenge.LastScore;
      dailyCooldownScoreTmp.text = last > 0
          ? "Today's Score: " + last
          : "Today: not finished";
    }
    if (dailyCooldownBestTmp != null)
    {
      int best = DailyChallenge.BestStreak;
      dailyCooldownBestTmp.text = best > 0 ? "Best Streak: " + best : "";
    }
    UpdateDailyCooldownTimer();
  }

  // Throttle the cooldown timer to one repaint per second — the format is
  // whole-second granularity so per-frame updates would just thrash TMP.
  private float dailyCooldownTickAccumulator;
  void TickDailyCooldown()
  {
    if (dailyCooldownPanel == null || !dailyCooldownPanel.activeInHierarchy) return;
    dailyCooldownTickAccumulator += Time.unscaledDeltaTime;
    if (dailyCooldownTickAccumulator < 1f) return;
    dailyCooldownTickAccumulator = 0f;
    UpdateDailyCooldownTimer();
  }

  // Repaints just the live countdown — cheap, runs every frame while the
  // cooldown panel is visible. Falls back to "Resets soon" once the timer
  // is below a second to keep the format short.
  void UpdateDailyCooldownTimer()
  {
    if (dailyCooldownTimerTmp == null) return;
    TimeSpan ts = DailyChallenge.TimeUntilNextChallenge;
    string text;
    if (ts.TotalSeconds < 1)
    {
      text = "New challenge available now!";
    }
    else if (ts.TotalHours >= 1)
    {
      text = string.Format("Next challenge in {0}h {1:00}m {2:00}s",
          (int)ts.TotalHours, ts.Minutes, ts.Seconds);
    }
    else
    {
      text = string.Format("Next challenge in {0:00}m {1:00}s",
          ts.Minutes, ts.Seconds);
    }
    dailyCooldownTimerTmp.text = text;
  }

  // Game over → "Main Menu". Reload the scene without setting SkipMainMenuOnLoad so we
  // land on the main menu on the next scene start. Always reset Mode to Normal —
  // a daily run is one-and-done, and a normal run obviously stays normal.
  void ReturnToMainMenu()
  {
    // Stop all audio BEFORE resetting state — ResetLives clears IsGameOver
    // which would cause SyncGameplayMusic to briefly restart the BGM.
    GameState.IsPlaying = false;
    SoundManager.StopAll();
    GemCatcher.ResetScore();
    GemCatcher.ResetLives();
    GameState.SkipMainMenuOnLoad = false;
    GameState.Mode = GameState.GameMode.Normal;
    ShowInterstitialThenLoadScene(LevelManager.GameplaySceneName);
  }

  // Requests a cadence-eligible interstitial before loading the scene. The ad
  // manager skips immediately when the player is protected by the first-run,
  // run-count, rewarded-ad, cooldown, availability, or Remove Ads rules.
  void ShowInterstitialThenLoadScene(string sceneName)
  {
    if (sceneTransitionPending) return;
    sceneTransitionPending = true;

    if (AdsManager.Instance != null)
    {
      AdsManager.Instance.ShowInterstitial(() => SceneTransitionCurtain.LoadScene(sceneName));
    }
    else
    {
      SceneTransitionCurtain.LoadScene(sceneName);
    }
  }

  // Spawn a "+20" / "-N" numeric pop-up at the given world position, on the HUD canvas.
  public void SpawnFloatingScore(int amount, Vector3 worldPosition)
  {
    GameObject go = CreateFloatingTextHost(worldPosition);
    if (go == null) return;
    FloatingScoreText popup = go.AddComponent<FloatingScoreText>();
    if (amount > 0 && GameState.UsesRushGameplay)
      popup.Initialize("+" + amount, ComboManager.CatchColor);
    else
      popup.Initialize(amount);
  }

  // -------------------------------------------------------------------------
  // Bonus-life notification — fired by GemCatcher when AddLives runs (the
  // every-third-catch combo award and the ExtraLife power-up are the two
  // sources). Banner text adapts to the count actually granted, so a player
  // near the MAX_LIVES cap doesn't see "EXTRA LIVES +3" when only +1 fit.
  // -------------------------------------------------------------------------

  void HandleBonusLifeAwarded(int count)
  {
    string text = count == 1
        ? "EXTRA LIFE  +1 \u2665"
        : "EXTRA LIVES  +" + count + " \u2665";
    SpawnBannerNotification(text, new Color(1f, 0.85f, 0.35f));

    // Quick scale pop on the lives counter so the heart count visibly reacts.
    if (livesDisplay != null)
    {
      livesDisplay.transform.localScale = Vector3.one * 1.4f;
    }
  }

  // Spawns a top-of-screen, auto-sizing banner with the given text/color. Self-
  // destructs after the BannerNotification component finishes its in/hold/out
  // animation. Positioned below the placement countdown area so the two don't
  // collide.
  public void SpawnBannerNotification(string text, Color color)
  {
    EnsureHudCanvas();
    if (UiRoot == null) return;

    GameObject go = new GameObject("BannerNotification (auto)", typeof(RectTransform));
    go.transform.SetParent(UiRoot, false);
    RectTransform rt = go.GetComponent<RectTransform>();
    rt.anchorMin = new Vector2(0f, 1f);
    rt.anchorMax = new Vector2(1f, 1f);
    rt.pivot = new Vector2(0.5f, 1f);
    // sizeDelta.x = -120 with stretched anchors leaves a 60px margin on each side, so
    // long messages auto-fit any portrait/landscape phone via TMP auto-sizing.
    rt.sizeDelta = new Vector2(-120f, 110f);
    // Below the placement countdown number (which lives at -180 to -400) so a banner
    // shown during a placement phase doesn't sit directly on top of the countdown.
    rt.anchoredPosition = new Vector2(0f, -460f);

    TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
    tmp.text = text;
    tmp.color = color;
    tmp.fontStyle = FontStyles.Bold;
    tmp.alignment = TextAlignmentOptions.Center;
    tmp.enableAutoSizing = true;
    tmp.fontSizeMin = 40f;
    tmp.fontSizeMax = 90f;
    tmp.enableWordWrapping = false;
    // Render above the placement countdown if both ever overlap.
    rt.SetAsLastSibling();

    go.AddComponent<BannerNotification>().Initialize(text, color);
  }

  // Spawn an arbitrary-text pop-up with the given color (used for miss "-1 ♥" pop-ups).
  public void SpawnFloatingText(string text, Color color, Vector3 worldPosition)
  {
    GameObject go = CreateFloatingTextHost(worldPosition);
    if (go == null) return;
    go.AddComponent<FloatingScoreText>().Initialize(text, color);
  }

  // Builds the shared RectTransform / TextMeshProUGUI scaffold that every floating-text
  // pop-up uses. Returns null if the HUD canvas or main camera isn't available.
  GameObject CreateFloatingTextHost(Vector3 worldPosition)
  {
    EnsureHudCanvas();
    if (hudCanvas == null) return null;

    Camera cam = Camera.main;
    if (cam == null) return null;

    GameObject go = new GameObject("FloatingScore", typeof(RectTransform));
    Transform parent = UiRoot;
    if (parent == null) return null;
    go.transform.SetParent(parent, false);

    RectTransform rect = go.GetComponent<RectTransform>();
    // Center-anchor the text so its anchoredPosition is in parent-local coordinates
    // with origin at the parent rect centre — matches ScreenPointToLocalPointInRectangle's output.
    rect.anchorMin = new Vector2(0.5f, 0.5f);
    rect.anchorMax = new Vector2(0.5f, 0.5f);
    rect.pivot = new Vector2(0.5f, 0.5f);
    rect.sizeDelta = new Vector2(300f, 120f);

    Vector2 screenPos = cam.WorldToScreenPoint(worldPosition);
    RectTransform parentRect = parent as RectTransform;
    Vector2 localPoint;
    RectTransformUtility.ScreenPointToLocalPointInRectangle(
        parentRect, screenPos, null, out localPoint);
    rect.anchoredPosition = localPoint;

    TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
    tmp.alignment = TextAlignmentOptions.Center;
    tmp.fontSize = 72f;
    tmp.fontStyle = FontStyles.Bold;
    GameTextStyle.Apply(tmp);

    return go;
  }

  static string HighScoreKey()
  {
    return GameState.Mode == GameState.GameMode.Endless ? "HighScore_Endless_" + LevelManager.SelectedLevel : "HighScore_" + LevelManager.SelectedLevel.ToString();
  }

  void UpdateHighScoreText()
  {
    if (highScoreText != null)
    {
      highScoreText.text = "High Score: " + highScore;
    }
  }

  public void GameOver()
  {
    if (gameIsOver) return;
    gameIsOver = true;
    StartCoroutine(GameOverSequence());
  }

  // Hit-stop on the killing blow followed by the panel reveal. Uses unscaled time so
  // the timing is consistent regardless of the time-scale dip during the hit-stop.
  // CameraShake also runs on unscaled time, so its shake keeps playing through the dip.
  System.Collections.IEnumerator GameOverSequence()
  {
    const float hitStopScale = 0.12f;
    const float hitStopDuration = 0.42f;

    bool suspendForContinue =
        RoundManager.Instance != null
        && RoundManager.Instance.IsContinuePending;
    float prevScale = Time.timeScale;
    Time.timeScale = suspendForContinue ? 0f : hitStopScale;
    yield return new WaitForSecondsRealtime(hitStopDuration);

    if (suspendForContinue)
    {
      Time.timeScale = 0f;
    }
    // Recover from our own dip but don't stomp on a user-initiated pause that
    // may have happened in the meantime.
    else if (Mathf.Approximately(Time.timeScale, hitStopScale))
    {
      Time.timeScale = prevScale > 0f ? prevScale : 1f;
    }

    float remaining = Mathf.Max(0f, gameOverDelay - hitStopDuration);
    if (remaining > 0f) yield return new WaitForSecondsRealtime(remaining);

    ShowGameOverPanel();
  }

  void ShowGameOverPanel()
  {
    int finalScore = GemCatcher.Score;

    // Check for new high score on this level.
    bool isNewHighScore = finalScore > highScoreAtRoundStart && finalScore > 0;

    CreditGameOverProgress(finalScore);

    if (gameOverTitleTmp != null)
    {
      gameOverTitleTmp.text = GameState.Mode == GameState.GameMode.Endless ? "Endless Results" : "Game Over";
      gameOverTitleTmp.color = Color.white;
    }
    if (gameOverNewHighScoreGo != null)
    {
      gameOverNewHighScoreGo.SetActive(isNewHighScore);
    }
    if (gameOverDailySubtitleTmp != null)
    {
      gameOverDailySubtitleTmp.gameObject.SetActive(false);
    }

    if (restartButton != null)
    {
      restartButton.gameObject.SetActive(true);
    }

    // Populate the breakdown BEFORE fading in so layout is settled when the panel appears.
    if (finalScoreText != null) finalScoreText.text = BuildGameOverSummary();
    RebuildGemIcons();

    // Slow fade-in for the game-over panel — feels more like a curtain than a snap.
    FadePanel(gameOverPanel, true, 0.45f);

    // Count the final-score number up from 0 to its real value as the panel
    // fades in. Reads as more dramatic / earned than a static number snapping
    // into place at the same moment as the title.
    StartFinalScoreCountUp(finalScore, 1.1f);

    if (SoundManager.Instance != null)
    {
      SoundManager.Instance.PlayGameOverSound();
    }

    ShowRewardedContinueOffer();
  }

  // The first game-over can now be provisional. Credit only the score delta
  // not already banked for this run so a continued run is never counted twice.
  void CreditGameOverProgress(int finalScore)
  {
    int scoreDelta = Mathf.Max(0, finalScore - scoreCreditedThisRun);
    if (scoreDelta > 0)
    {
      totalPoints += scoreDelta;
      scoreCreditedThisRun = finalScore;
      PlayerPrefs.SetString("TotalPoints", totalPoints.ToString());
    }

    if (GameState.Mode != GameState.GameMode.Endless)
      LevelManager.RecordLevelScore(LevelManager.SelectedLevel, finalScore);
    PlayerPrefs.Save();
  }

  void ShowRewardedContinueOffer()
  {
    EnsureRewardedContinuePanel();
    if (rewardedContinuePanel == null
        || RoundManager.Instance == null
        || !RoundManager.Instance.TryMarkContinueOffered())
    {
      return;
    }

    rewardedContinueInProgress = false;
    rewardedContinuePanel.transform.SetAsLastSibling();
    RefreshRewardedContinueControls();
    FadePanel(rewardedContinuePanel, true, 0.38f);
    UpdateRewardedContinueScale();

    if (AdsManager.Instance != null)
    {
      AdsManager.Instance.PrepareRewardedContinue();
    }
  }

  void EnsureRewardedContinuePanel()
  {
    if (rewardedContinuePanel != null) return;

    EnsureHudCanvas();
    if (hudCanvas == null) return;

    rewardedContinuePanel = new GameObject(
        "RewardedContinuePanel (auto)",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
    rewardedContinuePanel.transform.SetParent(hudCanvas.transform, false);

    RectTransform overlayRect = rewardedContinuePanel.GetComponent<RectTransform>();
    overlayRect.anchorMin = Vector2.zero;
    overlayRect.anchorMax = Vector2.one;
    overlayRect.offsetMin = Vector2.zero;
    overlayRect.offsetMax = Vector2.zero;

    Image scrim = rewardedContinuePanel.GetComponent<Image>();
    scrim.color = new Color(0f, 0f, 0f, 0.52f);
    scrim.raycastTarget = true;

    GameObject safeAreaGo = new GameObject(
        "SafeArea", typeof(RectTransform), typeof(SafeAreaFitter));
    safeAreaGo.transform.SetParent(rewardedContinuePanel.transform, false);
    RectTransform safeRect = safeAreaGo.GetComponent<RectTransform>();
    safeRect.anchorMin = Vector2.zero;
    safeRect.anchorMax = Vector2.one;
    safeRect.offsetMin = Vector2.zero;
    safeRect.offsetMax = Vector2.zero;

    GameObject cardGo = new GameObject(
        "ContinueCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    cardGo.transform.SetParent(safeAreaGo.transform, false);
    RectTransform cardRect = cardGo.GetComponent<RectTransform>();
    cardRect.anchorMin = new Vector2(0.5f, 0.5f);
    cardRect.anchorMax = new Vector2(0.5f, 0.5f);
    cardRect.pivot = new Vector2(0.5f, 0.5f);
    cardRect.anchoredPosition = new Vector2(0f, 15f);
    cardRect.sizeDelta = new Vector2(860f, 800f);
    rewardedContinueCardRect = cardRect;

    Image cardImage = cardGo.GetComponent<Image>();
    rewardedContinueCardImage = cardImage;
    cardImage.raycastTarget = false;

    GameObject fallbackTitleGo = new GameObject("FallbackTitle", typeof(RectTransform));
    fallbackTitleGo.transform.SetParent(cardGo.transform, false);
    RectTransform fallbackTitleRect = fallbackTitleGo.GetComponent<RectTransform>();
    fallbackTitleRect.anchorMin = new Vector2(0.5f, 0.72f);
    fallbackTitleRect.anchorMax = new Vector2(0.5f, 0.72f);
    fallbackTitleRect.sizeDelta = new Vector2(720f, 180f);
    rewardedContinueFallbackTitleTmp =
        fallbackTitleGo.AddComponent<TextMeshProUGUI>();
    rewardedContinueFallbackTitleTmp.fontSize = 68f;
    rewardedContinueFallbackTitleTmp.fontStyle = FontStyles.Bold;
    rewardedContinueFallbackTitleTmp.alignment = TextAlignmentOptions.Center;
    rewardedContinueFallbackTitleTmp.color = Color.white;
    rewardedContinueFallbackTitleTmp.raycastTarget = false;

    SetRewardedContinueArtwork();

    GameObject statusGo = new GameObject("RewardStatus", typeof(RectTransform));
    statusGo.transform.SetParent(cardGo.transform, false);
    RectTransform statusRect = statusGo.GetComponent<RectTransform>();
    statusRect.anchorMin = new Vector2(0.5f, 0.5f);
    statusRect.anchorMax = new Vector2(0.5f, 0.5f);
    statusRect.pivot = new Vector2(0.5f, 0.5f);
    statusRect.anchoredPosition = new Vector2(0f, -175f);
    statusRect.sizeDelta = new Vector2(650f, 70f);

    rewardedContinueStatusTmp = statusGo.AddComponent<TextMeshProUGUI>();
    rewardedContinueStatusTmp.text = "LOADING AD...";
    rewardedContinueStatusTmp.fontSize = 34f;
    rewardedContinueStatusTmp.fontStyle = FontStyles.Bold;
    rewardedContinueStatusTmp.alignment = TextAlignmentOptions.Center;
    rewardedContinueStatusTmp.enableAutoSizing = true;
    rewardedContinueStatusTmp.fontSizeMin = 24f;
    rewardedContinueStatusTmp.fontSizeMax = 34f;
    rewardedContinueStatusTmp.enableWordWrapping = false;
    rewardedContinueStatusTmp.color = new Color(1f, 0.22f, 0.18f);
    rewardedContinueStatusTmp.raycastTarget = false;
    GameTextStyle.Apply(rewardedContinueStatusTmp);

    rewardedContinueAcceptButton = BuildRewardedContinueImageButton(
        cardGo.transform,
        "AcceptRewardedContinue",
        "UI/ContinueAcceptButton",
        new Vector2(240f, 120f),
        new Vector2(110f, -247f),
        "CONTINUE",
        new Color(0.20f, 0.72f, 0.30f),
        OnRewardedContinueAccepted);

    rewardedContinueDeclineButton = BuildRewardedContinueImageButton(
        cardGo.transform,
        "DeclineRewardedContinue",
        "UI/ContinueDeclineButton",
        new Vector2(134.4f, 120f),
        new Vector2(-110f, -247f),
        "X",
        new Color(0.85f, 0.18f, 0.16f),
        OnRewardedContinueDeclined);

    CanvasGroup group = rewardedContinuePanel.GetComponent<CanvasGroup>();
    group.alpha = 0f;
    group.interactable = false;
    group.blocksRaycasts = false;
    rewardedContinuePanel.SetActive(false);
  }

  void UpdateRewardedContinueScale()
  {
    if (rewardedContinueCardRect == null) return;

    RectTransform parent = rewardedContinueCardRect.parent as RectTransform;
    float availableWidth = parent != null ? parent.rect.width : 0f;
    if (availableWidth <= 0f && hudCanvas != null)
    {
      availableWidth = ((RectTransform)hudCanvas.transform).rect.width;
    }
    if (availableWidth <= 0f) return;

    float scale = availableWidth * ContinueCardScreenWidth
        / ContinueCardReferenceWidth;
    rewardedContinueCardRect.localScale =
        new Vector3(scale, scale, 1f);
  }

  void SetRewardedContinueArtwork()
  {
    if (rewardedContinueCardImage == null) return;

    const string resourcePath = "UI/ContinueOfferPanel";
    Texture2D texture = Resources.Load<Texture2D>(resourcePath);
    bool hasArtwork = texture != null;

    if (hasArtwork)
    {
      rewardedContinueCardImage.sprite = CreateSprite(texture);
      rewardedContinueCardImage.type = Image.Type.Simple;
      rewardedContinueCardImage.preserveAspect = true;
      rewardedContinueCardImage.color = Color.white;
    }
    else
    {
      Debug.LogError($"[UIManager] Missing Resources/{resourcePath} artwork.");
      rewardedContinueCardImage.sprite = CreateUiRoundedSprite();
      rewardedContinueCardImage.type = Image.Type.Sliced;
      rewardedContinueCardImage.color = new Color(0.23f, 0.10f, 0.04f, 0.98f);
    }

    if (rewardedContinueFallbackTitleTmp != null)
    {
      rewardedContinueFallbackTitleTmp.text = "WATCH AN AD\nTO CONTINUE?";
      rewardedContinueFallbackTitleTmp.gameObject.SetActive(!hasArtwork);
    }
  }

  Button BuildRewardedContinueImageButton(
      Transform parent,
      string name,
      string resourcePath,
      Vector2 size,
      Vector2 position,
      string fallbackLabel,
      Color fallbackColor,
      UnityAction onClick)
  {
    GameObject buttonGo = new GameObject(
        name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
    buttonGo.transform.SetParent(parent, false);

    RectTransform rect = buttonGo.GetComponent<RectTransform>();
    rect.anchorMin = new Vector2(0.5f, 0.5f);
    rect.anchorMax = new Vector2(0.5f, 0.5f);
    rect.pivot = new Vector2(0.5f, 0.5f);
    rect.anchoredPosition = position;
    rect.sizeDelta = size;

    Image image = buttonGo.GetComponent<Image>();
    Texture2D texture = Resources.Load<Texture2D>(resourcePath);
    if (texture != null)
    {
      image.sprite = CreateSprite(texture);
      image.type = Image.Type.Simple;
      image.preserveAspect = true;
      image.color = Color.white;
    }
    else
    {
      Debug.LogError($"[UIManager] Missing Resources/{resourcePath} artwork.");
      image.sprite = CreateUiRoundedSprite();
      image.type = Image.Type.Sliced;
      image.color = fallbackColor;

      GameObject labelGo = new GameObject("FallbackLabel", typeof(RectTransform));
      labelGo.transform.SetParent(buttonGo.transform, false);
      RectTransform labelRect = labelGo.GetComponent<RectTransform>();
      labelRect.anchorMin = Vector2.zero;
      labelRect.anchorMax = Vector2.one;
      labelRect.offsetMin = new Vector2(20f, 12f);
      labelRect.offsetMax = new Vector2(-20f, -12f);
      TextMeshProUGUI label = labelGo.AddComponent<TextMeshProUGUI>();
      label.text = fallbackLabel;
      label.fontSize = 44f;
      label.fontStyle = FontStyles.Bold;
      label.alignment = TextAlignmentOptions.Center;
      label.color = Color.white;
      label.raycastTarget = false;
    }

    Button button = buttonGo.GetComponent<Button>();
    button.targetGraphic = image;
    button.navigation = new Navigation { mode = Navigation.Mode.None };
    ColorBlock colors = button.colors;
    colors.normalColor = Color.white;
    colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
    colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
    colors.selectedColor = Color.white;
    colors.disabledColor = new Color(1f, 1f, 1f, 0.45f);
    colors.fadeDuration = 0.08f;
    button.colors = colors;
    button.onClick.AddListener(onClick);
    return button;
  }

  static Sprite CreateSprite(Texture2D texture)
  {
    if (texture == null) return null;

    int key = texture.GetInstanceID();
    if (ResourceSpriteCache.TryGetValue(key, out Sprite cached) && cached != null)
      return cached;

    Sprite sprite = Sprite.Create(
        texture,
        new Rect(0f, 0f, texture.width, texture.height),
        new Vector2(0.5f, 0.5f),
        100f,
        0,
        SpriteMeshType.FullRect);
    sprite.name = texture.name + "_RuntimeSprite";
    sprite.hideFlags = HideFlags.DontSave;
    ResourceSpriteCache[key] = sprite;
    return sprite;
  }

  void OnRewardedContinueAccepted()
  {
    if (rewardedContinueInProgress) return;

    AdsManager ads = AdsManager.Instance;
    if (ads == null)
    {
      rewardedContinueAcceptButton.interactable = false;
      rewardedContinueDeclineButton.interactable = true;
      SetRewardedContinueStatus("AD UNAVAILABLE", new Color(1f, 0.70f, 0.35f));
      return;
    }

    rewardedContinueInProgress = true;
    rewardedContinueLostFocus = false;
    int attemptId = ++rewardedContinueAttemptId;
    rewardedContinueAcceptButton.interactable = false;
    rewardedContinueDeclineButton.interactable = false;
    SetRewardedContinueStatus("OPENING AD...", Color.white);
    StartRewardedAdTimeout(attemptId, 180f);

    if (!ads.TryShowRewardedContinue(
        rewardEarned => HandleRewardedContinueResult(attemptId, rewardEarned)))
    {
      CancelRewardedAdTimeout();
      rewardedContinueInProgress = false;
      rewardedContinueDeclineButton.interactable = true;
      rewardedContinueAcceptButton.interactable = false;
      SetRewardedContinueStatus("AD NOT READY - TRY AGAIN SOON", new Color(1f, 0.70f, 0.35f));
    }
  }

  void OnRewardedContinueDeclined()
  {
    if (rewardedContinueInProgress) return;
    rewardedContinueAttemptId++;
    RoundManager.Instance?.FinalizeContinueDecline();
    Time.timeScale = 1f;
    FadePanel(rewardedContinuePanel, false, 0.18f);
  }

  void HandleRewardedContinueResult(int attemptId, bool rewardEarned)
  {
    if (this == null
        || attemptId != rewardedContinueAttemptId
        || !rewardedContinueInProgress)
    {
      return;
    }

    CancelRewardedAdTimeout();
    rewardedContinueInProgress = false;

    if (!rewardEarned)
    {
      rewardedContinueDeclineButton.interactable = true;
      rewardedContinueAcceptButton.interactable = false;
      SetRewardedContinueStatus("WATCH THE FULL AD TO CONTINUE", new Color(1f, 0.70f, 0.35f));
      AdsManager.Instance?.PrepareRewardedContinue();
      return;
    }

    if (!TryResumeRound())
    {
      Debug.LogError(
          "[UIManager] Reward earned, but the round could not resume.");
      rewardedContinueDeclineButton.interactable = true;
      RefreshRewardedContinueControls();
      SetRewardedContinueStatus(
          "UNABLE TO CONTINUE",
          new Color(1f, 0.78f, 0.42f));
      return;
    }

    CompleteContinueResume();
  }

  bool TryResumeRound()
  {
    return RoundManager.Instance != null
        && RoundManager.Instance.ContinueAfterOffer();
  }

  void CompleteContinueResume()
  {
    rewardedContinueInProgress = false;
    finalScoreTweenActive = false;
    gameIsOver = false;
    GameState.IsPlaying = true;
    SetGameplayHudVisible(true);

    FadePanel(rewardedContinuePanel, false, 0.16f);
    FadePanel(gameOverPanel, false, 0.22f);

    CatcherManager.Instance?.BeginContinueInvincibility();
    SoundManager.Instance?.ResumeGameplayMusicAfterContinue();
    Time.timeScale = 1f;

    SpawnBannerNotification(
        "BACK IN THE GAME!",
        new Color(0.35f, 1f, 0.45f));
  }

  void OnApplicationPause(bool isPaused)
  {
    TrackRewardedContinueFocus(!isPaused);
  }

  void OnApplicationFocus(bool hasFocus)
  {
    TrackRewardedContinueFocus(hasFocus);
  }

  void TrackRewardedContinueFocus(bool hasFocus)
  {
    if (!rewardedContinueInProgress) return;

    if (!hasFocus)
    {
      rewardedContinueLostFocus = true;
      return;
    }

    if (rewardedContinueLostFocus)
    {
      rewardedContinueLostFocus = false;
      StartRewardedAdTimeout(rewardedContinueAttemptId, 5f);
    }
  }

  void StartRewardedAdTimeout(int attemptId, float delay)
  {
    CancelRewardedAdTimeout();
    rewardedAdTimeoutCoroutine =
        StartCoroutine(RecoverInterruptedRewardedAd(attemptId, delay));
  }

  System.Collections.IEnumerator RecoverInterruptedRewardedAd(
      int attemptId,
      float delay)
  {
    yield return new WaitForSecondsRealtime(delay);
    rewardedAdTimeoutCoroutine = null;

    if (!rewardedContinueInProgress || attemptId != rewardedContinueAttemptId)
    {
      yield break;
    }

    rewardedContinueInProgress = false;
    rewardedContinueAttemptId++;
    rewardedContinueDeclineButton.interactable = true;
    rewardedContinueAcceptButton.interactable = false;
    SetRewardedContinueStatus("AD INTERRUPTED - TRY AGAIN", new Color(1f, 0.70f, 0.35f));
    AdsManager.Instance?.PrepareRewardedContinue();
  }

  void CancelRewardedAdTimeout()
  {
    if (rewardedAdTimeoutCoroutine == null) return;
    StopCoroutine(rewardedAdTimeoutCoroutine);
    rewardedAdTimeoutCoroutine = null;
  }

  void HandleRewardedAvailabilityChanged(bool isReady)
  {
    if (rewardedContinuePanel == null
        || !rewardedContinuePanel.activeInHierarchy
        || rewardedContinueInProgress)
    {
      return;
    }

    RefreshRewardedContinueControls();
  }

  void RefreshRewardedContinueControls()
  {
    bool ready = AdsManager.Instance != null
        && AdsManager.Instance.IsRewardedContinueReady;

    if (rewardedContinueAcceptButton != null)
    {
      rewardedContinueAcceptButton.interactable = ready && !rewardedContinueInProgress;
    }
    if (rewardedContinueDeclineButton != null)
    {
      rewardedContinueDeclineButton.interactable = !rewardedContinueInProgress;
    }

    if (!rewardedContinueInProgress)
    {
      SetRewardedContinueStatus(
          ready ? "+3 LIVES" : "LOADING AD...",
          new Color(1f, 0.78f, 0.42f));
    }
  }

  void SetRewardedContinueStatus(string message, Color color)
  {
    if (rewardedContinueStatusTmp == null) return;

    RectTransform rect = rewardedContinueStatusTmp.rectTransform;
    rect.anchoredPosition = new Vector2(0f, -175f);
    rect.sizeDelta = new Vector2(650f, 55f);
    rewardedContinueStatusTmp.fontSize = 28f;
    rewardedContinueStatusTmp.fontSizeMin = 20f;
    rewardedContinueStatusTmp.fontSizeMax = 28f;
    rewardedContinueStatusTmp.outlineColor = GameTextStyle.OutlineColor;
    rewardedContinueStatusTmp.outlineWidth = GameTextStyle.OutlineWidth;
    rewardedContinueStatusTmp.text = message;
    rewardedContinueStatusTmp.color = color;
  }

  // Rebuilds the auto-panel's vertical "[icon] × N" list from GemCatcher.CatchesByGemName.
  // No-ops on manually-wired panels (which don't expose an icons container).
  void RebuildGemIcons()
  {
    if (autoGemIconsContainer == null) return;

    // Tear down any rows from a previous game so re-shows don't duplicate entries.
    for (int i = 0; i < spawnedIconRows.Count; i++)
    {
      if (spawnedIconRows[i] != null) Destroy(spawnedIconRows[i]);
    }
    spawnedIconRows.Clear();

    // Map prefab name -> prefab so we can look up which prefab to render for each
    // entry in CatchesByGemName (which stores names with the "(Clone)" suffix stripped).
    Dictionary<string, GameObject> prefabsByName = new Dictionary<string, GameObject>();
    if (objectPooler != null && objectPooler.objectPrefabs != null)
    {
      foreach (GameObject prefab in objectPooler.objectPrefabs)
      {
        if (prefab != null) prefabsByName[prefab.name] = prefab;
      }
    }

    // Also include level-specific extra gem prefabs loaded from Resources
    var levelCfg = LevelManager.CurrentConfig;
    if (levelCfg.extraGemPrefabs != null)
    {
      foreach (string path in levelCfg.extraGemPrefabs)
      {
        GameObject extraPrefab = Resources.Load<GameObject>(path);
        if (extraPrefab != null && !prefabsByName.ContainsKey(extraPrefab.name))
          prefabsByName[extraPrefab.name] = extraPrefab;
      }
    }

    Dictionary<string, int> catches = GemCatcher.CatchesByGemName;
    if (catches == null || catches.Count == 0)
    {
      BuildEmptyRow();
      return;
    }

    // Sort by count desc so the most-caught gem appears at the top.
    foreach (var entry in catches.OrderByDescending(kv => kv.Value))
    {
      prefabsByName.TryGetValue(entry.Key, out GameObject prefab);
      Sprite icon = prefab != null ? GemIconRenderer.GetOrCapture(prefab) : null;
      BuildIconRow(icon, entry.Key, entry.Value);
    }
  }

  // Build one row: [gem icon] × N. Icon is a square Image; count uses TMP for crisp text.
  void BuildIconRow(Sprite icon, string fallbackName, int count)
  {
    GameObject row = new GameObject("Row_" + fallbackName,
        typeof(RectTransform), typeof(HorizontalLayoutGroup));
    row.transform.SetParent(autoGemIconsContainer, false);
    RectTransform rowRect = row.GetComponent<RectTransform>();
    rowRect.sizeDelta = new Vector2(420f, 96f);

    HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
    hlg.childAlignment = TextAnchor.MiddleCenter;
    hlg.spacing = 18f;
    hlg.childControlWidth = false;
    hlg.childControlHeight = false;
    hlg.childForceExpandWidth = false;
    hlg.childForceExpandHeight = false;

    // Icon — falls back to the gem name in italics if rendering wasn't possible
    // (e.g. the prefab couldn't be located in objectPrefabs).
    if (icon != null)
    {
      GameObject iconGo = new GameObject("Icon",
          typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
      iconGo.transform.SetParent(row.transform, false);
      RectTransform iconRect = iconGo.GetComponent<RectTransform>();
      iconRect.sizeDelta = new Vector2(80f, 80f);
      Image iconImg = iconGo.GetComponent<Image>();
      iconImg.sprite = icon;
      iconImg.preserveAspect = true;
    }
    else
    {
      GameObject nameGo = new GameObject("Name", typeof(RectTransform));
      nameGo.transform.SetParent(row.transform, false);
      RectTransform nameRect = nameGo.GetComponent<RectTransform>();
      nameRect.sizeDelta = new Vector2(220f, 80f);
      TextMeshProUGUI nameTmp = nameGo.AddComponent<TextMeshProUGUI>();
      nameTmp.text = fallbackName;
      nameTmp.fontSize = 36f;
      nameTmp.fontStyle = FontStyles.Italic;
      nameTmp.alignment = TextAlignmentOptions.MidlineRight;
      nameTmp.color = Color.white;
    }

    GameObject countGo = new GameObject("Count", typeof(RectTransform));
    countGo.transform.SetParent(row.transform, false);
    RectTransform countRect = countGo.GetComponent<RectTransform>();
    countRect.sizeDelta = new Vector2(140f, 80f);
    TextMeshProUGUI countTmp = countGo.AddComponent<TextMeshProUGUI>();
    countTmp.text = "\u00D7 " + count;
    countTmp.fontSize = 52f;
    countTmp.fontStyle = FontStyles.Bold;
    countTmp.alignment = TextAlignmentOptions.MidlineLeft;
    countTmp.color = Color.white;

    spawnedIconRows.Add(row);
  }

  // Friendly placeholder when the player didn't catch any gems.
  void BuildEmptyRow()
  {
    GameObject row = new GameObject("Row_None", typeof(RectTransform));
    row.transform.SetParent(autoGemIconsContainer, false);
    RectTransform rowRect = row.GetComponent<RectTransform>();
    rowRect.sizeDelta = new Vector2(420f, 80f);
    TextMeshProUGUI tmp = row.AddComponent<TextMeshProUGUI>();
    tmp.text = "None";
    tmp.fontSize = 40f;
    tmp.fontStyle = FontStyles.Italic;
    tmp.alignment = TextAlignmentOptions.Center;
    tmp.color = new Color(0.7f, 0.7f, 0.7f);
    spawnedIconRows.Add(row);
  }

  // "Final Score: 240\n\nGems Caught:\n  RedGem ×8\n  BlueGem ×4"
  string BuildGameOverSummary()
  {
    StringBuilder sb = new StringBuilder();
    sb.Append("Final Score: ").Append(GemCatcher.Score);

    Dictionary<string, int> catches = GemCatcher.CatchesByGemName;
    sb.Append("\n\nGems Caught:");
    if (catches == null || catches.Count == 0)
    {
      sb.Append("\n  None");
    }
    else
    {
      // Sort highest count first for a nicer reveal.
      foreach (var entry in catches.OrderByDescending(kv => kv.Value))
      {
        sb.Append("\n  ").Append(entry.Key).Append(" \u00D7").Append(entry.Value);
      }
    }
    return sb.ToString();
  }

  void RestartGame()
  {
    // Resetting lives clears the game-over state. Stop the current round first so
    // its music cannot restart while an interstitial is covering the transition.
    GameState.IsPlaying = false;
    SoundManager.StopAll();
    GemCatcher.ResetScore();
    GemCatcher.ResetLives();

    // "Try Again" only exists for Normal and Rush modes (the button is hidden in daily
    // game-over). Force Mode back to Normal only when in Daily mode so the next round
    // can never accidentally re-enter the daily seed; otherwise preserve current mode
    // (e.g. Rush stays Rush).
    if (GameState.Mode == GameState.GameMode.Daily)
        GameState.Mode = GameState.GameMode.Normal;

    // "Try Again": skip the main menu on the next scene start and drop the player
    // straight into a fresh round.
    GameState.SkipMainMenuOnLoad = true;
    ShowInterstitialThenLoadScene(LevelManager.GameplaySceneName);
  }

  // Called by ObjectPooler when a new placement phase starts
  public void OnPlacementPhaseStarted(float duration)
  {
    // Countdown text removed — gem blinking replaces the visual cue.
    // Keep the event subscription so other systems (catcher spin) still work.
  }

  // Called by ObjectPooler when the placement timer is updated
  public void OnPlacementTimerUpdated(float remainingTime)
  {
    // No-op — countdown text removed in favour of gem blinking.
  }

  // Update the countdown display — no-op, gem blinking replaces visual cue.
  void UpdateCountdownDisplay(float remainingTime) { }

  // Called by ObjectPooler when the placement phase ends
  public void OnPlacementPhaseEnded()
  {
    // No-op — countdown text removed. Gem blinking handles the visual cue.
  }

  // ---------------------------------------------------------------------------
  // Polish layer — pause overlay, power-up vignette flash, settings panel,
  // and the count-up tween on the game-over screen. All auto-built on first
  // demand so the project doesn't need any inspector wiring.
  // ---------------------------------------------------------------------------

  /// <summary>
  /// Show the auto-paused overlay with a Resume button. Called from
  /// <see cref="PauseHandler"/> when the OS backgrounds the app. Safe to call
  /// repeatedly; the panel is built once and reused.
  /// </summary>
  public void ShowPauseOverlay()
  {
    EnsurePausePanel();
    if (pausePanel == null) return;
    // Use unscaled-time fade because Time.timeScale is already 0 here.
    FadePanel(pausePanel, true, 0.18f);
  }

  /// <summary>Hide the pause overlay (called when the player taps Resume).</summary>
  public void HidePauseOverlay()
  {
    if (pausePanel == null) return;
    FadePanel(pausePanel, false, 0.15f);
  }

  void EnsurePausePanel()
  {
    if (pausePanel != null) return;
    EnsureHudCanvas();
    if (hudCanvas == null) return;

    GameObject panel = BuildFullScreenPanel(
        "PausePanel (auto)", new Color(0f, 0f, 0f, 0.78f), out Transform contentParent);

    AddPanelTitle(contentParent, "Paused", new Color(1f, 0.95f, 0.85f), 200f);

    GameObject hintGo = new GameObject("PauseHint", typeof(RectTransform));
    hintGo.transform.SetParent(contentParent, false);
    RectTransform hintRect = hintGo.GetComponent<RectTransform>();
    hintRect.anchorMin = new Vector2(0.5f, 0.5f);
    hintRect.anchorMax = new Vector2(0.5f, 0.5f);
    hintRect.pivot = new Vector2(0.5f, 0.5f);
    hintRect.sizeDelta = new Vector2(700f, 80f);
    hintRect.anchoredPosition = new Vector2(0f, 40f);
    TextMeshProUGUI hint = hintGo.AddComponent<TextMeshProUGUI>();
    hint.text = "The game paused while you were away.";
    hint.alignment = TextAlignmentOptions.Center;
    hint.fontStyle = FontStyles.Italic;
    hint.color = new Color(0.78f, 0.80f, 0.85f);
    hint.enableAutoSizing = true;
    hint.fontSizeMin = 22f;
    hint.fontSizeMax = 38f;
    hint.enableWordWrapping = false;

    BuildPanelButton(contentParent, "ResumeButton", "Resume",
        new Color(0.20f, 0.60f, 0.35f),
        new Vector2(0f, 240f), new Vector2(360f, 100f),
        OnPauseResumeClicked);

    pausePanel = panel;
    pausePanel.SetActive(false);
  }

  void OnPauseResumeClicked()
  {
    if (PauseHandler.Instance != null) PauseHandler.Instance.Resume();
    else HidePauseOverlay();
  }

  /// <summary>
  /// Briefly tint the screen with <paramref name="color"/>. Used on power-up
  /// activation to sell the "something cool just happened" moment without
  /// blocking gameplay or eating much performance budget.
  /// </summary>
  public void FlashVignette(Color color, float duration = 0.55f, float peakAlpha = 0.32f)
  {
    EnsureVignetteOverlay();
    if (vignetteOverlay == null) return;

    vignetteColor = color;
    vignetteDuration = Mathf.Max(0.05f, duration);
    vignettePeakAlpha = Mathf.Clamp01(peakAlpha);
    vignetteAge = 0f;

    Color c = color;
    c.a = 0f;
    vignetteOverlay.color = c;
    vignetteOverlay.gameObject.SetActive(true);
  }

  void EnsureVignetteOverlay()
  {
    if (vignetteOverlay != null) return;
    EnsureHudCanvas();
    if (hudCanvas == null) return;

    // Anchored to the canvas root (not the safe-area inset) so the wash
    // really does cover the whole display, including the top notch area.
    Transform parent = hudCanvas.transform;
    GameObject go = new GameObject("VignetteOverlay (auto)",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    go.transform.SetParent(parent, false);
    // Render below settings/menu panels but above gameplay HUD.
    go.transform.SetSiblingIndex(0);
    RectTransform rect = go.GetComponent<RectTransform>();
    rect.anchorMin = Vector2.zero;
    rect.anchorMax = Vector2.one;
    rect.offsetMin = Vector2.zero;
    rect.offsetMax = Vector2.zero;
    Image img = go.GetComponent<Image>();
    img.color = new Color(1f, 1f, 1f, 0f);
    img.raycastTarget = false; // never block taps on the catcher / slot area
    vignetteOverlay = img;
    go.SetActive(false);
  }

  void TickVignetteFlash()
  {
    if (vignetteOverlay == null) return;
    if (!vignetteOverlay.gameObject.activeSelf) return;

    vignetteAge += Time.unscaledDeltaTime;
    float t = Mathf.Clamp01(vignetteAge / vignetteDuration);

    // Symmetric ease-in-out: rise to peak around t=0.25, then ease out. Smoothstep
    // keeps both edges soft so it never feels like a hard flash.
    float envelope;
    if (t < 0.25f)
    {
      float k = t / 0.25f;
      envelope = Mathf.SmoothStep(0f, 1f, k);
    }
    else
    {
      float k = (t - 0.25f) / 0.75f;
      envelope = Mathf.SmoothStep(1f, 0f, k);
    }

    Color c = vignetteColor;
    c.a = vignettePeakAlpha * envelope;
    vignetteOverlay.color = c;

    if (t >= 1f) vignetteOverlay.gameObject.SetActive(false);
  }

  // -- Settings panel --------------------------------------------------------

  /// <summary>
  /// Build the settings panel on first demand. Includes audio, haptics,
  /// purchases, the privacy policy, and UMP privacy choices when required.
  /// </summary>
  void EnsureSettingsPanel()
  {
    if (settingsPanel != null) return;
    EnsureHudCanvas();
    if (hudCanvas == null) return;

    GameObject panel = BuildFullScreenPanel(
        "SettingsPanel (auto)", new Color(0.05f, 0.07f, 0.10f, 0.97f), out Transform contentParent);

    GameObject stackGo = new GameObject("ToggleStack",
        typeof(RectTransform), typeof(VerticalLayoutGroup));
    stackGo.transform.SetParent(contentParent, false);
    settingsStackRect = stackGo.GetComponent<RectTransform>();
    settingsStackRect.anchorMin = new Vector2(0.5f, 0.5f);
    settingsStackRect.anchorMax = new Vector2(0.5f, 0.5f);
    settingsStackRect.pivot = new Vector2(0.5f, 0.5f);
    settingsStackRect.anchoredPosition = new Vector2(0f, -10f);
    settingsStackRect.sizeDelta =
        new Vector2(SettingsContentWidth, IAPManager.RemoveAdsPurchaseEnabled ? 700f : 560f);
    VerticalLayoutGroup vlg = stackGo.GetComponent<VerticalLayoutGroup>();
    vlg.childAlignment = TextAnchor.MiddleCenter;
    vlg.spacing = 20f;
    vlg.childControlWidth = false;
    vlg.childControlHeight = false;
    vlg.childForceExpandWidth = false;
    vlg.childForceExpandHeight = false;

    BuildSettingsVolumeRow(stackGo.transform, "Music", SoundManager.MusicVolume,
        v => SoundManager.MusicVolume = v);
    BuildSettingsVolumeRow(stackGo.transform, "Sound FX", SoundManager.SfxVolume,
        v => SoundManager.SfxVolume = v);
    BuildSettingsToggleRow(stackGo.transform, "Haptics", HapticManager.HapticsEnabled,
        v => HapticManager.HapticsEnabled = v);
    if (IAPManager.RemoveAdsPurchaseEnabled)
    {
      BuildSettingsActionRow(stackGo.transform, "Purchases", "Restore",
          new Color(0.30f, 0.32f, 0.38f), OnRestorePurchasesClicked);
    }
    BuildSettingsActionRow(stackGo.transform, "Privacy Policy", "View",
        new Color(0.18f, 0.48f, 0.72f), OnPrivacyPolicyClicked);
    BuildPrivacySettingsRow(stackGo.transform);
    RefreshPrivacySettingsRow();

    BuildTopBarBackArrow(contentParent, "SETTINGS", OnSettingsBackClicked);

    settingsPanel = panel;
    settingsPanel.SetActive(false);
  }

  GameObject BuildSettingsRow(
      Transform parent,
      string name,
      out HorizontalLayoutGroup layout)
  {
    GameObject row = new GameObject(name,
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
        typeof(HorizontalLayoutGroup), typeof(LayoutElement));
    row.transform.SetParent(parent, false);

    RectTransform rowRect = row.GetComponent<RectTransform>();
    rowRect.sizeDelta = new Vector2(SettingsContentWidth, SettingsRowHeight);

    LayoutElement rowLayout = row.GetComponent<LayoutElement>();
    rowLayout.preferredWidth = SettingsContentWidth;
    rowLayout.preferredHeight = SettingsRowHeight;

    Image background = row.GetComponent<Image>();
    background.sprite = CreateUiRoundedSprite();
    background.type = Image.Type.Sliced;
    background.color = new Color(0.08f, 0.11f, 0.16f, 0.88f);
    background.raycastTarget = false;

    layout = row.GetComponent<HorizontalLayoutGroup>();
    layout.padding = new RectOffset(32, 32, 8, 8);
    layout.childAlignment = TextAnchor.MiddleCenter;
    layout.spacing = 24f;
    layout.childControlWidth = true;
    layout.childControlHeight = true;
    layout.childForceExpandWidth = false;
    layout.childForceExpandHeight = false;

    return row;
  }

  // "Music  [========·---]  70%" — label, slider, percent readout.
  void BuildSettingsVolumeRow(Transform parent, string label, float initial, System.Action<float> onChange)
  {
    GameObject row = BuildSettingsRow(
        parent, label + "VolumeRow", out HorizontalLayoutGroup hlg);
    hlg.spacing = 24f;

    GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(LayoutElement));
    labelGo.transform.SetParent(row.transform, false);
    LayoutElement labelLe = labelGo.GetComponent<LayoutElement>();
    labelLe.preferredWidth = 220f;
    labelLe.preferredHeight = 100f;
    TextMeshProUGUI labelTmp = labelGo.AddComponent<TextMeshProUGUI>();
    labelTmp.text = label;
    labelTmp.alignment = TextAlignmentOptions.MidlineLeft;
    labelTmp.fontStyle = FontStyles.Bold;
    labelTmp.color = Color.white;
    labelTmp.fontSize = 42f;
    labelTmp.enableWordWrapping = false;

    // Slider root
    GameObject sliderGo = new GameObject(label + "Slider",
        typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
    sliderGo.transform.SetParent(row.transform, false);
    LayoutElement sliderLe = sliderGo.GetComponent<LayoutElement>();
    sliderLe.preferredWidth = 460f;
    sliderLe.preferredHeight = 64f;
    RectTransform sliderRect = sliderGo.GetComponent<RectTransform>();
    sliderRect.sizeDelta = new Vector2(460f, 64f);

    Sprite sliderTrackSprite = CreateUiSliderTrackSprite();

    // Background track
    GameObject bgGo = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    bgGo.transform.SetParent(sliderGo.transform, false);
    RectTransform bgRect = bgGo.GetComponent<RectTransform>();
    bgRect.anchorMin = new Vector2(0f, 0.5f);
    bgRect.anchorMax = new Vector2(1f, 0.5f);
    bgRect.offsetMin = new Vector2(0f, -15f);
    bgRect.offsetMax = new Vector2(0f, 15f);
    Image bgImg = bgGo.GetComponent<Image>();
    bgImg.sprite = sliderTrackSprite;
    bgImg.color = new Color(0.12f, 0.15f, 0.21f, 1f);
    bgImg.type = Image.Type.Sliced;

    // Fill area + fill
    GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
    fillArea.transform.SetParent(sliderGo.transform, false);
    RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
    fillAreaRect.anchorMin = new Vector2(0f, 0.5f);
    fillAreaRect.anchorMax = new Vector2(1f, 0.5f);
    fillAreaRect.offsetMin = new Vector2(4f, -11f);
    fillAreaRect.offsetMax = new Vector2(-4f, 11f);

    GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    fillGo.transform.SetParent(fillArea.transform, false);
    RectTransform fillRect = fillGo.GetComponent<RectTransform>();
    fillRect.anchorMin = Vector2.zero;
    fillRect.anchorMax = Vector2.one;
    fillRect.offsetMin = Vector2.zero;
    fillRect.offsetMax = Vector2.zero;
    Image fillImg = fillGo.GetComponent<Image>();
    fillImg.sprite = sliderTrackSprite;
    fillImg.type = Image.Type.Sliced;
    fillImg.color = new Color(0.20f, 0.68f, 1f, 1f);

    // Handle
    GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
    handleArea.transform.SetParent(sliderGo.transform, false);
    RectTransform handleAreaRect = handleArea.GetComponent<RectTransform>();
    handleAreaRect.anchorMin = Vector2.zero;
    handleAreaRect.anchorMax = Vector2.one;
    handleAreaRect.offsetMin = new Vector2(16f, 0f);
    handleAreaRect.offsetMax = new Vector2(-16f, 0f);

    GameObject handleGo = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    handleGo.transform.SetParent(handleArea.transform, false);
    RectTransform handleRect = handleGo.GetComponent<RectTransform>();
    handleRect.sizeDelta = new Vector2(52f, 52f);
    Image handleImg = handleGo.GetComponent<Image>();
    handleImg.sprite = sliderTrackSprite;
    handleImg.type = Image.Type.Sliced;
    handleImg.color = new Color(1f, 0.93f, 0.62f);
    Shadow handleShadow = handleGo.AddComponent<Shadow>();
    handleShadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
    handleShadow.effectDistance = new Vector2(0f, -3f);

    // Percent label
    GameObject pctGo = new GameObject("Percent", typeof(RectTransform), typeof(LayoutElement));
    pctGo.transform.SetParent(row.transform, false);
    LayoutElement pctLe = pctGo.GetComponent<LayoutElement>();
    pctLe.preferredWidth = 110f;
    pctLe.preferredHeight = 100f;
    TextMeshProUGUI pctTmp = pctGo.AddComponent<TextMeshProUGUI>();
    pctTmp.alignment = TextAlignmentOptions.MidlineLeft;
    pctTmp.fontStyle = FontStyles.Bold;
    pctTmp.color = new Color(0.85f, 0.85f, 0.9f);
    pctTmp.fontSize = 38f;
    pctTmp.enableWordWrapping = false;

    Slider slider = sliderGo.GetComponent<Slider>();
    slider.targetGraphic = handleImg;
    slider.fillRect = fillRect;
    slider.handleRect = handleRect;
    slider.direction = Slider.Direction.LeftToRight;
    slider.minValue = 0f;
    slider.maxValue = 1f;
    slider.wholeNumbers = false;
    slider.value = Mathf.Clamp01(initial);

    System.Action refreshPct = () =>
    {
      pctTmp.text = Mathf.RoundToInt(slider.value * 100f) + "%";
    };
    refreshPct();

    slider.onValueChanged.AddListener(v =>
    {
      onChange?.Invoke(v);
      refreshPct();
    });
  }

  static Sprite s_uiRoundedSprite;
  static Sprite CreateUiRoundedSprite()
  {
    if (s_uiRoundedSprite != null) return s_uiRoundedSprite;
    s_uiRoundedSprite = CreateUiRoundedSprite(
        "Settings Rounded UI",
        radius: 30f,
        border: 28f);
    return s_uiRoundedSprite;
  }

  static Sprite s_uiSliderTrackSprite;
  static Sprite CreateUiSliderTrackSprite()
  {
    if (s_uiSliderTrackSprite != null) return s_uiSliderTrackSprite;
    s_uiSliderTrackSprite = CreateUiRoundedSprite(
        "Settings Slider Track",
        radius: 8f,
        border: 8f);
    return s_uiSliderTrackSprite;
  }

  static Sprite CreateUiRoundedSprite(string textureName, float radius, float border)
  {
    const int size = 64;
    Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
    tex.name = textureName;
    tex.filterMode = FilterMode.Bilinear;
    tex.wrapMode = TextureWrapMode.Clamp;

    Color[] pixels = new Color[size * size];
    for (int y = 0; y < size; y++)
    {
      for (int x = 0; x < size; x++)
      {
        float px = x + 0.5f;
        float py = y + 0.5f;
        float dx = Mathf.Max(radius - px, px - (size - radius), 0f);
        float dy = Mathf.Max(radius - py, py - (size - radius), 0f);
        float distance = Mathf.Sqrt(dx * dx + dy * dy) - radius;
        pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - distance));
      }
    }

    tex.SetPixels(pixels);
    tex.Apply(false, true);

    return Sprite.Create(
        tex,
        new Rect(0f, 0f, size, size),
        new Vector2(0.5f, 0.5f),
        64f,
        0,
        SpriteMeshType.FullRect,
        new Vector4(border, border, border, border));
  }

  // Visual: "Haptics  [ ON ]" / "Haptics  [ OFF ]" — a label and a toggle button
  // colored green when on, gray when off. Cheap and reads instantly.
  void BuildSettingsToggleRow(Transform parent, string label, bool initial, System.Action<bool> onChange)
  {
    GameObject row = BuildSettingsRow(
        parent, label + "Row", out HorizontalLayoutGroup hlg);
    hlg.spacing = 36f;

    GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(LayoutElement));
    labelGo.transform.SetParent(row.transform, false);
    LayoutElement labelLe = labelGo.GetComponent<LayoutElement>();
    labelLe.preferredWidth = 300f;
    labelLe.preferredHeight = 100f;
    TextMeshProUGUI labelTmp = labelGo.AddComponent<TextMeshProUGUI>();
    labelTmp.text = label;
    labelTmp.alignment = TextAlignmentOptions.MidlineLeft;
    labelTmp.fontStyle = FontStyles.Bold;
    labelTmp.color = Color.white;
    labelTmp.fontSize = 42f;
    labelTmp.enableWordWrapping = false;

    GameObject btnGo = new GameObject(label + "Toggle",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
    btnGo.transform.SetParent(row.transform, false);
    LayoutElement btnLe = btnGo.GetComponent<LayoutElement>();
    btnLe.preferredWidth = SettingsActionButtonWidth;
    btnLe.preferredHeight = 96f;
    Image bg = btnGo.GetComponent<Image>();

    GameObject lblGo = new GameObject("Label", typeof(RectTransform));
    lblGo.transform.SetParent(btnGo.transform, false);
    RectTransform lblRect = lblGo.GetComponent<RectTransform>();
    lblRect.anchorMin = Vector2.zero;
    lblRect.anchorMax = Vector2.one;
    lblRect.offsetMin = Vector2.zero;
    lblRect.offsetMax = Vector2.zero;
    TextMeshProUGUI lblTmp = lblGo.AddComponent<TextMeshProUGUI>();
    lblTmp.enableAutoSizing = true;
    lblTmp.fontSizeMin = 30f;
    lblTmp.fontSizeMax = 42f;
    lblTmp.fontStyle = FontStyles.Bold;
    lblTmp.alignment = TextAlignmentOptions.Center;
    lblTmp.color = Color.white;
    lblTmp.margin = new Vector4(28f, 8f, 28f, 8f);
    lblTmp.enableWordWrapping = false;

    bool current = initial;
    System.Action apply = () =>
    {
      lblTmp.text = current ? "ON" : "OFF";
      bg.color = current ? new Color(0.20f, 0.55f, 0.30f) : new Color(0.45f, 0.20f, 0.20f);
    };
    apply();

    Button btn = btnGo.GetComponent<Button>();
    btn.targetGraphic = bg;
    btn.onClick.AddListener(() =>
    {
      current = !current;
      onChange?.Invoke(current);
      apply();
      // Re-apply crystal style with updated color.
      Color c = current ? new Color(0.20f, 0.55f, 0.30f) : new Color(0.45f, 0.20f, 0.20f);
      CrystalButtonStyle.Apply(btnGo, c);
    });

    // Initial crystal styling.
    Color initColor = initial ? new Color(0.20f, 0.55f, 0.30f) : new Color(0.45f, 0.20f, 0.20f);
    CrystalButtonStyle.Apply(btnGo, initColor);
  }

  void BuildPrivacySettingsRow(Transform parent)
  {
    GameObject container = new GameObject(
        "PrivacySettingsGroup",
        typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
    container.transform.SetParent(parent, false);
    RectTransform containerRect = container.GetComponent<RectTransform>();
    containerRect.sizeDelta = new Vector2(SettingsContentWidth, SettingsPrivacyRowHeight);
    LayoutElement containerLayout = container.GetComponent<LayoutElement>();
    containerLayout.preferredWidth = SettingsContentWidth;
    containerLayout.preferredHeight = SettingsPrivacyRowHeight;

    VerticalLayoutGroup layout = container.GetComponent<VerticalLayoutGroup>();
    layout.childAlignment = TextAnchor.UpperCenter;
    layout.spacing = 6f;
    layout.childControlWidth = false;
    layout.childControlHeight = false;
    layout.childForceExpandWidth = false;
    layout.childForceExpandHeight = false;

    GameObject actionRow = BuildSettingsActionRow(
        container.transform,
        "Privacy",
        "Choices",
        new Color(0.18f, 0.48f, 0.72f),
        OnPrivacyOptionsClicked);
    privacyOptionsButton = actionRow.GetComponentInChildren<Button>();
    if (privacyOptionsButton != null)
    {
      privacyOptionsButtonLabel =
          privacyOptionsButton.GetComponentInChildren<TextMeshProUGUI>();
    }

    GameObject statusGo = new GameObject(
        "PrivacyStatus", typeof(RectTransform), typeof(LayoutElement));
    statusGo.transform.SetParent(container.transform, false);
    RectTransform statusRect = statusGo.GetComponent<RectTransform>();
    statusRect.sizeDelta = new Vector2(SettingsContentWidth - 64f, 48f);
    LayoutElement statusLayout = statusGo.GetComponent<LayoutElement>();
    statusLayout.preferredWidth = SettingsContentWidth - 64f;
    statusLayout.preferredHeight = 48f;
    privacyOptionsStatusTmp = statusGo.AddComponent<TextMeshProUGUI>();
    privacyOptionsStatusTmp.alignment = TextAlignmentOptions.Center;
    privacyOptionsStatusTmp.color = new Color(0.68f, 0.82f, 0.95f);
    privacyOptionsStatusTmp.fontSize = 28f;
    privacyOptionsStatusTmp.textWrappingMode = TextWrappingModes.NoWrap;

    privacyOptionsRow = container;
    privacyOptionsRow.SetActive(false);
  }

  // Same row layout as BuildSettingsToggleRow, but with a plain action button.
  GameObject BuildSettingsActionRow(
      Transform parent,
      string label,
      string buttonText,
      Color btnColor,
      UnityAction onClick)
  {
    GameObject row = BuildSettingsRow(
        parent, label + "Row", out HorizontalLayoutGroup hlg);
    hlg.spacing = 36f;

    GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(LayoutElement));
    labelGo.transform.SetParent(row.transform, false);
    LayoutElement labelLe = labelGo.GetComponent<LayoutElement>();
    labelLe.preferredWidth = 300f;
    labelLe.preferredHeight = 100f;
    TextMeshProUGUI labelTmp = labelGo.AddComponent<TextMeshProUGUI>();
    labelTmp.text = label;
    labelTmp.alignment = TextAlignmentOptions.MidlineLeft;
    labelTmp.fontStyle = FontStyles.Bold;
    labelTmp.color = Color.white;
    labelTmp.fontSize = 42f;
    labelTmp.enableWordWrapping = false;

    GameObject btnGo = new GameObject(label + "Button",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
    btnGo.transform.SetParent(row.transform, false);
    LayoutElement btnLe = btnGo.GetComponent<LayoutElement>();
    btnLe.preferredWidth = SettingsActionButtonWidth;
    btnLe.preferredHeight = 96f;
    Image bg = btnGo.GetComponent<Image>();
    bg.color = btnColor;

    GameObject lblGo = new GameObject("Label", typeof(RectTransform));
    lblGo.transform.SetParent(btnGo.transform, false);
    RectTransform lblRect = lblGo.GetComponent<RectTransform>();
    lblRect.anchorMin = Vector2.zero;
    lblRect.anchorMax = Vector2.one;
    lblRect.offsetMin = Vector2.zero;
    lblRect.offsetMax = Vector2.zero;
    TextMeshProUGUI lblTmp = lblGo.AddComponent<TextMeshProUGUI>();
    lblTmp.text = buttonText;
    lblTmp.enableAutoSizing = true;
    lblTmp.fontSizeMin = 30f;
    lblTmp.fontSizeMax = 40f;
    lblTmp.fontStyle = FontStyles.Bold;
    lblTmp.alignment = TextAlignmentOptions.Center;
    lblTmp.color = Color.white;
    lblTmp.margin = new Vector4(28f, 8f, 28f, 8f);
    lblTmp.enableWordWrapping = false;

    Button btn = btnGo.GetComponent<Button>();
    btn.targetGraphic = bg;
    btn.onClick.AddListener(onClick);

    CrystalButtonStyle.Apply(btnGo, btnColor);
    return row;
  }

  void OnSettingsButtonClicked()
  {
    EnsureSettingsPanel();
    RefreshPrivacySettingsRow();
    FadePanel(mainMenuPanel, false);
    FadePanel(settingsPanel, true, 0.2f);
  }

  void OnSettingsBackClicked()
  {
    FadePanel(settingsPanel, false, 0.15f);
    ShowMainMenu();
  }

  void OnPrivacyOptionsClicked()
  {
    if (AdsManager.Instance == null
        || !AdsManager.Instance.ShowPrivacyOptionsForm())
    {
      RefreshPrivacySettingsRow();
    }
  }

  void OnPrivacyPolicyClicked()
  {
    Application.OpenURL(PrivacyPolicyUrl);
  }

  void RefreshPrivacySettingsRow()
  {
    if (privacyOptionsRow == null) return;

    bool visible =
        AdsManager.SelectedAgeBand == AdsManager.AgeBand.Adult16Plus
        && AdsManager.PrivacyOptionsRequired;
    privacyOptionsRow.SetActive(visible);

    if (privacyOptionsButton != null)
    {
      privacyOptionsButton.interactable =
          visible && !AdsManager.PrivacyOptionsFormInProgress;
    }
    if (privacyOptionsButtonLabel != null)
    {
      privacyOptionsButtonLabel.text =
          AdsManager.PrivacyOptionsFormInProgress ? "Opening..." : "Choices";
    }
    if (privacyOptionsStatusTmp != null)
    {
      privacyOptionsStatusTmp.text = AdsManager.PrivacyOptionsStatusMessage;
      privacyOptionsStatusTmp.gameObject.SetActive(
          visible && !string.IsNullOrEmpty(privacyOptionsStatusTmp.text));
    }

    if (settingsStackRect != null)
    {
      float baseHeight = IAPManager.RemoveAdsPurchaseEnabled ? 700f : 560f;
      settingsStackRect.sizeDelta = new Vector2(
          SettingsContentWidth,
          baseHeight + (visible ? SettingsPrivacyRowHeight + 20f : 0f));
    }
  }

  void OnRemoveAdsClicked()
  {
    if (IAPManager.Instance != null)
    {
      IAPManager.Instance.BuyRemoveAds();
    }
  }

  // Required by App Store review guidelines for any non-consumable IAP —
  // re-derives ownership from the store's own records (handles reinstalls
  // and new devices where local PlayerPrefs has no purchase history).
  void OnRestorePurchasesClicked()
  {
    if (IAPManager.Instance != null)
    {
      IAPManager.Instance.RestorePurchases();
    }
  }

  void RefreshRemoveAdsButton()
  {
    if (removeAdsMenuButton == null) return;

    removeAdsMenuButton.gameObject.SetActive(IAPManager.RemoveAdsPurchaseEnabled);
    removeAdsMenuButton.interactable = !IAPManager.AdsRemoved;
  }

  // Fired once by IAPManager right after ads are removed (purchase or
  // restore). Refreshes the gated storefront state immediately.
  void HandleAdsRemoved()
  {
    RefreshRemoveAdsButton();
  }

  // Builds a small "Settings" pill anchored to the top-right of the main-menu
  // panel. Uses plain text for the label so it renders cleanly with any font
  // asset (the unicode gear glyph isn't guaranteed in the default TMP atlas).
  // -- Final-score count-up tween -------------------------------------------

  /// <summary>
  /// Start a count-up animation on the auto-built final score TMP. Called
  /// from <see cref="ShowGameOverPanel"/> right after the panel begins fading
  /// in, so the viewer's eye is drawn to a number that "earns" itself onto
  /// the screen instead of just snapping in.
  /// </summary>
  void StartFinalScoreCountUp(int targetScore, float duration = 1.1f)
  {
    if (autoFinalScoreText == null) return;

    finalScoreTweenTarget = Mathf.Max(0, targetScore);
    finalScoreTweenDuration = Mathf.Max(0.1f, duration);
    finalScoreTweenAge = 0f;
    finalScoreTweenActive = true;
    autoFinalScoreText.text = "Final Score: 0";
  }

  void TickFinalScoreCountUp()
  {
    if (!finalScoreTweenActive || autoFinalScoreText == null) return;

    finalScoreTweenAge += Time.unscaledDeltaTime;
    float t = Mathf.Clamp01(finalScoreTweenAge / finalScoreTweenDuration);
    // EaseOutCubic — fast climb, soft landing on the final value.
    float eased = 1f - Mathf.Pow(1f - t, 3f);
    int value = Mathf.RoundToInt(finalScoreTweenTarget * eased);
    autoFinalScoreText.text = "Final Score: " + value;

    if (t >= 1f)
    {
      autoFinalScoreText.text = "Final Score: " + finalScoreTweenTarget;
      finalScoreTweenActive = false;
    }
  }

  void OnDestroy()
  {
    // Unsubscribe from events
    GemCatcher.OnScoreChanged -= UpdateScore;
    GemCatcher.OnLivesChanged -= UpdateLives;
    GemCatcher.OnGameOver -= HandleGameOverEvent;
    GemCatcher.OnGameWon -= HandleGameWonEvent;
    GemCatcher.OnGemCaught -= HandleGemCaught;
    GemCatcher.OnGemMissed -= HandleGemMissed;
    GemCatcher.OnBonusLifeAwarded -= HandleBonusLifeAwarded;
    PowerUpManager.OnActivated -= HandlePowerUpActivated;
    PowerUpManager.OnExpired -= HandlePowerUpExpired;
    PowerUpManager.OnShieldConsumed -= HandleShieldConsumed;
    ComboManager.OnComboChanged -= HandleComboChanged;
    ComboManager.OnComboTierUp -= HandleComboTierUp;
    ComboManager.OnComboBroken -= HandleComboBroken;
    GemCatcher.OnBombHit -= HandleBombHit;
    if (IAPManager.RemoveAdsPurchaseEnabled)
    {
      IAPManager.OnAdsRemoved -= HandleAdsRemoved;
    }
    AdsManager.OnRewardedAvailabilityChanged -= HandleRewardedAvailabilityChanged;
    AdsManager.OnPrivacyStateChanged -= HandlePrivacyStateChanged;
    AdsManager.OnPrivacyOptionsStateChanged -= HandlePrivacyOptionsStateChanged;

    if (objectPooler != null)
    {
      objectPooler.PlacementPhaseStarted -= OnPlacementPhaseStarted;
      objectPooler.PlacementTimerUpdated -= OnPlacementTimerUpdated;
      objectPooler.PlacementPhaseEnded -= OnPlacementPhaseEnded;
    }

    // Remove button listener
    if (restartButton != null)
    {
      restartButton.onClick.RemoveListener(RestartGame);
    }

    if (Instance == this) Instance = null;
  }

  // ----------------------------------------------------------------------
  // Combo HUD — next-tier progress under the score; visible at zero in Rush.
  // ----------------------------------------------------------------------

  void EnsureComboDisplay()
  {
    if (comboDisplayTmp != null || hudCanvas == null || UiRoot == null) return;

    GameObject go = new GameObject("ComboDisplay (auto)", typeof(RectTransform));
    go.transform.SetParent(UiRoot, false);
    comboDisplayRoot = go.GetComponent<RectTransform>();
    comboDisplayRoot.anchorMin = new Vector2(0.28f, 1f);
    comboDisplayRoot.anchorMax = new Vector2(0.72f, 1f);
    comboDisplayRoot.pivot = new Vector2(0.5f, 1f);
    // Keep streak feedback below the centered level meter.
    comboDisplayRoot.anchoredPosition = new Vector2(0f, -142f);
    comboDisplayRoot.sizeDelta = new Vector2(0f, 52f);

    comboDisplayTmp = go.AddComponent<TextMeshProUGUI>();
    comboDisplayTmp.alignment = TextAlignmentOptions.Top;
    comboDisplayTmp.fontSize = 48f;
    comboDisplayTmp.fontStyle = FontStyles.Bold;
    comboDisplayTmp.color = Color.white;
    comboDisplayTmp.text = string.Empty;
    comboDisplayTmp.raycastTarget = false;
    comboDisplayTmp.enableAutoSizing = true;
    comboDisplayTmp.fontSizeMin = 26f;
    comboDisplayTmp.fontSizeMax = 34f;
    GameTextStyle.Apply(comboDisplayTmp);

    GameObject track = new GameObject("NextTierProgress", typeof(RectTransform), typeof(Image));
    track.transform.SetParent(go.transform, false);
    RectTransform trackRect = track.GetComponent<RectTransform>();
    trackRect.anchorMin = new Vector2(0f, 0f);
    trackRect.anchorMax = new Vector2(1f, 0f);
    trackRect.pivot = new Vector2(0.5f, 1f);
    trackRect.sizeDelta = new Vector2(0f, 8f);
    trackRect.anchoredPosition = Vector2.zero;
    track.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.15f, 0.8f);
    track.GetComponent<Image>().raycastTarget = false;
    GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
    fill.transform.SetParent(track.transform, false);
    comboProgressFill = fill.GetComponent<RectTransform>();
    comboProgressFill.anchorMin = Vector2.zero;
    comboProgressFill.anchorMax = new Vector2(0f, 1f);
    comboProgressFill.offsetMin = Vector2.zero;
    comboProgressFill.offsetMax = Vector2.zero;
    comboProgressImage = fill.GetComponent<Image>();
    comboProgressImage.raycastTarget = false;
    lightningChargeTmp = ProgressText("LightningTimer", go.transform, "", 28f, new Color(0.55f, 0.9f, 1f));
    RectTransform chargeRect = lightningChargeTmp.rectTransform;
    chargeRect.anchorMin = new Vector2(0f, 0f);
    chargeRect.anchorMax = new Vector2(1f, 0f);
    chargeRect.pivot = new Vector2(0.5f, 1f);
    chargeRect.sizeDelta = new Vector2(0f, 40f);
    chargeRect.anchoredPosition = new Vector2(0f, -18f);
    lightningChargeTmp.alignment = TextAlignmentOptions.Top;
    go.SetActive(false);
  }

  void HandleComboChanged(int combo, float multiplier)
  {
    if (comboDisplayTmp == null) return;

    bool rush = GameState.UsesRushGameplay;
    comboDisplayRoot.gameObject.SetActive(GameState.IsPlaying && !GemCatcher.IsGameOver
        && (rush || combo > 0));
    int next = ComboManager.NextThreshold;
    comboDisplayTmp.text = ComboManager.IsGemRush
        ? $"{ComboManager.RushName}! ×{multiplier:0.#} · {combo}"
        : next > 0 ? $"×{multiplier:0.#} · {combo}/{next}"
        : $"×{multiplier:0.#} · {combo}";
    comboDisplayTmp.color = rush ? ComboManager.CatchColor : ColorForMultiplier(multiplier);
    if (comboProgressFill != null)
    {
      comboProgressFill.anchorMax = new Vector2(ComboManager.TierProgress, 1f);
      comboProgressImage.color = comboDisplayTmp.color;
    }

    // Quick scale pop on every catch — the ticker eases it back to 1.
    comboTargetScale = 1.18f;
  }

  void HandleComboTierUp(int combo, float newMultiplier)
  {
    // Bigger pop and a banner when the multiplier itself goes up.
    comboTierUpPending = true;
    Color color = GameState.UsesRushGameplay
        ? ComboManager.CatchColor : ColorForMultiplier(newMultiplier);
    SpawnBannerNotification(ComboManager.IsGemRush
        ? $"{ComboManager.RushName}! ×{newMultiplier:0.#}" : $"×{newMultiplier:0.#} STREAK!", color);
    GameObject catcher = CatcherManager.Instance?.CatcherInstance;
    if (catcher != null) CatchBurst.Spawn(catcher.transform.position, color);
  }

  void HandleComboBroken(int lostCombo, float lostMultiplier)
  {
    // Only show a "lost" banner for streaks the player actually invested in
    // (multiplier was active). Tiny 1- or 2-streaks just disappear silently
    // so a normal early-round miss doesn't get framed as a "loss".
    if (lostMultiplier > 1f)
    {
      SpawnBannerNotification(
          $"STREAK LOST  ×{lostMultiplier:0.#}",
          new Color(0.85f, 0.85f, 0.85f));
    }
  }

  void TickComboDisplay()
  {
    if (comboDisplayRoot == null) return;
    if (lightningChargeTmp != null)
    {
      ComboLightning charge = ComboLightning.Instance;
      lightningChargeTmp.text = charge != null && charge.Active
          ? $"{(charge.IsUltra ? "ULTRA RUSH" : "CHARGED")} · {Mathf.CeilToInt(charge.Remaining)}s" : "";
      if (charge != null && charge.Active) lightningChargeTmp.color = charge.ChargeColor;
    }
    if (!GameState.IsPlaying || GemCatcher.IsGameOver)
      comboDisplayRoot.gameObject.SetActive(false);

    // Pop on tier-up: oversize once, then ease back down.
    if (comboTierUpPending)
    {
      comboTargetScale = 1.4f;
      comboTierUpPending = false;
    }

    Vector3 current = comboDisplayRoot.localScale;
    Vector3 target = Vector3.one * comboTargetScale;
    comboDisplayRoot.localScale = Vector3.Lerp(current, target,
        Mathf.Clamp01(14f * Time.unscaledDeltaTime));

    // Ease the target itself back to 1 so the next pop has somewhere to go.
    comboTargetScale = Mathf.Lerp(comboTargetScale, 1f,
        Mathf.Clamp01(8f * Time.unscaledDeltaTime));
  }

  static Color ColorForMultiplier(float mult)
  {
    if (mult >= 5f) return new Color(1.00f, 0.30f, 0.35f); // bright red
    if (mult >= 3f) return new Color(1.00f, 0.55f, 0.25f); // orange
    if (mult >= 2f) return new Color(1.00f, 0.85f, 0.30f); // amber
    if (mult >= 1.5f) return new Color(1.00f, 1.00f, 0.55f); // pale yellow
    return Color.white;
  }

  // ----------------------------------------------------------------------
  // Special-gem reactions
  // ----------------------------------------------------------------------

  void HandleBombHit(Vector3 worldPosition)
  {
    SpawnFloatingText("BOOM!  -1 \u2665", new Color(1.00f, 0.35f, 0.30f), worldPosition);
    // Heavy red burst at the impact point.
    CatchBurst.Spawn(worldPosition, new Color(1.00f, 0.25f, 0.20f));
  }

}

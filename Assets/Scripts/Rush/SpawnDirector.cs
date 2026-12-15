using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Orchestrates Rush Mode spawning using the decision-first
/// <see cref="WaveGeneratorV2"/> pipeline. Manages wave memory,
/// seeded generation, and debug visualization.
/// </summary>
public class SpawnDirector : MonoBehaviour
{
    [Tooltip("Drag the RushConfig ScriptableObject here.")]
    public RushConfig config;

    public float CurrentFallSpeed { get; private set; }

    // ---- runtime state --------------------------------------------------
    private float roundStartTime;
    private FinishLine finishLine;
    private float nextWaveSpawnY;        // world-Y where the next wave starts
    private WaveDefinition activeWave;   // wave currently being materialized
    private DecisionPlan activePlan;     // plan for current wave
    private int activeRowIndex;          // next row to spawn in activeWave
    private float lastRowSpawnTime;

    // Wave generation state
    private WaveMemory waveMemory;
    private int runSeed;
    private int waveIndex;

    // Debug stats
    private int totalWavesGenerated;
    private int totalRejectedAttempts;
    private WaveDefinition lastSpawnedWave; // for Gizmo drawing
    private DecisionPlan lastSpawnedPlan;   // for Gizmo overlay
    private WaveGeneratorV2.GenerateResult lastResult; // for debug details
    private WaveDefinition.Row lastWaveFinalRow; // for cross-wave reachability
    private float activeTierPause; // current tier's wave pause
    private readonly RushConfig.DifficultyTier currentTier =
        new RushConfig.DifficultyTier();

    // Magnet power-up drop
    private float nextMagnetDropTime;
    private const float MagnetDropInterval = 45f;
    private GameObject magnetPrefab;
    private bool pendingMagnet;

    // Shield power-up drop
    private float nextShieldDropTime;
    private const float ShieldDropInterval = 45f;
    private GameObject shieldPrefab;
    private bool pendingShield;

    // Dice (swap) power-up drop
    private float nextDiceDropTime;
    private const float DiceDropInterval = 90f;
    private GameObject dicePrefab;
    private bool pendingDice;

    // MasterGem (invincibility) power-up drop
    private float nextMasterGemDropTime;
    private const float MasterGemDropInterval = 180f; // every 3 minutes
    private bool pendingMasterGem;

    // Tutorial intro
    private int tutorialCatchCount;
    private int tutorialWaveIndex; // Even waves move right; odd waves move left.
    private bool tutorialActive;
    private float tutorialWaveSpawnTime;
    private bool tutorialWaveInFlight;
    private TutorialOverlay tutorialOverlay;
    private const string TutorialCompletedKey = "TutorialCompleted";
    private const float TutorialFallSpeed = 1.8f;
    private bool firstRunWarmupActive;
    private const float FirstRunWarmupDuration = 60f;

    // Pool references (grabbed from ObjectPooler at Start)
    private ObjectPooler pooler;

    // Single rock pool (all same size).
    private List<GameObject> rockPool;
    private readonly List<GameObject> standaloneDrops = new List<GameObject>();

    // Pre-loaded rock prefabs.
    private GameObject[] rockPrefabs;
    private const int RockPoolSize = 30;

    void Start()
    {
        pooler = FindObjectOfType<ObjectPooler>();

        if (!GameState.UsesRushGameplay)
        {
            enabled = false;
            return;
        }

        if (config == null)
        {
            // Try loading a default from Resources.
            config = Resources.Load<RushConfig>("RushConfig");
        }

        if (config == null)
        {
            // Create a runtime default so Rush Mode works out of the box
            // before the user creates a ScriptableObject asset.
            config = ScriptableObject.CreateInstance<RushConfig>();
            Debug.Log("[SpawnDirector] Using default RushConfig (create Assets/Resources/RushConfig via Assets → Create → Gem Catch → Rush Config to customize).");
        }

        config.EvaluateTier(0f, currentTier);
        currentTier.fallSpeed = GameState.Mode == GameState.GameMode.Endless ? 2.4f : config.GetLevelFallSpeed(0, LevelManager.GetFinishLineScore(), LevelManager.SelectedLevel);
        CurrentFallSpeed = currentTier.fallSpeed;

        BuildRockPool();
        roundStartTime = Time.time;
        nextWaveSpawnY = ScreenPadding.WorldTop + 2f;

        // Initialize wave memory and seeded generation.
        waveMemory = new WaveMemory(6);
        runSeed = GameState.Mode == GameState.GameMode.Daily ? DailyChallenge.TodaySeed : System.Environment.TickCount;
        waveIndex = 0;

        // Load magnet prefab.
        magnetPrefab = Resources.Load<GameObject>("PowerUps/Magnet_V1_0");
        nextMagnetDropTime = MagnetDropInterval;

        // Load shield prefab.
        shieldPrefab = Resources.Load<GameObject>("PowerUps/Shield_V2_1");
        nextShieldDropTime = 40f;

        // Probability drive is available in every level, including Cave.
        dicePrefab = Resources.Load<GameObject>("PowerUps/Dice_V3_0");
        nextDiceDropTime = 60f;

        // MasterGem (invincibility) — only levels 3+.
        bool masterGemEnabled = LevelManager.SelectedLevel == LevelManager.LevelId.Space
                             || LevelManager.SelectedLevel == LevelManager.LevelId.Lava
                             || LevelManager.SelectedLevel == LevelManager.LevelId.Underwater
                             || LevelManager.SelectedLevel == LevelManager.LevelId.MoltenDepths
                             || LevelManager.SelectedLevel == LevelManager.LevelId.Snow
                             || LevelManager.SelectedLevel == LevelManager.LevelId.Desert
                             || LevelManager.SelectedLevel == LevelManager.LevelId.DiamondCave
                             || LevelManager.SelectedLevel == LevelManager.LevelId.BlackHole;
        if (!masterGemEnabled)
            nextMasterGemDropTime = float.MaxValue;
        else
            nextMasterGemDropTime = MasterGemDropInterval;

        if (config.logValidation)
            Debug.Log($"[SpawnDirector] Run seed: {runSeed}");

        // Tutorial intro — only on first-ever play.
        if (LevelManager.SelectedLevel == LevelManager.LevelId.Cave
            && PlayerPrefs.GetInt(TutorialCompletedKey, 0) == 0)
        {
            tutorialActive = true;
            firstRunWarmupActive = true;
            tutorialCatchCount = 0;
            tutorialWaveIndex = 0;
            tutorialWaveInFlight = false;
            tutorialWaveSpawnTime = Time.time + 1.5f; // short delay before first tutorial wave
            CurrentFallSpeed = TutorialFallSpeed;

            // Create the arrow overlay.
            GameObject overlayGo = new GameObject("TutorialOverlay", typeof(TutorialOverlay));
            tutorialOverlay = overlayGo.GetComponent<TutorialOverlay>();
        }
    }

    void BuildRockPool()
    {
        rockPool = new List<GameObject>();

        // Load specific rock prefabs.
        var loaded = new List<GameObject>();
        GameObject r1 = Resources.Load<GameObject>("Rocks/Rock1B");
        GameObject r5 = Resources.Load<GameObject>("Rocks/Rock5B");
        if (r1 != null) loaded.Add(r1);
        if (r5 != null) loaded.Add(r5);
        rockPrefabs = loaded.ToArray();
        if (rockPrefabs.Length == 0)
        {
            Debug.LogWarning("[SpawnDirector] No rock prefabs in Resources/Rocks/.");
            return;
        }

        RushConfig.HazardSize size = config.rockSize;

        for (int i = 0; i < RockPoolSize; i++)
        {
            GameObject prefab = rockPrefabs[i % rockPrefabs.Length];
            GameObject obj = Instantiate(prefab);
            obj.name = $"Rock_{i}";
            obj.SetActive(false);

            obj.transform.localScale = Vector3.one * size.scale;

            FallingObject fo = obj.GetComponent<FallingObject>();
            if (fo == null) fo = obj.AddComponent<FallingObject>();
            fo.SetHazard(true);

            // Strip all existing colliders from prefab.
            foreach (Collider c in obj.GetComponentsInChildren<Collider>())
                Object.Destroy(c);

            Rigidbody prefabRb = obj.GetComponent<Rigidbody>();
            if (prefabRb != null) Object.Destroy(prefabRb);

            SphereCollider sc = obj.AddComponent<SphereCollider>();
            sc.radius = size.colliderRadius;
            sc.isTrigger = true;

            rockPool.Add(obj);
        }

        Debug.Log($"[SpawnDirector] Built rock pool: {rockPool.Count} instances, scale={size.scale}");
    }

    void Update()
    {
        if (!GameState.IsPlaying || GemCatcher.IsGameOver || Time.timeScale <= 0f) return;

        if (pooler != null && pooler.DailyLimitReached) return;

        // --- Tutorial phase: scripted intro waves before normal gameplay ---
        if (tutorialActive)
        {
            UpdateTutorial();
            return; // skip normal wave generation during tutorial
        }

        if (RoundManager.Instance != null && RoundManager.Instance.HasReachedLevelGoal)
        {
            RevealFinishLine();
            return; // Existing objects keep falling, but no new waves appear past the finish.
        }

        float elapsed = Time.time - roundStartTime;
        float difficultyElapsed = firstRunWarmupActive
            ? Mathf.Max(0f, elapsed - FirstRunWarmupDuration)
            : elapsed;
        config.EvaluateTier(difficultyElapsed, currentTier);
        ApplyFirstRunWarmup(elapsed, currentTier);
        // Pattern variety still follows its existing curve; speed only follows points.
        if (GameState.Mode == GameState.GameMode.Endless)
            currentTier.fallSpeed = Mathf.Min(9f, 2.4f + difficultyElapsed / 45f * 0.5f);
        else
            currentTier.fallSpeed = config.GetLevelFallSpeed(GemCatcher.Score,
                LevelManager.GetFinishLineScore(), LevelManager.SelectedLevel);
        ApplyScoreSpeed(currentTier.fallSpeed);
        RushConfig.DifficultyTier tier = currentTier;

        // Mark power-ups as pending when timers elapse.
        // They'll replace the next gem slot in the wave grid.
        if (elapsed >= nextMagnetDropTime)
        {
            nextMagnetDropTime = elapsed + MagnetDropInterval;
            pendingMagnet = true;
        }
        if (elapsed >= nextShieldDropTime)
        {
            nextShieldDropTime = elapsed + ShieldDropInterval;
            pendingShield = true;
        }
        if (elapsed >= nextDiceDropTime)
        {
            nextDiceDropTime = elapsed + DiceDropInterval;
            pendingDice = true;
        }

        if (elapsed >= nextMasterGemDropTime)
        {
            nextMasterGemDropTime = elapsed + MasterGemDropInterval;
            pendingMasterGem = true;
        }

        // If no active wave, generate a new one.
        if (activeWave == null)
        {
            var result = WaveGeneratorV2.Generate(
                config, tier, GetPlayAreaLeft(), GetPlayAreaRight(),
                waveMemory, lastWaveFinalRow, runSeed, waveIndex);

            activeWave = result.wave;
            activePlan = result.plan;
            activeWave.fallSpeed = tier.fallSpeed;
            CurrentFallSpeed = activeWave.fallSpeed;
            activeTierPause = tier.wavePauseOverride;
            activeRowIndex = 0;
            lastRowSpawnTime = Time.time;
            lastSpawnedWave = activeWave;
            lastSpawnedPlan = activePlan;
            lastResult = result;
            totalWavesGenerated++;
            totalRejectedAttempts += result.candidatesRejected;
            waveIndex++;

            // Track final row for cross-wave validation.
            if (activeWave.rows.Count > 0)
                lastWaveFinalRow = activeWave.rows[activeWave.rows.Count - 1];

            if (config.logValidation)
            {
                Debug.Log($"[SpawnDirector] Wave #{totalWavesGenerated}: {activeWave.archetypeName}, " +
                          $"{activeWave.rows.Count} rows, speed={tier.fallSpeed:F1}, " +
                          $"interest={result.interestScore:F1}, candidates={result.candidatesGenerated}, " +
                          $"rejected={result.candidatesRejected}, seed={result.plan?.seed}");
                if (result.scoreBreakdown != null)
                    Debug.Log($"  Score: {result.scoreBreakdown}");
            }
        }

        // Spawn rows on a timed cadence based on fall speed and row spacing.
        if (activeRowIndex < activeWave.rows.Count)
        {
            float timeBetweenRows = config.rowSpacing / activeWave.fallSpeed;
            if (Time.time - lastRowSpawnTime >= timeBetweenRows || activeRowIndex == 0)
            {
                SpawnRow(activeWave.rows[activeRowIndex], activeWave.fallSpeed);
                activeRowIndex++;
                lastRowSpawnTime = Time.time;
            }
        }
        else
        {
            // Wave is fully spawned. Wait for the wave pause before generating the next.
            float effectivePause = activeTierPause > 0f ? activeTierPause : config.wavePause;
            float pauseTime = effectivePause / activeWave.fallSpeed;
            if (Time.time - lastRowSpawnTime >= pauseTime)
            {
                activeWave = null;
            }
        }
    }

    private void ApplyScoreSpeed(float speed)
    {
        if (Mathf.Approximately(CurrentFallSpeed, speed)) return;
        CurrentFallSpeed = speed;
        if (activeWave != null) activeWave.fallSpeed = speed;
        // Apply each milestone to the whole playfield immediately, rather than
        // mixing old and new wave speeds until the old objects disappear.
        foreach (FallingObject falling in FallingObject.ActiveInstances)
            if (falling != null && falling.gameObject.activeInHierarchy)
                falling.UpdateFallSpeed(speed);
    }

    private void RevealFinishLine()
    {
        if (finishLine != null || RoundManager.Instance.HasCompletedLevel) return;
        // The 100% score step sets the finish speed, without a separate speed jump.
        CurrentFallSpeed = config.GetLevelFallSpeed(GemCatcher.Score,
            LevelManager.GetFinishLineScore(), LevelManager.SelectedLevel);
        float y = ScreenPadding.WorldTop + 2f;
        foreach (FallingObject falling in FallingObject.ActiveInstances)
        {
            if (falling == null || !falling.gameObject.activeInHierarchy) continue;
            y = Mathf.Max(y, falling.transform.position.y + config.rowSpacing);
            falling.UpdateFallSpeed(CurrentFallSpeed);
        }
        finishLine = FinishLine.Create(y, CurrentFallSpeed, LevelManager.GetNextLevel());
    }

    public void ClearActiveRushObjects()
    {
        if (finishLine != null) Destroy(finishLine.gameObject);
        finishLine = null; // A rewarded continue can reveal it again if the goal was reached.
        if (rockPool != null)
        {
            for (int i = 0; i < rockPool.Count; i++)
            {
                if (rockPool[i] != null && rockPool[i].activeSelf)
                {
                    rockPool[i].SetActive(false);
                }
            }
        }

        for (int i = standaloneDrops.Count - 1; i >= 0; i--)
        {
            GameObject drop = standaloneDrops[i];
            if (drop == null) continue;
            drop.SetActive(false);
            Destroy(drop);
        }
        standaloneDrops.Clear();
    }

    private void ApplyFirstRunWarmup(
        float elapsed,
        RushConfig.DifficultyTier tier)
    {
        if (!firstRunWarmupActive || elapsed >= FirstRunWarmupDuration) return;

        float t = Mathf.SmoothStep(
            0f,
            1f,
            Mathf.Clamp01(elapsed / FirstRunWarmupDuration));
        tier.maxRows = Mathf.RoundToInt(Mathf.Lerp(2f, tier.maxRows, t));
        tier.safeCorridorFraction =
            Mathf.Lerp(0.65f, tier.safeCorridorFraction, t);
        tier.complexPatternWeight *= t;
        tier.poisonGemChance = 0f;
        tier.wavePauseOverride =
            Mathf.Lerp(4f, Mathf.Max(3f, tier.wavePauseOverride), t);
    }

    void SpawnRow(WaveDefinition.Row row, float fallSpeed)
    {
        float spawnY = ScreenPadding.WorldTop + 1.5f;

        bool swapped = PowerUpManager.SwapActive;

        foreach (WaveDefinition.Slot slot in row.slots)
        {
            switch (slot.type)
            {
                case WaveDefinition.SlotType.Hazard:
                    if (swapped)
                        SpawnSwappedGemAt(slot.x, spawnY, fallSpeed);
                    else
                        SpawnHazardAt(slot.x, spawnY, fallSpeed, slot.hazardSizeIndex);
                    break;
                case WaveDefinition.SlotType.Gem:
                    if (swapped)
                        SpawnHazardAt(slot.x, spawnY, fallSpeed, 0);
                    else
                        SpawnGemAt(slot.x, spawnY, fallSpeed);
                    break;
                case WaveDefinition.SlotType.PoisonGem:
                    if (swapped)
                        SpawnHazardAt(slot.x, spawnY, fallSpeed, 0);
                    else
                        SpawnPoisonGemAt(slot.x, spawnY, fallSpeed);
                    break;
            }
        }

        // Debug visualization
        if (config.debugVisualization)
        {
            // Draw safe corridor in Scene view.
            Debug.DrawLine(
                new Vector3(row.safeMinX, spawnY, 0f),
                new Vector3(row.safeMaxX, spawnY, 0f),
                Color.green, 3f);
        }
    }

    void SpawnHazardAt(
        float x,
        float y,
        float fallSpeed,
        int sizeIdx,
        bool trainingHazard = false)
    {
        if (rockPool == null) return;

        GameObject obj = GetInactive(rockPool);
        if (obj == null) return;

        obj.transform.position = new Vector3(x, y, 0f);
        obj.transform.rotation = Quaternion.identity;
        FallingObject fo = obj.GetComponent<FallingObject>();
        if (fo != null)
        {
            fo.ResetObject();
            fo.SetHazard(true);
            fo.SetTrainingHazard(trainingHazard);
            fo.verticalOnly = true;
            fo.horizontalSpeed = 0f;
            fo.fallSpeed = fallSpeed;
            fo.InitializeMovement(fallSpeed);
        }
        obj.SetActive(true);
    }

    void SpawnGemAt(float x, float y, float fallSpeed)
    {
        // If a power-up is pending, replace this gem slot with it.
        if (pendingMagnet)
        {
            pendingMagnet = false;
            SpawnMagnetPowerUp(x, y, fallSpeed);
            return;
        }
        if (pendingShield)
        {
            pendingShield = false;
            SpawnShieldPowerUp(x, y, fallSpeed);
            return;
        }
        if (pendingDice)
        {
            pendingDice = false;
            SpawnDicePowerUp(x, y, fallSpeed);
            return;
        }
        if (pendingMasterGem)
        {
            pendingMasterGem = false;
            SpawnMasterGemPowerUp(x, y, fallSpeed);
            return;
        }
        if (pooler == null) return;
        pooler.SpawnRushGemAt(x, y, fallSpeed, currentTier.redGemChance);
    }

    void SpawnPoisonGemAt(float x, float y, float fallSpeed)
    {
        if (pooler == null) return;
        pooler.SpawnRushPoisonGemAt(x, y, fallSpeed);
    }

    GameObject GetInactive(List<GameObject> pool)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (!pool[i].activeInHierarchy) return pool[i];
        }
        return null;
    }

    float GetPlayAreaLeft() => ScreenPadding.WorldLeft + 0.3f;
    float GetPlayAreaRight() => ScreenPadding.WorldRight - 0.3f;

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        if (config == null || !config.debugVisualization) return;
        if (lastSpawnedWave == null) return;

        float spawnY = ScreenPadding.WorldTop + 1.5f;

        for (int i = 0; i < lastSpawnedWave.rows.Count; i++)
        {
            var row = lastSpawnedWave.rows[i];
            float y = spawnY - row.yOffset;

            // Draw safe corridor in green.
            Gizmos.color = new Color(0f, 1f, 0f, 0.3f);
            float corridorCenter = (row.safeMinX + row.safeMaxX) * 0.5f;
            float corridorWidth = row.SafeWidth;
            Gizmos.DrawCube(new Vector3(corridorCenter, y, 0f), new Vector3(corridorWidth, 0.15f, 0.1f));

            // Draw slots.
            foreach (var slot in row.slots)
            {
                if (slot.type == WaveDefinition.SlotType.Hazard)
                {
                    Gizmos.color = new Color(1f, 0f, 0f, 0.25f);
                    Gizmos.DrawWireCube(new Vector3(slot.x, y, 0f), new Vector3(slot.width, 0.3f, 0.1f));
                }
                else if (slot.type == WaveDefinition.SlotType.Gem)
                {
                    Gizmos.color = Color.cyan;
                    Gizmos.DrawWireSphere(new Vector3(slot.x, y, 0f), 0.12f);
                }
                else if (slot.type == WaveDefinition.SlotType.PoisonGem)
                {
                    Gizmos.color = new Color(0.6f, 0f, 0.8f, 0.8f);
                    Gizmos.DrawWireSphere(new Vector3(slot.x, y, 0f), 0.12f);
                }
            }
        }

        // Draw route paths if available.
        if (lastSpawnedPlan?.routes != null)
        {
            foreach (var route in lastSpawnedPlan.routes.routes)
            {
                if (route.columns == null || route.columns.Length < 2) continue;

                Gizmos.color = route.isSafe
                    ? new Color(0f, 1f, 0f, 0.6f)
                    : new Color(1f, 1f, 0f, 0.6f);

                for (int i = 0; i < route.columns.Length - 1; i++)
                {
                    if (i >= lastSpawnedWave.rows.Count - 1) break;
                    float y1 = spawnY - lastSpawnedWave.rows[i].yOffset;
                    float y2 = spawnY - lastSpawnedWave.rows[i + 1].yOffset;
                    float x1 = RushColumns.GetColumnX(route.columns[i]);
                    float x2 = RushColumns.GetColumnX(route.columns[i + 1]);
                    Gizmos.DrawLine(new Vector3(x1, y1, 0f), new Vector3(x2, y2, 0f));
                }
            }
        }

        // Display stats.
        string label = $"Wave #{totalWavesGenerated}: {lastSpawnedWave.archetypeName}\n" +
                       $"Rejects: {totalRejectedAttempts}";
        if (lastResult != null)
        {
            label += $"\nInterest: {lastResult.interestScore:F1}";
            if (lastResult.scoreBreakdown != null)
                label += $"\n{lastResult.scoreBreakdown}";
        }
        if (lastSpawnedPlan != null)
            label += $"\nSeed: {lastSpawnedPlan.seed}";

        UnityEditor.Handles.Label(
            new Vector3(GetPlayAreaLeft(), spawnY + 1f, 0f), label);
    }
#endif

    void SpawnMagnetPowerUp(float x, float y, float fallSpeed)
    {
        if (magnetPrefab == null)
        {
            Debug.LogWarning("[SpawnDirector] Magnet prefab not loaded!");
            return;
        }

        GameObject obj = Instantiate(magnetPrefab);
        obj.transform.position = new Vector3(x, y, 0f);
        obj.transform.localScale = Vector3.one * 1.15f;

        FallingObject fo = obj.GetComponent<FallingObject>();
        if (fo == null) fo = obj.AddComponent<FallingObject>();
        fo.ResetObject();
        fo.verticalOnly = true;
        fo.horizontalSpeed = 0f;
        fo.fallSpeed = fallSpeed;
        fo.InitializeMovement(fallSpeed);
        fo.isRushMagnet = true;

        var spinner = obj.AddComponent<SimpleSpinner>();
        spinner.speed = new Vector3(0f, 120f, 30f);

        if (obj.GetComponent<Collider>() == null)
        {
            SphereCollider sc = obj.AddComponent<SphereCollider>();
            sc.radius = 0.5f;
            sc.isTrigger = true;
        }

        // Blue glow via MaterialPropertyBlock on all renderers.
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        foreach (Renderer r in renderers)
        {
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", new Color(0.3f, 0.5f, 1f));
            mpb.SetColor("_EmissionColor", new Color(0.2f, 0.4f, 1f) * 2f);
            r.SetPropertyBlock(mpb);
        }

        obj.SetActive(true);
        standaloneDrops.Add(obj);

        if (config.logValidation)
            Debug.Log($"[SpawnDirector] Magnet power-up spawned at ({x:F2}, {y:F2})");
    }

    void SpawnShieldPowerUp(float x, float y, float fallSpeed)
    {
        if (shieldPrefab == null)
        {
            Debug.LogWarning("[SpawnDirector] Shield prefab not loaded!");
            return;
        }

        GameObject obj = Instantiate(shieldPrefab);
        obj.transform.position = new Vector3(x, y, 0f);
        obj.transform.localScale = Vector3.one * 1.725f;

        FallingObject fo = obj.GetComponent<FallingObject>();
        if (fo == null) fo = obj.AddComponent<FallingObject>();
        fo.ResetObject();
        fo.verticalOnly = true;
        fo.horizontalSpeed = 0f;
        fo.fallSpeed = fallSpeed;
        fo.InitializeMovement(fallSpeed);
        fo.isRushShield = true;

        var spinner = obj.AddComponent<SimpleSpinner>();
        spinner.speed = new Vector3(0f, 120f, 30f);

        if (obj.GetComponent<Collider>() == null)
        {
            SphereCollider sc = obj.AddComponent<SphereCollider>();
            sc.radius = 0.5f;
            sc.isTrigger = true;
        }

        // Golden glow via GemGlowVolume (same system gems use).
        var glow = obj.AddComponent<GemGlowVolume>();
        glow.glowColor = new Color(1f, 0.84f, 0f, 1f);
        glow.glowAlpha = 0.9f;
        glow.glowRadius = 1.5f;

        obj.SetActive(true);
        standaloneDrops.Add(obj);

        if (config.logValidation)
            Debug.Log($"[SpawnDirector] Shield power-up spawned at ({x:F2}, {y:F2})");
    }

    /// <summary>
    /// Spawn a gem using the upgrade type for the current level (used during swap).
    /// Always spawns the upgrade gem regardless of redGemChance.
    /// </summary>
    void SpawnSwappedGemAt(float x, float y, float fallSpeed)
    {
        if (pooler == null) return;
        // Force upgrade gem by passing redGemChance=1 (100% upgrade).
        pooler.SpawnRushGemAt(x, y, fallSpeed, 1f);
    }

    void SpawnDicePowerUp(float x, float y, float fallSpeed)
    {
        if (dicePrefab == null)
        {
            Debug.LogWarning("[SpawnDirector] Dice prefab not loaded!");
            return;
        }

        GameObject obj = Instantiate(dicePrefab);
        obj.transform.position = new Vector3(x, y, 0f);
        obj.transform.localScale = Vector3.one * 1.15f;

        FallingObject fo = obj.GetComponent<FallingObject>();
        if (fo == null) fo = obj.AddComponent<FallingObject>();
        fo.ResetObject();
        fo.verticalOnly = true;
        fo.horizontalSpeed = 0f;
        fo.fallSpeed = fallSpeed;
        fo.InitializeMovement(fallSpeed);
        fo.isRushDice = true;

        var spinner = obj.AddComponent<SimpleSpinner>();
        spinner.speed = new Vector3(0f, 120f, 30f);

        if (obj.GetComponent<Collider>() == null)
        {
            SphereCollider sc = obj.AddComponent<SphereCollider>();
            sc.radius = 0.5f;
            sc.isTrigger = true;
        }

        // Black Hole dice telegraph their enhanced duration with red lightning.
        bool enhanced = LevelManager.SelectedLevel == LevelManager.LevelId.BlackHole;
        if (enhanced) obj.AddComponent<DiceLightning>();
        var glow = obj.AddComponent<GemGlowVolume>();
        glow.glowColor = enhanced ? ComboManager.UltraRushColor : new Color(0.2f, 0.5f, 1f, 1f);
        glow.glowAlpha = 0.9f;
        glow.glowRadius = 1.5f;

        obj.SetActive(true);
        standaloneDrops.Add(obj);

        if (config.logValidation)
            Debug.Log($"[SpawnDirector] Dice (swap) power-up spawned at ({x:F2}, {y:F2})");
    }

    void SpawnMasterGemPowerUp(float x, float y, float fallSpeed)
    {
        GameObject masterPrefab = Resources.Load<GameObject>("Gems/MasterGem");
        if (masterPrefab == null)
        {
            Debug.LogWarning("[SpawnDirector] MasterGem prefab not loaded!");
            return;
        }

        GameObject obj = Instantiate(masterPrefab);
        obj.transform.position = new Vector3(x, y, 0f);
        obj.transform.localScale = Vector3.one * 4f;

        // Center all child meshes so rotation doesn't orbit them off-screen.
        foreach (Transform child in obj.transform)
        {
            child.localPosition = Vector3.zero;
        }

        FallingObject fo = obj.GetComponent<FallingObject>();
        if (fo == null) fo = obj.AddComponent<FallingObject>();
        fo.ResetObject();
        fo.verticalOnly = true;
        fo.horizontalSpeed = 0f;
        fo.fallSpeed = fallSpeed;
        fo.InitializeMovement(fallSpeed);
        fo.isRushMasterGem = true;

        var spinner = obj.AddComponent<SimpleSpinner>();
        spinner.speed = new Vector3(0f, 90f, 0f);

        // White glow aura.
        var glow = obj.AddComponent<GemGlowVolume>();
        glow.glowColor = Color.white;
        glow.glowAlpha = 0.9f;
        glow.glowRadius = 2f;

        obj.SetActive(true);
        standaloneDrops.Add(obj);

        if (config.logValidation)
            Debug.Log($"[SpawnDirector] MasterGem (invincibility) spawned at ({x:F2}, {y:F2})");
    }

    // ─── Tutorial intro ─────────────────────────────────────────────────

    private GameObject tutorialGem; // track the gem so we know when it's caught
    private int tutorialScoreBefore; // score before tutorial wave spawned

    /// <summary>
    /// Called each frame during tutorial. Spawns scripted rock walls with a
    /// gap and a gem, alternates the prompted side, and counts successful catches.
    /// </summary>
    void UpdateTutorial()
    {
        // Check if the tutorial gem has been deactivated (caught or missed).
        if (tutorialWaveInFlight && tutorialGem != null && !tutorialGem.activeInHierarchy)
        {
            int currentScore = RoundManager.Instance != null ? RoundManager.Instance.Score : 0;
            bool wasCaught = currentScore > tutorialScoreBefore;

            if (wasCaught)
            {
                // Complete the tutorial after two successful catches. Wave
                // direction advances independently so misses still alternate.
                tutorialWaveInFlight = false;
                if (tutorialOverlay != null) tutorialOverlay.HideArrows();
                tutorialCatchCount++;
                ShowTutorialCatchFeedback();
                if (tutorialCatchCount >= 2)
                {
                    // Tutorial complete.
                    tutorialActive = false;
                    PlayerPrefs.SetInt(TutorialCompletedKey, 1);
                    PlayerPrefs.Save();
                    if (tutorialOverlay != null)
                    {
                        Destroy(tutorialOverlay.gameObject);
                        tutorialOverlay = null;
                    }
                    // Reset round timer so power-up timers start from now.
                    roundStartTime = Time.time;
                    Debug.Log("[SpawnDirector] Tutorial complete, starting normal gameplay.");
                    return;
                }
                // Pause before next tutorial wave.
                tutorialWaveSpawnTime = Time.time + 2f;
            }
            else
            {
                // A miss does not count, but the next wave still switches sides.
                tutorialWaveInFlight = false;
                if (tutorialOverlay != null) tutorialOverlay.HideArrows();
                tutorialWaveSpawnTime = Time.time + 1.5f;
            }
        }

        // Spawn next tutorial wave when timer elapses.
        if (!tutorialWaveInFlight && Time.time >= tutorialWaveSpawnTime)
        {
            SpawnTutorialWave(tutorialWaveIndex);
            tutorialWaveIndex++;
            tutorialWaveInFlight = true;
        }
    }

    void ShowTutorialCatchFeedback()
    {
        if (UIManager.Instance == null) return;

        bool tutorialComplete = tutorialCatchCount >= 2;
        UIManager.Instance.SpawnBannerNotification(
            tutorialComplete
                ? "AWESOME! YOU'RE READY!"
                : "GREAT CATCH! ONE MORE!",
            tutorialComplete
                ? new Color(1f, 0.85f, 0.25f)
                : new Color(0.30f, 0.90f, 0.40f));
    }

    /// <summary>
    /// Spawns a wall of rocks with a gap on the specified side, plus a gem
    /// in the gap. Consecutive waves alternate between the right and left.
    /// </summary>
    void SpawnTutorialWave(int waveIndex)
    {
        float left = GetPlayAreaLeft();
        float right = GetPlayAreaRight();
        float width = right - left;
        float spawnY = ScreenPadding.WorldTop + 1.5f;
        float fallSpeed = TutorialFallSpeed;

        bool moveRight = waveIndex % 2 == 0;

        // Alternate the gap between the far right and far left.
        float gapCenter, gapWidth;
        gapWidth = width * 0.4f;
        if (moveRight)
            gapCenter = right - gapWidth * 0.5f; // far right
        else
            gapCenter = left + gapWidth * 0.5f;  // far left

        float gapLeft = gapCenter - gapWidth * 0.5f;
        float gapRight = gapCenter + gapWidth * 0.5f;

        // Spawn rocks across the screen, skipping the gap area.
        float rockSpacing = 1.2f; // spacing between rock centers
        for (float x = left; x <= right; x += rockSpacing)
        {
            if (x >= gapLeft && x <= gapRight)
                continue; // skip the gap
            SpawnHazardAt(x, spawnY, fallSpeed, 0, trainingHazard: true);
        }

        // Spawn a gem in the center of the gap.
        if (pooler != null)
            pooler.SpawnRushGemAt(gapCenter, spawnY, fallSpeed, 0f);

        // Track the gem so we know when it's caught.
        if (pooler != null && pooler.CurrentActiveGem != null)
            tutorialGem = pooler.CurrentActiveGem;

        tutorialScoreBefore = RoundManager.Instance != null ? RoundManager.Instance.Score : 0;

        // Show directional arrows.
        int arrowDir = moveRight ? 1 : -1;
        if (tutorialOverlay != null)
            tutorialOverlay.ShowArrows(arrowDir);

        Debug.Log(
            $"[SpawnDirector] Tutorial wave {waveIndex}: gap at x={gapCenter:F1}, "
            + $"arrows={arrowDir}, catches={tutorialCatchCount}/2");
    }

    void OnDestroy()
    {
        if (tutorialOverlay != null)
            Destroy(tutorialOverlay.gameObject);

        if (rockPool != null)
        {
            foreach (GameObject obj in rockPool)
            {
                if (obj != null) Destroy(obj);
            }
        }
    }
}

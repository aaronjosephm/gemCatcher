using UnityEngine;

/// <summary>
/// Centralized catch detection running on the catcher. Each frame, checks all
/// active FallingObjects against the catcher's bounds. Replaces the old per-gem
/// GemCatcher.Update() approach with a single check point on the catcher side.
///
/// <para>Uses direct transform-based bounds checking (identical math to the
/// original) rather than Unity's physics system, since gem prefabs may not have
/// physics colliders configured for overlap queries.</para>
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class CatchZone : MonoBehaviour
{
    private BoxCollider catcherCollider;

    // Invincibility after hazard hit
    private bool isInvincible = false;
    private float invincibilityTimer = 0f;
    private const float InvincibilityDuration = 3f;
    private Renderer[] catcherRenderers;
    private float flashTimer = 0f;

    // ProcessCatch can deactivate one or every falling object, which mutates
    // FallingObject.ActiveInstances through OnDisable. Keep iteration stable
    // without allocating a new collection every frame.
    private readonly System.Collections.Generic.List<FallingObject> catchCandidates =
        new System.Collections.Generic.List<FallingObject>(32);

    // Shield grace: blocks rocks but still allows gem catching
    private bool isShieldGrace = false;
    private float shieldGraceTimer = 0f;
    private const float ShieldGraceDuration = 2f;

    void Awake()
    {
        catcherCollider = GetComponent<BoxCollider>();
    }

    void Start()
    {
        catcherRenderers = GetComponentsInChildren<Renderer>(true);
    }

    void Update()
    {
        // Bounds checks still run at timeScale zero unless explicitly suspended.
        if (Time.timeScale <= 0f || (!GameState.IsPlaying && !GameState.IsTutorial)) return;
        if (RoundManager.Instance != null && RoundManager.Instance.IsGameOver) return;

        if (isInvincible)
        {
            invincibilityTimer -= Time.deltaTime;
            if (invincibilityTimer <= 0f)
            {
                EndInvincibility();
            }
            else
            {
                UpdateFlash();
            }
        }

        if (isShieldGrace)
        {
            shieldGraceTimer -= Time.deltaTime;
            if (shieldGraceTimer <= 0f)
                isShieldGrace = false;
        }

        catchCandidates.Clear();
        catchCandidates.AddRange(FallingObject.ActiveInstances);

        Vector3 catcherCenter = transform.TransformPoint(catcherCollider.center);
        Vector3 catcherSize = Vector3.Scale(catcherCollider.size, transform.lossyScale);

        for (int i = catchCandidates.Count - 1; i >= 0; i--)
        {
            FallingObject fo = catchCandidates[i];
            if (fo == null || !fo.gameObject.activeInHierarchy) continue;

            if (IsWithinBounds(fo, catcherCenter, catcherSize))
            {
                ProcessCatch(fo, IsCentered(fo.transform.position.x - catcherCenter.x, catcherSize.x));
            }
        }
    }

    private bool IsWithinBounds(FallingObject fo, Vector3 catcherCenter, Vector3 catcherSize)
    {
        Vector3 gemPosition = fo.transform.position;

        float gemRadius = fo.CatchRadius;

        bool withinX = Mathf.Abs(gemPosition.x - catcherCenter.x) <= (catcherSize.x / 2 + gemRadius);
        bool withinY = Mathf.Abs(gemPosition.y - catcherCenter.y) <= (catcherSize.y / 2 + gemRadius);
        bool withinZ = Mathf.Abs(gemPosition.z - catcherCenter.z) <= (catcherSize.z / 2 + gemRadius);

        return withinX && withinY && withinZ;
    }

    public bool CanLightningCatch(FallingObject fo)
    {
        return !isInvincible && fo != null && fo.gameObject.activeInHierarchy
            && !fo.isHazard && !fo.isPoisonGem && !fo.isPowerUp
            && !fo.isRushHeart && !fo.isRushMagnet && !fo.isRushShield
            && !fo.isRushDice && !fo.isRushMasterGem
            && fo.specialType != SpecialGemType.Bomb
            && fo.specialType != SpecialGemType.MasterGem;
    }

    public bool TryLightningCatch(FallingObject fo)
    {
        if (!GameState.IsPlaying || Time.timeScale <= 0f
            || RoundManager.Instance == null || RoundManager.Instance.IsGameOver
            || RoundManager.Instance.HasCompletedLevel || !CanLightningCatch(fo)) return false;
        ProcessCatch(fo, null);
        return !fo.gameObject.activeSelf;
    }

    // Use the gem pivot, so larger gems do not get a wider target.
    public static bool IsCentered(float horizontalOffset, float width)
        => width > 0f && Mathf.Abs(horizontalOffset) <= width * .15f;

    private void ProcessCatch(FallingObject fo, bool? centered)
    {
        if (!fo.gameObject.activeInHierarchy) return;

        RoundManager rm = RoundManager.Instance;
        if (rm == null || rm.IsGameOver || rm.HasCompletedLevel) return;

        Vector3 catchPosition = fo.transform.position;

        // Hazards (rocks) hurt — same as bombs.
        if (fo.isHazard)
        {
            if (fo.isTrainingHazard)
            {
                fo.gameObject.SetActive(false);
                return;
            }

            // MasterGem invincibility: catch rocks for points.
            if (PowerUpManager.InvincibilityActive)
            {
                int beforeRock = rm.Score;
                rm.AddScore(50);
                UIManager.Instance?.SpawnFloatingText($"+{rm.Score - beforeRock}", new Color(1f, 0.85f, 0.2f), catchPosition);
                CatchBurst.Spawn(catchPosition, new Color(0.6f, 0.6f, 0.6f));
                if (SoundManager.Instance != null)
                    SoundManager.Instance.PlayWithPitch("RockBreak", 1f);
                fo.gameObject.SetActive(false);
                return;
            }
            if (isInvincible || isShieldGrace)
            {
                fo.gameObject.SetActive(false);
                return;
            }
            bool shielded = ApplyBombHit(catchPosition);
            fo.gameObject.SetActive(false);
            if (shielded)
                StartShieldGrace();
            else
                StartInvincibility();
            return;
        }

        // Poison gems look like gems but cost a life (disabled in Rush Mode).
        if (fo.isPoisonGem && !GameState.UsesRushGameplay)
        {
            if (isInvincible || isShieldGrace)
            {
                fo.gameObject.SetActive(false);
                return;
            }
            bool shielded = ApplyBombHit(catchPosition);
            fo.gameObject.SetActive(false);
            if (shielded)
                StartShieldGrace();
            else
                StartInvincibility();
            return;
        }

        // During invincibility, no points or catches.
        if (isInvincible)
        {
            fo.gameObject.SetActive(false);
            return;
        }

        // Rush Mode heart gem — awards life if missing one, otherwise 100 points.
        if (fo.isRushHeart)
        {
            RoundManager rm2 = RoundManager.Instance;
            if (rm2 != null)
            {
                if (rm2.Lives < RoundManager.EffectiveMaxLives)
                {
                    rm2.AddLives(1);
                }
                else
                {
                    int beforeHeart = rm2.Score;
                    rm2.AddScore(100);
                    rm2.NotifyGemCaught(rm2.Score - beforeHeart, catchPosition);
                }
            }
            PlayCatchEffect(fo);
            if (SoundManager.Instance != null)
                SoundManager.Instance.PlayWithPitch("GemCaught", 1.5f);
            fo.gameObject.SetActive(false);
            return;
        }

        // Rush Mode magnet power-up pickup.
        if (fo.isRushMagnet)
        {
            PowerUpManager.Activate(PowerUpType.Magnet);
            PlayCatchEffect(fo);
            if (SoundManager.Instance != null)
                SoundManager.Instance.Play("MagnetOn");
            fo.gameObject.SetActive(false);
            return;
        }

        // Rush Mode shield power-up pickup.
        if (fo.isRushShield)
        {
            PowerUpManager.Activate(PowerUpType.Shield);
            PlayCatchEffect(fo);
            if (SoundManager.Instance != null)
                SoundManager.Instance.Play("MagnetOn");
            fo.gameObject.SetActive(false);
            return;
        }

        // Rush Mode dice (swap) power-up pickup.
        if (fo.isRushDice)
        {
            PowerUpManager.Activate(PowerUpType.Swap);
            PlayCatchEffect(fo);
            if (SoundManager.Instance != null)
                SoundManager.Instance.Play("MagnetOn");
            fo.gameObject.SetActive(false);
            return;
        }

        // Rush Mode MasterGem (invincibility) power-up pickup.
        if (fo.isRushMasterGem)
        {
            PowerUpManager.Activate(PowerUpType.Invincibility);
            PlayCatchEffect(fo);
            if (SoundManager.Instance != null)
                SoundManager.Instance.Play("MagnetOn");
            fo.gameObject.SetActive(false);
            return;
        }

        // Power-up gems short-circuit variant routing — no points, no combo change.
        if (fo.isPowerUp)
        {
            HandlePowerUpCatch(fo.powerUpType, catchPosition);
            fo.gameObject.SetActive(false);
            return;
        }

        SpecialGemType variant = fo.specialType;
        HandleVariantCatch(variant, catchPosition, fo, centered);

        fo.gameObject.SetActive(false);
    }

    // ---- Power-up catch path -----------------------------------------------

    private void HandlePowerUpCatch(PowerUpType type, Vector3 catchPosition)
    {
        PowerUpManager.Activate(type);

        Color burstColor = PowerUpPickup.ColorForType(type);
        CatchBurst.Spawn(catchPosition, burstColor);

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.Play("PowerUp");
        }
    }

    // ---- Variant catch routing ---------------------------------------------

    private void HandleVariantCatch(SpecialGemType variant, Vector3 catchPosition, FallingObject fo, bool? centered)
    {
        RoundManager rm = RoundManager.Instance;

        // Bombs hurt — short-circuit everything else (disabled in Rush Mode).
        if (variant == SpecialGemType.Bomb && !GameState.UsesRushGameplay)
        {
            ApplyBombHit(catchPosition);
            return;
        }

        // MasterGem caught — the player wins!
        if (variant == SpecialGemType.MasterGem)
        {
            PlayCatchEffect(fo);
            // Play catch sound at higher pitch for the ultimate catch.
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayWithPitch("GemCaught", 1.8f);
            }
            rm.WinGame();
            return;
        }

        // Count before scoring so the threshold catch earns the new multiplier.
        bool isRush = GameState.UsesRushGameplay;
        ComboManager.RegisterCatch();
        float comboMultiplier = ComboManager.CurrentMultiplier;
        int comboAfterCatch = isRush ? 0 : ComboManager.CurrentCombo;

        // Base points per variant.
        int basePoints;
        switch (variant)
        {
            case SpecialGemType.Golden:  basePoints = RoundManager.POINTS_PER_GOLDEN_CATCH; break;
            default:
                basePoints = fo.isRushCrystalGem ? 10240 : fo.isRushDesertGem ? 5120 : fo.isRushSnowGem ? 2560 : fo.isRushMoltenGem ? 1280 : fo.isRushSapphireGem ? 640 : fo.isRushPlatinumGem ? 320 : (fo.isRushGoldenGem ? 160 : (fo.isRushDiamondGem ? 80 : (fo.isRushRedGem ? 40 : RoundManager.POINTS_PER_CATCH)));
                break;
        }

        // 2× SCORE power-up stacks multiplicatively with combo.
        int awarded = Mathf.RoundToInt(basePoints * comboMultiplier * PowerUpManager.DoubleScoreMultiplier);
        int before = rm.Score;
        // Lightning has no physical contact, so it neither builds nor breaks precision.
        int requestedBonus = centered.HasValue && !GameState.IsTutorial && !fo.isPoisonGem && variant != SpecialGemType.Bomb
            ? ComboManager.RegisterPrecision(centered.Value, awarded) : 0;
        rm.AddScore(awarded + requestedBonus);
        // Campaign goals can clip part or all of the bonus.
        int earned = rm.Score - before;
        int bonus = Mathf.Max(0, earned - awarded);
        rm.NotifyGemCaught(earned, catchPosition, bonus);

        // Every third consecutive catch grants +1 life (disabled in Rush — hearts only).
        if (!isRush && comboAfterCatch > 0 && comboAfterCatch % 3 == 0)
        {
            rm.AddLives(1);
        }

        // Record for game-over breakdown.
        string gemName = fo.gameObject.name.Replace("(Clone)", "").Trim();
        rm.RecordCatch(gemName);

        PlayCatchEffect(fo);
        if (bonus > 0)
        {
            CatchBurst.Spawn(catchPosition, ComboManager.PerfectColor);
            HapticManager.Instance?.PerfectImpact();
        }
        else if (ComboManager.IsGemRush)
            CatchBurst.Spawn(catchPosition + Vector3.up * 0.15f, ComboManager.CatchColor);
    }

    // ---- Bomb handling -----------------------------------------------------

    /// <returns>true if the shield absorbed the hit (no damage taken).</returns>
    private bool ApplyBombHit(Vector3 worldPosition)
    {
        RoundManager rm = RoundManager.Instance;
        if (rm.IsGameOver) return false;

        if (PowerUpManager.TryConsumeShield(worldPosition))
        {
            return true;
        }

        // Invincibility absorbs bomb hits (non-rock hazards).
        if (PowerUpManager.InvincibilityActive)
        {
            return true;
        }

        PowerUpManager.RevokeAllOnMiss();
        ComboManager.Break();

        rm.NotifyBombHit(worldPosition);
        CameraShake.Shake(0.30f, 0.45f);
        rm.DeductLife();
        return false;
    }

    // ---- Catch effect -------------------------------------------------------

    private void PlayCatchEffect(FallingObject fo)
    {
        Color burstColor = fo.GetBurstColor();
        CatchBurst.Spawn(fo.transform.position, burstColor);
    }

    // ---- Invincibility --------------------------------------------------------

    private void StartInvincibility()
    {
        isInvincible = true;
        invincibilityTimer = InvincibilityDuration;
        flashTimer = 0f;
        if (catcherRenderers == null || catcherRenderers.Length == 0)
            catcherRenderers = GetComponentsInChildren<Renderer>(true);
        SetRenderersVisible(true);
    }

    public void BeginContinueInvincibility()
    {
        StartInvincibility();
    }

    private void StartShieldGrace()
    {
        isShieldGrace = true;
        shieldGraceTimer = ShieldGraceDuration;
    }

    private void EndInvincibility()
    {
        isInvincible = false;
        SetRenderersVisible(true);
    }

    private void UpdateFlash()
    {
        // Flash rate accelerates as invincibility wears off (slow → fast).
        float remaining = invincibilityTimer / InvincibilityDuration; // 1→0
        float flashRate = Mathf.Lerp(16f, 3f, remaining); // starts slow (3 Hz), ends fast (16 Hz)
        flashTimer += Time.deltaTime * flashRate;
        bool visible = Mathf.Sin(flashTimer * Mathf.PI * 2f) > 0f;
        SetRenderersVisible(visible);
    }

    private void SetRenderersVisible(bool visible)
    {
        if (catcherRenderers == null) return;
        for (int i = 0; i < catcherRenderers.Length; i++)
        {
            if (catcherRenderers[i] != null)
                catcherRenderers[i].enabled = visible;
        }
    }
}

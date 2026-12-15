using UnityEngine;

/// <summary>
/// Central level/theme management. Tracks which level is selected, which
/// levels are unlocked, and provides difficulty parameters to ObjectPooler.
///
/// Each locked level is unlocked by crossing the finish line after reaching
/// the score goal in the preceding level. The selected level and unlocks
/// persist in PlayerPrefs so the player returns to their last choice.
/// </summary>
public static class LevelManager
{
    public enum LevelId { Cave, Jungle, Space, Lava, Underwater, MoltenDepths, Snow, Desert, DiamondCave, BlackHole }

    public const string GameplaySceneName = "Gameplay";
    public const int JungleUnlockScore = 25_000;
    public const int SpaceUnlockScore = 75_000;
    public const int LavaUnlockScore = 150_000;
    public const int UnderwaterUnlockScore = 350_000;
    public const int MoltenDepthsUnlockScore = 700_000;
    public const int SnowUnlockScore = 1_500_000;
    public const int DesertUnlockScore = 3_000_000;
    public const int DiamondCaveUnlockScore = 6_000_000;
    public const int BlackHoleUnlockScore = 12_000_000;
    public const int FinalLevelGoal = 12_000_000;

    [System.Serializable]
    public struct LevelConfig
    {
        public LevelId id;
        public string displayName;
        public string backgroundResource;   // Resources/ path to background texture
        public string backgroundMaterialResource; // Resources/ path to a Material (overrides texture)
        public string midgroundResource;     // Resources/ path to midground texture (null = none)
        public string musicResource;         // Resources/ path to background music
        public string[] extraGemPrefabs;     // Additional gem prefab names (from Resources/Gems/) for this level
        public int unlockScore;              // Previous level score goal (0 = always unlocked)
        public Color cameraColor;            // Camera.backgroundColor for this level

        // Difficulty overrides
        public float initialFallSpeed;
        public float initialSpawnInterval;
        public float bombChance;
        public float goldenChance;
        public float dailyMaxFallSpeed;
        public float dailyMinSpawnInterval;
        public float catcherYOffset;         // Extra downward offset for catcher position (0 = default)
        public float placementDuration;
        public float backgroundWallZ;        // Override for background plane Z (0 = use default 2)      // Seconds the gem blinks before going solid (0 = use default 3s)
    }

    private static readonly LevelConfig[] levels = new[]
    {
        new LevelConfig
        {
            id = LevelId.Cave,
            displayName = "Crystal Cave",
            backgroundResource = "Backgrounds/CaveBackground",
            midgroundResource = "Backgrounds/MidgroundCave",
            musicResource = "Audio/BackgroundMusic",
            extraGemPrefabs = null,
            unlockScore = 0,
            cameraColor = new Color(0.05f, 0.06f, 0.12f, 1f),
            initialFallSpeed = 3.0f,
            initialSpawnInterval = 3.0f,
            bombChance = 0.07f,
            goldenChance = 0.05f,
            dailyMaxFallSpeed = 5.5f,
            dailyMinSpawnInterval = 2.0f,
            placementDuration = 4.0f,
        },
        new LevelConfig
        {
            id = LevelId.Jungle,
            displayName = "Jungle Falls",
            backgroundResource = "Backgrounds/WaterfallBackground",
            midgroundResource = null,
            musicResource = "Audio/JungleMusic",
            extraGemPrefabs = new[] { "Gems/BlueGem" },
            unlockScore = JungleUnlockScore,
            cameraColor = new Color(0.08f, 0.15f, 0.10f, 1f),
            initialFallSpeed = 4.0f,
            initialSpawnInterval = 2.4f,
            bombChance = 0.12f,
            goldenChance = 0.06f,
            dailyMaxFallSpeed = 7.0f,
            dailyMinSpawnInterval = 1.5f,
            placementDuration = 3.5f,
        },
        new LevelConfig
        {
            id = LevelId.Space,
            displayName = "Deep Space",
            backgroundResource = "Backgrounds/SpaceBackground",
            midgroundResource = null,
            musicResource = "Audio/SpaceMusic",
            extraGemPrefabs = new[] { "Gems/BlueGem" },
            unlockScore = SpaceUnlockScore,
            cameraColor = new Color(0.01f, 0.02f, 0.06f, 1f),
            initialFallSpeed = 4.5f,
            initialSpawnInterval = 2.0f,
            bombChance = 0.15f,
            goldenChance = 0.07f,
            dailyMaxFallSpeed = 8.0f,
            dailyMinSpawnInterval = 1.2f,
            catcherYOffset = 0f,
            placementDuration = 3.0f,
        },
        new LevelConfig
        {
            id = LevelId.Lava,
            displayName = "Bay Lookout",
            backgroundResource = "Backgrounds/BayLookoutBackground",
            backgroundMaterialResource = null,
            midgroundResource = null,
            musicResource = "Audio/BayLookoutMusic",
            extraGemPrefabs = new[] { "Gems/Magic_Gem_22" },
            unlockScore = LavaUnlockScore,
            cameraColor = new Color(0.02f, 0.08f, 0.18f, 1f),
            initialFallSpeed = 5.0f,
            initialSpawnInterval = 1.8f,
            bombChance = 0.18f,
            goldenChance = 0.08f,
            dailyMaxFallSpeed = 9.0f,
            dailyMinSpawnInterval = 1.0f,
            catcherYOffset = 0f,
            placementDuration = 2.5f,
            backgroundWallZ = 500f,
        },
        new LevelConfig
        {
            id = LevelId.Underwater,
            displayName = "Sapphire Reef",
            backgroundResource = "Backgrounds/UnderwaterBackground",
            musicResource = "Audio/UnderwaterMusic",
            extraGemPrefabs = new[] { "Gems/Magic_Gem_22", "Gems/Magic_Gem_18" },
            unlockScore = UnderwaterUnlockScore,
            cameraColor = new Color(0.015f, 0.12f, 0.28f),
            initialFallSpeed = 3.6f,
            initialSpawnInterval = 1.8f,
            bombChance = 0.15f,
            goldenChance = 0.08f,
            dailyMaxFallSpeed = 5.4f,
            dailyMinSpawnInterval = 1f,
            placementDuration = 2.5f,
        },
        new LevelConfig
        {
            id = LevelId.MoltenDepths,
            displayName = "Molten Depths",
            backgroundResource = "Backgrounds/MoltenDepthsBackground",
            musicResource = "Audio/MoltenDepthsMusic",
            extraGemPrefabs = new[] { "Gems/Magic_Gem_18", "Gems/Magic_Gem_3" },
            unlockScore = MoltenDepthsUnlockScore,
            cameraColor = new Color(0.055f, 0.025f, 0.035f),
            initialFallSpeed = 3.8f,
            initialSpawnInterval = 1.8f,
            bombChance = 0.15f,
            goldenChance = 0.08f,
            dailyMaxFallSpeed = 5.6f,
            dailyMinSpawnInterval = 1f,
            placementDuration = 2.5f,
        },
        new LevelConfig
        {
            id = LevelId.Snow,
            displayName = "Frostpeak Summit",
            backgroundResource = "Backgrounds/SnowBackground",
            musicResource = "Audio/SnowMusic",
            extraGemPrefabs = new[] { "Gems/Magic_Gem_3", "Gems/Magic_Gem_20" },
            unlockScore = SnowUnlockScore,
            cameraColor = new Color(0.12f, 0.20f, 0.36f),
            initialFallSpeed = 4.0f,
            initialSpawnInterval = 1.8f,
            bombChance = 0.15f,
            goldenChance = 0.08f,
            dailyMaxFallSpeed = 5.8f,
            dailyMinSpawnInterval = 1f,
            placementDuration = 2.5f,
        },
        new LevelConfig
        {
            id = LevelId.Desert,
            displayName = "Amber Dunes",
            backgroundResource = "Backgrounds/DesertBackground",
            musicResource = "Audio/DesertMusic",
            extraGemPrefabs = new[] { "Gems/Magic_Gem_20", "Gems/Magic_Gem_9" },
            unlockScore = DesertUnlockScore,
            cameraColor = new Color(0.60f, 0.36f, 0.18f),
            initialFallSpeed = 4.2f,
            initialSpawnInterval = 1.8f,
            bombChance = 0.15f,
            goldenChance = 0.08f,
            dailyMaxFallSpeed = 6.0f,
            dailyMinSpawnInterval = 1f,
            placementDuration = 2.5f,
        },
        new LevelConfig
        {
            id = LevelId.DiamondCave,
            displayName = "Diamond Cave",
            backgroundResource = "Backgrounds/DiamondCaveBackground",
            musicResource = "Audio/DiamondCaveMusic",
            extraGemPrefabs = new[] { "Gems/Magic_Gem_9", "Gems/Magic_Gem_5" },
            unlockScore = DiamondCaveUnlockScore,
            cameraColor = new Color(0.04f, 0.08f, 0.25f),
            initialFallSpeed = 4.4f,
            initialSpawnInterval = 1.8f,
            bombChance = 0.15f,
            goldenChance = 0.08f,
            dailyMaxFallSpeed = 6.2f,
            dailyMinSpawnInterval = 1f,
            placementDuration = 2.5f,
        },
        new LevelConfig
        {
            id = LevelId.BlackHole,
            displayName = "Black Hole",
            musicResource = "Audio/BlackHoleMusic",
            extraGemPrefabs = new[] { "Gems/Magic_Gem_22", "Gems/Magic_Gem_18", "Gems/Magic_Gem_3", "Gems/Magic_Gem_20", "Gems/Magic_Gem_9", "Gems/Magic_Gem_5" },
            unlockScore = BlackHoleUnlockScore,
            cameraColor = Color.black,
            initialFallSpeed = 4.6f,
            initialSpawnInterval = 1.8f,
            bombChance = 0.15f,
            goldenChance = 0.08f,
            dailyMaxFallSpeed = 6.4f,
            dailyMinSpawnInterval = 1f,
            placementDuration = 2.5f,
        },
    };

    private const string SelectedKey = "SelectedLevel";
    private const string UnlockNotifiedKey = "LevelUnlockNotified_";
    private const string UnlockProgressionVersionKey = "LevelUnlockProgressionVersion";
    private const int CurrentUnlockProgressionVersion = 1;
    private static bool unlockProgressionInitialized;

    public static LevelConfig[] AllLevels => levels;

    public static LevelId SelectedLevel
    {
        get
        {
            EnsureUnlockProgressionInitialized();
            string saved = PlayerPrefs.GetString(SelectedKey, LevelId.Cave.ToString());

            if (System.Enum.TryParse<LevelId>(saved, out var id)
                && System.Enum.IsDefined(typeof(LevelId), id)
                && IsUnlocked(id))
                return id;

            PlayerPrefs.SetString(SelectedKey, LevelId.Cave.ToString());
            PlayerPrefs.Save();
            return LevelId.Cave;
        }
        set
        {
            EnsureUnlockProgressionInitialized();
            bool valid = System.Enum.IsDefined(typeof(LevelId), value);
            LevelId selected = valid && IsUnlocked(value) ? value : LevelId.Cave;
            PlayerPrefs.SetString(SelectedKey, selected.ToString());
            PlayerPrefs.Save();
        }
    }

    public static LevelConfig GetConfig(LevelId id)
    {
        foreach (var l in levels)
            if (l.id == id) return l;
        return levels[0];
    }

    public static LevelConfig CurrentConfig => GetConfig(SelectedLevel);

    /// <summary>
    /// Returns the best score achieved on a specific level.
    /// </summary>
    public static int GetLevelBestScore(LevelId id)
    {
        return PlayerPrefs.GetInt("BestScore_" + id, 0);
    }

    /// <summary>
    /// Records a score for the given level. Updates best if higher.
    /// </summary>
    public static int GetMastery(LevelId id) => Mathf.Clamp(PlayerPrefs.GetInt("Mastery." + id, 0), 0, 3);

    public static void RecordMastery(LevelId id, int stars)
    {
        if (GameState.IsTutorial || GameState.Mode != GameState.GameMode.Rush) return;
        stars = Mathf.Clamp(stars, 0, 3);
        if (stars <= GetMastery(id)) return;
        PlayerPrefs.SetInt("Mastery." + id, stars);
        PlayerPrefs.Save();
    }

    public static void RecordLevelScore(LevelId id, int score)
    {
        int current = GetLevelBestScore(id);
        if (score > current)
        {
            PlayerPrefs.SetInt("BestScore_" + id, score);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// A level is unlocked if its unlockScore is 0, or if the player has
    /// completed the previous level to unlock it (persisted in PlayerPrefs).
    /// </summary>
    public static bool IsUnlocked(LevelId id)
    {
        if (!System.Enum.IsDefined(typeof(LevelId), id)) return false;
        // Temporary testing access: Editor Play Mode and Development Builds.
        // Do not persist unlock flags, so release builds retain earned progression.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        return true;
#else
        EnsureUnlockProgressionInitialized();
        var config = GetConfig(id);
        if (config.unlockScore <= 0) return true;
        return PlayerPrefs.GetInt("KeyUnlocked_" + id, 0) == 1;
#endif
    }

    /// <summary>
    /// Permanently unlock a level when the preceding level is completed.
    /// </summary>
    public static void UnlockLevel(LevelId id)
    {
        EnsureUnlockProgressionInitialized();
        PlayerPrefs.SetInt("KeyUnlocked_" + id, 1);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Returns the LevelId of the next locked level that the current level's
    /// finish line would unlock, or null if there's nothing to unlock.
    /// </summary>
    public static LevelId? GetNextLockedLevel()
    {
        int idx = System.Array.FindIndex(levels, l => l.id == SelectedLevel);
        if (idx < 0 || idx >= levels.Length - 1) return null;
        var next = levels[idx + 1];
        if (IsUnlocked(next.id)) return null;
        return next.id;
    }

    /// <summary>Next level in the sequence, including levels already unlocked.</summary>
    public static LevelId? GetNextLevel()
    {
        int idx = System.Array.FindIndex(levels, l => l.id == SelectedLevel);
        return idx >= 0 && idx < levels.Length - 1 ? levels[idx + 1].id : (LevelId?)null;
    }

    /// <summary>Run score needed to complete this level; including the final level.</summary>
    public static int GetFinishLineScore()
    {
        var next = GetNextLevel();
        return next.HasValue ? GetConfig(next.Value).unlockScore : FinalLevelGoal;
    }

    /// <summary>
    /// Returns the LevelId of a newly unlocked level that hasn't been notified
    /// yet, or null if nothing new to announce.
    /// </summary>
    public static LevelId? CheckNewUnlock()
    {
        EnsureUnlockProgressionInitialized();
        foreach (var l in levels)
        {
            if (l.unlockScore <= 0) continue;
            if (!IsUnlocked(l.id)) continue;
            string key = UnlockNotifiedKey + l.id;
            if (PlayerPrefs.GetInt(key, 0) == 0)
            {
                PlayerPrefs.SetInt(key, 1);
                PlayerPrefs.Save();
                return l.id;
            }
        }
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        unlockProgressionInitialized = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeUnlockProgression()
    {
        EnsureUnlockProgressionInitialized();
    }

    private static void EnsureUnlockProgressionInitialized()
    {
        if (unlockProgressionInitialized) return;
        unlockProgressionInitialized = true;

        int savedVersion = PlayerPrefs.GetInt(UnlockProgressionVersionKey, 0);
        if (savedVersion >= CurrentUnlockProgressionVersion) return;

        // Early pre-release builds used the same 100-point threshold for every
        // level. Reset only that obsolete unlock state so installed test builds
        // start the current progression with Crystal Cave while preserving
        // scores, points, cosmetics, settings, and purchase entitlements.
        foreach (var level in levels)
        {
            if (level.unlockScore <= 0) continue;
            PlayerPrefs.DeleteKey("KeyUnlocked_" + level.id);
            PlayerPrefs.DeleteKey(UnlockNotifiedKey + level.id);
        }

        PlayerPrefs.SetString(SelectedKey, LevelId.Cave.ToString());
        PlayerPrefs.SetInt(UnlockProgressionVersionKey, CurrentUnlockProgressionVersion);
        PlayerPrefs.Save();
    }
}

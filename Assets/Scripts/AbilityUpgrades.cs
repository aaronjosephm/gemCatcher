using UnityEngine;

public static class AbilityUpgrades
{
    public const int MaxLevel = 10;
    public static readonly string[] Ids = { "magnet", "shield", "invincibility", "swap" };
    public static bool IsValid(string id) => System.Array.IndexOf(Ids, id) >= 0;
    public static int Level(string id) => IsValid(id) ? Mathf.Clamp(PlayerPrefs.GetInt("Upgrade." + id, 0), 0, MaxLevel) : 0;
    public static long Cost(string id) => !IsValid(id) || Level(id) >= MaxLevel ? 0 : 25000L * (1L << Level(id));
    public static float EffectiveDuration(string id, float baseline) =>
        baseline * (GameState.Mode == GameState.GameMode.Rush && !GameState.IsTutorial ? 1f + 0.05f * Level(id) : 1f);
    public static bool Purchase(string id)
    {
        if (!IsValid(id) || Level(id) >= MaxLevel) return false;
        int next = Level(id) + 1;
        if (!WearableManager.SpendPoints(Cost(id))) return false;
        PlayerPrefs.SetInt("Upgrade." + id, next);
        PlayerPrefs.Save();
        return true;
    }
}

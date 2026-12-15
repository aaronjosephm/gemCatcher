using UnityEngine;

/// <summary>One wallet deposit per UTC day, independent of missions and run scores.</summary>
public static class DailyLoginRewards
{
    const string LastKey = "LoginRewards.LastDay";
    const string StreakKey = "LoginRewards.Streak";
    static readonly int[] Points = { 5000, 7500, 10000, 12500, 15000, 20000, 50000 };
    public static int Amount(int day) => Points[day - 1];

    // Zero means this day has already been paid, or the device clock moved back.
    public static int NextDay(int today, int last, int streak)
    {
        if (today <= last) return 0;
        return last > 0 && today - last == 1 && streak >= 1 && streak < Points.Length
            ? streak + 1 : 1;
    }

    public static int LastDay => PlayerPrefs.GetInt(LastKey,0);
    public static int Streak => Mathf.Clamp(PlayerPrefs.GetInt(StreakKey,0),0,Points.Length);

    public static int CreditToday(ref long totalPoints)
    {
        int today = DailyChallenge.DayNumber;
        int day = NextDay(today,LastDay,Streak);
        if (day == 0) return 0;

        int reward = Amount(day);
        totalPoints += reward;
        PlayerPrefs.SetString("TotalPoints",totalPoints.ToString());
        PlayerPrefs.SetInt(LastKey,today);
        PlayerPrefs.SetInt(StreakKey,day);
        PlayerPrefs.Save();
        return reward;
    }
}

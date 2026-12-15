using System;
using UnityEngine;

public static class TreasureChests
{
    public readonly struct Prize
    {
        public readonly string Name;
        public readonly int Odds, Points;
        public readonly Color Color;

        public Prize(string name, int odds, int points, Color color)
        {
            Name = name;
            Odds = odds;
            Points = points;
            Color = color;
        }
    }

    static readonly Prize[] prizes = {
        new Prize("Common",60,5000,new Color(.48f,1,.55f)),
        new Prize("Rare",25,12500,new Color(.35f,.86f,1)),
        new Prize("Epic",12,25000,new Color(.93f,.57f,1)),
        new Prize("Legendary",3,75000,new Color(1,.83f,.29f))
    };

    const string FreeKey = "Treasure.Free";
    const string ExtraKey = "Treasure.Extra";
    static readonly System.Random random = new System.Random();
    public static int Count => prizes.Length;
    public static Prize Get(int tier) => prizes[tier];

    public static int TierForRoll(int roll)
    {
        if (roll < 0 || roll >= 100) throw new ArgumentOutOfRangeException(nameof(roll));
        for (int i=0; i<Count; i++)
        {
            roll -= prizes[i].Odds;
            if (roll < 0) return i;
        }
        throw new InvalidOperationException("Chest odds must total 100%.");
    }

    // Store the UTC day and rarity together so reopening shows the original prize.
    public static int FreeDay => PlayerPrefs.GetInt(FreeKey) / 10;
    public static int ExtraDay => PlayerPrefs.GetInt(ExtraKey) / 10;
    public static int LastTier(int day)
    {
        string key = ExtraDay == day ? ExtraKey : FreeKey;
        int receipt = PlayerPrefs.GetInt(key);
        return receipt / 10 == day && receipt % 10 < Count ? receipt % 10 : -1;
    }

    public static bool CanOpen(int day, bool extra, int freeDay, int extraDay)
    {
        return day > extraDay && (extra ? freeDay == day : day > freeDay);
    }

    // The offer day is captured before the ad so a midnight callback can't spend tomorrow's chest.
    public static int Grant(int day, bool extra, ref long totalPoints)
    {
        if (!CanOpen(day,extra,FreeDay,ExtraDay)) return -1;
        int tier = TierForRoll(random.Next(100));
        totalPoints += prizes[tier].Points;
        PlayerPrefs.SetInt(extra ? ExtraKey : FreeKey,day*10+tier);
        PlayerPrefs.SetString("TotalPoints",totalPoints.ToString());
        PlayerPrefs.Save();
        return tier;
    }
}

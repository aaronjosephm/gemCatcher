using System;
using UnityEditor;
using UnityEngine;

public static class TreasureChestChecks
{
    [MenuItem("Quick Slick Labs/Validation/Check Treasure Chests")]
    public static void Run()
    {
        int[] counts = new int[TreasureChests.Count];
        for (int roll=0;roll<100;roll++) counts[TreasureChests.TierForRoll(roll)]++;
        int previous = 0;
        for (int i=0;i<counts.Length;i++)
        {
            var prize = TreasureChests.Get(i);
            if (counts[i] != prize.Odds || prize.Points <= previous)
                throw new InvalidOperationException("Check chest odds and reward order.");
            previous = prize.Points;
        }
        Check(0,0,true,false);
        Check(10,0,false,true);
        Check(10,10,false,false);
        Check(9,9,true,false);
        Check(11,10,false,false);
        Debug.Log("Treasure chest regression checks passed.");
    }

    static void Check(int free, int extra, bool freeAllowed, bool adAllowed)
    {
        if (TreasureChests.CanOpen(10,false,free,extra) != freeAllowed ||
            TreasureChests.CanOpen(10,true,free,extra) != adAllowed)
            throw new InvalidOperationException("Invalid daily chest eligibility.");
    }
}

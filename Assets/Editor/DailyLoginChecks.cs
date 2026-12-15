using System;
using UnityEditor;
using UnityEngine;

public static class DailyLoginChecks
{
    [MenuItem("Quick Slick Labs/Validation/Check Daily Login Rewards")]
    public static void Run()
    {
        int previous = 0, streak = 0, total = 0;
        for (int i=0;i<14;i++)
        {
            int today = 100+i;
            streak = DailyLoginRewards.NextDay(today,previous,streak);
            Require(streak == i%7+1,"Unexpected cycle day");
            int reward = DailyLoginRewards.Amount(streak);
            if (streak>1) Require(reward>DailyLoginRewards.Amount(streak-1),"Rewards must increase");
            total += reward;
            previous = today;
            Require(DailyLoginRewards.NextDay(today,previous,streak)==0,"Same-day duplicate");
            Require(DailyLoginRewards.NextDay(today-1,previous,streak)==0,"Clock rollback");
            Require(DailyLoginRewards.NextDay(today+2,previous,streak)==1,"Missed day");
        }
        Require(total==240000,"Incorrect two-week payout");
        Debug.Log("Daily login regression checks passed.");
    }

    static void Require(bool condition,string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

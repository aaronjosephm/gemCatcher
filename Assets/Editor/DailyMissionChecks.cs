using System;
using UnityEditor;
using UnityEngine;

public static class DailyMissionChecks
{
    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    [MenuItem("Quick Slick Labs/Validation/Check Daily Missions")]
    public static void Run()
    {
        for (int day = 1; day <= 366; day++)
        {
            var set = new DailyMissions(day);
            var next = new DailyMissions(day+1);
            for (int i=0;i<DailyMissions.Count;i++)
            {
                Require(next.Progress(i)==0, "A new day should start empty.");
                for (int j=0;j<DailyMissions.Count;j++)
                {
                    Require(set[i].Kind != next[j].Kind, "Repeated consecutive daily goal.");
                    if (i!=j) Require(set[i].Kind != set[j].Kind, "Duplicate goal.");
                }
            }
            int reward = set.Score(50000);
            for (int i=1;i<=100;i++) reward += set.Catch(Math.Min(i,30));
            Require(reward == 25000 && set.Completed==2, "Catch and score payout mismatch.");
            var mode = set[2].Kind == DailyMissions.Goal.Endless ? GameState.GameMode.Endless : GameState.GameMode.Rush;
            if (set[2].Kind != DailyMissions.Goal.Rounds)
            {
                set.Finish(GameState.GameMode.Daily);
                Require(set.Progress(2)==0, "Wrong mode counted.");
            }
            for (int i=0;i<set[2].Target;i++) reward += set.Finish(mode);
            Require(reward==60000 && set.Completed==3, "All-three bonus mismatch.");
            var restored = new DailyMissions(day,set.Progress(0),set.Progress(1),set.Progress(2));
            Require(restored.Completed==3 && restored.Finish(mode)+restored.Catch(30)+restored.Score(9999)==0,
                "Reload allowed a duplicate payout.");
        }
        var split = new DailyMissions(1);
        for (int i=0;i<10;i++) split.Catch(1);
        split.Finish(GameState.GameMode.Endless);
        for (int i=0;i<10;i++) split.Catch(1);
        Require(split.Progress(1)==10, "Single-run catches accumulated across runs.");
        Require(split.Finish(GameState.GameMode.Endless)==10000, "Round payout mismatch.");
        Require(split.Score(2000)==10000, "Score payout mismatch.");
        for (int i=0;i<split[1].Target-1;i++) split.Catch(1);
        Require(split.Catch(1)==40000, "Last catch should trigger the all-three bonus.");
        Debug.Log("Daily mission regression checks passed.");
    }
}

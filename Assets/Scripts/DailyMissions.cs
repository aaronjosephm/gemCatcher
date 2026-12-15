using System;
using UnityEngine;

/// <summary>One UTC day's objectives. Capped progress doubles as the payout receipt.</summary>
public sealed class DailyMissions
{
    public const int Bonus = 25000;
    public const int Count = 3;
    public enum Goal { Gems, Points, Combo, RunGems, RunScore, Rounds, Campaign, Endless }

    public readonly struct Mission
    {
        public readonly Goal Kind;
        public readonly int Target, Reward;
        public readonly string Title;
        public Mission(Goal kind, int target, int reward, string title)
        {
            Kind = kind;
            Target = target;
            Reward = reward;
            Title = title;
        }
    }

    readonly Mission[] missions = new Mission[Count];
    readonly int[] progress = new int[Count];
    int runGems, runScore;
    public int Day { get; }
    public int Completed { get; private set; }
    public Mission this[int index] => missions[index];
    public int Progress(int index) => progress[index];

    public DailyMissions(int day, int first = 0, int second = 0, int third = 0)
    {
        Day = day;
        // Each slot changes objective every midnight. Vary targets across cycles.
        int cycle = day / 6 % 3;
        int gems = 40 + 10 * cycle;
        int points = 1500 + 500 * cycle;
        missions[0] = day % 2 == 0
            ? new Mission(Goal.Gems, gems, 10000, $"Catch {gems} gems")
            : new Mission(Goal.Points, points, 10000, $"Score {points:N0} points");
        int combo = 8 + 2 * cycle;
        int runGemsTarget = 15 + 5 * cycle;
        int runPoints = 500 + 250 * cycle;
        missions[1] = (day % 3) switch
        {
            0 => new Mission(Goal.Combo, combo, 15000, $"Reach a {combo}-gem combo"),
            1 => new Mission(Goal.RunGems, runGemsTarget, 15000, $"Catch {runGemsTarget} gems in one run"),
            _ => new Mission(Goal.RunScore, runPoints, 15000, $"Score {runPoints:N0} in one run")
        };
        missions[2] = (day % 3) switch
        {
            0 => new Mission(Goal.Campaign, 2, 10000, "Finish 2 Campaign runs"),
            1 => new Mission(Goal.Endless, 2, 10000, "Finish 2 Endless runs"),
            _ => new Mission(Goal.Rounds, 3, 10000, "Finish 3 runs in any mode")
        };
        Restore(0,first);
        Restore(1,second);
        Restore(2,third);
    }

    void Restore(int slot, int value)
    {
        progress[slot] = Mathf.Clamp(value,0,missions[slot].Target);
        if (progress[slot] == missions[slot].Target) Completed++;
    }

    int Advance(int slot, long value)
    {
        var mission = missions[slot];
        if (progress[slot] >= mission.Target || value <= progress[slot]) return 0;
        progress[slot] = (int)Math.Min(value,mission.Target);
        if (progress[slot] < mission.Target) return 0;
        Completed++;
        return mission.Reward + (Completed == Count ? Bonus : 0);
    }

    public int Catch(int combo)
    {
        runGems++;
        int reward = missions[0].Kind == Goal.Gems ? Advance(0,progress[0]+1) : 0;
        if (missions[1].Kind == Goal.Combo) reward += Advance(1,combo);
        if (missions[1].Kind == Goal.RunGems) reward += Advance(1,runGems);
        return reward;
    }

    public int Score(int gain)
    {
        if (gain <= 0) return 0;
        runScore = (int)Math.Min(int.MaxValue,(long)runScore + gain);
        int reward = missions[0].Kind == Goal.Points ? Advance(0,(long)progress[0]+gain) : 0;
        if (missions[1].Kind == Goal.RunScore) reward += Advance(1,runScore);
        return reward;
    }

    public int Finish(GameState.GameMode mode)
    {
        runGems = runScore = 0;
        if (missions[2].Kind == Goal.Campaign && mode != GameState.GameMode.Rush) return 0;
        if (missions[2].Kind == Goal.Endless && mode != GameState.GameMode.Endless) return 0;
        return Advance(2,progress[2]+1);
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class UIManager
{
    const string MissionDayKey = "Missions.v1.Day";
    static readonly string[] MissionKeys = { "Missions.v1.First", "Missions.v1.Second", "Missions.v1.Third" };
    DailyMissions missions;
    bool missionRunActive;
    readonly int[] savedMissionProgress = new int[DailyMissions.Count];
    int previousMissionScore, missionRunReward;
    GameObject missionPanel;
    TextMeshProUGUI missionBadge, missionClock, missionBonus, missionResults;
    readonly Image[] missionIcons = new Image[DailyMissions.Count];
    readonly Image[] missionFills = new Image[DailyMissions.Count];
    readonly TextMeshProUGUI[] missionTitles = new TextMeshProUGUI[DailyMissions.Count];
    readonly TextMeshProUGUI[] missionCounts = new TextMeshProUGUI[DailyMissions.Count];
    readonly TextMeshProUGUI[] missionRewards = new TextMeshProUGUI[DailyMissions.Count];
    Sprite missionChest, missionInfinity;
    float nextMissionTick;

    void EnsureMissionDay()
    {
        int day = DailyChallenge.DayNumber;
        if (missions != null && missions.Day == day) return;
        if (PlayerPrefs.GetInt(MissionDayKey, -1) != day)
        {
            PlayerPrefs.SetInt(MissionDayKey,day);
            foreach (var key in MissionKeys) PlayerPrefs.SetInt(key,0);
        }
        for (int i=0;i<DailyMissions.Count;i++)
            savedMissionProgress[i] = PlayerPrefs.GetInt(MissionKeys[i]);
        missions = new DailyMissions(day,savedMissionProgress[0],savedMissionProgress[1],savedMissionProgress[2]);
        RefreshMissionBoard();
    }

    void BeginMissionRun()
    {
        EnsureMissionDay();
        missionRunActive = GameState.UsesRushGameplay && !GameState.IsTutorial;
        previousMissionScore = GemCatcher.Score;
        missionRunReward = 0;
        if (missionResults) missionResults.gameObject.SetActive(false);
    }

    void TrackMissionScore(int score)
    {
        if (!missionRunActive) return;
        int gain = score - previousMissionScore;
        previousMissionScore = score;
        if (gain <= 0) return;
        EnsureMissionDay();
        SaveMissionProgress(missions.Score(gain));
    }

    void TrackMissionCatch()
    {
        if (!missionRunActive) return;
        EnsureMissionDay();
        SaveMissionProgress(missions.Catch(ComboManager.CurrentCombo));
    }

    void FinishMissionRun()
    {
        // A provisional death with a continue offer is still the same run.
        if (!missionRunActive) return;
        missionRunActive = false;
        EnsureMissionDay();
        SaveMissionProgress(missions.Finish(GameState.Mode));
        PlayerPrefs.Save();
        if (!missionResults) return;
        missionResults.gameObject.SetActive(true);
        missionResults.text = $"Missions  {missions.Completed}/3" +
            (missionRunReward > 0 ? $"     +{missionRunReward:N0} points" : "");
    }

    void SaveMissionProgress(int reward)
    {
        // Save receipts and wallet together. Ad doubling only uses scoreCreditedThisRun.
        for (int i=0;i<DailyMissions.Count;i++)
        {
            int value = missions.Progress(i);
            if (savedMissionProgress[i] == value) continue;
            savedMissionProgress[i] = value;
            PlayerPrefs.SetInt(MissionKeys[i],value);
        }
        if (reward == 0) return;
        missionRunReward += reward;
        totalPoints += reward;
        PlayerPrefs.SetString("TotalPoints",totalPoints.ToString());
        PlayerPrefs.Save();
        if (!gameIsOver && !levelCompleted)
            SpawnBannerNotification($"Mission complete!  +{reward:N0}",PageGold);
    }

    void BuildMissionDock(Button tile, Sprite chest, Sprite infinity)
    {
        missionChest = chest;
        missionInfinity = infinity;
        var badge = Art(tile.transform,"Mission count",pagePurple,.6f,-.045f,.44f,.345f);
        badge.pixelsPerUnitMultiplier = 5;
        missionBadge = MenuLabel(badge.transform,"",30,.09f,.07f,.82f,.8f);
    }

    void OpenMissions()
    {
        EnsureMissionDay();
        if (!missionPanel)
        {
            missionPanel = BuildFullScreenPanel("Missions",Color.black,out var parent);
            BuildTopBarBackArrow(parent,"MISSIONS",ShowMainMenu);
            missionClock = MenuLabel(parent,"",35,.08f,.113f,.84f,.045f);
            for(int i=0;i<DailyMissions.Count;i++)
            {
                var card = Art(parent,"Mission "+(i+1),pageGold,.04f,.17f+.18f*i,.92f,.17f);
                card.pixelsPerUnitMultiplier = 1.85f;
                var root = card.transform;
                missionIcons[i] = Art(root,"Goal",pageGem,.07f,.2f,.21f,.58f);
                missionTitles[i] = MenuLabel(root,"",44,.30f,.17f,.61f,.23f,true);
                var track = CreateUiSliderTrackSprite();
                var rim = Art(root,"Rim",track,.3f,.43f,.6f,.13f);
                rim.color = new Color(.62f,.4f,1);
                var bar = Art(rim.transform,"Track",track,.006f,.09f,.988f,.82f);
                bar.color = new Color(.08f,.03f,.19f);
                missionFills[i] = Art(bar.transform,"Progress",track,0,0,1,1);
                Art(missionFills[i].transform,"Reflection",track,.03f,.12f,.94f,.22f).color =
                    new Color(1,1,1,.5f);
                missionCounts[i] = MenuLabel(root,"",34,.30f,.59f,.26f,.18f,true);
                missionRewards[i] = MenuLabel(root,"",34,.53f,.59f,.39f,.18f);
                missionRewards[i].color = PageGold;
            }
            var bonus = Art(parent,"All three",pagePurple,.06f,.735f,.88f,.169f).transform;
            var chest = Art(bonus,"Chest",missionChest,.07f,.045f,.28f,.84f);
            Animate(chest,MenuTileMotion.Effect.Gem,1);
            MenuLabel(bonus,"ALL THREE BONUS",42,.35f,.18f,.54f,.25f).color = PageGold;
            missionBonus = MenuLabel(bonus,"",37,.34f,.45f,.56f,.27f);
            MenuLabel(parent,"Rewards go straight to your balance",35,.05f,.91f,.90f,.055f);
            missionPanel.SetActive(false);
        }
        RefreshMissionBoard();
        UpdateMissionClock();
        FadePanel(mainMenuPanel,false);
        FadePanel(missionPanel,true);
    }

    void RefreshMissionBoard()
    {
        if (missionBadge) missionBadge.text = $"{missions.Completed}/3";
        if (!missionPanel) return;
        for(int i=0;i<DailyMissions.Count;i++)
        {
            var goal = missions[i];
            int progress = missions.Progress(i);
            bool done = progress == goal.Target;
            missionTitles[i].text = goal.Title;
            missionIcons[i].sprite = goal.Kind switch
            {
                DailyMissions.Goal.Endless => missionInfinity,
                DailyMissions.Goal.Combo => pageSkin.Item(2),
                DailyMissions.Goal.Rounds or DailyMissions.Goal.Campaign => pageArrow,
                DailyMissions.Goal.Points or DailyMissions.Goal.RunScore => pageStar,
                _ => pageGem
            };
            missionFills[i].gameObject.SetActive(progress > 0);
            missionFills[i].rectTransform.anchorMax = new Vector2((float)progress/goal.Target,1);
            missionFills[i].color = done ? new Color(.3f,1,.45f) : Color.cyan;
            missionCounts[i].text = $"{progress:N0} / {goal.Target:N0}";
            missionRewards[i].text = done ? $"+{goal.Reward:N0} earned" : $"+{goal.Reward:N0} pts";
        }
        missionBonus.text = $"+{DailyMissions.Bonus:N0} " +
            (missions.Completed == DailyMissions.Count ? "earned!" : "points");
    }

    void TickMissions()
    {
        if (Time.unscaledTime < nextMissionTick) return;
        nextMissionTick = Time.unscaledTime + 1;
        if (!mainMenuPanel || (!mainMenuPanel.activeInHierarchy && (!missionPanel || !missionPanel.activeInHierarchy))) return;
        EnsureMissionDay();
        if (missionPanel && missionPanel.activeInHierarchy) UpdateMissionClock();
    }

    void UpdateMissionClock()
    {
        var remaining = DailyChallenge.TimeUntilNextChallenge;
        missionClock.text = $"Daily reset in {remaining.Hours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}";
    }
}

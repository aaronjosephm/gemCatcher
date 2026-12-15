using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class UIManager
{
    GameObject loginPanel;
    TextMeshProUGUI loginShortcut, loginStatus, loginClock, loginBalance, loginJackpot;
    readonly Image[] loginCards = new Image[7];
    readonly TextMeshProUGUI[] loginDays = new TextMeshProUGUI[6];
    float nextLoginTick, receiptUntil;
    int displayedLoginDate;

    void BuildLoginShortcut(Transform parent)
    {
        var tile = Art(parent,"RewardsButton",pagePurple,.625f,.012f,.238f,.063f);
        StylePageButton(tile,pagePurple);
        tile.GetComponent<Button>().onClick.AddListener(OpenLoginRewards);
        Art(tile.transform,"Calendar",pageSkin.Slice(false,132,242,56,57),.045f,.09f,.33f,.8f);
        loginShortcut = MenuLabel(tile.transform,"Rewards",32,.37f,.1f,.54f,.76f);
    }

    void RefreshLoginRewards()
    {
        displayedLoginDate = DailyChallenge.DayNumber;
        int paid = DailyLoginRewards.CreditToday(ref totalPoints);
        if (paid > 0)
        {
            menuBalance.text = WearableManager.Balance.ToString("N0");
            loginShortcut.text = $"Daily\n+{paid:N0}";
            loginShortcut.color = PageGold;
            receiptUntil = Time.unscaledTime + 4f;
        }
        if (!loginPanel) return;
        int day = DailyLoginRewards.Streak;
        bool credited = day > 0 && displayedLoginDate == DailyLoginRewards.LastDay;
        loginBalance.text = WearableManager.Balance.ToString("N0");
        loginStatus.text = credited
            ? $"Day {day} of 7   +{DailyLoginRewards.Amount(day):N0} points added"
            : "Rewards resume after your last login date";
        for (int i=0;i<6;i++)
        {
            bool today = credited && i+1 == day;
            loginCards[i].sprite = today ? pageGreen : i < day ? pagePurple : pageDark;
            loginDays[i].text = today ? "TODAY" : $"DAY {i+1}";
            loginDays[i].color = i < day ? PageGold : Color.white;
            loginCards[i].transform.Find("Collected").gameObject.SetActive(i < day);
        }
        loginCards[6].sprite = day == 7 ? pageGreen : pageGold;
        loginJackpot.text = day == 7 ? "DAY 7 COLLECTED!" : "DAY 7 BONUS";
        UpdateLoginClock();
    }

    void ShowRewardsLabel()
    {
        receiptUntil = 0;
        loginShortcut.text = "Rewards";
        loginShortcut.color = Color.white;
    }

    void OpenLoginRewards()
    {
        if (!loginPanel) BuildLoginCalendar();
        RefreshLoginRewards();
        FadePanel(mainMenuPanel,false);
        FadePanel(loginPanel,true);
    }

    void BuildLoginCalendar()
    {
        loginPanel = BuildFullScreenPanel("LoginRewards",Color.black,out var root);
        BuildTopBarBackArrow(root,"DAILY REWARDS",ShowMainMenu);
        loginBalance = PageBalance(root);
        loginStatus = MenuLabel(root,"",42,.04f,.18f,.92f,.055f);
        loginStatus.color = PageGold;
        Sprite[] prizes = {
            pageSkin.Slice(false,4,180,62,51), pageSkin.Slice(false,66,180,62,51),
            pageSkin.Slice(false,190,180,62,51), pageGem, pageStar, pageSkin.Item(2)
        };
        for (int i=0;i<6;i++)
        {
            var card = Art(root,"Day "+(i+1),pageDark,.039f+.311f*(i%3),.252f+.19f*(i/3),.3f,.178f);
            card.pixelsPerUnitMultiplier = 2.6f;
            loginCards[i] = card;
            loginDays[i] = MenuLabel(card.transform,"",34,.11f,.11f,.78f,.16f);
            Art(card.transform,"Prize",prizes[i],.2f,.28f,.6f,.38f);
            MenuLabel(card.transform,$"+{DailyLoginRewards.Amount(i+1):N0}",38,.09f,.675f,.82f,.18f);
            Art(card.transform,"Collected",pageSkin.Slice(false,132,242,56,57),.735f,.005f,.26f,.26f);
        }
        var jackpot = Art(root,"Day 7",pageGold,.04f,.635f,.92f,.192f);
        loginCards[6] = jackpot;
        jackpot.pixelsPerUnitMultiplier = 1.5f;
        var chest = Art(jackpot.transform,"Treasure",missionChest,.07f,.11f,.32f,.75f);
        Animate(chest,MenuTileMotion.Effect.Gem,0);
        loginJackpot = MenuLabel(jackpot.transform,"",43,.39f,.19f,.52f,.22f);
        loginJackpot.color = PageGold;
        MenuLabel(jackpot.transform,$"+{DailyLoginRewards.Amount(7):N0}",74,.38f,.415f,.54f,.32f);
        var timer = Art(root,"Reset timer",pageDark,.14f,.833f,.72f,.073f);
        timer.pixelsPerUnitMultiplier = 2.5f;
        loginClock = MenuLabel(timer.transform,"",36,.09f,.1f,.82f,.75f);
        MenuLabel(root,"Visit daily. Missing a day restarts the streak.",31,.04f,.921f,.92f,.044f);
        loginPanel.SetActive(false);
    }

    void UpdateLoginClock()
    {
        if (DailyLoginRewards.LastDay > displayedLoginDate)
        {
            loginClock.text = "Check your device date";
            return;
        }
        var remaining = DailyChallenge.TimeUntilNextChallenge;
        loginClock.text = $"Next reward in {remaining.Hours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}";
    }

    void TickLoginRewards()
    {
        if (Time.unscaledTime < nextLoginTick) return;
        if (receiptUntil > 0 && Time.unscaledTime >= receiptUntil) ShowRewardsLabel();
        nextLoginTick = Time.unscaledTime + 1;
        bool calendar = loginPanel && loginPanel.activeInHierarchy;
        if (!calendar && (!mainMenuPanel || !mainMenuPanel.activeInHierarchy || GameState.IsPlaying)) return;
        if (displayedLoginDate != DailyChallenge.DayNumber) RefreshLoginRewards();
        else if (calendar) UpdateLoginClock();
    }
}

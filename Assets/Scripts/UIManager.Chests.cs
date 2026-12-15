using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class UIManager
{
    GameObject chestPanel;
    Button freeChest, extraChest, chestBack;
    Image chestHero, chestLight, chestShortcut;
    Sprite mysteryChest;
    readonly Sprite[] chestArt = new Sprite[TreasureChests.Count];
    TextMeshProUGUI chestBalance, chestTitle, chestAmount, chestStatus, chestTimer;
    int chestDay, chestAttempt, chestOfferDay;
    float chestDeadline, nextChestTick;
    bool chestPending, chestLostFocus, chestRevealing, chestFailed;

    void BuildChestShortcut(Transform parent)
    {
        mysteryChest = pageSkin.Chest(-1);
        chestShortcut = Art(parent,"ChestsButton",pageGreen,.375f,.012f,.24f,.063f);
        StylePageButton(chestShortcut,pageGreen);
        chestShortcut.GetComponent<Button>().onClick.AddListener(OpenChests);
        Art(chestShortcut.transform,"Chest",mysteryChest,.035f,.02f,.37f,.93f);
        MenuLabel(chestShortcut.transform,"Chests",33,.39f,.1f,.5f,.76f);
    }

    void RefreshChestShortcut()
    {
        if (!chestShortcut) return;
        chestDay = DailyChallenge.DayNumber;
        chestShortcut.sprite = chestDay > TreasureChests.FreeDay ? pageGreen : pageDark;
    }

    void OpenChests()
    {
        if (!chestPanel) BuildChests();
        RefreshChestShortcut();
        FadePanel(mainMenuPanel,false);
        FadePanel(chestPanel,true);
        ShowChestPrize(TreasureChests.LastTier(chestDay));
        RefreshChestControls();
        if (TreasureChests.ExtraDay < chestDay) AdsManager.Instance?.PrepareRewardedAd();
    }

    void BuildChests()
    {
        chestPanel = BuildFullScreenPanel("TreasureChests",Color.black,out var root);
        BuildTopBarBackArrow(root,"TREASURE",ShowMainMenu);
        chestBack = root.Find("TopBar/BackBtn").GetComponent<Button>();
        chestBalance = PageBalance(root);
        chestLight = Art(root,"Aura",softLight,.08f,.105f,.84f,.43f);
        chestHero = Art(root,"Treasure",mysteryChest,.20f,.178f,.60f,.262f);
        for (int i=0;i<12;i++)
        {
            float angle = i*Mathf.PI/6;
            var star = Art(root,"Spark",pageStar,.476f+.28f*Mathf.Cos(angle),
                .292f+.096f*Mathf.Sin(angle),.042f,.03f);
            Animate(star,MenuTileMotion.Effect.Spark,i*.81f);
        }
        chestTitle = MenuLabel(root,"",56,.06f,.431f,.88f,.048f);
        chestAmount = MenuLabel(root,"",39,.06f,.482f,.88f,.04f);
        freeChest = MenuTile(root,"OpenFreeChest","OPEN FREE",pageGreen,pageGem,
            OpenFreeChest,.145f,.536f,.71f,.091f,wide:true);
        var ad = Art(root,"ExtraChest",pagePurple,.12f,.534f,.76f,.098f);
        StylePageButton(ad,pagePurple);
        extraChest = ad.GetComponent<Button>();
        extraChest.onClick.AddListener(RequestChestAd);
        Art(ad.transform,"Watch",pageArrow,.10f,.18f,.16f,.62f);
        MenuLabel(ad.transform,"EXTRA CHEST",46,.27f,.13f,.61f,.38f);
        MenuLabel(ad.transform,"Watch a rewarded ad",29,.25f,.51f,.65f,.31f);
        chestStatus = MenuLabel(root,"",35,.06f,.55f,.88f,.06f);
        chestStatus.color = PageGold;
        MenuLabel(root,"Rewards per chest",34,.12f,.638f,.76f,.038f).color = PageGold;
        for(int i=0;i<chestArt.Length;i++)
        {
            var prize = TreasureChests.Get(i);
            chestArt[i] = pageSkin.Chest(i);
            var card = Art(root,prize.Name,pageDark,.035f+.47f*(i%2),.683f+.107f*(i/2),.46f,.099f);
            card.pixelsPerUnitMultiplier = 2.8f;
            Art(card.transform,"Chest",chestArt[i],.05f,.085f,.32f,.8f);
            MenuLabel(card.transform,$"{prize.Name}  {prize.Odds}%",32,.39f,.15f,.52f,.31f,true).color = prize.Color;
            MenuLabel(card.transform,$"+{prize.Points:N0} pts",32,.39f,.46f,.52f,.31f,true);
        }
        var timer = Art(root,"Timer",pageDark,.115f,.906f,.77f,.062f);
        timer.pixelsPerUnitMultiplier = 2.5f;
        chestTimer = MenuLabel(timer.transform,"",32,.08f,.1f,.84f,.76f);
        chestPanel.SetActive(false);
    }

    void TickChests()
    {
        if (chestPending && Time.realtimeSinceStartup >= chestDeadline)
            FinishChestAd(chestAttempt,false);
        if (Time.unscaledTime < nextChestTick) return;
        nextChestTick = Time.unscaledTime + 1;
        bool open = chestPanel && chestPanel.activeInHierarchy;
        if (!open && (!mainMenuPanel || !mainMenuPanel.activeInHierarchy)) return;
        if (chestPending || chestRevealing) return;
        if (DailyChallenge.DayNumber != chestDay)
        {
            RefreshChestShortcut();
            chestFailed = false;
            if (open) ShowChestPrize(TreasureChests.LastTier(chestDay));
        }
        if (open) RefreshChestControls();
    }

    void RefreshChestControls()
    {
        bool busy = chestPending || chestRevealing;
        bool free = TreasureChests.FreeDay < chestDay;
        bool extra = TreasureChests.CanOpen(chestDay,true,TreasureChests.FreeDay,TreasureChests.ExtraDay);
        bool ready = AdsManager.Instance && AdsManager.Instance.IsRewardedAdReady;
        chestBack.interactable = !busy;
        freeChest.gameObject.SetActive(!busy && free);
        extraChest.gameObject.SetActive(!busy && extra && ready);
        chestStatus.gameObject.SetActive(busy || (!free && (!extra || !ready)));
        chestStatus.text = chestPending ? "Opening ad..." : chestRevealing ? "Opening chest..."
            : extra ? "Extra chest ad unavailable" : "Both chests collected!";
        if (chestFailed && extra && !busy)
            chestAmount.text = "Ad incomplete. No extra chest awarded.";
        var time = DailyChallenge.TimeUntilNextChallenge;
        chestTimer.text = chestDay < TreasureChests.FreeDay ? "Check your device date"
            : $"Daily reset in {time.Hours:00}:{time.Minutes:00}:{time.Seconds:00}";
    }

    void ShowChestPrize(int tier)
    {
        chestBalance.text = WearableManager.Balance.ToString("N0");
        chestHero.sprite = tier < 0 ? mysteryChest : chestArt[tier];
        chestTitle.color = tier < 0 ? PageGold : TreasureChests.Get(tier).Color;
        chestLight.color = chestTitle.color;
        chestTitle.text = tier < 0 ? "Daily treasure" : TreasureChests.Get(tier).Name + " chest";
        chestAmount.text = tier < 0 ? "One free chest every day" : $"+{TreasureChests.Get(tier).Points:N0} points added";
    }

    void OpenFreeChest()
    {
        if (chestPending || chestRevealing || chestDay != DailyChallenge.DayNumber) return;
        AwardChest(chestDay,false);
    }

    void RequestChestAd()
    {
        if (chestPending || chestRevealing || chestDay != DailyChallenge.DayNumber ||
            !TreasureChests.CanOpen(chestDay,true,TreasureChests.FreeDay,TreasureChests.ExtraDay)) return;
        var ads = AdsManager.Instance;
        if (!ads || !ads.IsRewardedAdReady) { RefreshChestControls(); return; }
        chestPending = true;
        chestLostFocus = false;
        chestOfferDay = chestDay;
        chestDeadline = Time.realtimeSinceStartup + 180f;
        int attempt = ++chestAttempt;
        RefreshChestControls();
        if (!ads.TryShowRewardedAd(granted => FinishChestAd(attempt,granted)))
            FinishChestAd(attempt,false);
    }

    void FinishChestAd(int attempt,bool granted)
    {
        if (!this || !chestPending || chestAttempt != attempt) return;
        chestPending = false;
        chestFailed = !granted;
        if (granted) AwardChest(chestOfferDay,true);
        else
        {
            RefreshChestControls();
            AdsManager.Instance?.PrepareRewardedAd();
        }
    }

    void AwardChest(int day,bool extra)
    {
        int tier = TreasureChests.Grant(day,extra,ref totalPoints);
        if (tier < 0) { RefreshChestControls(); return; }
        StartCoroutine(RevealChest(tier));
    }

    IEnumerator RevealChest(int tier)
    {
        chestRevealing = true;
        RefreshChestControls();
        chestHero.sprite = mysteryChest;
        chestTitle.text = chestAmount.text = "";
        float start = Time.unscaledTime;
        while (Time.unscaledTime-start < .38f)
        {
            float t = (Time.unscaledTime-start)/.38f;
            chestHero.transform.localRotation = Quaternion.Euler(0,0,Mathf.Sin(t*24)*6*t);
            chestHero.transform.localScale = Vector3.one*(1-.16f*t);
            yield return null;
        }
        chestHero.transform.localRotation = Quaternion.identity;
        ShowChestPrize(tier);
        start = Time.unscaledTime;
        while (Time.unscaledTime-start < .55f)
        {
            float t = (Time.unscaledTime-start)/.55f;
            chestHero.transform.localScale = Vector3.one*(1-.22f*Mathf.Cos(t*11)*(1-t));
            chestLight.transform.localScale = Vector3.one*(2-t);
            yield return null;
        }
        chestLight.transform.localScale = chestHero.transform.localScale = Vector3.one;
        chestRevealing = false;
        RefreshChestControls();
    }
}

using UnityEngine;
using UnityEngine.UI;
using TMPro;

public partial class UIManager
{
    Button earningsButton;
    CanvasGroup resultsActions;
    TextMeshProUGUI earningsTitle, earningsDetail;
    bool earningsPending, earningsPaid, earningsLostFocus, earningsFailed;
    int earningsAttempt;
    Coroutine earningsTimeout;

    void BuildEarningsOffer(RectTransform actions)
    {
        resultsActions = actions.gameObject.AddComponent<CanvasGroup>();
        var face = Art(actions,"DoubleEarnings",pageGold,-.06f,-.65f,1.12f,.58f);
        StylePageButton(face,pageGold);
        earningsButton = face.GetComponent<Button>();
        earningsButton.onClick.AddListener(RequestDoubleEarnings);
        Art(face.transform,"Gem",pageGem,.075f,.21f,.19f,.58f);
        earningsTitle = MenuLabel(face.transform,"",46,.26f,.15f,.65f,.34f);
        earningsTitle.color = PageGold;
        earningsDetail = MenuLabel(face.transform,"",31,.24f,.49f,.69f,.29f);
        face.gameObject.SetActive(false);
    }

    void ResetEarningsOffer()
    {
        earningsAttempt++;
        earningsPaid = earningsPending = earningsFailed = earningsLostFocus = false;
        if (earningsTimeout != null) StopCoroutine(earningsTimeout);
        earningsTimeout = null;
        if (resultsActions) resultsActions.interactable = true;
        if (earningsButton) earningsButton.gameObject.SetActive(false);
    }

    bool CanOfferEarnings()
    {
        var round = RoundManager.Instance;
        return gameIsOver && gameOverPanel && gameOverPanel.activeInHierarchy
            && !sceneTransitionPending && !GameState.IsTutorial && round && round.IsGameOver
            && !round.IsContinuePending && !rewardedContinueInProgress && scoreCreditedThisRun > 0;
    }

    void RefreshEarningsOffer()
    {
        if (!earningsButton) return;
        bool ready = AdsManager.Instance && AdsManager.Instance.IsRewardedAdReady;
        bool visible = CanOfferEarnings() && (ready || earningsPending || earningsPaid || earningsFailed);
        earningsButton.gameObject.SetActive(visible);
        if (missionResults && missionResults.gameObject.activeSelf)
        {
            // The summary sits above the highest visible results action.
            missionResults.rectTransform.anchoredPosition = visible ? Vector2.zero : Vector2.down * 203f;
            FitResultRows(visible);
        }
        if (!visible) return;

        // Leave the base score and its record alone. Only wallet earnings double.
        earningsButton.interactable = ready && !earningsPending && !earningsPaid;
        earningsTitle.text = earningsPaid ? "EARNINGS DOUBLED" : "DOUBLE EARNINGS";
        earningsDetail.text = earningsPaid ? $"{2L * scoreCreditedThisRun:N0} points earned"
            : earningsPending ? "Opening ad..."
            : earningsFailed && !ready ? "No bonus. Your points are safe."
            : earningsFailed ? $"Retry ad for +{scoreCreditedThisRun:N0} points"
            : $"Watch ad for +{scoreCreditedThisRun:N0} points";
    }

    void FitResultRows(bool offerVisible)
    {
        // Keep long catch lists clear of the mission summary and optional action.
        float height = ((RectTransform)autoGemIconsContainer.parent).rect.height;
        float available = height * .85f - 250f - (offerVisible ? 660f : 450f);
        autoGemIconsContainer.localScale = Vector3.one * Mathf.Clamp(
            available / (108f * Mathf.Max(1,spawnedIconRows.Count)), .1f, 1f);
    }

    void RequestDoubleEarnings()
    {
        if (earningsPending || earningsPaid || !CanOfferEarnings()) return;
        var ads = AdsManager.Instance;
        if (!ads) return;
        int attempt = ++earningsAttempt;
        earningsPending = true;
        earningsLostFocus = false;
        resultsActions.interactable = false;
        RefreshEarningsOffer();
        ScheduleEarningsTimeout(180f);
        if (!ads.TryShowRewardedAd(granted => FinishEarnings(attempt,granted)))
            FinishEarnings(attempt,false);
    }

    void ScheduleEarningsTimeout(float seconds)
    {
        if (earningsTimeout != null) StopCoroutine(earningsTimeout);
        earningsTimeout = StartCoroutine(WaitForEarnings(earningsAttempt,seconds));
    }

    System.Collections.IEnumerator WaitForEarnings(int attempt,float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        earningsTimeout = null;
        FinishEarnings(attempt,false);
    }

    void FinishEarnings(int attempt,bool granted)
    {
        if (!this || !earningsPending || attempt != earningsAttempt) return;
        if (earningsTimeout != null) StopCoroutine(earningsTimeout);
        earningsTimeout = null;
        earningsPending = false;
        resultsActions.interactable = true;
        earningsFailed = !granted;
        if (granted && !earningsPaid && CanOfferEarnings())
        {
            earningsPaid = true;
            totalPoints += scoreCreditedThisRun;
            PlayerPrefs.SetString("TotalPoints",totalPoints.ToString());
            PlayerPrefs.Save();
        }
        RefreshEarningsOffer();
        if (!granted) AdsManager.Instance?.PrepareRewardedAd();
    }
}

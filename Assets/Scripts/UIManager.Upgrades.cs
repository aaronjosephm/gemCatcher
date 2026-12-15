using UnityEngine;
using UnityEngine.UI;
using TMPro;

public partial class UIManager
{
    private GameObject upgradePanel;
    private TextMeshProUGUI upgradeBalance;
    private readonly TextMeshProUGUI[] upgradeLabels = new TextMeshProUGUI[4];
    private readonly Button[] upgradeButtons = new Button[4];

    void BuildUpgradeTab(Transform parent)
    {
        var go = new GameObject("Tab_upgrades", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = new Color(0.14f, 0.15f, 0.22f, 0.95f);
        ProgressText("Label", go.transform, "UPGRADES", 30f, Color.white).rectTransform.anchorMin = Vector2.zero;
        var rect = go.transform.GetChild(0).GetComponent<RectTransform>();
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        go.GetComponent<Button>().onClick.AddListener(OpenUpgradePanel);
    }

    void OpenUpgradePanel() => OpenUpgradePanel(false);

    void OpenUpgradePanel(bool fromMenu)
    {
        if (upgradePanel != null) Destroy(upgradePanel);
        upgradePanel = BuildFullScreenPanel("Upgrades", new Color(0.05f, 0.07f, 0.10f, 1f), out Transform content);
        BuildTopBarBackArrow(content, "UPGRADES", () =>
        {
            upgradePanel.SetActive(false);
            Destroy(upgradePanel);
            upgradePanel = null;
            if (fromMenu)
            {
                ShowMainMenu();
                return;
            }
            if (shopBalanceText != null) shopBalanceText.text = $"\u2666 {WearableManager.Balance:N0}";
            RefreshShopGrid();
            RefreshShopActionBar();
            FadePanel(shopPanel, true);
        });
        upgradeBalance = UpgradeLabel(content, "", 34f, 0.84f, 0.08f);
        for (int i = 0; i < AbilityUpgrades.Ids.Length; i++)
        {
            int index = i;
            float y = 0.72f - i * 0.17f;
            upgradeLabels[i] = UpgradeLabel(content, "", 32f, y, 0.07f);
            Button button = BuildPanelButton(content, "Upgrade" + i, "Upgrade",
                new Color(0.15f, 0.45f, 0.28f), Vector2.zero, new Vector2(500f, 70f),
                () => { AbilityUpgrades.Purchase(AbilityUpgrades.Ids[index]); RefreshUpgradePanel(); });
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.2f, y - 0.075f);
            rect.anchorMax = new Vector2(0.8f, y - 0.025f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            upgradeButtons[i] = button;
        }
        RefreshUpgradePanel();
        FadePanel(fromMenu ? mainMenuPanel : shopPanel, false);
        FadePanel(upgradePanel, true);
    }

    static TextMeshProUGUI UpgradeLabel(Transform parent, string value, float size, float y, float height)
    {
        var label = ProgressText("UpgradeLabel", parent, value, size, Color.white);
        var rect = label.rectTransform;
        rect.anchorMin = new Vector2(0.08f, y - height / 2f);
        rect.anchorMax = new Vector2(0.92f, y + height / 2f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return label;
    }

    void RefreshUpgradePanel()
    {
        upgradeBalance.text = $"Points: {WearableManager.Balance:N0}";
        string[] names = { "Magnet", "Shield", "Invincibility", "Probability Drive" };
        float[] baselines = { PowerUpManager.MagnetDuration, PowerUpManager.ShieldDuration,
            PowerUpManager.InvincibilityDuration, PowerUpManager.SwapDuration };
        for (int i = 0; i < AbilityUpgrades.Ids.Length; i++)
        {
            string id = AbilityUpgrades.Ids[i];
            int level = AbilityUpgrades.Level(id);
            long cost = AbilityUpgrades.Cost(id);
            float duration = baselines[i] * (1f + 0.05f * level);
            upgradeLabels[i].text = $"{names[i]}  Lv {level}/10  |  {duration:0.#}s";
            upgradeButtons[i].interactable = level < AbilityUpgrades.MaxLevel && WearableManager.Balance >= cost;
            var label = upgradeButtons[i].GetComponentInChildren<TextMeshProUGUI>();
            if (label != null) label.text = level == AbilityUpgrades.MaxLevel ? "MAX LEVEL" : $"Upgrade: {cost:N0} pts";
        }
    }
}

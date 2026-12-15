using UnityEngine;
using UnityEngine.UI;
using TMPro;

public partial class UIManager
{
    private GameObject upgradePanel;
    private TextMeshProUGUI upgradeBalance;
    private readonly TextMeshProUGUI[] upgradeLabels = new TextMeshProUGUI[AbilityUpgrades.Ids.Length];
    private readonly Button[] upgradeButtons = new Button[AbilityUpgrades.Ids.Length];

    void BuildUpgradeTab(Transform parent)
    {
        var go = new GameObject("Tab_upgrades", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        StyleTab(go.GetComponent<Image>(),"Upgrades",false);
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
            if (shopBalanceText != null) shopBalanceText.text = WearableManager.Balance.ToString("N0");
            RefreshShopGrid();
            RefreshShopActionBar();
            FadePanel(shopPanel, true);
        });
        upgradeBalance = PageBalance(content);
        for (int i = 0; i < AbilityUpgrades.Ids.Length; i++)
        {
            int index = i;
            var card = Art(content,"Ability",pageGold,.04f,.19f+i*.195f,.92f,.184f).transform;
            card.GetComponent<Image>().pixelsPerUnitMultiplier = 1.8f;
            Art(card,"Icon",pageSkin.Item(i),.07f,.16f,.24f,.64f);
            upgradeLabels[i] = MenuLabel(card,"",46,.31f,.16f,.59f,.18f);
            upgradeDetails[i] = MenuLabel(card,"",32,.30f,.34f,.61f,.14f);
            upgradeDetails[i].color = PageGold;
            var face = Art(card,"Upgrade"+i,pageGreen,.34f,.49f,.53f,.33f);
            StylePageButton(face,pageGreen);
            MenuLabel(face.transform,"",34,.09f,.09f,.82f,.76f);
            var button = face.GetComponent<Button>();
            button.onClick.AddListener(() => { AbilityUpgrades.Purchase(AbilityUpgrades.Ids[index]); RefreshUpgradePanel(); });
            upgradeButtons[i] = button;
        }
        RefreshUpgradePanel();
        FadePanel(fromMenu ? mainMenuPanel : shopPanel, false);
        FadePanel(upgradePanel, true);
    }

    readonly TextMeshProUGUI[] upgradeDetails = new TextMeshProUGUI[AbilityUpgrades.Ids.Length];

    void RefreshUpgradePanel()
    {
        upgradeBalance.text = WearableManager.Balance.ToString("N0");
        string[] names = { "Magnet", "Shield", "Invincibility", "Probability Drive" };
        float[] baselines = { PowerUpManager.MagnetDuration, PowerUpManager.ShieldDuration,
            PowerUpManager.InvincibilityDuration, PowerUpManager.SwapDuration };
        for (int i = 0; i < AbilityUpgrades.Ids.Length; i++)
        {
            string id = AbilityUpgrades.Ids[i];
            int level = AbilityUpgrades.Level(id);
            long cost = AbilityUpgrades.Cost(id);
            float duration = baselines[i] * (1f + 0.05f * level);
            upgradeLabels[i].text = names[i];
            upgradeDetails[i].text = $"Level {level}/{AbilityUpgrades.MaxLevel}    {duration:0.##}s";
            if (level < AbilityUpgrades.MaxLevel)
                upgradeDetails[i].text += $" to {duration + .05f * baselines[i]:0.##}s";
            upgradeButtons[i].interactable = level < AbilityUpgrades.MaxLevel && WearableManager.Balance >= cost;
            var label = upgradeButtons[i].GetComponentInChildren<TextMeshProUGUI>();
            if (label != null) label.text = level == AbilityUpgrades.MaxLevel ? "MAX LEVEL" : $"Upgrade   {cost:N0}";
        }
    }
}

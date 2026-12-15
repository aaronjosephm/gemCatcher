using TMPro;
using UnityEngine;

public partial class UIManager
{
    CanvasGroup perfectPopup;
    TextMeshProUGUI perfectScore, perfectTitle;
    UnityEngine.UI.Image perfectHalo, perfectBadge;
    readonly RectTransform[] perfectCrown = new RectTransform[ComboManager.MaxPerfectTier];
    float perfectPower;
    readonly RectTransform[] perfectStars = new RectTransform[6];
    Vector2 perfectOrigin;
    float perfectAge;

    void BuildPerfectPopup()
    {
        var root = MenuRegion(UiRoot, "PerfectCatch", .5f, .5f, 0, 0);
        root.sizeDelta = new Vector2(370, 148);
        perfectPopup = root.gameObject.AddComponent<CanvasGroup>();
        perfectPopup.blocksRaycasts = false;
        perfectHalo = Art(root, "Halo", softLight, 0, -.5f, 1, 2);
        perfectBadge = Art(root, "Badge", pageDark, -.08f, -.15f, 1.16f, 1.38f);
        perfectTitle = MenuLabel(root, "PERFECT!", 65, .085f, .015f, .83f, .55f);
        perfectTitle.transform.localRotation = Quaternion.Euler(0, 0, 2);
        for (int i = 0; i < perfectCrown.Length; i++)
            perfectCrown[i] = Art(root, "Tier", pageStar, .43f, .325f, .14f, .35f).rectTransform;
        perfectScore = MenuLabel(root, "", 42, .075f, .50f, .85f, .42f);
        for (int i = 0; i < perfectStars.Length; ++i)
            perfectStars[i] = Art(root, "Spark", pageStar, .45f, .375f, .1f, .25f).rectTransform;
    }

    void ShowPerfectCatch(int total, int bonus, Vector3 world)
    {
        var camera = Camera.main;
        if (!camera || !UiRoot) return;
        if (!perfectPopup) BuildPerfectPopup();
        var parent = (RectTransform)UiRoot;
        var uiCamera = hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : hudCanvas.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, camera.WorldToScreenPoint(world),
            uiCamera, out perfectOrigin);
        int count = ComboManager.PerfectCount;
        int tier = ComboManager.PerfectTier;
        perfectPower = (tier - 1f) / (ComboManager.MaxPerfectTier - 1);
        float margin = Mathf.Min(parent.rect.width * .5f, 270 + 44 * perfectPower);
        perfectOrigin.x = Mathf.Clamp(perfectOrigin.x, parent.rect.xMin + margin, parent.rect.xMax - margin);
        perfectBadge.sprite = tier == ComboManager.MaxPerfectTier ? pageGold : pageDark;
        perfectTitle.text = count == 1 ? "PERFECT!" : $"PERFECT x{count}";
        perfectTitle.color = Color.Lerp(ComboManager.PerfectColor, Color.white, .28f);
        perfectHalo.color = ComboManager.PerfectColor;
        for (int i = 0; i < perfectCrown.Length; i++)
        {
            var star = perfectCrown[i];
            star.gameObject.SetActive(i < tier);
            float offset = i - (tier - 1) * .5f;
            star.anchoredPosition = new Vector2(offset * 54, 115 - offset * offset * 4);
            star.localRotation = Quaternion.Euler(0, 0, -offset * 10);
        }
        perfectOrigin.y += 135;
        perfectScore.text = $"+{total - bonus}  <color=#FFDF52>+{bonus} BONUS</color>";
        perfectPopup.gameObject.SetActive(true);
        perfectPopup.transform.SetAsLastSibling();
        perfectAge = 0;
        TickPerfectCatch();
    }

    void TickPerfectCatch()
    {
        if (!perfectPopup || !perfectPopup.gameObject.activeSelf) return;
        perfectAge += Time.deltaTime;
        float t = perfectAge / (.82f + .14f * perfectPower);
        if (t >= 1 || !GameState.IsPlaying)
        {
            perfectPopup.gameObject.SetActive(false);
            return;
        }
        var root = (RectTransform)perfectPopup.transform;
        float pop = Mathf.SmoothStep(0, 1, t * 7);
        float settle = Mathf.SmoothStep(0, 1, (t - .14f) * 5);
        root.localScale = Vector3.one * (.6f + .52f * pop - .12f * settle);
        root.localScale *= 1 + .12f * perfectPower * pop;
        perfectHalo.rectTransform.localScale = Vector3.one * (1 + perfectPower * (.55f + .3f * settle));
        for (int i = 0; i < perfectCrown.Length; i++)
        {
            float rise = Mathf.Clamp01((t - i * .022f) * 6);
            perfectCrown[i].localScale = Vector3.one * (rise + .48f * Mathf.Sin(Mathf.PI * rise));
        }
        root.anchoredPosition = perfectOrigin + Vector2.up * (120 * t + 28 * pop);
        perfectPopup.alpha = 1 - Mathf.SmoothStep(0, 1, (t - .61f) / .39f);
        float spread = 1 - (1 - t) * (1 - t);
        for (int i = 0; i < perfectStars.Length; ++i)
        {
            var star = perfectStars[i];
            float row = i % 3 - 1;
            star.anchoredPosition = new Vector2((i < 3 ? -1 : 1) * (186 + (row == 0 ? 72 : 28) * spread),
                row * (30 + (95 + 65 * perfectPower) * spread) - 50 * t * t);
            star.localScale = Vector3.one * (1 - t) * (1 + .45f * perfectPower) * (row == 0 ? 1.4f : 1);
            star.localRotation = Quaternion.Euler(0, 0, i * 55 + 160 * t);
        }
    }
}

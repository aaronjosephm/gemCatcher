using TMPro;
using UnityEngine;

public partial class UIManager
{
    CanvasGroup perfectPopup;
    TextMeshProUGUI perfectScore;
    readonly RectTransform[] perfectStars = new RectTransform[6];
    Vector2 perfectOrigin;
    float perfectAge;

    void BuildPerfectPopup()
    {
        var root = MenuRegion(UiRoot, "PerfectCatch", .5f, .5f, 0, 0);
        root.sizeDelta = new Vector2(370, 148);
        perfectPopup = root.gameObject.AddComponent<CanvasGroup>();
        perfectPopup.blocksRaycasts = false;
        Art(root, "Halo", softLight, 0, -.5f, 1, 2).color = new Color(1, .5f, .03f, .8f);
        Art(root, "Badge", pageDark, -.08f, -.15f, 1.16f, 1.38f).color = new Color(1, 1, 1, .93f);
        var title = MenuLabel(root, "PERFECT!", 65, .04f, 0, .92f, .55f);
        title.color = new Color(1, .88f, .21f);
        title.transform.localRotation = Quaternion.Euler(0, 0, 4);
        perfectScore = MenuLabel(root, "", 42, .04f, .50f, .92f, .42f);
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
        perfectOrigin.x = Mathf.Clamp(perfectOrigin.x, parent.rect.xMin + 268, parent.rect.xMax - 268);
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
        float t = perfectAge / .82f;
        if (t >= 1 || !GameState.IsPlaying)
        {
            perfectPopup.gameObject.SetActive(false);
            return;
        }
        var root = (RectTransform)perfectPopup.transform;
        float pop = Mathf.SmoothStep(0, 1, t * 7);
        float settle = Mathf.SmoothStep(0, 1, (t - .14f) * 5);
        root.localScale = Vector3.one * (.6f + .52f * pop - .12f * settle);
        root.anchoredPosition = perfectOrigin + Vector2.up * (120 * t + 28 * pop);
        perfectPopup.alpha = 1 - Mathf.SmoothStep(0, 1, (t - .61f) / .39f);
        float spread = 1 - (1 - t) * (1 - t);
        for (int i = 0; i < perfectStars.Length; ++i)
        {
            var star = perfectStars[i];
            float row = i % 3 - 1;
            star.anchoredPosition = new Vector2((i < 3 ? -1 : 1) * (186 + (row == 0 ? 72 : 28) * spread),
                row * (30 + 95 * spread) - 50 * t * t);
            star.localScale = Vector3.one * (1 - t) * (row == 0 ? 1.4f : 1);
            star.localRotation = Quaternion.Euler(0, 0, i * 55 + 160 * t);
        }
    }
}

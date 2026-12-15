using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class MenuTileMotion : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public enum Effect { Button, Gem, Spark, Stream, Shine, Glow }
    public Effect effect;
    public float phase;
    bool pressed;
    Button button;
    RectTransform rect;
    Image graphic;

    void Awake()
    {
        button = GetComponent<Button>();
        rect = (RectTransform)transform;
        graphic = GetComponent<Image>();
    }

    void OnDisable() { pressed = false; transform.localScale = Vector3.one; }
    public void OnPointerDown(PointerEventData e) { pressed = button && button.IsInteractable(); }
    public void OnPointerUp(PointerEventData e) { pressed = false; }
    public void OnPointerExit(PointerEventData e) { pressed = false; }

    void Update()
    {
        float t = Time.unscaledTime + phase;
        switch (effect)
        {
            case Effect.Button:
                rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * (pressed ? .94f : 1f),
                    1 - Mathf.Exp(-24 * Time.unscaledDeltaTime));
                break;
            case Effect.Gem:
                rect.anchoredPosition = new Vector2(6*Mathf.Sin(t), 13*Mathf.Sin(1.8f*t));
                rect.localRotation = Quaternion.Euler(0,0,7*Mathf.Cos(t));
                break;
            case Effect.Glow:
                graphic.color = new Color(1,.08f,.82f,.65f+.22f*Mathf.Sin(t*2));
                break;
            case Effect.Spark:
                float pulse = Mathf.Pow(Mathf.Max(0, Mathf.Sin(2*t)), 3);
                rect.anchoredPosition = Vector2.up * (Mathf.Repeat(t, Mathf.PI)*35);
                rect.localScale = Vector3.one * pulse;
                break;
            case Effect.Stream:
                float flow = Mathf.Repeat(t * (1.3f + phase%1), 1);
                rect.anchoredPosition = Vector2.down * (((RectTransform)rect.parent).rect.height * flow);
                graphic.canvasRenderer.SetAlpha(.55f * Mathf.Sin(flow*Mathf.PI));
                break;
            case Effect.Shine:
                float sweep = Mathf.Clamp01(Mathf.Repeat(t, 5) / 1.1f);
                rect.anchoredPosition = Vector2.right * ((sweep-.5f)*.68f*((RectTransform)rect.parent).rect.width);
                graphic.canvasRenderer.SetAlpha(.5f * Mathf.Sin(sweep*Mathf.PI));
                break;
        }
    }
}

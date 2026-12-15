using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class MenuTileMotion : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    Image image;
    Button button;
    bool pressed;
    float phase;
    void Awake(){ image=GetComponent<Image>(); button=GetComponent<Button>(); phase=Random.Range(0f,6.28f); }
    void OnDisable(){ pressed=false; transform.localScale=Vector3.one; }
    public void OnPointerDown(PointerEventData e){ if(button!=null && button.IsInteractable()) pressed=true; }
    public void OnPointerUp(PointerEventData e){ pressed=false; }
    public void OnPointerExit(PointerEventData e){ pressed=false; }
    void Update()
    {
        float t=Time.unscaledTime;
        float target=pressed?.95f:1f;
        transform.localScale=Vector3.Lerp(transform.localScale,Vector3.one*target,1f-Mathf.Exp(-18f*Time.unscaledDeltaTime));
        if(image!=null && button!=null && button.IsInteractable() && !pressed)
        {
            float glow=1f+.045f*Mathf.Sin(t*1.4f+phase);
            image.color=new Color(glow,glow,glow,1f);
        }
    }
}

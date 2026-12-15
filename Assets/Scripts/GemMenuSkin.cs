using UnityEngine;
using UnityEngine.UI;
using TMPro;

public static class GemMenuSkin
{
    public static bool Apply(Button button, string skin, string icon, string label)
    {
        var texture = Resources.Load<Texture2D>("UI/MenuKit/"+skin);
        if (!texture) return false;
        var image = button.GetComponent<Image>();
        if (!image) return false;
        float border = Mathf.Min(texture.width,texture.height)*.24f;
        image.sprite = Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),
            new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(border,border,border,border));
        image.type=Image.Type.Sliced;
        image.preserveAspect=false;
        image.color=Color.white;
        foreach (Transform child in button.transform)
            child.gameObject.SetActive(false);
        var iconTexture=Resources.Load<Texture2D>("UI/MenuKit/"+icon);
        if(iconTexture)
        {
            var go=new GameObject("Icon",typeof(RectTransform),typeof(Image));
            go.transform.SetParent(button.transform,false);
            var rect=go.GetComponent<RectTransform>();
            rect.anchorMin=new Vector2(.06f,.15f); rect.anchorMax=new Vector2(.30f,.85f);
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            var graphic=go.GetComponent<Image>();
            graphic.sprite=Sprite.Create(iconTexture,new Rect(0,0,iconTexture.width,iconTexture.height),new Vector2(.5f,.5f));
            graphic.preserveAspect=true; graphic.raycastTarget=false;
        }
        var textGo=new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI));
        textGo.transform.SetParent(button.transform,false);
        var r=textGo.GetComponent<RectTransform>();
        r.anchorMin=new Vector2(iconTexture?.32f:.08f,.12f); r.anchorMax=new Vector2(.94f,.88f);
        r.offsetMin=r.offsetMax=Vector2.zero;
        var tmp=textGo.GetComponent<TextMeshProUGUI>();
        tmp.text=label; tmp.fontStyle=FontStyles.Bold; tmp.color=Color.white;
        tmp.alignment=TextAlignmentOptions.Center; tmp.enableAutoSizing=true;
        tmp.fontSizeMin=12; tmp.fontSizeMax=48; tmp.raycastTarget=false;
        return true;
    }
}

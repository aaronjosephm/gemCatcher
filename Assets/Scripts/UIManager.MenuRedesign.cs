using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using TMPro;

public partial class UIManager
{
    RectTransform MenuRegion(Transform parent, string name, float x0, float y0, float x1, float y1)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<RectTransform>();
        r.anchorMin = new Vector2(x0,y0); r.anchorMax = new Vector2(x1,y1);
        r.offsetMin = r.offsetMax = Vector2.zero;
        return r;
    }

    TextMeshProUGUI MenuLabel(Transform parent, string name, string value, float size, Color color, float x0, float y0, float x1, float y1)
    {
        var r = MenuRegion(parent,name,x0,y0,x1,y1);
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = value; t.fontSize = size; t.fontStyle = FontStyles.Bold;
        t.color = color; t.alignment = TextAlignmentOptions.Center;
        t.enableAutoSizing = true; t.fontSizeMin = 12; t.fontSizeMax = size;
        t.raycastTarget = false;
        return t;
    }

    Button MenuTile(Transform parent, string name, string label, string resource, Color color, UnityAction action, float x0,float y0,float x1,float y1)
    {
        var slot = MenuRegion(parent,name+"Slot",x0,y0,x1,y1);
        string skin = name == "PlayButton" ? "GreenButton" : name == "EndlessButton" ? "RedButton" : name == "DailyButton" ? "PurpleButton" : "NavigationTile";
        var texture = Resources.Load<Texture2D>("UI/Redesign/" + skin);
        Button b;
        if (texture != null)
        {
            var surface = MenuRegion(slot,name,0,0,1,1);
            var image = surface.gameObject.AddComponent<Image>();
            float border = Mathf.Min(texture.width, texture.height) * .22f;
            image.sprite = Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(border,border,border,border));
            image.type = Image.Type.Sliced;
            b = surface.gameObject.AddComponent<Button>();
            b.targetGraphic = image;
            b.onClick.AddListener(action);
            var iconTexture = Resources.Load<Texture2D>("UI/Redesign/" + name + "Icon");
            if(iconTexture != null)
            {
                var icon = MenuRegion(surface,"Icon",.08f,.18f,.30f,.82f).gameObject.AddComponent<Image>();
                icon.sprite = CreateSprite(iconTexture);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
            MenuLabel(surface,"Label",label.ToUpperInvariant(),38,Color.white,iconTexture != null ? .32f : .05f,.08f,.95f,.92f);
        }
        else
            b = string.IsNullOrEmpty(resource) ? BuildStackedMenuButton(slot,name,label,color,action) : BuildImageMenuButton(slot,name,label,resource,color,action);
        var r = b.GetComponent<RectTransform>();
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        r.localScale = Vector3.one;
        string menuKitSkin = name == "PlayButton" ? "GreenButtonBase" :
            name == "EndlessButton" ? "RedButtonBase" :
            name == "DailyButton" ? "PurpleButtonBase" : "NavigationTileBase";
        GemMenuSkin.Apply(b,menuKitSkin,name+"Icon",label);
        b.gameObject.AddComponent<MenuTileMotion>();
        return b;
    }

    void BuildRedesignedMenuControls(Transform parent)
    {
        Color gold = new Color(1f,.83f,.38f);
        var card = MenuRegion(parent,"CampaignProgress",.07f,.45f,.93f,.60f);
        var bg = card.gameObject.AddComponent<Image>();
        bg.color = new Color(.12f,.07f,.28f,.97f);
        bg.raycastTarget = false;
        var outline = card.gameObject.AddComponent<Outline>();
        outline.effectColor = gold; outline.effectDistance = new Vector2(2,-2);
        int stars=0, completed=0;
        foreach(var level in LevelManager.AllLevels)
        {
            int mastery = LevelManager.GetMastery(level.id);
            stars += mastery;
            if(mastery>0) completed++;
        }
        MenuLabel(card,"Heading","CAMPAIGN",30,gold,.04f,.70f,.96f,.98f);
        MenuLabel(card,"World",LevelManager.CurrentConfig.displayName,38,Color.white,.04f,.38f,.96f,.72f);
        MenuLabel(card,"Mastery",completed+" / "+LevelManager.AllLevels.Length+" worlds   •   "+stars+" / "+(LevelManager.AllLevels.Length*3)+" stars",24,gold,.03f,.02f,.97f,.30f);
        var track = MenuRegion(card,"ProgressTrack",.08f,.31f,.92f,.37f);
        track.gameObject.AddComponent<Image>().color = new Color(.03f,.02f,.10f);
        var fill = MenuRegion(track,"Fill",0,0,Mathf.Clamp01((float)completed/LevelManager.AllLevels.Length),1);
        fill.gameObject.AddComponent<Image>().color = new Color(.15f,.8f,1f);
        MenuTile(parent,"PlayButton","Play","UI/PlayButton",Color.green,OnPlayClicked,.13f,.32f,.87f,.44f);
        MenuTile(parent,"EndlessButton","Endless","UI/EndlessButton",Color.red,OnEndlessClicked,.05f,.20f,.49f,.31f);
        MenuTile(parent,"DailyButton","Daily Challenge",null,new Color(.45f,.18f,.75f),OnDailyChallengeClicked,.51f,.20f,.95f,.31f);
        MenuTile(parent,"LevelsButton","Levels","UI/LevelsButton",Color.blue,OnLevelsClicked,.03f,.025f,.32f,.115f);
        MenuTile(parent,"ShopButton","Shop","UI/ShopButton",Color.magenta,OnShopClicked,.35f,.025f,.65f,.115f);
        MenuTile(parent,"SettingsButton","Settings","UI/SettingsButton",Color.gray,OnSettingsButtonClicked,.77f,.925f,.98f,.99f);
        if(IAPManager.RemoveAdsPurchaseEnabled)
        {
            removeAdsMenuButton=MenuTile(parent,"RemoveAdsButton","Remove Ads","UI/RemoveAdsButton",gold,OnRemoveAdsClicked,.68f,.025f,.97f,.115f);
            RefreshRemoveAdsButton();
        }
    }
}

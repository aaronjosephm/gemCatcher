using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using TMPro;
using Effect = MenuTileMotion.Effect;

public partial class UIManager
{
    TextMeshProUGUI menuBalance, menuWorld, menuStars, menuCompleted;
    RawImage menuPreview;
    Image[] worldSegments;
    TMP_FontAsset menuFont;
    Sprite softLight;

    // Normalized safe-area layout, with y measured down from the top.
    RectTransform MenuRegion(Transform parent, string name, float x,float y,float w,float h)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent,false);
        r.anchorMin = new Vector2(x,1-y-h);
        r.anchorMax = new Vector2(x+w,1-y);
        r.offsetMin = r.offsetMax = Vector2.zero;
        return r;
    }

    Image Art(Transform parent,string name,Sprite sprite,float x,float y,float w,float h)
    {
        var image = MenuRegion(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        if (sprite && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
        else image.preserveAspect = true;
        return image;
    }

    TextMeshProUGUI MenuLabel(Transform parent,string value,float size,float x,float y,float w,float h,bool left=false)
    {
        var t = MenuRegion(parent,"Label",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = menuFont;
        t.text = value;
        t.alignment = left ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Midline;
        t.enableAutoSizing = true;
        t.fontSizeMin = 12;
        t.fontSizeMax = size;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        var shadow = t.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0,0,0,.85f);
        shadow.effectDistance = new Vector2(1,-4);
        return t;
    }

    static void Animate(Image image,Effect effect,float phase)
    {
        var motion = image.gameObject.AddComponent<MenuTileMotion>();
        motion.effect = effect;
        motion.phase = phase;
    }

    Button MenuTile(Transform parent,string name,string label,Sprite frame,Sprite icon,UnityAction action,
        float x,float y,float w,float h,bool stacked=false,bool wide=false)
    {
        var face = Art(parent,name,frame,x,y,w,h);
        face.raycastTarget = true;
        var b = face.gameObject.AddComponent<Button>();
        b.targetGraphic = face;
        if (action != null) b.onClick.AddListener(action);
        Animate(face,Effect.Button,0);
        if (stacked)
        {
            Art(face.transform,"Icon",icon,.18f,-.04f,.64f,.68f);
            MenuLabel(face.transform,label,40,.08f,.59f,.84f,.28f);
        }
        else if (label == "")
            Art(face.transform,"Icon",icon,.17f,.15f,.66f,.7f);
        else
        {
            bool play = name == "PlayButton";
            Art(face.transform,"Icon",icon,wide ? .13f : play ? .21f : .09f,.18f,wide ? .16f : play ? .18f : .25f,.61f);
            MenuLabel(face.transform,label,play ? 104 : 58,wide ? .3f : play ? .39f : .34f,.13f,wide ? .55f : play ? .4f : .56f,.68f);
            var shine = Art(face.transform,"Reflection",softLight,.37f,.045f,.26f,.16f);
            shine.preserveAspect = false;
            shine.rectTransform.localRotation = Quaternion.Euler(0,0,-4);
            Animate(shine,Effect.Shine,x*5+y);
        }
        return b;
    }

    void BuildRedesignedMenuControls(Transform parent)
    {
        var panel = parent.parent;
        var skin = panel.gameObject.AddComponent<GemMenuSkin>();
        PreparePages(skin);
        softLight = skin.CreateLight();
        menuFont = Resources.Load<TMP_FontAsset>("Fonts/Fredoka One SDF");
        var cave = MenuRegion(panel,"Crystal Cave",0,0,1,1).gameObject.AddComponent<RawImage>();
        cave.texture = Resources.Load<Texture2D>("UI/MenuKit/Cave");
        cave.raycastTarget = false;
        cave.transform.SetAsFirstSibling();
        for (int tier=0;tier<2;tier++)
        {
            var falls = MenuRegion(cave.transform,"Falls",tier==0 ? .863f : .828f,tier==0 ? .15f : .23f,.045f,.066f);
            for(int i=0;i<8;i++)
            {
                var streak = Art(falls,"Water",softLight,i/8f,-.1f,.14f,.45f);
                streak.preserveAspect = false;
                streak.color = new Color(.55f,.96f,1);
                Animate(streak,Effect.Stream,i*.372f+tier);
            }
        }
        Animate(Art(parent,"Aura",softLight,.09f,-.015f,.82f,.39f),Effect.Glow,0);
        Art(parent,"Logo",skin.Slice(false,18,0,220,173),.145f,.014f,.71f,.307f);
        float[] gemRows = { .273f,.309f,.309f,.273f };
        for(int i=0;i<4;i++)
        {
            var gem = Art(parent,"Floating Gem",skin.Slice(false,4+i*62,180,62,51),.18f+i*.17f,gemRows[i],.127f,.063f);
            Animate(gem,Effect.Gem,i*1.37f);
        }
        var star = pageStar;
        for(int i=0;i<24;i++)
        {
            float size = .024f + i%4*.012f;
            Animate(Art(parent,"Spark",softLight,.04f+(i*.381966f)%.9f,.09f+(i*.127f)%.75f,size,size),
                Effect.Spark,i*.71f);
        }
        var dark = pageDark;
        var nav = skin.Slice(true,0,260,256,57,30);
        var wallet = Art(parent,"Balance",dark,.015f,.012f,.35f,.055f).transform;
        wallet.GetComponent<Image>().pixelsPerUnitMultiplier = 3;
        Art(wallet,"Gem",pageGem,0,0,.26f,1);
        menuBalance = MenuLabel(wallet,"",36,.24f,.12f,.68f,.72f);
        MenuTile(parent,"SettingsButton","",dark,skin.Slice(false,192,242,58,57),OnSettingsButtonClicked,.875f,.01f,.11f,.074f).GetComponent<Image>().pixelsPerUnitMultiplier = 3;

        var gold = new Color(1,.86f,.31f);
        var card = Art(parent,"Campaign",pageGold,.044f,.37f,.912f,.17f).transform;
        var preview = Art(card,"Frame",CreateUiRoundedSprite(),.08f,.18f,.19f,.64f);
        preview.color = new Color(.78f,.48f,1);
        var crop = Art(preview.transform,"Crop",CreateUiRoundedSprite(),.017f,.017f,.966f,.966f);
        crop.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        menuPreview = MenuRegion(crop.transform,"World",0,0,1,1).gameObject.AddComponent<RawImage>();
        menuPreview.raycastTarget = false;
        menuPreview.uvRect = new Rect(0,.23f,1,.54f);
        MenuLabel(card,"CAMPAIGN",34,.30f,.16f,.41f,.15f,true).color = gold;
        menuWorld = MenuLabel(card,"",48,.30f,.29f,.43f,.21f,true);
        Art(card,"Mastery",star,.74f,.24f,.07f,.23f);
        menuStars = MenuLabel(card,"",34,.81f,.24f,.126f,.23f);
        menuStars.color = gold;
        var bar = MenuRegion(card,"Progress",.30f,.53f,.63f,.119f);
        Art(bar,"Track",CreateUiRoundedSprite(),0,0,1,1).color = new Color(.54f,.31f,.94f);
        Art(bar,"Inset",CreateUiRoundedSprite(),.004f,.07f,.992f,.86f).color = new Color(.05f,.02f,.14f);
        worldSegments = new Image[LevelManager.AllLevels.Length];
        float width = .98f/worldSegments.Length;
        for(int i=0;i<worldSegments.Length;i++)
        {
            var segment = Art(bar,"World",CreateUiRoundedSprite(),.01f+i*width,.16f,width-.004f,.68f);
            Art(segment.transform,"Highlight",softLight,.05f,.02f,.9f,.4f).preserveAspect = false;
            worldSegments[i] = segment;
        }
        menuCompleted = MenuLabel(card,"",29,.30f,.65f,.62f,.16f,true);
        MenuTile(parent,"PlayButton","PLAY",pageGreen,pageArrow,
            OnPlayClicked,.14f,.54f,.72f,.126f);
        var infinity = skin.Slice(false,68,246,60,49);
        MenuTile(parent,"EndlessButton","ENDLESS",pageRed,infinity,
            OnEndlessClicked,.03f,.677f,.46f,.119f);
        MenuTile(parent,"DailyButton","DAILY\nCHALLENGE",pagePurple,skin.Slice(false,132,242,56,57),
            OnDailyChallengeClicked,.51f,.677f,.46f,.119f);
        float step = .96f / (IAPManager.RemoveAdsPurchaseEnabled ? 5 : 4);
        Button Dock(int index,string name,string label,Sprite icon,UnityAction action) =>
            MenuTile(parent,name,label,nav,icon,action,.02f+step*(index+.05f),.849f,step*.9f,.117f,true);
        Dock(0,"LevelsButton","Levels",skin.Slice(false,5,313,62,54),OnLevelsClicked);
        var chest = skin.Slice(false,68,310,60,60);
        Dock(1,"ShopButton","Shop",chest,OnShopClicked);
        Dock(2,"UpgradesButton","Upgrades",star,() => OpenUpgradePanel(true));
        BuildMissionDock(Dock(3,"MissionsButton","Missions",skin.Slice(false,132,242,56,57),OpenMissions),chest,infinity);
        BuildLoginShortcut(parent);
        BuildChestShortcut(parent);
        if(IAPManager.RemoveAdsPurchaseEnabled)
            removeAdsMenuButton = Dock(4,"RemoveAdsButton","Remove Ads",skin.Slice(false,130,313,59,56),OnRemoveAdsClicked);
    }

    void RefreshMenuProgress()
    {
        if (!menuBalance) return;
        var levels = LevelManager.AllLevels;
        var world = LevelManager.CurrentConfig;
        int stars=0, completed=0;
        for(int i=0;i<levels.Length;i++)
        {
            int count = LevelManager.GetMastery(levels[i].id);
            stars += count;
            if(count>0) completed++;
            worldSegments[i].transform.GetChild(0).gameObject.SetActive(count>0);
            worldSegments[i].color = count>0 ? Color.cyan : new Color(.09f,.04f,.18f);
            if(levels[i].id == world.id) menuWorld.text = $"Level {i+1} - {world.displayName}";
        }
        menuStars.text = $"{stars} / {levels.Length*3}";
        menuCompleted.text = $"{completed} of {levels.Length} Worlds Completed";
        menuBalance.text = WearableManager.Balance.ToString("N0");
        menuPreview.texture = Resources.Load<Texture2D>(world.backgroundResource ?? "Backgrounds/SpaceBackground");
    }
}

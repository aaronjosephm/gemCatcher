using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;

public partial class UIManager
{
    GemMenuSkin pageSkin;
    Sprite pageGold, pageDark, pagePurple, pageGreen, pageRed, pageStar, pageGem, pageArrow;
    static readonly Color PageGold = new Color(1,.85f,.34f);

    void PreparePages(GemMenuSkin skin)
    {
        pageSkin = skin;
        pageGold = skin.Slice(true,0,5,256,74,39);
        pageDark = skin.Slice(true,0,320,256,60,31);
        pagePurple = skin.Slice(true,0,200,256,58,31);
        pageGreen = skin.Slice(true,0,80,256,61,32);
        pageRed = skin.Slice(true,0,142,256,57,30);
        pageStar = skin.Slice(false,192,313,56,55);
        pageGem = skin.Slice(false,128,180,62,51);
        pageArrow = skin.Slice(false,12,244,48,55);
    }

    void BuildTopBarBackArrow(Transform parent,string title,UnityAction back)
    {
        var cave = MenuRegion(parent.parent,"Crystal Cave",0,0,1,1).gameObject.AddComponent<RawImage>();
        cave.texture = Resources.Load<Texture2D>("UI/MenuKit/Cave");
        cave.color = new Color(.68f,.63f,.87f);
        cave.raycastTarget = false;
        cave.transform.SetAsFirstSibling();
        var bar = MenuRegion(parent,"TopBar",.035f,.012f,.93f,.095f);
        var arrow = MenuTile(bar,"BackBtn","",pagePurple,pageArrow,back,0,.11f,.14f,.78f);
        arrow.GetComponent<Image>().pixelsPerUnitMultiplier = 2;
        arrow.transform.Find("Icon").localRotation = Quaternion.Euler(0,0,180);
        Art(bar,"Banner",pageGold,.16f,0,.68f,1).pixelsPerUnitMultiplier = 1.6f;
        MenuLabel(bar,title,76,.23f,.12f,.54f,.7f).color = PageGold;
        Animate(Art(bar,"Jewel",pageGem,.87f,.20f,.105f,.56f),MenuTileMotion.Effect.Gem,1);
    }

    TextMeshProUGUI PageBalance(Transform parent)
    {
        var plate = Art(parent,"Wallet",pageDark,.28f,.115f,.44f,.057f);
        plate.pixelsPerUnitMultiplier = 2.5f;
        Art(plate.transform,"Gem",pageGem,.04f,.08f,.22f,.84f);
        return MenuLabel(plate.transform,WearableManager.Balance.ToString("N0"),40,.25f,.1f,.64f,.76f);
    }

    void StylePageButton(Image face,Sprite frame)
    {
        face.sprite = frame;
        face.color = Color.white;
        face.type = Image.Type.Sliced;
        face.pixelsPerUnitMultiplier = 2;
        face.raycastTarget = true;
        var button = face.GetComponent<Button>();
        if (!button) button = face.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        if (!face.GetComponent<MenuTileMotion>()) Animate(face,MenuTileMotion.Effect.Button,0);
    }

    void BuildWorldGrid(Transform parent)
    {
        var levels = LevelManager.AllLevels;
        // One thumbnail atlas avoids retaining ten full-size level backgrounds.
        var atlas = Resources.Load<Texture2D>("UI/MenuKit/Worlds");
        float step = .855f / Mathf.CeilToInt(levels.Length/2f);
        for (int i=0;i<levels.Length;i++)
        {
            var world = levels[i];
            bool open = LevelManager.IsUnlocked(world.id);
            bool selected = world.id == LevelManager.SelectedLevel;
            var card = Art(parent,world.displayName+"Card",selected ? pageGreen : pageGold,
                .026f+.482f*(i%2),.12f+step*(i/2),.466f,step*.97f);
            card.pixelsPerUnitMultiplier = 2;
            if (open && !selected)
            {
                StylePageButton(card,pageGold);
                card.GetComponent<Button>().onClick.AddListener(()=>SelectLevel(world.id));
            }
            var root = card.transform;
            var mask = Art(root,"Window",CreateUiRoundedSprite(),.106f,.14f,.788f,.38f);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var view = MenuRegion(mask.transform,"Landscape",0,0,1,1).gameObject.AddComponent<RawImage>();
            view.texture = atlas;
            view.uvRect = new Rect((i%2)*.5f+.001f, (204*(i/2)+1)/1024f, .498f, 202/1024f);
            view.raycastTarget = false;
            if (!open) view.color = Color.gray;
            var badge = Art(root,"Number",pageDark,.10f,.14f,.18f,.24f);
            badge.pixelsPerUnitMultiplier = 4;
            MenuLabel(badge.transform,(i+1).ToString(),32,.1f,.06f,.8f,.83f);
            MenuLabel(root,world.displayName,38,.09f,.52f,.82f,.17f);
            if (!open)
                MenuLabel(root,$"Locked  /  {world.unlockScore:N0} pts",26,.08f,.7f,.84f,.14f).color = PageGold;
            else
            {
                int earned = LevelManager.GetMastery(world.id);
                string difficulty = i==0 ? "Easy" : i==1 ? "Hard" : i==2 ? "Expert" : "Brutal";
                MenuLabel(root,selected ? "Selected" : difficulty,27,.13f,.695f,.35f,.14f).color = PageGold;
                for(int j=0;j<3;j++)
                    Art(root,"Star",pageStar,.51f+j*.115f,.685f,.108f,.16f).color =
                        j<earned ? Color.white : new Color(.5f,.46f,.65f);
            }
        }
    }

    void StyleTab(Image bg,string title,bool active)
    {
        StylePageButton(bg,active ? pagePurple : pageDark);
        MenuLabel(bg.transform,title,34,.1f,.12f,.8f,.7f);
    }

    void StyleProduct(Image bg,string name,long price,bool owned,bool equipped,bool selected,string id)
    {
        StylePageButton(bg,selected ? pagePurple : equipped ? pageGreen : pageGold);
        bg.pixelsPerUnitMultiplier = 2.7f;
        bg.GetComponent<Button>().onClick.AddListener(()=>OnShopItemSelected(id));
        MenuLabel(bg.transform,name,30,.115f,.51f,.77f,.17f);
        string status = equipped ? "Equipped" : owned || price==0 ? "Owned" : price.ToString("N0");
        MenuLabel(bg.transform,status,26,.12f,.69f,.76f,.14f).color = PageGold;
    }
}

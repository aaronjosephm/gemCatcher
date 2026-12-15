using UnityEngine;

// Coordinates in quarter-resolution artboard units, measured from the top.
public sealed class GemMenuSkin : MonoBehaviour
{
    Texture2D icons, frames;

    public Sprite Slice(bool frame, int x, int y, int w, int h, int cap = 0)
    {
        if (!icons) icons = Resources.Load<Texture2D>("UI/MenuKit/Icons");
        if (!frames) frames = Resources.Load<Texture2D>("UI/MenuKit/Frames");
        var sheet = frame ? frames : icons;
        float scale = sheet.width / 256f;
        var rect = new Rect(x * scale, (384-y-h) * scale, w * scale, h * scale);
        float edge = cap * scale;
        float rim = Mathf.Min(cap, 9) * scale;
        var sprite = Sprite.Create(sheet, rect, Vector2.one * .5f, 100, 0,
            SpriteMeshType.FullRect, new Vector4(edge,rim,edge,rim));
        sprites.Add(sprite);
        return sprite;
    }

    readonly System.Collections.Generic.List<Sprite> sprites = new();
    readonly Sprite[] items = new Sprite[9];
    public Sprite Item(int index)
    {
        if (items[index]) return items[index];
        var texture = Resources.Load<Texture2D>("UI/MenuKit/Items");
        // Centers and row boundaries on the 1536 x 1024 atlas.
        int x = index%3 == 0 ? 175 : index%3 == 1 ? 566 : 967;
        int y = index/3 == 0 ? 688 : index/3 == 1 ? 366 : 18;
        int height = index/3 == 1 ? 314 : 332;
        var sprite = Sprite.Create(texture,new Rect(x,y,389,height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        sprites.Add(sprite);
        return items[index] = sprite;
    }

    public Sprite Chest(int tier)
    {
        bool closed = tier < 0;
        var texture = Resources.Load<Texture2D>(closed ? "UI/MenuKit/Mystery" : "UI/MenuKit/Chests");
        float width = texture.width * (closed ? 1f : .5f);
        float height = texture.height * (closed ? 1f : .5f);
        var rect = new Rect(closed ? 0 : tier%2 * width, closed ? 0 : (1-tier/2)*height, width, height);
        var sprite = Sprite.Create(texture,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        sprites.Add(sprite);
        return sprite;
    }

    Texture2D lightTexture;
    public Sprite CreateLight()
    {
        lightTexture = new Texture2D(64,64,TextureFormat.RGBA32,false);
        for(int y=0;y<64;y++)
        for(int x=0;x<64;x++)
        {
            float radius = new Vector2(x-31.5f,y-31.5f).magnitude/32;
            lightTexture.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-radius),2)));
        }
        lightTexture.Apply(false,true);
        var sprite = Sprite.Create(lightTexture,new Rect(0,0,64,64),Vector2.one*.5f);
        sprites.Add(sprite);
        return sprite;
    }

    void OnDestroy()
    {
        Destroy(lightTexture);
        foreach (var sprite in sprites) Destroy(sprite);
    }
}

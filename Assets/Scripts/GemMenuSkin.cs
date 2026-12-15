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

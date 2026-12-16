using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>C 組介面的共用排版工具；不更動既有場景物件。</summary>
public static class CUIBuilder
{
    private static Sprite _solid;
    /// <summary>Filled UI 共用的白色像素，不修改專案素材。</summary>
    public static Sprite SolidSprite
    {
        get
        {
            if(_solid)return _solid;
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
            texture.SetPixels(new[]{Color.white,Color.white,Color.white,Color.white});texture.Apply();
            return _solid=Sprite.Create(texture,new Rect(0,0,2,2),new Vector2(.5f,.5f));
        }
    }
    /// <summary>建立依 1920×1080 縮放的獨立畫布。</summary>
    public static RectTransform Canvas(Transform parent, string name, int order)
    {
        RectTransform r = Rect(parent, name, Vector2.zero, Vector2.zero);
        Canvas c = r.gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
        CanvasScaler s = r.gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = .5f;
        r.gameObject.AddComponent<GraphicRaycaster>(); return r;
    }
    /// <summary>建立置中矩形。</summary>
    public static RectTransform Rect(Transform parent, string name, Vector2 size, Vector2 position)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
        r.sizeDelta = size; r.anchoredPosition = position; return r;
    }
    /// <summary>建立色塊；圖片可在 Inspector 替換。</summary>
    public static Image Image(Transform parent, string name, Vector2 size, Vector2 position, Color color)
    {
        Image i = Rect(parent, name, size, position).gameObject.AddComponent<Image>(); i.color = color; if(name=="BreakWords"||name.StartsWith("Token")){i.sprite=UArtTheme.Art("word-card");i.type=UnityEngine.UI.Image.Type.Sliced;i.color=Color.white;} return i;
    }
    /// <summary>建立文字並沿用專案字型。</summary>
    public static TMP_Text Text(Transform parent, string name, Vector2 size, Vector2 position, string text, float fontSize, TMP_FontAsset font)
    {
        TMP_Text t = Rect(parent, name, size, position).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = CubicFontThemeRuntime.Resolve(font ? font : TMP_Settings.defaultFontAsset); t.text = text; t.fontSize = fontSize;
        t.color = UArtTheme.Ink; t.fontStyle=FontStyles.Normal; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.Normal; return t;
    }
    /// <summary>建立滑鼠按鈕。</summary>
    public static Button Button(Transform parent, string name, Vector2 size, Vector2 position, string text, TMP_FontAsset font)
    {
        Image i = Image(parent, name, size, position, new Color(.16f, .27f, .29f, 1));
        Button b = i.gameObject.AddComponent<Button>(); b.targetGraphic = i;
        Text(i.transform, "Label", size - new Vector2(24, 8), Vector2.zero, text, 36, font); UArtTheme.StyleButton(b); return b;
    }
}

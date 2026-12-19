using UnityEngine;
/// <summary>開場危害警示的 Cubic 字型與咳嗽動畫。</summary>
public static class UOpeningWarningArt
{
    /// <summary>使用當次接受路線路人的實際正面頭像，不以固定男孩替代不同角色。</summary>
    public static Sprite ResolvePortrait(string roleName,Sprite configured=null)
    {
        if(!string.IsNullOrWhiteSpace(roleName))
        {
            var captured=UArtTheme.Art("Portraits/passerby-"+roleName.Trim());
            if(captured)return captured;
        }
        return configured?configured:UArtPortraitCatalog.Resolve(roleName);
    }
    /// <summary>保留既有呼叫相容；沒有當次角色時不顯示不相關的頭像。</summary>
    public static void Draw(){Draw(null);}
    /// <summary>在警示下方以當次人物頭像播放簡短咳嗽示意，不改開場時序。</summary>
    public static void Draw(Sprite face)
    {
        if(!face)return;
        float scale=Mathf.Min(Screen.width/1920f,Screen.height/1080f),t=Time.unscaledTime*7f;
        float size=144*scale;var rect=new Rect(Screen.width*.5f-size*.5f+Mathf.Sin(t)*3*scale,Screen.height*.5f+94*scale,size,size);
        GUI.DrawTextureWithTexCoords(rect,face.texture,new Rect(face.rect.x/face.texture.width,face.rect.y/face.texture.height,face.rect.width/face.texture.width,face.rect.height/face.texture.height));
        var style=new GUIStyle(GUI.skin.label);style.font=CubicFontThemeRuntime.Theme?CubicFontThemeRuntime.Theme.LegacyFont:null;style.fontSize=Mathf.RoundToInt(24*scale);style.normal.textColor=new Color(.84f,.84f,.8f,Mathf.PingPong(Time.unscaledTime,1));
        GUI.Label(new Rect(rect.xMax+10*scale,rect.y+32*scale,200*scale,70*scale),"咳、咳……",style);
    }
}

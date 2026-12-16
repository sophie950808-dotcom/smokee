using UnityEngine;
/// <summary>開場危害警示的 Cubic 字型與咳嗽動畫。</summary>
public static class UOpeningWarningArt
{
    /// <summary>在警示下方播放簡短的角色咳嗽示意，不改開場時序。</summary>
    public static void Draw()
    {
        var face=UArtTheme.Art("Portraits/boy");if(!face)return;
        float scale=Mathf.Min(Screen.width/1920f,Screen.height/1080f),t=Time.unscaledTime*7f;
        float size=128*scale;var rect=new Rect(Screen.width*.5f-size*.5f+Mathf.Sin(t)*3*scale,Screen.height*.5f+64*scale,size,size);
        GUI.DrawTextureWithTexCoords(rect,face.texture,new Rect(face.rect.x/face.texture.width,face.rect.y/face.texture.height,face.rect.width/face.texture.width,face.rect.height/face.texture.height));
        var style=new GUIStyle(GUI.skin.label);style.font=CubicFontThemeRuntime.Theme?CubicFontThemeRuntime.Theme.LegacyFont:null;style.fontSize=Mathf.RoundToInt(24*scale);style.normal.textColor=new Color(.84f,.84f,.8f,Mathf.PingPong(Time.unscaledTime,1));
        GUI.Label(new Rect(rect.xMax+10*scale,rect.y+32*scale,200*scale,70*scale),"咳、咳……",style);
    }
}

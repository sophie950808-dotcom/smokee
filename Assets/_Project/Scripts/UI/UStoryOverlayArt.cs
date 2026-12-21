using UnityEngine;
/// <summary>沿用 B 的故事時序與判定，只繪製故事三與藏寶圖的風格介面。</summary>
public static class UStoryOverlayArt
{
    private static GUIStyle Text(int size,Color color,bool bold=false)
    {var style=new GUIStyle(GUI.skin.label);style.font=CubicFontThemeRuntime.Theme?CubicFontThemeRuntime.Theme.LegacyFont:null;style.fontSize=size;style.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;style.alignment=TextAnchor.MiddleCenter;style.wordWrap=true;style.normal.textColor=style.hover.textColor=style.active.textColor=style.focused.textColor=color;return style;}
    private static void Paper(Rect rect,float alpha=.9f){var art=UArtTheme.Art("flat-panel");Color old=GUI.color;GUI.color=new Color(1,1,1,alpha);if(art)GUI.DrawTexture(rect,art.texture,ScaleMode.StretchToFill,true);else GUI.Box(rect,"");GUI.color=old;}
    /// <summary>顯示音量節奏遊戲；不讀空白鍵或新增遊戲狀態。</summary>
    public static void Quiet(float cursor,float min,float max,int hits,int required,string feedback)
    {
        var matrix=GUI.matrix;GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(Screen.width/1920f,Screen.height/1080f,1));
        try{UStoryModelPreview.Phone(new Rect(300,100,590,840),hits);Paper(new Rect(930,350,860,380),.88f);GUI.Label(new Rect(970,380,780,60),"讓堂爺爺聽見胡奶奶的聲音",Text(34,UArtTheme.Ink,true));GUI.Label(new Rect(980,445,760,50),"手機音量　"+(hits==0?"100%":hits<required?"50%":"靜音")+"　／　"+hits+" / "+required,Text(28,UArtTheme.Ink));
            Color old=GUI.color;GUI.color=new Color(.25f,.23f,.20f,.3f);GUI.DrawTexture(new Rect(1020,525,680,34),Texture2D.whiteTexture);GUI.color=UArtTheme.Olive;GUI.DrawTexture(new Rect(1020+680*min,525,680*(max-min),34),Texture2D.whiteTexture);GUI.color=UArtTheme.Orange;GUI.DrawTexture(new Rect(1014+680*cursor,515,12,54),Texture2D.whiteTexture);GUI.color=old;
            GUI.Label(new Rect(985,595,750,90),feedback.Replace("阿公","堂爺爺").Replace("奶奶","胡奶奶").Replace("✔",""),Text(26,UArtTheme.Ink));}
        finally{GUI.matrix=matrix;}
    }
    /// <summary>有風格的確認視窗；回傳按鈕點擊結果，完成通知仍由故事管理器處理。</summary>
    public static bool Notice(string title,string body,string button,Texture2D image)
    {
        var matrix=GUI.matrix;GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(Screen.width/1920f,Screen.height/1080f,1));bool clicked=false;
        try{bool map=title.Contains("藏寶圖");if(map)image=Resources.Load<Texture2D>("UArt/treasure-map");float h=image?960:430;float y=(1080-h)/2;Paper(new Rect(390,y,1140,h),.94f);GUI.Label(new Rect(430,y+28,1060,75),title.Replace("✦",""),Text(38,UArtTheme.Ink,true));if(image)GUI.DrawTexture(new Rect(530,y+110,860,580),image,ScaleMode.ScaleToFit,true);GUI.Label(new Rect(440,y+(image?705:120),1040,image?110:170),body,Text(28,UArtTheme.Ink));
            var style=new GUIStyle(GUI.skin.button);style.font=Text(30,UArtTheme.Ink).font;style.fontSize=30;clicked=GUI.Button(new Rect(700,y+h-110,520,70),button,style);if(clicked)UStageAudio.Click();}
        finally{GUI.matrix=matrix;}return clicked;
    }
}

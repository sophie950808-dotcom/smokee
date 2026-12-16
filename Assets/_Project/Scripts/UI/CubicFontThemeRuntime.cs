using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
/// <summary>統一主選單、正式場景與執行時新建視窗的字型，不建立遊戲管理器。</summary>
public static class CubicFontThemeRuntime
{
    private static CubicFontTheme _theme;
    private static int _appliedFrame=-1;
    private static bool _applying;
    /// <summary>讀取共用字型設定；沒有指定時沿用原本字型。</summary>
    public static CubicFontTheme Theme
    {
        get
        {
            if(!_theme)_theme=Resources.Load<CubicFontTheme>("CubicFontTheme");
            return _theme;
        }
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        Canvas.preWillRenderCanvases-=ApplyBeforeRender;
        _theme=null;_appliedFrame=-1;_applying=false;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        Canvas.preWillRenderCanvases-=ApplyBeforeRender;
        Canvas.preWillRenderCanvases+=ApplyBeforeRender;
    }
    private static void ApplyBeforeRender()
    {
        if(!Application.isPlaying||_applying||_appliedFrame==Time.frameCount||!Theme)return;
        _appliedFrame=Time.frameCount;_applying=true;
        try
        {
            foreach(TMP_Text text in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(text.gameObject.scene.IsValid()&&text.gameObject.scene.isLoaded)Apply(text,Theme);
            foreach(Text text in Object.FindObjectsByType<Text>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(text.gameObject.scene.IsValid()&&text.gameObject.scene.isLoaded&&Theme.LegacyFont&&text.font!=Theme.LegacyFont)text.font=Theme.LegacyFont;
        }
        finally{_applying=false;}
    }
    /// <summary>套用單一 TMP 文字，保留內文、尺寸、對齊、顏色與字型樣式。</summary>
    public static void Apply(TMP_Text text,CubicFontTheme theme)
    {
        if(!text||!theme||!theme.PrimaryFont||text.font==theme.PrimaryFont)return;
        text.font=theme.PrimaryFont;text.fontSharedMaterial=theme.PrimaryFont.material;
    }
    /// <summary>UI 建立時即使用 Cubic，避免先建立舊字型後才替換。</summary>
    public static TMP_FontAsset Resolve(TMP_FontAsset original)
        => Theme&&Theme.PrimaryFont?Theme.PrimaryFont:original;
}

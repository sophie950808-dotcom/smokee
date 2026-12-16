using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
/// <summary>整張畫紙自由選色；只計算實際塗過的區域，100% 才完成，不提前補圖。</summary>
public sealed class ColoringMiniGame:MiniGameView
{
    private const int Width=512,Height=320;
    private bool[] _painted;
    private Color[] _pixels,_line;
    private Texture2D _texture;
    private RectTransform _paper;
    private TMP_Text _progress,_message;
    private Image _fill;
    private Button[] _paletteButtons;
    private int _count,_palette;
    private bool _finishing;
    private float _displayCoverage;
    private const float CompletionCoverage=.94f;
    private Vector2? _last;
    /// <summary>真正塗過的畫紙比例，重複塗色不累加。</summary>
    public float Coverage=>_painted!=null?(float)_count/_painted.Length:0;
    protected override void StartGame()
    {
        CUIBuilder.Image(Panel,"UArtColoringBackground",new Vector2(1920,1080),Vector2.zero,UArtTheme.Paper);
        _progress=CUIBuilder.Text(Panel,"Progress",new Vector2(1300,64),new Vector2(0,458),"全家福塗色  0%",36,Font);
        var track=CUIBuilder.Image(Panel,"UArtPaintTrack",new Vector2(1120,8),new Vector2(0,405),new Color(.25f,.22f,.18f,.2f));
        _fill=CUIBuilder.Image(track.transform,"UArtPaintFill",new Vector2(1120,8),Vector2.zero,UArtTheme.Olive);_fill.sprite=CUIBuilder.SolidSprite;_fill.type=Image.Type.Filled;_fill.fillMethod=Image.FillMethod.Horizontal;_fill.fillAmount=0;
        _paper=CUIBuilder.Rect(Panel,"Paper",new Vector2(1120,700),new Vector2(0,35));var view=_paper.gameObject.AddComponent<RawImage>();_texture=new Texture2D(Width,Height,TextureFormat.RGBA32,false);_texture.filterMode=FilterMode.Bilinear;view.texture=_texture;
        _painted=new bool[Width*Height];_pixels=new Color[_painted.Length];_line=Sample(Settings.LineArt);
        for(int i=0;i<_pixels.Length;i++)_pixels[i]=_line!=null?_line[i]:UArtTheme.Paper;
        Apply();_paletteButtons=new Button[Settings.Palette.Length];
        string[] names={"紅色","橘色","黃色","綠色","藍色","紫色"};
        for(int i=0;i<Settings.Palette.Length;i++)
        {
            int index=i;var button=CUIBuilder.Button(Panel,"Crayon"+i,new Vector2(166,78),new Vector2((i-(Settings.Palette.Length-1)*.5f)*182,-395),i<names.Length?names[i]:"顏色 "+(i+1),Font);_paletteButtons[i]=button;
            var swatch=CUIBuilder.Image(button.transform,"UArtSwatch",new Vector2(30,30),new Vector2(-52,0),Settings.Palette[i]);swatch.sprite=UArtTheme.Art("circle-mask");swatch.raycastTarget=false;
            button.onClick.AddListener(()=>SelectColor(index));
        }
        _message=CUIBuilder.Text(Panel,"Message",new Vector2(1600,66),new Vector2(0,-491),"先選顏色，再按住左鍵塗色；整張畫紙都能塗，留下一點小空隙也沒關係。",26,Font);SelectColor(0);
    }
    /// <summary>選擇蠟筆顏色，接下來的筆畫立即使用此顏色。</summary>
    public void SelectColor(int index)
    {
        if(Settings.Palette.Length==0)return;_palette=Mathf.Clamp(index,0,Settings.Palette.Length-1);
        if(_paletteButtons!=null)for(int i=0;i<_paletteButtons.Length;i++){_paletteButtons[i].image.color=i==_palette?new Color(.87f,.94f,.82f):Color.white;var outline=_paletteButtons[i].GetComponent<Outline>();if(!outline)outline=_paletteButtons[i].gameObject.AddComponent<Outline>();outline.effectColor=UArtTheme.Olive;outline.effectDistance=new Vector2(2,2);outline.enabled=i==_palette;}
    }
    private static Color[] Sample(Texture2D source)
    {
        if(!source)return null;var rt=RenderTexture.GetTemporary(Width,Height);var old=RenderTexture.active;Texture2D copy=null;
        try{Graphics.Blit(source,rt);RenderTexture.active=rt;copy=new Texture2D(Width,Height);copy.ReadPixels(new Rect(0,0,Width,Height),0,0);copy.Apply();return copy.GetPixels();}
        finally{RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);if(copy){if(Application.isPlaying)Destroy(copy);else DestroyImmediate(copy);}}
    }
    private void Update()
    {
        if(_progress&&_fill){_displayCoverage=Mathf.MoveTowards(_displayCoverage,_finishing?1:Mathf.Min(.99f,Coverage/CompletionCoverage),Time.unscaledDeltaTime*.18f);_fill.fillAmount=_displayCoverage;_progress.text="全家福塗色  "+Mathf.FloorToInt(_displayCoverage*100)+"%";}
        if(!CanOperate||_finishing||Mouse.current==null){_last=null;return;}var screen=Mouse.current.position.ReadValue();
        if(!Mouse.current.leftButton.isPressed||!RectTransformUtility.RectangleContainsScreenPoint(_paper,screen)){_last=null;return;}
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_paper,screen,null,out Vector2 p);var uv=new Vector2(p.x/_paper.rect.width+.5f,p.y/_paper.rect.height+.5f);
        if(_last.HasValue){int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(_last.Value,uv)*Width));for(int i=1;i<=steps;i++)PaintBrush(Vector2.Lerp(_last.Value,uv,(float)i/steps));}else PaintBrush(uv);
        _last=uv;CommitStroke();
    }
    /// <summary>在畫紙 0～1 座標塗一筆；四個角落與背景也可上色。</summary>
    public void Paint(Vector2 uv){if(!CanOperate||_finishing)return;PaintBrush(uv);CommitStroke();}
    private void PaintBrush(Vector2 uv)
    {
        if(_finishing||uv.x<0||uv.x>1||uv.y<0||uv.y>1||Settings.Palette.Length==0)return;
        int cx=Mathf.RoundToInt(uv.x*(Width-1)),cy=Mathf.RoundToInt(uv.y*(Height-1)),radius=Settings.BrushRadius*4;Color selected=Settings.Palette[_palette];
        for(int y=Mathf.Max(0,cy-radius);y<=Mathf.Min(Height-1,cy+radius);y++)for(int x=Mathf.Max(0,cx-radius);x<=Mathf.Min(Width-1,cx+radius);x++)
        {if((x-cx)*(x-cx)+(y-cy)*(y-cy)>radius*radius)continue;int i=y*Width+x;if(!_painted[i]){_painted[i]=true;_count++;}float contour=_line!=null?Mathf.Clamp01(_line[i].grayscale*1.08f):1;Color tint=Color.Lerp(UArtTheme.Paper,selected,.83f);_pixels[i]=new Color(tint.r*contour,tint.g*contour,tint.b*contour,1);}
    }
    private void CommitStroke()
    {
        Apply();
        if(!_finishing&&Coverage>=CompletionCoverage){_finishing=true;_message.text=Settings.ColoringMessage;if(_paletteButtons!=null)foreach(var button in _paletteButtons)button.interactable=false;if(Application.isPlaying)StartCoroutine(FinishPainting());}
    }
    private void Apply(){_texture.SetPixels(_pixels);_texture.Apply();}
    private IEnumerator FinishPainting(){float elapsed=0;while(elapsed<1.6f||_displayCoverage<1f){if(CanOperate)elapsed+=Time.unscaledDeltaTime;yield return null;}Complete();}
    private void OnDestroy(){if(_texture){if(Application.isPlaying)Destroy(_texture);else DestroyImmediate(_texture);}}
}

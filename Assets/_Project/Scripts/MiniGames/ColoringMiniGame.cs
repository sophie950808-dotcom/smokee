using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
/// <summary>遮罩內塗色，網格計算覆蓋率；達門檻後自動補完。</summary>
public sealed class ColoringMiniGame : MiniGameView
{
    private const int Width=128,Height=80;
    private bool[] _painted,_eligible;
    private Color[] _pixels,_colors;
    private Texture2D _texture;
    private RectTransform _paper;
    private TMP_Text _progress,_message;
    private Image _fill;
    private int _count,_total,_palette;
    private bool _finishing;
    private Vector2? _last;
    /// <summary>目前覆蓋率；重複塗同一格不累加。</summary>
    public float Coverage=>_total>0?(float)_count/_total:0;
    protected override void StartGame()
    {
        CUIBuilder.Image(Panel,"Backdrop",new Vector2(1920,1080),Vector2.zero,new Color(.055f,.08f,.075f,1));
        _progress=CUIBuilder.Text(Panel,"Progress",new Vector2(1100,80),new Vector2(0,440),"全家福塗色 0%",34,Font);
        var track=CUIBuilder.Image(Panel,"ProgressTrack",new Vector2(1100,12),new Vector2(0,392),new Color(.15f,.25f,.18f));
        _fill=CUIBuilder.Image(track.transform,"Fill",new Vector2(1100,12),Vector2.zero,new Color(.55f,.85f,.55f));_fill.sprite=CUIBuilder.SolidSprite;_fill.type=Image.Type.Filled;_fill.fillMethod=Image.FillMethod.Horizontal;_fill.fillAmount=0;
        _paper=CUIBuilder.Rect(Panel,"Paper",new Vector2(1120,700),new Vector2(0,35));
        RawImage image=_paper.gameObject.AddComponent<RawImage>();_texture=new Texture2D(Width,Height,TextureFormat.RGBA32,false);_texture.filterMode=FilterMode.Bilinear;image.texture=_texture;
        _painted=new bool[Width*Height];_eligible=new bool[_painted.Length];_pixels=new Color[_painted.Length];_colors=new Color[_painted.Length];
        // 可替換圖片透過 GPU 複製讀取，不要求修改原素材的 Read/Write 設定。
        Color[] line=Sample(Settings.LineArt),color=Sample(Settings.ColorArt),mask=Sample(Settings.PaintMask);
        for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)
        {
            int i=y*Width+x;Color target=color!=null?color[i]:Placeholder(x,y);
            _colors[i]=target;_eligible[i]=mask==null||mask[i].grayscale>.5f&&mask[i].a>.5f;if(_eligible[i])_total++;
            _pixels[i]=line!=null?line[i]:Color.Lerp(new Color(.97f,.94f,.85f),new Color(target.grayscale,target.grayscale,target.grayscale),.55f);
        }
        Apply();for(int i=0;i<Settings.Palette.Length;i++) {int k=i;var b=CUIBuilder.Button(Panel,"Crayon"+i,new Vector2(130,65),new Vector2(-240+i*160,-390),"蠟筆 "+(i+1),Font);b.image.color=Settings.Palette[i];b.onClick.AddListener(()=>_palette=k);}
        _message=CUIBuilder.Text(Panel,"Message",new Vector2(1200,80),new Vector2(0,-480),"按住左鍵，為畫紙塗上溫暖的顏色",30,Font);
    }
    private static Color[] Sample(Texture2D source)
    {
        if(!source)return null;RenderTexture rt=RenderTexture.GetTemporary(Width,Height);RenderTexture old=RenderTexture.active;
        Texture2D copy=null;try{Graphics.Blit(source,rt);RenderTexture.active=rt;copy=new Texture2D(Width,Height);copy.ReadPixels(new Rect(0,0,Width,Height),0,0);copy.Apply();return copy.GetPixels();}
        finally{RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);if(copy)Destroy(copy);}
    }
    private static Color Placeholder(int x,int y)
    {
        if(y<15)return new Color(.4f,.66f,.35f); // 公園與牽手父子；正式圖可獨立替換。
        if((x-43)*(x-43)+(y-56)*(y-56)<90)return new Color(.93f,.73f,.53f);
        if(x>33&&x<53&&y>16&&y<48)return new Color(.33f,.56f,.75f);
        if((x-79)*(x-79)+(y-43)*(y-43)<55)return new Color(.96f,.76f,.55f);
        if(x>72&&x<87&&y>16&&y<37)return new Color(.93f,.60f,.29f);
        if(x>51&&x<74&&Mathf.Abs(y-(42-(x-51)*.45f))<3)return new Color(.95f,.75f,.55f);
        return new Color(.98f,.95f,.84f);
    }
    private void Update()
    {
        if(!CanOperate||_finishing||Mouse.current==null){_last=null;return;}
        Vector2 screen=Mouse.current.position.ReadValue();
        if(!Mouse.current.leftButton.isPressed||!RectTransformUtility.RectangleContainsScreenPoint(_paper,screen)){_last=null;return;}
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_paper,screen,null,out Vector2 p);
        Vector2 uv=new Vector2(p.x/_paper.rect.width+.5f,p.y/_paper.rect.height+.5f);
        if(_last.HasValue){int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(_last.Value,uv)*Width));for(int i=1;i<=steps;i++)Paint(Vector2.Lerp(_last.Value,uv,(float)i/steps));}else Paint(uv);
        _last=uv;
    }
    /// <summary>以畫紙座標 0～1 塗抹；滑鼠與驗收共用相同演算法。</summary>
    public void Paint(Vector2 uv)
    {
        if(!CanOperate||_finishing||uv.x<0||uv.x>1||uv.y<0||uv.y>1)return;
        int cx=Mathf.RoundToInt(uv.x*(Width-1)),cy=Mathf.RoundToInt(uv.y*(Height-1)),r=Settings.BrushRadius;
        for(int y=Mathf.Max(0,cy-r);y<=Mathf.Min(Height-1,cy+r);y++)for(int x=Mathf.Max(0,cx-r);x<=Mathf.Min(Width-1,cx+r);x++)
        {int i=y*Width+x;if((x-cx)*(x-cx)+(y-cy)*(y-cy)>r*r||!_eligible[i])continue;if(!_painted[i]){_painted[i]=true;_count++;}_pixels[i]=Settings.ColorArt?_colors[i]:Color.Lerp(_colors[i],Settings.Palette[_palette],.15f);}
        Apply();_fill.fillAmount=Coverage;_progress.text="全家福塗色 "+Mathf.RoundToInt(Coverage*100)+"%";
        if(Coverage>=Settings.FinishCoverage)StartCoroutine(FinishPainting());
    }
    private void Apply(){_texture.SetPixels(_pixels);_texture.Apply();}
    private IEnumerator FinishPainting()
    {
        _finishing=true;for(int i=0;i<_pixels.Length;i++)if(_eligible[i])_pixels[i]=_colors[i];_count=_total;Apply();_progress.text="全家福塗色 100%";_fill.fillAmount=1;_message.text=Settings.ColoringMessage;
        float t=0;while(t<1.6f){if(CanOperate)t+=Time.unscaledDeltaTime;yield return null;}Complete();
    }
    private void OnDestroy(){if(_texture)Destroy(_texture);}
}

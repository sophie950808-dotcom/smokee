using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>相簿以中央書脊為軸逐頁翻動；原有故事回呼與台詞流程不變。</summary>
public sealed class AlbumFlipMiniGame:MiniGameView
{
    private Image _leftPhoto,_rightPhoto;
    private TMP_Text _leftCaption,_rightCaption;
    private RectTransform _turn;
    private Image _turnPhoto,_shadow;
    private TMP_Text _turnCaption;
    protected override void StartGame(){BuildBook();if(Application.isPlaying)StartCoroutine(Flip());}
    /// <summary>建立書頁與書脊，供編輯模式核對版面。</summary>
    public void BuildBook()
    {
        var back=CUIBuilder.Image(Panel,"UArtAlbumBackdrop",new Vector2(1920,1080),Vector2.zero,new Color(.04f,.04f,.03f,.22f));back.raycastTarget=false;
        var book=CUIBuilder.Image(Panel,"UArtAlbumCover",new Vector2(1390,790),new Vector2(0,10),new Color32(83,65,47,255));book.sprite=UArtTheme.Art("flat-panel");book.type=Image.Type.Sliced;
        void Page(string name,float x,out Image photo,out TMP_Text caption){var paper=CUIBuilder.Image(book.transform,name,new Vector2(660,730),new Vector2(x,0),UArtTheme.Paper);photo=CUIBuilder.Image(paper.transform,"UArtAlbumPhoto",new Vector2(550,470),new Vector2(0,75),Color.white);photo.preserveAspect=true;caption=CUIBuilder.Text(paper.transform,"UArtAlbumCaption",new Vector2(590,150),new Vector2(0,-230),"",28,Font);caption.color=UArtTheme.Ink;caption.enableAutoSizing=true;caption.fontSizeMin=24;caption.fontSizeMax=28;}
        Page("UArtAlbumLeft",-335,out _leftPhoto,out _leftCaption);Page("UArtAlbumRight",335,out _rightPhoto,out _rightCaption);
        var spine=CUIBuilder.Image(book.transform,"UArtAlbumSpine",new Vector2(12,730),Vector2.zero,new Color(.2f,.16f,.1f,.5f));spine.raycastTarget=false;
        var turning=CUIBuilder.Image(book.transform,"UArtTurningPage",new Vector2(660,730),new Vector2(0,0),UArtTheme.Paper);_turn=turning.rectTransform;_turn.pivot=new Vector2(0,.5f);
        _turnPhoto=CUIBuilder.Image(_turn,"UArtTurningPhoto",new Vector2(550,470),new Vector2(0,75),Color.white);_turnPhoto.preserveAspect=true;
        _turnCaption=CUIBuilder.Text(_turn,"UArtTurningCaption",new Vector2(590,150),new Vector2(0,-230),"",28,Font);_turnCaption.color=UArtTheme.Ink;
        _shadow=CUIBuilder.Image(book.transform,"UArtPageShadow",new Vector2(32,730),Vector2.zero,new Color(0,0,0,.15f));_shadow.raycastTarget=false;
        SetPage(0,_leftPhoto,_leftCaption);SetPage(Mathf.Min(1,Settings.Photos.Count),_rightPhoto,_rightCaption);_turn.gameObject.SetActive(false);
    }
    private void SetPage(int index,Image photo,TMP_Text caption)
    {bool exists=index<Settings.Photos.Count;photo.sprite=exists?Settings.Photos[index].Art:null;photo.enabled=exists&&photo.sprite;caption.text=exists?Settings.Photos[index].Year+"\n"+Settings.Photos[index].Caption:Settings.EmptyYear+"\n"+Settings.AlbumMessage;}
    private IEnumerator Flip()
    {
        for(int page=1;page<Settings.Photos.Count;page++)
        {
            float wait=0;while(wait<1f){if(CanOperate)wait+=Time.unscaledDeltaTime;yield return null;}
            SetPage(page,_turnPhoto,_turnCaption);SetPage(page+1,_rightPhoto,_rightCaption);_turn.gameObject.SetActive(true);float t=0;
            while(t<1.05f){if(CanOperate)t+=Time.unscaledDeltaTime;float progress=Mathf.SmoothStep(0,1,t/1.05f),width=Mathf.Cos(progress*Mathf.PI);_turn.localScale=new Vector3(width,1+Mathf.Sin(progress*Mathf.PI)*.025f,1);_turnPhoto.rectTransform.localScale=_turnCaption.rectTransform.localScale=new Vector3(width<0?-1:1,1,1);_shadow.color=new Color(0,0,0,Mathf.Sin(progress*Mathf.PI)*.2f);_shadow.rectTransform.sizeDelta=new Vector2(12+Mathf.Sin(progress*Mathf.PI)*90,730);yield return null;}
            _turn.gameObject.SetActive(false);SetPage(page,_leftPhoto,_leftCaption);_shadow.color=Color.clear;
        }
        // 2005 已在前面的回憶頁出現；最後停留頁不再重複放這張照片。
        if(_leftPhoto&&Settings.Photos.Count>0&&Settings.Photos[Settings.Photos.Count-1].Year=="2005")
        {_leftPhoto.sprite=null;_leftPhoto.enabled=false;}
        if(_leftCaption)_leftCaption.text=Settings.Photos.Count>0?Settings.Photos[Settings.Photos.Count-1].Year:"";if(_rightCaption)_rightCaption.text=Settings.EmptyYear;
        if(DialogueUI.Instance&&Settings.AlbumDialogue){bool done=false;DialogueUI.Instance.Show(Settings.AlbumDialogue,()=>done=true);while(!done)yield return null;}Complete();
    }
}

using System.Collections;
using UnityEngine;
/// <summary>第四幕自動翻相簿，之後播放四句資料台詞；不讀 E 鍵。</summary>
public sealed class AlbumFlipMiniGame : MiniGameView
{
    protected override void StartGame(){StartCoroutine(Flip());}
    private IEnumerator Flip()
    {
        CUIBuilder.Image(Panel,"Backdrop",new Vector2(1920,1080),Vector2.zero,new Color(.12f,.1f,.08f,1));
        var page=CUIBuilder.Image(Panel,"Page",new Vector2(1350,720),Vector2.zero,new Color(.88f,.82f,.69f,1)).rectTransform;
        for(int i=0;i<Settings.Photos.Count;i++)
        {
            var photo=Settings.Photos[i];var img=CUIBuilder.Image(page,"Photo"+i,new Vector2(330,360),new Vector2(-430+i*430,50),Color.white);
            if(photo.Art){img.sprite=photo.Art;img.preserveAspect=true;}
            CUIBuilder.Text(img.transform,"Caption",new Vector2(310,60),new Vector2(0,-145),photo.Art?photo.Year:photo.Caption+"\n"+photo.Year,28,Font).color=Color.black;
        }
        CUIBuilder.Text(page,"Message",new Vector2(1250,100),new Vector2(0,-260),Settings.EmptyYear+"　"+Settings.AlbumMessage,28,Font).color=new Color(.25f,.17f,.1f);
        float elapsed=0;while(elapsed<1.2f){if(CanOperate)elapsed+=Time.unscaledDeltaTime;page.localScale=new Vector3(Mathf.Max(.02f,Mathf.Abs(Mathf.Cos(elapsed/1.2f*Mathf.PI))),1,1);yield return null;}
        page.localScale=Vector3.one;
        if(DialogueUI.Instance&&Settings.AlbumDialogue)
        {
            bool done=false;DialogueUI.Instance.Show(Settings.AlbumDialogue,()=>done=true);while(!done)yield return null;
        }
        Complete();
    }
}

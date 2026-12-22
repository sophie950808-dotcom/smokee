using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
/// <summary>照片依年份配對，放錯飄回，正確時播放奶奶的回憶。</summary>
public sealed class PhotoAlbumMiniGame : MiniGameView
{
    private readonly List<RectTransform> _slots=new List<RectTransform>();
    private readonly List<CDragToken> _tokens=new List<CDragToken>();
    private bool[] _placed;
    private TMP_Text _progress,_memory;
    private bool _talking;
    /// <summary>正確放好的照片數。</summary>
    public int PlacedCount{get;private set;}
    protected override void StartGame()
    {
        var backdrop=CUIBuilder.Image(Panel,"UArtPhotoAlbumBackdrop",new Vector2(1920,1080),Vector2.zero,new Color(.05f,.06f,.05f,.45f));backdrop.raycastTarget=false;
        var left=CUIBuilder.Image(Panel,"AlbumLeftPage",new Vector2(830,870),new Vector2(-420,0),new Color32(243,232,208,255));
        var right=CUIBuilder.Image(Panel,"AlbumRightPage",new Vector2(830,870),new Vector2(420,0),new Color32(250,241,221,255));
        CUIBuilder.Image(Panel,"AlbumSpine",new Vector2(22,870),Vector2.zero,new Color32(120,93,65,255));
        for(int i=0;i<5;i++) CUIBuilder.Image(Panel,"AlbumBinding"+i,new Vector2(44,10),new Vector2(0,-320+i*160),new Color32(183,157,112,255));
        _progress=CUIBuilder.Text(Panel,"Progress",new Vector2(1300,70),new Vector2(0,455),"金婚相簿　0 / 3",34,Font);
        _placed=new bool[Settings.Photos.Count];
        for(int i=0;i<4;i++)
        {
            string year=i<Settings.Photos.Count?Settings.Photos[i].Year:Settings.EmptyYear;
            var slot=CUIBuilder.Image(Panel,"Year"+year,new Vector2(330,300),new Vector2(-570+i*380,160),new Color(.74f,.66f,.53f,.55f)).rectTransform;
            _slots.Add(slot);CUIBuilder.Text(slot,"Year",new Vector2(320,60),new Vector2(0,-190),year,32,Font);
        }
        for(int i=0;i<Settings.Photos.Count;i++)
        {
            int index=i;var photo=Settings.Photos[i];Vector2 home=new Vector2(-430+i*430,-230);
            var img=CUIBuilder.Image(Panel,"Photo"+i,new Vector2(305,260),home,new Color(.94f,.85f,.65f,1));
            if(photo.Art){img.sprite=photo.Art;img.preserveAspect=true;}else CUIBuilder.Text(img.transform,"Caption",new Vector2(270,230),Vector2.zero,photo.Caption+"\n"+photo.Year,26,Font).color=new Color(.25f,.17f,.1f);
            var token=img.gameObject.AddComponent<CDragToken>();token.Index=i;token.RestPosition=home;token.CanDrag=()=>CanOperate&&!_talking&&!_placed[index];
            token.Dropped=(t,screen)=>{for(int s=0;s<_slots.Count;s++)if(RectTransformUtility.RectangleContainsScreenPoint(_slots[s],screen)){Place(t.Index,s);return;}};_tokens.Add(token);
        }
        _memory=CUIBuilder.Text(Panel,"Memory",new Vector2(1500,110),new Vector2(0,-445),"拖曳照片，放回相同年份的格子。",28,Font);
    }
    /// <summary>放下照片；錯誤年份不累加也不懲罰。</summary>
    public void Place(int photo,int slot)
    {
        if(!CanOperate||_talking||photo<0||photo>=_placed.Length||_placed[photo]||slot!=photo)return;
        _placed[photo]=true;PlacedCount++;_tokens[photo].RestPosition=_slots[slot].anchoredPosition;
        _progress.text="金婚相簿　"+PlacedCount+" / "+_placed.Length;StartCoroutine(Remember(photo));
    }
    private IEnumerator Remember(int photo)
    {
        _talking=true;_memory.text="";
        if(DialogueUI.Instance)
        {
            bool done=false;DialogueUI.Instance.Show(new[]{new DialogueLine{Speaker="老奶奶",Text=Settings.Photos[photo].Memory}},()=>done=true);while(!done)yield return null;
        }
        else{float t=0;while(t<1.5f){if(CanOperate)t+=Time.unscaledDeltaTime;yield return null;}}
        if(PlacedCount==_placed.Length)
        {
            _memory.text="";float t=0;
            while(t<1.7f){if(CanOperate)t+=Time.unscaledDeltaTime;yield return null;}Complete();
        }
        else {_talking=false;_memory.text="拖曳照片，放回相同年份的格子。";}
    }
}

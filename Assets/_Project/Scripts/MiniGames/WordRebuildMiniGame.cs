using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>三回合文字重組，使用詞組內容比較，支援取出及交換。</summary>
public sealed class WordRebuildMiniGame : MiniGameView
{
    private RectTransform _layer;
    private TMP_Text _hint;
    private readonly List<CDragToken> _tokens=new List<CDragToken>();
    private readonly List<RectTransform> _slots=new List<RectTransform>();
    private int[] _placed,_from;
    private Vector2[] _homes;
    private bool _broken,_checking;
    /// <summary>目前回合，從零開始。</summary>
    public int RoundIndex{get;private set;}
    /// <summary>目前是否已打碎話語。</summary>
    public bool IsBroken=>_broken;
    protected override void StartGame(){ShowRound();}
    private void ShowRound()
    {
        if(_layer){_layer.gameObject.SetActive(false);Destroy(_layer.gameObject);}
        _layer=CUIBuilder.Rect(Panel,"Round"+RoundIndex,new Vector2(1920,1080),Vector2.zero);
        CUIBuilder.Image(_layer,"Backdrop",new Vector2(1920,1080),Vector2.zero,new Color(.075f,.07f,.09f,1));
        var r=Settings.Rounds[RoundIndex];_broken=false;_checking=false;_tokens.Clear();_slots.Clear();
        CUIBuilder.Text(_layer,"Title",new Vector2(1500,80),new Vector2(0,460),"打破話語的束縛　"+(RoundIndex+1)+" / "+Settings.Rounds.Count,34,Font);
        Button block=CUIBuilder.Button(_layer,"BreakWords",new Vector2(1460,170),new Vector2(0,310),r.Challenge+"\n（點擊打碎這句話）",Font);
        block.onClick.AddListener(()=>{if(CanOperate&&!_broken){block.gameObject.SetActive(false);BreakWords();}});
        _hint=CUIBuilder.Text(_layer,"Hint",new Vector2(1450,100),new Vector2(0,-450),r.Hint,28,Font);
    }
    /// <summary>點擊話語後拆成可拖曳詞組。</summary>
    public void BreakWords()
    {
        if(!CanOperate||_broken)return;_broken=true;var r=Settings.Rounds[RoundIndex];
        var block=_layer.Find("BreakWords");if(block)block.gameObject.SetActive(false);
        _placed=new int[r.Answer.Length];for(int i=0;i<_placed.Length;i++)
        {
            _placed[i]=-1;var slot=CUIBuilder.Image(_layer,"Slot"+i,new Vector2(235,85),new Vector2((i-(_placed.Length-1)/2f)*255,100),new Color(.18f,.22f,.25f,1)).rectTransform;
            _slots.Add(slot);CUIBuilder.Text(slot,"Index",new Vector2(220,75),Vector2.zero,(i+1).ToString(),26,Font);
        }
        _homes=new Vector2[r.Tokens.Length];_from=new int[r.Tokens.Length];
        for(int i=0;i<r.Tokens.Length;i++)
        {
            _from[i]=-1;_homes[i]=new Vector2(-540+i%5*270,-90-i/5*110);
            var img=CUIBuilder.Image(_layer,"Token"+i,new Vector2(235,85),_homes[i],new Color(.27f,.42f,.44f,1));
            CUIBuilder.Text(img.transform,"Word",new Vector2(225,75),Vector2.zero,r.Tokens[i],27,Font);
            var token=img.gameObject.AddComponent<CDragToken>();token.Index=i;token.RestPosition=_homes[i];token.CanDrag=()=>CanOperate&&!_checking;
            token.Picked=Pick;token.Dropped=Drop;_tokens.Add(token);
        }
    }
    private void Pick(CDragToken token)
    {
        _from[token.Index]=-1;for(int i=0;i<_placed.Length;i++)if(_placed[i]==token.Index){_from[token.Index]=i;_placed[i]=-1;}
    }
    private void Drop(CDragToken token,Vector2 screen)
    {
        if(!CanOperate||_checking){token.RestPosition=_homes[token.Index];return;}
        for(int i=0;i<_slots.Count;i++)if(RectTransformUtility.RectangleContainsScreenPoint(_slots[i],screen)){Place(token.Index,i);return;}
        token.RestPosition=_homes[token.Index];
    }
    /// <summary>將指定詞組放入欄位；滑鼠放下與驗收使用同一入口。</summary>
    public void Place(int tokenIndex,int slotIndex)
    {
        if(!CanOperate||!_broken||_checking||tokenIndex<0||tokenIndex>=_tokens.Count||slotIndex<0||slotIndex>=_placed.Length)return;
        int old=-1;for(int i=0;i<_placed.Length;i++)if(_placed[i]==tokenIndex){old=i;_placed[i]=-1;}
        if(old<0)old=_from[tokenIndex];_from[tokenIndex]=-1;
        int displaced=_placed[slotIndex];
        if(displaced>=0&&displaced!=tokenIndex){if(old>=0&&old!=slotIndex){_placed[old]=displaced;_tokens[displaced].RestPosition=_slots[old].anchoredPosition;}else _tokens[displaced].RestPosition=_homes[displaced];}
        _placed[slotIndex]=tokenIndex;_tokens[tokenIndex].RestPosition=_slots[slotIndex].anchoredPosition;
        foreach(int index in _placed)if(index<0)return;StartCoroutine(Check());
    }
    /// <summary>讀取目前放入的詞組內容。</summary>
    public string[] PlacedWords()
    {
        var result=new string[_placed.Length];for(int i=0;i<result.Length;i++)result[i]=_placed[i]<0?null:Settings.Rounds[RoundIndex].Tokens[_placed[i]];return result;
    }
    private IEnumerator Check()
    {
        _checking=true;var r=Settings.Rounds[RoundIndex];bool correct=true;
        for(int i=0;i<_placed.Length;i++)if(!string.Equals(r.Tokens[_placed[i]],r.Answer[i],System.StringComparison.Ordinal))correct=false;
        if(!correct)
        {
            _hint.text=Settings.WrongAnswerHint;float t=0;
            while(t<.35f){if(CanOperate){t+=Time.unscaledDeltaTime;for(int i=0;i<_slots.Count;i++)_slots[i].anchoredPosition=new Vector2((i-(_placed.Length-1)/2f)*255,100+Mathf.Sin(t*90)*7);}yield return null;}
            for(int i=0;i<_slots.Count;i++)_slots[i].anchoredPosition=new Vector2((i-(_placed.Length-1)/2f)*255,100);
            _checking=false;yield break;
        }
        _hint.text=r.Spoken;
        if(DialogueUI.Instance)
        {
            bool done=false;DialogueUI.Instance.Show(new[]{new DialogueLine{Speaker="女孩",Text=r.Spoken}},()=>done=true);while(!done)yield return null;
        }
        else{float t=0;while(t<1.5f){if(CanOperate)t+=Time.unscaledDeltaTime;yield return null;}}
        RoundIndex++;if(RoundIndex<Settings.Rounds.Count)ShowRound();else Complete();
    }
}

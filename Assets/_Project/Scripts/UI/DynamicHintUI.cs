using System.Collections.Generic;
using TMPro;
using UnityEngine;
/// <summary>一次顯示一則資料提示，後到排隊；不宣告中斷。</summary>
public sealed class DynamicHintUI : MonoBehaviour
{
    [Tooltip("七種提示的資料。") ] public DynamicHintData[] Hints;
    [Tooltip("沿用專案字型。") ] public TMP_FontAsset Font;
    private readonly Queue<DynamicHintData> _queue=new Queue<DynamicHintData>();
    private TMP_Text _text,_skip;
    private CanvasGroup _group;
    private float _remaining,_duration;
    private BossHintId _current;
    private BossHintDirector _director;
    private PhaseManager _phase;
    private GameManager _manager;
    /// <summary>場景動態提示。</summary>
    public static DynamicHintUI Instance{get;private set;}
    /// <summary>目前等待顯示的提示數。</summary>
    public int PendingCount=>_queue.Count;
    private void Awake()
    {
        if(Instance&&Instance!=this){enabled=false;return;}Instance=this;
        var canvas=CUIBuilder.Canvas(transform,"HintCanvas",170);
        _text=CUIBuilder.Text(canvas,"Hint",new Vector2(1500,140),new Vector2(0,340),"",33,Font);_group=_text.gameObject.AddComponent<CanvasGroup>();_group.alpha=0;
        _skip=CUIBuilder.Text(canvas,"SkipIntro",new Vector2(360,70),new Vector2(735,-460),"按左鍵跳過",27,Font);_skip.gameObject.SetActive(false);
    }
    private void Bind()
    {
        if(_director!=BossHintDirector.Instance){if(_director)_director.OnHintRequested-=Show;_director=BossHintDirector.Instance;if(_director)_director.OnHintRequested+=Show;}
        if(_phase!=PhaseManager.Instance){if(_phase)_phase.OnBossIntroSkipHintChanged-=Skip;_phase=PhaseManager.Instance;if(_phase)_phase.OnBossIntroSkipHintChanged+=Skip;}
        if(_manager!=GameManager.Instance){if(_manager){_manager.OnPhase3Retry-=Clear;_manager.OnGameEnded-=Ended;}_manager=GameManager.Instance;if(_manager){_manager.OnPhase3Retry+=Clear;_manager.OnGameEnded+=Ended;}}
    }
    /// <summary>加入一則提示；文字及版型只讀資料檔。</summary>
    public void Show(BossHintId id)
    {
        DynamicHintData data=System.Array.Find(Hints??System.Array.Empty<DynamicHintData>(),x=>x&&x.Id==id);
        if(!data){Debug.LogWarning("DynamicHintUI：缺少提示資料 "+id,this);return;}_queue.Enqueue(data);
    }
    private void Skip(bool visible){_skip.gameObject.SetActive(visible);}
    private void Ended(ScoreResult result){Clear();}
    /// <summary>清除當前與排隊提示。</summary>
    public void Clear(){_queue.Clear();_remaining=0;if(_group)_group.alpha=0;if(_text)_text.text="";if(_skip)_skip.gameObject.SetActive(false);}
    private void Update()
    {
        Bind();if(Time.timeScale<=0||(_manager&&(_manager.IsInterrupted||_manager.State==GameState.Paused)))return;
        // 【A 修改 C 的檔案，2026-12-22】QTE 期間先藏起提示並停住倒數，避免看到「按 E」而按錯鍵
        if(SmokerNPC.ActiveQte){_group.alpha=0;return;}
        if(_remaining>0&&_current==BossHintId.AttackWhileSmoking&&SmokerNPC.SmokingCount==0){_remaining=0;_group.alpha=0;}
        if(_remaining<=0&&_queue.Count>0)
        {
            var d=_queue.Dequeue();_current=d.Id;_text.richText=true;_text.text=UImportantCopy.Mark(d.Text);_text.color=UArtTheme.Ink;
            float y=d.Style==HintStyle.TopBanner?430:d.Style==HintStyle.Short?310:d.Style==HintStyle.CenterBubble?160:0;
            _text.rectTransform.anchoredPosition=new Vector2(0,y);_remaining=_duration=Mathf.Max(.1f,d.Seconds);
            if(HotbarUI.Instance){if(d.Id==BossHintId.BattleStart)for(int i=1;i<=3;i++)HotbarUI.Instance.FlashSlot(i);else HotbarUI.Instance.FlashSlot(d.FlashSlot);}
        }
        if(_remaining>0){_remaining=Mathf.Max(0,_remaining-Time.unscaledDeltaTime);_group.alpha=Mathf.Min(1,Mathf.Min((_duration-_remaining)/.15f,_remaining/.4f));}
    }
    private void OnDisable(){if(_director)_director.OnHintRequested-=Show;if(_phase)_phase.OnBossIntroSkipHintChanged-=Skip;if(_manager){_manager.OnPhase3Retry-=Clear;_manager.OnGameEnded-=Ended;}_director=null;_phase=null;_manager=null;Clear();}
    private void OnDestroy(){if(Instance==this)Instance=null;}
}

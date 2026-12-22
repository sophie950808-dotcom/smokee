using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>接收道具展示要求；數量仍只由 Inventory 增加。</summary>
public sealed class ItemAcquiredUI : CModalUI
{
    [Tooltip("三種道具的既有顯示資料。")]
    [SerializeField] private HealthItemData[] _items;
    public static ItemAcquiredUI Instance { get; private set; }
    private TMP_Text _title,_body,_placeholder;
    private Image _icon;
    private readonly Queue<(ItemType,Action)> _queue=new Queue<(ItemType,Action)>();
    private Action _closed;
    private bool _stopping,_revealing;
    private Coroutine _reveal;
    private Button _take;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        if (Instance && Instance != this) { enabled = false; return; }
        Instance = this;
        BuildPanel("ItemAcquired");_panel.sizeDelta=new Vector2(1240,870);var background=_panel.GetComponent<Image>();if(background){background.sprite=UArtTheme.Art("flat-panel");background.type=Image.Type.Sliced;background.color=new Color(1,1,1,.9f);}_title=CUIBuilder.Text(_panel,"Title",new Vector2(1100,90),new Vector2(0,340),"",34,_font);
        _icon=CUIBuilder.Image(_panel,"ItemArt",new Vector2(194,194),new Vector2(0,190),Color.white);
        _icon.gameObject.AddComponent<UItemGlow>().Build();
        _placeholder=CUIBuilder.Text(_icon.transform,"Placeholder",new Vector2(165,165),Vector2.zero,"",28,_font);
        _body=CUIBuilder.Text(_panel,"Education",new Vector2(1080,320),new Vector2(0,-95),"",30,_font);
        _body.alignment=TextAlignmentOptions.Top;_body.lineSpacing=6;_body.enableAutoSizing=true;_body.richText=true;_body.fontSizeMax=30;_body.fontSizeMin=24;
        _take=CUIBuilder.Button(_panel,"Close",new Vector2(400,80),new Vector2(0,-355),"收下道具",_font);_take.onClick.AddListener(Close);
    }
    private void OnDestroy() { if (Instance == this) Instance = null; }
    private void OnEnable(){if(Instance&&Instance!=this)return;_stopping=false;ItemRewards.OnItemPresentRequested+=Present;}
    private void Present(ItemType type,Action callback)
    {
        if(IsShowing){_queue.Enqueue((type,callback));return;}
        HealthItemData data=Array.Find(_items??Array.Empty<HealthItemData>(),x=>x&&x.Type==type);
        Open("ItemAcquired");_closed=callback;
        _title.text=data?data.AcquiredTitle:type.ToString();_icon.sprite=data?data.Icon:null;_icon.enabled=true;_icon.color=_icon.sprite?Color.white:new Color(.22f,.45f,.36f);
        _placeholder.text=type==ItemType.NicotinePatch?"貼片":type==ItemType.NicotineGum?"口嚼錠":"噴霧";_placeholder.gameObject.SetActive(!_icon.sprite);
        _body.text=(data?"<b><color=#B82F30>遊戲效果："+data.InfoText+"</color></b>\n\n":"")+CHealthCopy.AcquiredBody(data?data.EducationText:"道具說明尚待提供。",data&&data.ShowPhase3Note);
        _reveal=StartCoroutine(Reveal());
    }
    private IEnumerator Reveal()
    {
        _revealing=true;_title.gameObject.SetActive(false);_body.gameObject.SetActive(false);_take.gameObject.SetActive(false);
        var paper=_panel.GetComponent<Image>();var old=new Color(1,1,1,.9f);paper.color=Color.clear;
        UStageAudio.Cue("victory",.38f,duckMusic:false);
        float t=0;var icon=_icon.rectTransform;
        while(t<1.25f)
        {
            t+=Time.unscaledDeltaTime;float u=Mathf.Clamp01(t/1.25f);
            icon.anchoredPosition=Vector2.Lerp(Vector2.zero,new Vector2(0,190),u*u);
            icon.localScale=Vector3.one*Mathf.Lerp(.1f,1,1-Mathf.Pow(1-u,3));
            icon.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(-240,0,1-Mathf.Pow(1-u,3)));
            yield return null;
        }
        icon.localScale=Vector3.one;icon.localRotation=Quaternion.identity;paper.color=old;
        _title.gameObject.SetActive(true);_body.gameObject.SetActive(true);_take.gameObject.SetActive(true);_revealing=false;_reveal=null;
    }
    /// <summary>滑鼠關閉目前取得畫面並回呼一次。</summary>
    public void Close()
    {
        if(!CanClick||_revealing)return;Action cb=_closed;_closed=null;ClosePanel();cb?.Invoke();
        if(!_stopping&&!IsShowing&&_queue.Count>0){var next=_queue.Dequeue();Present(next.Item1,next.Item2);}
    }
    protected override void OnDisable()
    {
        if(_reveal!=null)StopCoroutine(_reveal);_reveal=null;_revealing=false;
        _stopping=true;ItemRewards.OnItemPresentRequested-=Present;
        Action cb=_closed;_closed=null;base.OnDisable();cb?.Invoke();
        while(_queue.Count>0)_queue.Dequeue().Item2?.Invoke();
    }
}

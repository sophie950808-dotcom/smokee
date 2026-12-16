using System;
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
    private bool _stopping;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        if (Instance && Instance != this) { enabled = false; return; }
        Instance = this;
        BuildPanel("ItemAcquired");_title=CUIBuilder.Text(_panel,"Title",new Vector2(1300,120),new Vector2(0,330),"",38,_font);
        _icon=CUIBuilder.Image(_panel,"ItemArt",new Vector2(170,170),new Vector2(0,155),Color.white);
        _placeholder=CUIBuilder.Text(_icon.transform,"Placeholder",new Vector2(165,165),Vector2.zero,"",28,_font);
        _body=CUIBuilder.Text(_panel,"Education",new Vector2(1460,400),new Vector2(0,-100),"",34,_font);
        _body.alignment=TextAlignmentOptions.TopLeft;
        CUIBuilder.Button(_panel,"Close",new Vector2(320,80),new Vector2(0,-360),"收下道具",_font).onClick.AddListener(Close);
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
        _body.text=CHealthCopy.AcquiredBody(data?data.EducationText:"道具說明尚待提供。",data&&data.ShowPhase3Note);
    }
    /// <summary>滑鼠關閉目前取得畫面並回呼一次。</summary>
    public void Close()
    {
        if(!CanClick)return;Action cb=_closed;_closed=null;ClosePanel();cb?.Invoke();
        if(!_stopping&&!IsShowing&&_queue.Count>0){var next=_queue.Dequeue();Present(next.Item1,next.Item2);}
    }
    protected override void OnDisable()
    {
        _stopping=true;ItemRewards.OnItemPresentRequested-=Present;
        Action cb=_closed;_closed=null;base.OnDisable();cb?.Invoke();
        while(_queue.Count>0)_queue.Dequeue().Item2?.Invoke();
    }
}

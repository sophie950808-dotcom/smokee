using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>接收道具展示要求；數量仍只由 Inventory 增加。（B 優化：新增金色閃亮星芒與彈出進場動畫）</summary>
public sealed class ItemAcquiredUI : CModalUI
{
    [Tooltip("三種道具的既有顯示資料。")]
    [SerializeField] private HealthItemData[] _items;
    public static ItemAcquiredUI Instance { get; private set; }
    private TMP_Text _title,_body,_placeholder;
    private Image _icon;
    private RectTransform _glowOuter;
    private RectTransform _glowInner;
    private readonly List<RectTransform> _sparkles = new List<RectTransform>();
    private Coroutine _animRoutine;
    private readonly Queue<(ItemType,Action)> _queue=new Queue<(ItemType,Action)>();
    private Action _closed;
    private bool _stopping;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        if (Instance && Instance != this) { enabled = false; return; }
        Instance = this;
        BuildPanel("ItemAcquired");

        // 閃亮金色星芒光環（放在道具圖示後方）
        Image outerImg = CUIBuilder.Image(_panel, "ShinyGlowOuter", new Vector2(270, 270), new Vector2(0, 155), new Color(1f, 0.86f, 0.30f, 0.36f));
        _glowOuter = outerImg.rectTransform;
        Image innerImg = CUIBuilder.Image(_panel, "ShinyGlowInner", new Vector2(215, 215), new Vector2(0, 155), new Color(1f, 0.96f, 0.65f, 0.55f));
        _glowInner = innerImg.rectTransform;
        _glowInner.localRotation = Quaternion.Euler(0f, 0f, 45f);

        for (int i = 0; i < 6; i++)
        {
            TMP_Text star = CUIBuilder.Text(_panel, "Sparkle_" + i, new Vector2(46, 46), new Vector2(0, 155), "✦", 34, _font);
            star.color = (i % 2 == 0) ? new Color(1f, 0.92f, 0.35f, 0.95f) : new Color(0.72f, 1f, 0.82f, 0.95f);
            _sparkles.Add(star.rectTransform);
        }

        _title=CUIBuilder.Text(_panel,"Title",new Vector2(1300,120),new Vector2(0,330),"",38,_font);
        _title.color = new Color(1f, 0.90f, 0.42f);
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
        _title.text="✦ " + (data?data.AcquiredTitle:type.ToString()) + " ✦";
        _icon.sprite=data?data.Icon:null;_icon.enabled=true;_icon.color=_icon.sprite?Color.white:new Color(.22f,.45f,.36f);
        _placeholder.text=type==ItemType.NicotinePatch?"貼片":type==ItemType.NicotineGum?"口嚼錠":"噴霧";_placeholder.gameObject.SetActive(!_icon.sprite);
        _body.text=CHealthCopy.AcquiredBody(data?data.EducationText:"道具說明尚待提供。",data&&data.ShowPhase3Note);

        if (_animRoutine != null) StopCoroutine(_animRoutine);
        _animRoutine = StartCoroutine(ShinyPopRoutine());
    }

    private IEnumerator ShinyPopRoutine()
    {
        float t = 0f;
        while (IsShowing)
        {
            t += Time.unscaledDeltaTime;

            // 進場 0.45 秒彈性放大彈出，之後微幅呼吸浮動
            float pop = t < 0.45f
                ? Mathf.Sin((t / 0.45f) * Mathf.PI * 0.5f) * (1f + Mathf.Sin((t / 0.45f) * Mathf.PI) * 0.22f)
                : 1f + Mathf.Sin(t * 3.2f) * 0.045f;
            if (_icon != null) _icon.rectTransform.localScale = Vector3.one * pop;

            if (_glowOuter != null)
            {
                _glowOuter.Rotate(0f, 0f, 38f * Time.unscaledDeltaTime);
                _glowOuter.localScale = Vector3.one * (0.95f + Mathf.Sin(t * 4.2f) * 0.12f);
            }
            if (_glowInner != null)
            {
                _glowInner.Rotate(0f, 0f, -55f * Time.unscaledDeltaTime);
                _glowInner.localScale = Vector3.one * (0.92f + Mathf.Cos(t * 5.0f) * 0.10f);
            }

            for (int i = 0; i < _sparkles.Count; i++)
            {
                RectTransform sp = _sparkles[i];
                if (sp == null) continue;
                float ang = t * 1.15f + i * (Mathf.PI * 2f / _sparkles.Count);
                float rad = 118f + Mathf.Sin(t * 3.5f + i) * 16f;
                sp.anchoredPosition = new Vector2(Mathf.Cos(ang) * rad, 155f + Mathf.Sin(ang) * rad * 0.85f);
                float s = 0.65f + 0.55f * Mathf.Abs(Mathf.Sin(t * 4.5f + i * 1.3f));
                sp.localScale = Vector3.one * s;
            }
            yield return null;
        }
    }

    /// <summary>滑鼠關閉目前取得畫面並回呼一次。</summary>
    public void Close()
    {
        if(!CanClick)return;
        if (_animRoutine != null) { StopCoroutine(_animRoutine); _animRoutine = null; }
        Action cb=_closed;_closed=null;ClosePanel();cb?.Invoke();
        if(!_stopping&&!IsShowing&&_queue.Count>0){var next=_queue.Dequeue();Present(next.Item1,next.Item2);}
    }
    protected override void OnDisable()
    {
        _stopping=true;ItemRewards.OnItemPresentRequested-=Present;
        if (_animRoutine != null) { StopCoroutine(_animRoutine); _animRoutine = null; }
        Action cb=_closed;_closed=null;base.OnDisable();cb?.Invoke();
        while(_queue.Count>0)_queue.Dequeue().Item2?.Invoke();
    }
}

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>C17 衛教分頁；從主選單或暫停選單開啟。</summary>
public sealed class HealthInfoUI : MonoBehaviour
{
    [SerializeField,Tooltip("衛教內容資料。")] private HealthInfoData _data;
    [SerializeField,Tooltip("Cubic 字型。")] private TMP_FontAsset _font;
    [SerializeField,Tooltip("面板畫布。")] private GameObject _root;
    [SerializeField,Tooltip("頁面標題。")] private TMP_Text _title;
    [SerializeField,Tooltip("頁面內文。")] private TMP_Text _body;
    [SerializeField,Tooltip("來源與頁碼。")] private TMP_Text _source;
    [SerializeField,Tooltip("上一頁。")] private Button _previous;
    [SerializeField,Tooltip("下一頁。")] private Button _next;
    [SerializeField,Tooltip("關閉面板。")] private Button _close;
    [SerializeField,Tooltip("開啟目前來源。")] private Button _link;
    private int _page;
    private ScrollRect _scroll;
    /// <summary>目前是否顯示。</summary>
    public bool IsShowing => _root && _root.activeSelf;
    private void Awake() { EnsureView(); Close(); }
    private void OnDisable() { Close(); }
    /// <summary>從第一頁開啟衛教資訊。</summary>
    public void Show() { EnsureView(); _root.SetActive(true); ShowPage(0); UWorldBlurBackdrop.Ensure(_root).RefreshBackground(); }
    /// <summary>返回原本面板。</summary>
    public void Close() { if(_root) _root.SetActive(false); }
    /// <summary>顯示指定分頁，限制於資料範圍內。</summary>
    public void ShowPage(int index)
    {
        EnsureView();
        int count = _data && _data.Pages != null ? _data.Pages.Length : 0;
        _page = Mathf.Clamp(index,0,Mathf.Max(0,count-1));
        var page = count>0 ? _data.Pages[_page] : null;
        _title.text = page != null ? page.Title : "衛教資料待提供";
        _body.text = page != null ? page.Body : "";
        Canvas.ForceUpdateCanvases();
        _body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(500, _body.GetPreferredValues(_body.text,1420,Mathf.Infinity).y+48));
        if (_scroll) _scroll.verticalNormalizedPosition=1;
        _source.text = (page != null ? "資料來源：" + page.SourceTitle : "") + "\n" + (count>0 ? (_page+1)+" / "+count : "");
        _previous.interactable = _page>0; _next.interactable = _page<count-1;
        _link.interactable = page != null && Uri.TryCreate(page.SourceUrl,UriKind.Absolute,out Uri uri) && uri.Scheme==Uri.UriSchemeHttps;
    }
    private void Previous() { ShowPage(_page-1); }
    private void Next() { ShowPage(_page+1); }
    private void Source()
    {
        if(_link.interactable) Application.OpenURL(_data.Pages[_page].SourceUrl);
    }
    /// <summary>建立與接上按鈕，避免重複建立畫布。</summary>
    public void EnsureView()
    {
        if(!_root)
        {
            var canvas=CUIBuilder.Canvas(transform,"HealthInfoCanvas",850); _root=canvas.gameObject;
            var panel=CUIBuilder.Image(canvas,"HealthInfoPanel",new Vector2(1920,1080),Vector2.zero,new Color(.035f,.065f,.075f,1));
            _title=CUIBuilder.Text(panel.transform,"Title",new Vector2(1650,120),new Vector2(0,410),"",54,_font);
            _body=CUIBuilder.Text(panel.transform,"Body",new Vector2(1520,530),new Vector2(0,40),"",36,_font);
            _body.alignment=TextAlignmentOptions.TopLeft; _body.lineSpacing=7; _body.paragraphSpacing=14; _body.richText=false;
            _source=CUIBuilder.Text(panel.transform,"Source",new Vector2(1580,100),new Vector2(0,-295),"",26,_font);
            _previous=Button(panel.transform,"Previous","上一頁",-660,280);
            _next=Button(panel.transform,"Next","下一頁",660,280);
            _close=Button(panel.transform,"Close","返回原畫面",-230,420);
            _link=Button(panel.transform,"SourceLink","查看官方資料",230,420);
        }
        UWorldBlurBackdrop.Ensure(_root);
        ApplyReadableLayout();
        _previous.onClick.RemoveListener(Previous); _previous.onClick.AddListener(Previous);
        _next.onClick.RemoveListener(Next); _next.onClick.AddListener(Next);
        _close.onClick.RemoveListener(Close); _close.onClick.AddListener(Close);
        _link.onClick.RemoveListener(Source); _link.onClick.AddListener(Source);
    }
    /// <summary>資訊標題及內文下移，標題以較深的橘褐色突顯。</summary>
    public void ApplyReadableLayout()
    {
        if(!_title||!_body)return;_title.rectTransform.anchoredPosition=new Vector2(0,350);_title.rectTransform.sizeDelta=new Vector2(1600,100);_title.fontSize=48;_title.enableAutoSizing=false;_title.color=new Color32(139,84,29,255);_title.alignment=TextAlignmentOptions.Center;
        if (!_scroll)
        {
            var viewport=CUIBuilder.Rect(_body.transform.parent,"InfoViewport",new Vector2(1460,500),new Vector2(-20,-8));
            var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            _body.transform.SetParent(viewport,false);
            _scroll=viewport.gameObject.AddComponent<ScrollRect>();_scroll.viewport=viewport;_scroll.content=_body.rectTransform;_scroll.horizontal=false;_scroll.movementType=ScrollRect.MovementType.Clamped;_scroll.scrollSensitivity=36;
            var rail=CUIBuilder.Image(viewport.parent,"InfoScrollbar",new Vector2(18,500),new Vector2(745,-8),new Color(.2f,.3f,.3f,.2f));
            var handle=CUIBuilder.Image(rail.transform,"Handle",new Vector2(18,80),Vector2.zero,new Color(.22f,.43f,.4f,.85f));
            var bar=rail.gameObject.AddComponent<Scrollbar>();bar.handleRect=handle.rectTransform;bar.targetGraphic=handle;bar.direction=Scrollbar.Direction.BottomToTop;_scroll.verticalScrollbar=bar;
        }
        _body.rectTransform.anchorMin=_body.rectTransform.anchorMax=_body.rectTransform.pivot=new Vector2(.5f,1);_body.rectTransform.anchoredPosition=Vector2.zero;_body.rectTransform.sizeDelta=new Vector2(1420,Mathf.Max(500,_body.rectTransform.sizeDelta.y));_body.fontSize=34;_body.enableAutoSizing=true;_body.fontSizeMax=34;_body.fontSizeMin=30;_body.alignment=TextAlignmentOptions.Top;_body.margin=new Vector4(12,16,12,12);
        _source.rectTransform.anchoredPosition=new Vector2(0,-315);_source.rectTransform.sizeDelta=new Vector2(1460,80);_source.fontSize=24;_source.enableAutoSizing=false;
    }
    private Button Button(Transform parent,string name,string text,float x,float width)
    {
        var button=CUIBuilder.Button(parent,name,new Vector2(width,90),new Vector2(x,-420),text,_font);
        button.GetComponentInChildren<TMP_Text>().fontSize=34; return button;
    }
}

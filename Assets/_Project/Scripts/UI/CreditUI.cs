using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>C28 製作團隊、素材與回饋頁；覆蓋在原畫面上，關閉後回到呼叫來源。</summary>
[DisallowMultipleComponent]
public sealed class CreditUI : MonoBehaviour
{
    [Header("內容與字型")]
    [SerializeField, Tooltip("正式名單、素材來源與回饋連結。")] private CreditData _data;
    [SerializeField, Tooltip("沿用專案字型。")] private TMP_FontAsset _font;
    [Header("版面")]
    [SerializeField, Tooltip("Credit 的全螢幕畫布。")] private GameObject _root;
    [SerializeField, Tooltip("遊戲標題。")] private TMP_Text _title;
    [SerializeField, Tooltip("可捲動的分頁內文。")] private TMP_Text _body;
    [SerializeField, Tooltip("分頁位置。")] private TMP_Text _pageText;
    [SerializeField, Tooltip("內文捲動區。")] private ScrollRect _scroll;
    [SerializeField, Tooltip("回饋問卷按鈕。")] private Button _survey;
    [SerializeField] private Button[] _tabs;
    [SerializeField] private Button _close;
    private Action _onClosed;
    private int _page;
    /// <summary>是否正在顯示 Credit。</summary>
    public bool IsShowing => _root && _root.activeSelf;

    private void Awake() { EnsureView(); _root.SetActive(false); }

    /// <summary>顯示 Credit；關閉時回到原本的主選單或勝利結算。</summary>
    public void Show(Action onClosed = null)
    {
        EnsureView();
        if (IsShowing) return;
        _onClosed = onClosed;
        _root.SetActive(true);
        ShowPage(0);
        UWorldBlurBackdrop.Ensure(_root).RefreshBackground();
    }

    /// <summary>關閉 Credit，完成通知只呼叫一次。</summary>
    public void Close()
    {
        if (_root) _root.SetActive(false);
        Action done = _onClosed;
        _onClosed = null;
        done?.Invoke();
    }

    /// <summary>切換至製作團隊、素材授權或衛教回饋頁。</summary>
    public void ShowPage(int page)
    {
        EnsureView();
        _page = Mathf.Clamp(page, 0, 2);
        _title.text = _data ? _data.GameTitle : "菸菸一熄";
        _body.text = (_data ? _data.GetPage(_page) : "Credit 資料尚未指定。").Replace("連祤亘","連小亘");
        _pageText.text = (_page + 1) + " / 3　拖曳或滾輪捲動內文";
        if (_tabs != null)
            for (int i = 0; i < _tabs.Length; i++)
                _tabs[i].targetGraphic.color = i == _page ? UArtTheme.Orange : Color.white;
        bool surveyVisible = _page == 2 && _data && _data.HasSurvey;
        _survey.gameObject.SetActive(surveyVisible);
        _close.GetComponent<RectTransform>().anchoredPosition = new Vector2(surveyVisible ? 260 : 0, -445);
        FitBody();
        _scroll.verticalNormalizedPosition = 1f;
    }

    /// <summary>名單使用固定可讀字級與可捲動區域，保留上下內距。</summary>
    public void ApplyReadableLayout()
    {
        if(!_root||!_body||!_scroll)return;
        _title.rectTransform.anchoredPosition=new Vector2(0,390);_title.fontSize=48;_title.enableAutoSizing=false;_title.color=new Color32(139,84,29,255);
        for(int i=0;i<_tabs.Length;i++)_tabs[i].GetComponent<RectTransform>().anchoredPosition=new Vector2((i-1)*470,275);
        _pageText.fontSize=24;_pageText.enableAutoSizing=false;var closeRect=_close.GetComponent<RectTransform>();closeRect.sizeDelta=new Vector2(460,80);closeRect.anchoredPosition=new Vector2(closeRect.anchoredPosition.x,-425);
        var view=_scroll.viewport;view.sizeDelta=new Vector2(1460,520);view.anchoredPosition=new Vector2(0,-42);
        var rect=_body.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);rect.pivot=new Vector2(.5f,1);rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,1364);
        _body.fontSize=_page==0?28:30;_body.enableAutoSizing=false;_body.alignment=TextAlignmentOptions.Top;rect.anchoredPosition=Vector2.zero;_body.margin=new Vector4(28,56,28,40);_body.richText=true;_body.lineSpacing=8;_body.paragraphSpacing=12;_body.textWrappingMode=TextWrappingModes.Normal;_body.overflowMode=TextOverflowModes.Overflow;
        if(!view.GetComponent<RectMask2D>())view.gameObject.AddComponent<RectMask2D>();
    }
    private void FitBody()
    {
        ApplyReadableLayout();Canvas.ForceUpdateCanvases();float height=Mathf.Max(_scroll.viewport.rect.height,_body.GetPreferredValues(_body.text,_body.rectTransform.rect.width,Mathf.Infinity).y+104);_body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);_body.ForceMeshUpdate(true,true);
    }
    private void LateUpdate(){if(IsShowing&&_body&&_scroll){float required=Mathf.Max(_scroll.viewport.rect.height,_body.GetPreferredValues(_body.text,_body.rectTransform.rect.width,Mathf.Infinity).y+104);if(Mathf.Abs(required-_body.rectTransform.rect.height)>1)_body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,required);}}

    private void OpenSurvey()
    {
        if (_data && _data.HasSurvey) Application.OpenURL(_data.SurveyUrl);
    }

    private void OnDisable() { if (_root) _root.SetActive(false); _onClosed = null; }

    // 編輯器工具也會呼叫，產生可檢查的 Prefab，而不把內容藏在場景切換邏輯中。
    /// <summary>建立尚未配置的 Credit 視圖，不建立額外遊戲管理器。</summary>
    public void EnsureView()
    {
        if (_root) { UWorldBlurBackdrop.Ensure(_root);ApplyReadableLayout();WireButtons(); return; }
        RectTransform canvas = CUIBuilder.Canvas(transform, "CreditCanvas", 700);
        _root = canvas.gameObject;
        var panel = CUIBuilder.Image(canvas, "CreditPanel", new Vector2(1920, 1080), Vector2.zero, new Color(.035f, .065f, .075f, 1));
        _title = Label(panel.transform, "GameTitle", new Vector2(1540, 100), new Vector2(0, 430), "菸菸一熄", 64);
        string[] names = { "製作團隊", "素材與字型", "衛教與回饋" };
        _tabs = new Button[3];
        for (int i = 0; i < 3; i++)
        {
            _tabs[i] = ActionButton(panel.transform, "Tab" + i, new Vector2(420, 86), new Vector2((i - 1) * 470, 310), names[i]);

        }
        var viewport = CUIBuilder.Image(panel.transform, "Viewport", new Vector2(1460, 550), new Vector2(0, -35), new Color(.08f, .13f, .15f, 1));
        viewport.gameObject.AddComponent<RectMask2D>();
        _body = Label(viewport.transform, "Body", new Vector2(1412, 550), Vector2.zero, "", 36);
        _body.alignment = TextAlignmentOptions.TopLeft;
        _body.rectTransform.anchorMin = _body.rectTransform.anchorMax = new Vector2(.5f, 1);
        _body.rectTransform.pivot = new Vector2(.5f, 1);
        _body.rectTransform.anchoredPosition = new Vector2(0, -20);
        _scroll = viewport.gameObject.AddComponent<ScrollRect>();
        _scroll.viewport = viewport.rectTransform;
        _scroll.content = _body.rectTransform;
        _scroll.horizontal = false;
        _scroll.movementType = ScrollRect.MovementType.Clamped;
        _scroll.scrollSensitivity = 48;
        _pageText = Label(panel.transform, "PageNumber", new Vector2(1440, 50), new Vector2(0, -350), "", 28);
        _survey = ActionButton(panel.transform, "Feedback", new Vector2(460, 88), new Vector2(-260, -445), "填寫回饋問卷");
        _close = ActionButton(panel.transform, "Close", new Vector2(460, 88), new Vector2(260, -445), "返回原畫面");
        UWorldBlurBackdrop.Ensure(_root);ApplyReadableLayout();WireButtons();
    }

    private void ShowTeam() { ShowPage(0); }
    private void ShowAssets() { ShowPage(1); }
    private void ShowEducation() { ShowPage(2); }
    private void WireButtons()
    {
        if (_tabs != null && _tabs.Length == 3)
        {
            _tabs[0].onClick.RemoveListener(ShowTeam); _tabs[0].onClick.AddListener(ShowTeam);
            _tabs[1].onClick.RemoveListener(ShowAssets); _tabs[1].onClick.AddListener(ShowAssets);
            _tabs[2].onClick.RemoveListener(ShowEducation); _tabs[2].onClick.AddListener(ShowEducation);
        }
        if (_survey) { _survey.onClick.RemoveListener(OpenSurvey); _survey.onClick.AddListener(OpenSurvey); }
        if (_close) { _close.onClick.RemoveListener(Close); _close.onClick.AddListener(Close); }
    }

    private TMP_Text Label(Transform parent, string name, Vector2 size, Vector2 position, string value, float fontSize)
    {
        TMP_Text text = CUIBuilder.Text(parent, name, size, position, value, fontSize, _font);
        text.richText = false;
        text.lineSpacing = 6;
        text.paragraphSpacing = 14;
        return text;
    }
    private Button ActionButton(Transform parent, string name, Vector2 size, Vector2 position, string value)
    {
        Button button = CUIBuilder.Button(parent, name, size, position, value, _font);
        button.GetComponentInChildren<TMP_Text>().fontSize = 34;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        return button;
    }
}

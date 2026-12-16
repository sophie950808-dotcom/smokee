using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>以滑鼠關閉虛構就診紀錄。</summary>
public sealed class MedicalRecordUI : CModalUI
{
    private TMP_Text _body;
    private Action _closed;
    /// <summary>場景唯一就診紀錄視窗。</summary>
    public static MedicalRecordUI Instance{get;private set;}
    private void Awake()
    {
        if(Instance&&Instance!=this){enabled=false;return;}Instance=this;BuildPanel("MedicalRecord");
        _panel.sizeDelta=new Vector2(1100,980);var paper=_panel.GetComponent<Image>();paper.sprite=UArtTheme.Art("flat-panel");paper.type=Image.Type.Sliced;paper.color=Color.white;
        var title=CUIBuilder.Text(_panel,"Title",new Vector2(960,75),new Vector2(0,410),"門診就診紀錄",42,_font);title.color=new Color32(65,93,85,255);
        CUIBuilder.Text(_panel,"UArtRecordNote",new Vector2(960,50),new Vector2(0,350),"劇情文件　／　虛構資料",24,_font);
        CUIBuilder.Image(_panel,"UArtRecordRule",new Vector2(960,2),new Vector2(0,310),new Color(.3f,.4f,.35f,.55f));
        var viewport=CUIBuilder.Rect(_panel,"UArtRecordViewport",new Vector2(960,550),new Vector2(0,5));viewport.gameObject.AddComponent<RectMask2D>();
        _body=CUIBuilder.Text(viewport,"Records",new Vector2(920,550),Vector2.zero,"",28,_font);_body.rectTransform.anchorMin=_body.rectTransform.anchorMax=_body.rectTransform.pivot=new Vector2(.5f,1);_body.rectTransform.anchoredPosition=Vector2.zero;_body.alignment=TextAlignmentOptions.TopLeft;_body.richText=true;_body.lineSpacing=10;_body.margin=new Vector4(10,24,10,24);
        var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=_body.rectTransform;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
        CUIBuilder.Text(_panel,"UArtRecordScrollHint",new Vector2(960,40),new Vector2(0,-310),"滾輪可閱讀完整紀錄",22,_font);
        CUIBuilder.Button(_panel,"Close",new Vector2(620,86),new Vector2(0,-405),"關閉紀錄，繼續對話",_font).onClick.AddListener(Close);
    }
    /// <summary>顯示虛構紀錄；資料未指定時顯示待補資料，不捏造內容。</summary>
    public void Show(MedicalRecordData data,Action onClosed)
    {
        Open("MedicalRecord");_closed=onClosed;var b=new StringBuilder();
        if(data)foreach(var e in data.Entries)b.Append("<b><color=#415D55>就診日期　").Append(e.Date).Append("</color></b>\n主訴與症狀\n").Append(e.Symptoms).Append("\n處置與衛教建議\n").Append(e.Advice).Append("\n────────────────────────\n\n");
        _body.text=b.Length==0?"紀錄內容尚待提供。":b.ToString();Canvas.ForceUpdateCanvases();_body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(550,_body.GetPreferredValues(_body.text,900,Mathf.Infinity).y+64));_body.rectTransform.anchoredPosition=Vector2.zero;
    }
    /// <summary>關閉並讓故事繼續。</summary>
    public void Close(){if(!CanClick)return;Finish();}
    private void Finish(){Action cb=_closed;_closed=null;ClosePanel();cb?.Invoke();}
    protected override void OnDisable(){if(IsShowing)Finish();base.OnDisable();}
    private void OnDestroy(){if(Instance==this)Instance=null;}
}

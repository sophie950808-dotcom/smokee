using System;
using System.Text;
using TMPro;
using UnityEngine;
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
        var phone=CUIBuilder.Image(_panel,"UArtPhone",new Vector2(1180,970),Vector2.zero,Color.white);phone.sprite=UArtTheme.Art("phone");phone.type=UnityEngine.UI.Image.Type.Sliced;phone.raycastTarget=false;
        CUIBuilder.Text(_panel,"Title",new Vector2(950,100),new Vector2(0,350),"就診紀錄｜虛構劇情資料",38,_font);
        _body=CUIBuilder.Text(_panel,"Records",new Vector2(1000,510),new Vector2(0,30),"",36,_font);
        CUIBuilder.Button(_panel,"Close",new Vector2(620,96),new Vector2(0,-350),"關閉紀錄，繼續對話",_font).onClick.AddListener(Close);
    }
    /// <summary>顯示虛構紀錄；資料未指定時顯示待補資料，不捏造內容。</summary>
    public void Show(MedicalRecordData data,Action onClosed)
    {
        Open("MedicalRecord");_closed=onClosed;var b=new StringBuilder();
        if(data)foreach(var e in data.Entries)b.Append(e.Date).Append("\n症狀：").Append(e.Symptoms).Append("\n建議：").Append(e.Advice).Append("\n\n");
        _body.text=b.Length==0?"紀錄內容尚待提供。":b.ToString();
    }
    /// <summary>關閉並讓故事繼續。</summary>
    public void Close(){if(!CanClick)return;Finish();}
    private void Finish(){Action cb=_closed;_closed=null;ClosePanel();cb?.Invoke();}
    protected override void OnDisable(){if(IsShowing)Finish();base.OnDisable();}
    private void OnDestroy(){if(Instance==this)Instance=null;}
}

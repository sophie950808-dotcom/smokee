using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
/// <summary>系統旁白與字幕，支援自動播放及滑鼠推進。</summary>
public sealed class NarrationUI : CModalUI
{
    private TMP_Text _text;
    private string[] _lines;
    private int _index;
    private float _seconds, _elapsed;
    private Action _finished;
    /// <summary>場景唯一旁白播放器。</summary>
    public static NarrationUI Instance {get;private set;}
    private void Awake()
    {
        if(Instance && Instance!=this) {enabled=false;return;} Instance=this;
        BuildPanel("Narration"); _text=CUIBuilder.Text(_panel,"Lines",new Vector2(1420,260),Vector2.zero,"",38,_font);
    }
    /// <summary>播放資料檔，空資料立即完成。</summary>
    public void Show(NarrationData data, Action onFinished) { Begin(data?data.Lines:null,data?data.Style:NarrationStyle.Subtitle,data?data.SecondsPerLine:0,onFinished); }
    /// <summary>播放指定文字，點擊推進。</summary>
    public void Show(IReadOnlyList<string> lines, NarrationStyle style, Action onFinished) { Begin(lines,style,0,onFinished); }
    private void Begin(IReadOnlyList<string> lines,NarrationStyle style,float seconds,Action callback)
    {
        if(IsShowing)throw new InvalidOperationException("旁白尚未結束。");
        if(lines==null || lines.Count==0){callback?.Invoke();return;}
        _lines=new string[lines.Count];for(int i=0;i<lines.Count;i++)_lines[i]=lines[i];
        _index=0;_seconds=Mathf.Max(0,seconds);_elapsed=0;_finished=callback;
        Open("Narration"); _text.rectTransform.sizeDelta=style==NarrationStyle.FullScreen?new Vector2(1420,260):new Vector2(1420,120); _text.rectTransform.anchoredPosition=style==NarrationStyle.FullScreen?Vector2.zero:new Vector2(0,-360);
        _panel.GetComponent<Image>().color=style==NarrationStyle.FullScreen?UArtTheme.Paper:Color.clear;
        var plate=_text.GetComponent<UArtTextPlate>();if(!plate)plate=_text.gameObject.AddComponent<UArtTextPlate>();plate.SetVisible(style!=NarrationStyle.FullScreen);if(style!=NarrationStyle.FullScreen)plate.Refresh();
        Display();
    }
    private void Display()
    {
        _text.text=_lines[_index];_elapsed=0;ShownFrame=Time.frameCount;
        // 先更新這一句文字，再量測字幕寬高，避免第一幀以空字串寬度擠成直排。
        var plate=_text.GetComponent<UArtTextPlate>();if(plate&&plate.enabled)plate.Refresh();
    }
    private void Update()
    {
        if(!CanClick)return;_elapsed+=Time.unscaledDeltaTime;Group.alpha=Mathf.Clamp01(_elapsed/.3f);
        if((_seconds>0 && _elapsed>=_seconds)||(_seconds==0 && Mouse.current!=null && Mouse.current.leftButton.wasPressedThisFrame))Advance();
    }
    /// <summary>推進至下一行；最後一行結束後回呼一次。</summary>
    public void Advance()
    {
        if(!CanClick)return;if(++_index<_lines.Length){Display();return;}
        Action cb=_finished;_finished=null;_lines=null;ClosePanel();cb?.Invoke();
    }
    protected override void OnDisable(){_finished=null;_lines=null;base.OnDisable();}
    private void OnDestroy(){if(Instance==this)Instance=null;}
}

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>開場與故事共用的二至三選項視窗。</summary>
public sealed class ChoiceUI : CModalUI
{
    private TMP_Text _prompt;
    private Button[] _buttons;
    private Action<int> _onSelected;
    /// <summary>場景唯一選項視窗。</summary>
    public static ChoiceUI Instance { get; private set; }
    private void Awake()
    {
        if (Instance && Instance != this) { enabled = false; return; } Instance = this;
        BuildPanel("Choice"); _prompt = CUIBuilder.Text(_panel,"Prompt",new Vector2(1100,180),new Vector2(0,160),"",36,_font);
        _buttons = new Button[3];
        for(int i=0;i<3;i++) { int index=i; _buttons[i]=CUIBuilder.Button(_panel,"Option"+i,new Vector2(1120,100),new Vector2(0,20-i*125),"",_font); _buttons[i].onClick.AddListener(()=>Select(index)); }
        ApplyCompactLayout();
    }
    /// <summary>顯示選項，選取後回傳從零開始的索引一次。</summary>
    public void Show(string prompt, IReadOnlyList<string> options, Action<int> onSelected)
    {
        if (options == null || options.Count < 2 || options.Count > 3) throw new ArgumentException("ChoiceUI 需要 2～3 個選項。");
        Open("Choice"); _onSelected=onSelected; _prompt.text=prompt??"";
        for(int i=0;i<3;i++) { _buttons[i].gameObject.SetActive(i<options.Count); if(i<options.Count) _buttons[i].GetComponentInChildren<TMP_Text>().text=options[i]; }
        ApplyCompactLayout();
    }
    /// <summary>依提示與選項數量縮小視窗，保留周圍遊戲畫面。</summary>
    public void ApplyCompactLayout()
    {
        if(!_prompt||_buttons==null)return;int count=0;foreach(var button in _buttons)if(button.gameObject.activeSelf)count++;
        _prompt.fontSize=30;_prompt.enableAutoSizing=false;float promptHeight=Mathf.Clamp(_prompt.GetPreferredValues(_prompt.text,1100,Mathf.Infinity).y+12,48,120);float height=promptHeight+count*92+72;_panel.sizeDelta=new Vector2(1220,height);
        var background=_panel.GetComponent<Image>();background.sprite=UArtTheme.Art("flat-panel");background.type=Image.Type.Sliced;background.color=new Color(1,1,1,.78f);
        _prompt.rectTransform.sizeDelta=new Vector2(1100,promptHeight);_prompt.rectTransform.anchoredPosition=new Vector2(0,height/2-28-promptHeight/2);
        for(int i=0;i<_buttons.Length;i++){var rect=_buttons[i].GetComponent<RectTransform>();rect.sizeDelta=new Vector2(1100,76);rect.anchoredPosition=new Vector2(0,height/2-40-promptHeight-38-i*92);var label=_buttons[i].GetComponentInChildren<TMP_Text>();label.fontSize=28;label.enableAutoSizing=true;label.fontSizeMax=30;label.fontSizeMin=24;}
    }
    /// <summary>供選項按鈕呼叫；同一畫面只接受一次選取。</summary>
    public void Select(int index)
    {
        if(!CanClick || index<0 || index>=_buttons.Length || !_buttons[index].gameObject.activeSelf)return;
        Action<int> cb=_onSelected; _onSelected=null; ClosePanel(); cb?.Invoke(index);
    }
    protected override void OnDisable() { _onSelected=null; base.OnDisable(); }
    private void OnDestroy() { if(Instance==this) Instance=null; }
}

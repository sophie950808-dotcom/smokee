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
    }
    /// <summary>顯示選項，選取後回傳從零開始的索引一次。</summary>
    public void Show(string prompt, IReadOnlyList<string> options, Action<int> onSelected)
    {
        if (options == null || options.Count < 2 || options.Count > 3) throw new ArgumentException("ChoiceUI 需要 2～3 個選項。");
        Open("Choice"); _onSelected=onSelected; _prompt.text=prompt??"";
        for(int i=0;i<3;i++) { _buttons[i].gameObject.SetActive(i<options.Count); if(i<options.Count) _buttons[i].GetComponentInChildren<TMP_Text>().text=options[i]; }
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

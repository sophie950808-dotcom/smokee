using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>對話視窗的共用中斷與清理；只放開自己申請的 key。</summary>
public abstract class CModalUI : MonoBehaviour
{
    [Header("可替換美術")]
    [Tooltip("沿用專案中文字型。")]
    [SerializeField] protected TMP_FontAsset _font;
    [Tooltip("可指定自訂子面板；留空建立獨立面板。")]
    [SerializeField] protected RectTransform _panel;
    protected CanvasGroup Group;
    private GameManager _manager;
    private PlayerController _player;
    private string _key;
    private bool _releasePending;
    protected int ShownFrame;
    /// <summary>目前是否開啟。</summary>
    public bool IsShowing { get; protected set; }
    protected void BuildPanel(string title, int order = 210)
    {
        if (!_panel)
        {
            RectTransform canvas = CUIBuilder.Canvas(transform, title + "Canvas", order);
            _panel = CUIBuilder.Image(canvas, title, new Vector2(1920,1080), Vector2.zero, new Color(.035f,.06f,.065f,.96f)).rectTransform;
        }
        if(title=="Choice")
        { _panel.sizeDelta=new Vector2(1320,720);var image=_panel.GetComponent<Image>();if(image){image.sprite=UArtTheme.Art("panel");image.type=Image.Type.Sliced;image.color=Color.white;} }
        Group = _panel.GetComponent<CanvasGroup>(); if (!Group) Group = _panel.gameObject.AddComponent<CanvasGroup>();
        _panel.gameObject.SetActive(false);
    }
    protected void Open(string key)
    {
        if (IsShowing) throw new InvalidOperationException("請先關閉目前的 " + key + " 視窗。");
        if (_releasePending) ReleaseLocks();
        _key = key; _manager = GameManager.Instance; _player = FindFirstObjectByType<PlayerController>();
        if (_manager) _manager.SetInterrupted(key, true);
        if (_player) _player.SetControlLock(key, true);
        ShownFrame = Time.frameCount; IsShowing = true; Group.alpha = 1;
        _panel.gameObject.SetActive(true);
    }
    protected bool CanClick => IsShowing && Time.frameCount > ShownFrame && Time.timeScale > 0
        && (!GameManager.Instance || GameManager.Instance.State != GameState.Paused);
    protected void ClosePanel()
    {
        IsShowing = false; if (_panel) _panel.gameObject.SetActive(false);
        _releasePending = true;
    }
    private void ReleaseLocks()
    {
        if (_player) _player.SetControlLock(_key, false);
        if (_manager) _manager.SetInterrupted(_key, false);
        _player = null; _manager = null; _key = null; _releasePending = false;
    }
    protected virtual void LateUpdate() { if (_releasePending && !IsShowing) ReleaseLocks(); }
    protected virtual void OnDisable() { ClosePanel(); ReleaseLocks(); }
}

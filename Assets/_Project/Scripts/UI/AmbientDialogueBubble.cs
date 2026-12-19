using System;
using TMPro;
using UnityEngine;

/// <summary>C27 環境對話氣泡；只負責顯示，由 B 的系統決定觸發及台詞。</summary>
[DisallowMultipleComponent]
public sealed class AmbientDialogueBubble : MonoBehaviour
{
    [Header("氣泡接線")]
    [Tooltip("世界空間畫布，不需 GraphicRaycaster。")]
    [SerializeField] private Canvas _canvas;
    [Tooltip("包含背景、尾端與文字的淡入淡出根物件。")]
    [SerializeField] private CanvasGroup _group;
    [Tooltip("背景矩形，底部保留尾端空間。")]
    [SerializeField] private RectTransform _panel;
    [Tooltip("沿用專案中文字型的文字元件。")]
    [SerializeField] private TMP_Text _text;

    [Header("顯示設定")]
    [Tooltip("預設淡入秒數；可在氣泡 Prefab 的 Inspector 調整。")]
    [Min(0f)] [SerializeField] private float _fadeInSeconds = .2f;
    [Tooltip("預設淡出秒數；可在氣泡 Prefab 的 Inspector 調整。")]
    [Min(0f)] [SerializeField] private float _fadeOutSeconds = .3f;
    [Tooltip("氣泡超過此攝影機距離就不渲染。B 仍負責玩家離開範圍時呼叫 Hide。")]
    [Min(.1f)] [SerializeField] private float _maxRenderDistance = 8f;

    private enum DisplayState { Hidden, FadingIn, Holding, FadingOut }
    private DisplayState _state;
    private float _elapsed;
    private float _displaySeconds;
    private float _fadeStartAlpha;
    private float _fadeStartScale;
    private Action _onHidden;
    private Camera _camera;
    private int _requestVersion;

    /// <summary>包含淡入、停留及淡出期間的顯示狀態。</summary>
    public bool IsShowing => _state != DisplayState.Hidden;

    // 【A 修改 C 的檔案，2026-12-20】記住場上所有氣泡，頭上的箭頭看到旁邊有氣泡就先藏起來，不會疊在一起
    private static readonly System.Collections.Generic.List<AmbientDialogueBubble> _all = new System.Collections.Generic.List<AmbientDialogueBubble>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _all.Clear();

    private void OnEnable() { if (!_all.Contains(this)) _all.Add(this); }

    /// <summary>（A 新增）這個位置附近有沒有正在顯示的氣泡（水平 radius 公尺、上下 1.5 公尺內）。</summary>
    public static bool IsAnyShowingNear(Vector3 position, float radius = .7f)
    {
        foreach (AmbientDialogueBubble bubble in _all)
        {
            if (!bubble || !bubble.IsShowing || !bubble._canvas || !bubble._canvas.enabled) continue;
            Vector3 offset = bubble._canvas.transform.position - position;
            if (Mathf.Abs(offset.y) > 1.5f) continue;
            offset.y = 0f;
            if (offset.sqrMagnitude <= radius * radius) return true;
        }
        return false;
    }

    private void Awake()
    {
        if (_group)
        {
            _group.interactable = false;
            _group.blocksRaycasts = false;
            _group.alpha = 0f;
            _group.gameObject.SetActive(false);
        }
        if (_canvas) _canvas.enabled = false;
    }

    /// <summary>顯示一句台詞；秒數不含淡入淡出，結束或取消後通知呼叫端一次。</summary>
    public void Show(string text, float displaySeconds, Action onHidden)
    {
        int request = ++_requestVersion;
        Complete();
        // 舊的完成通知可能停用本物件或發起另一句，避免蓋掉新的請求。
        if (request != _requestVersion) return;
        if (!isActiveAndEnabled || !_canvas || !_group || !_panel || !_text)
        {
            Debug.LogWarning("[C27] 氣泡未啟用或接線不完整，已取消顯示。", this);
            onHidden?.Invoke();
            return;
        }
        if (string.IsNullOrWhiteSpace(text))
        {
            onHidden?.Invoke();
            return;
        }

        _onHidden = onHidden;
        _displaySeconds = SafeSeconds(displaySeconds, 4f);
        _text.text = text;
        ApplyRoomyLayout(text);
        _group.gameObject.SetActive(true);
        _group.alpha = 0f;
        _group.transform.localScale = Vector3.one * .9f;
        _elapsed = 0f;
        _state = DisplayState.FadingIn;
    }

    /// <summary>依文字內容留下足夠內距，不用固定高度壓縮多行氣泡。</summary>
    public void ApplyRoomyLayout(string value=null)
    {
        if(!_text||!_panel)return;_text.fontSize=24;_text.enableAutoSizing=false;_text.lineSpacing=4;_text.margin=Vector4.zero;_text.alignment=TextAlignmentOptions.Center;
        string text=value??_text.text;float width=Mathf.Clamp(_text.GetPreferredValues(text,Mathf.Infinity,Mathf.Infinity).x+88,210,480);float height=_text.GetPreferredValues(text,width-88,Mathf.Infinity).y+56;
        _panel.sizeDelta=new Vector2(width,Mathf.Max(80,height));var rect=_text.rectTransform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(44,28);rect.offsetMax=new Vector2(-44,-28);
        Transform tail=_panel.Find("Tail");
        if(!tail&&_group)tail=_group.transform.Find("Tail");
        if(tail is RectTransform tailRect){tailRect.SetParent(_panel,false);tailRect.anchorMin=tailRect.anchorMax=new Vector2(.5f,0);tailRect.pivot=new Vector2(.5f,1);tailRect.anchoredPosition=new Vector2(0,2);tailRect.sizeDelta=new Vector2(20,12);var tailImage=tail.GetComponent<UnityEngine.UI.Image>();if(tailImage)tailImage.color=new Color(1,1,1,.58f);}
        var image=_panel.GetComponent<UnityEngine.UI.Image>();if(image){image.sprite=UArtTheme.Art("flat-panel");image.type=UnityEngine.UI.Image.Type.Sliced;image.color=new Color(1,1,1,.58f);}
    }

    /// <summary>提早淡出；重複呼叫不會重設淡出時間或重複通知。</summary>
    public void Hide()
    {
        if (!IsShowing || _state == DisplayState.FadingOut) return;
        _fadeStartAlpha = _group.alpha;
        _fadeStartScale = _group.transform.localScale.x;
        _elapsed = 0f;
        _state = DisplayState.FadingOut;
    }

    private void Update()
    {
        if (!IsShowing) return;
        _elapsed += Time.unscaledDeltaTime;
        switch (_state)
        {
            case DisplayState.FadingIn:
                float fadeIn = SafeSeconds(_fadeInSeconds, .2f);
                float enter = fadeIn > 0f ? Mathf.Clamp01(_elapsed / fadeIn) : 1f;
                _group.alpha = enter;
                _group.transform.localScale = Vector3.one * Mathf.Lerp(.9f, 1f, enter);
                if (enter >= 1f) { _state = DisplayState.Holding; _elapsed = 0f; }
                break;
            case DisplayState.Holding:
                if (_elapsed >= _displaySeconds) Hide();
                break;
            case DisplayState.FadingOut:
                float fadeOut = SafeSeconds(_fadeOutSeconds, .3f);
                float leave = fadeOut > 0f ? Mathf.Clamp01(_elapsed / fadeOut) : 1f;
                _group.alpha = Mathf.Lerp(_fadeStartAlpha, 0f, leave);
                _group.transform.localScale = Vector3.one * Mathf.Lerp(_fadeStartScale, .95f, leave);
                if (leave >= 1f) Complete();
                break;
        }
    }

    private void LateUpdate()
    {
        if (!_canvas) return;
        if (!_camera || !_camera.isActiveAndEnabled) _camera = Camera.main;
        if (!IsShowing || !_camera) { _canvas.enabled = false; return; }

        Transform canvasTransform = _canvas.transform;
        Vector3 offset = canvasTransform.position - _camera.transform.position;
        float depth = Vector3.Dot(offset, _camera.transform.forward);
        _canvas.enabled = depth > .01f && offset.sqrMagnitude <= _maxRenderDistance * _maxRenderDistance;
        if (!_canvas.enabled) return;

        _canvas.worldCamera = _camera;
        canvasTransform.rotation = _camera.transform.rotation;
        // 對應 1080 高參考解析度，維持文字可讀性；不把近距離氣泡放大成整片畫面。
        float viewHeight = _camera.orthographic ? 2f * _camera.orthographicSize
            : 2f * depth * Mathf.Tan(_camera.fieldOfView * .5f * Mathf.Deg2Rad);
        // 【A 修改 C 的檔案，2026-12-17】NPC 呼吸時會上下拉伸，三個方向分開抵消，氣泡才不會跟著變形
        Vector3 parentScale = canvasTransform.parent != null ? canvasTransform.parent.lossyScale : Vector3.one;
        float size = viewHeight / 1080f;
        canvasTransform.localScale = new Vector3(
            size / Mathf.Max(.0001f, Mathf.Abs(parentScale.x)),
            size / Mathf.Max(.0001f, Mathf.Abs(parentScale.y)),
            size / Mathf.Max(.0001f, Mathf.Abs(parentScale.z)));
    }

    private void OnDisable()
    {
        _all.Remove(this);
        ++_requestVersion;
        Complete();
    }

    private void Complete()
    {
        _state = DisplayState.Hidden;
        if (_canvas) _canvas.enabled = false;
        if (_group)
        {
            _group.alpha = 0f;
            _group.gameObject.SetActive(false);
        }
        Action callback = _onHidden;
        _onHidden = null;
        callback?.Invoke();
    }

    private static float SafeSeconds(float value, float fallback)
    {
        return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Max(0f, value);
    }
}

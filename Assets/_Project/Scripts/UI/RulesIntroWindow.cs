using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>第三階段規則視窗；只由流程要求顯示，開始按鈕回報核心。</summary>
public sealed class RulesIntroWindow : MonoBehaviour
{
    [Header("介面引用")]
    [Tooltip("顯示與隱藏的子面板，根物件保持啟用。")]
    [SerializeField] private GameObject _panel;
    [Tooltip("開始戰鬥按鈕。")]
    [SerializeField] private Button _startButton;
    private PhaseManager _phase;
    private GameManager _manager;
    private PlayerController _player;
    private bool _releasePending;
    private int _shownFrame;
    private const string LockKey = "RulesIntro";
    /// <summary>規則是否正在顯示。</summary>
    public bool IsShowing => _panel && _panel.activeSelf;
    private void Awake()
    {
        if (_panel) _panel.SetActive(false);
        if (_startButton) _startButton.onClick.AddListener(StartBattle);
    }
    private void OnEnable() => Bind();
    private void Update()
    {
        Bind();
        if (_startButton) _startButton.interactable = IsShowing && CanStart;
        if (IsShowing && _manager && _manager.State != GameState.Playing && _manager.State != GameState.Paused) Hide();
    }
    private void Bind()
    {
        if (_phase == PhaseManager.Instance) return;
        if (_phase) _phase.OnRulesIntroRequested -= Show;
        _phase = PhaseManager.Instance;
        if (_phase) _phase.OnRulesIntroRequested += Show;
    }
    private bool CanStart => Time.frameCount > _shownFrame && Time.timeScale > 0f
        && (!_manager || _manager.State == GameState.Playing);
    /// <summary>由 PhaseManager 在登場結束後開啟；不會自行啟動戰鬥。</summary>
    public void Show()
    {
        if (!_panel || !_startButton || _panel == gameObject)
        {
            Debug.LogError("[C12] RulesIntroWindow references are missing.", this); return;
        }
        _manager = GameManager.Instance;
        _player = FindFirstObjectByType<PlayerController>();
        if (_manager) _manager.SetTimerPaused(LockKey, true);
        if (_player) _player.SetControlLock(LockKey, true);
        _releasePending = false;
        _shownFrame = Time.frameCount;
        _startButton.interactable = false;
        _panel.SetActive(true);
    }
    /// <summary>按開始後關閉規則並通知核心一次。</summary>
    public void StartBattle()
    {
        if (!IsShowing || !CanStart || !_phase) return;
        _panel.SetActive(false);
        _startButton.interactable = false;
        _releasePending = true;
        _phase.NotifyRulesIntroClosed();
    }
    private void LateUpdate()
    {
        // 保留鎖到本幀結束，避免同一次點擊同時觸發近戰。
        if (_releasePending) Release();
    }
    private void Hide() { if (_panel) _panel.SetActive(false); Release(); }
    private void Release()
    {
        if (_player) _player.SetControlLock(LockKey, false);
        if (_manager) _manager.SetTimerPaused(LockKey, false);
        _player = null; _manager = null; _releasePending = false;
    }
    private void OnDisable()
    {
        if (_phase) _phase.OnRulesIntroRequested -= Show;
        _phase = null; Hide();
    }
    private void OnDestroy() { if (_startButton) _startButton.onClick.RemoveListener(StartBattle); }
}

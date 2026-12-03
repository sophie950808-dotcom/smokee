using TMPro;
using UnityEngine;

/// <summary>顯示玩家血量、第一階段起的用時與淨化進度。</summary>
public class HUD : MonoBehaviour
{
    [Header("場景資料")]
    [Tooltip("拖入場景中的玩家血量元件。")]
    [SerializeField] private PlayerHealth _playerHealth;
    [Tooltip("拖入玩家身上的互動元件。留空會自動在場景裡找。")]          // [I1 整合]
    [SerializeField] private PlayerInteractor _playerInteractor;

    [Header("介面文字")]
    [Tooltip("顯示目前血量與最大血量。")]
    [SerializeField] private TMP_Text _hpText;
    [Tooltip("以分、秒顯示第一階段開始後的核心用時；開場與教學顯示零。")]
    [SerializeField] private TMP_Text _timeText;
    [Tooltip("顯示目前淨化百分比與目標。")]
    [SerializeField] private TMP_Text _progressText;
    [Tooltip("顯示互動提示，例如「按 E 開啟寶箱」。沒有可互動物件時隱藏。")]  // [I1 整合]
    [SerializeField] private TMP_Text _interactPromptText;

    [Tooltip("顯示 TaskHint 提供的目前任務；空文字時隱藏。")]
    [SerializeField] private TMP_Text _taskText;
    [Tooltip("顯示短暫提示，包含 B12 拒絕警示；不覆蓋持續任務。")]
    [SerializeField] private TMP_Text _toastText;

    private float _toastRemaining;
    private GameManager _gameManager;
    private int _displayedSeconds = -1;

    private void OnEnable()
    {
        if (_playerHealth == null)                                   // [I1 整合] 欄位空著時自動找玩家
            _playerHealth = FindFirstObjectByType<PlayerHealth>();

        if (_playerHealth != null)
        {
            _playerHealth.OnHpChanged += ShowHealth;
            ShowHealth(_playerHealth.CurrentHp, _playerHealth.MaxHp);
        }

        BindGameManager(GameManager.Instance);
        TaskHint.OnTaskChanged += ShowTask;
        TaskHint.OnToast += ShowToast;
        ShowTask(TaskHint.CurrentTask);
        ClearToast();

        if (_playerInteractor == null)                               // [I1 整合] 互動提示
            _playerInteractor = FindFirstObjectByType<PlayerInteractor>();

        if (_playerInteractor != null)
        {
            _playerInteractor.OnFocusChanged += ShowInteractPrompt;
            ShowInteractPrompt(_playerInteractor.CurrentTarget);
        }
        else
            ShowInteractPrompt(null);
    }

    private void Start()
    {
        // 場景中所有物件完成 Awake 後，讀取初始血量。
        if (_playerHealth != null)
            ShowHealth(_playerHealth.CurrentHp, _playerHealth.MaxHp);

        if (_playerInteractor != null)                               // [I1 整合] 啟動時先讀一次目前的互動目標
            ShowInteractPrompt(_playerInteractor.CurrentTarget);

        ShowTask(TaskHint.CurrentTask);
    }

    private void Update()
    {
        GameManager manager = GameManager.Instance;
        if (manager != _gameManager)
            BindGameManager(manager);

        if (_toastRemaining > 0f)
        {
            _toastRemaining -= Time.unscaledDeltaTime;
            if (_toastRemaining <= 0f) ClearToast();
        }

        if (_timeText == null) return;

        PhaseManager phase = PhaseManager.Instance;
        bool beforePhase1 = phase == null || phase.CurrentPhase == GamePhase.Opening
            || phase.CurrentPhase == GamePhase.Tutorial;
        int seconds = manager == null || beforePhase1 ? 0 : Mathf.Max(0, Mathf.FloorToInt(manager.ElapsedTime));
        if (seconds == _displayedSeconds)
            return;

        _displayedSeconds = seconds;
        _timeText.text = $"{seconds / 60:00}:{seconds % 60:00}";
    }

    private void OnDisable()
    {
        if (_playerHealth != null)
            _playerHealth.OnHpChanged -= ShowHealth;

        if (_playerInteractor != null)                               // [I1 整合]
            _playerInteractor.OnFocusChanged -= ShowInteractPrompt;

        TaskHint.OnTaskChanged -= ShowTask;
        TaskHint.OnToast -= ShowToast;
        ClearToast();
        BindGameManager(null);
    }

    private void BindGameManager(GameManager manager)
    {
        if (_gameManager != null)
            _gameManager.OnProgressChanged -= ShowProgress;

        _gameManager = manager;
        _displayedSeconds = -1;

        if (manager != null)
        {
            manager.OnProgressChanged += ShowProgress;
            ShowProgress(manager.PurificationProgress);
        }
    }

    private void ShowTask(string text)
    {
        if (_taskText == null) return;
        _taskText.text = text ?? "";
        _taskText.enabled = !string.IsNullOrEmpty(text);
    }

    private void ShowToast(string text, float seconds)
    {
        if (_toastText == null || string.IsNullOrEmpty(text)) return;
        _toastText.text = text;
        _toastText.enabled = true;
        _toastRemaining = Mathf.Max(0.1f, seconds);
    }

    private void ClearToast()
    {
        _toastRemaining = 0f;
        if (_toastText == null) return;
        _toastText.text = "";
        _toastText.enabled = false;
    }

    private void ShowHealth(float current, float maximum)
    {
        if (_hpText != null)
            _hpText.text = $"{Mathf.RoundToInt(current)} / {Mathf.RoundToInt(maximum)}";
    }

    // [I1 整合] 有互動目標時顯示它的提示文字，沒有時隱藏
    private void ShowInteractPrompt(IInteractable target)
    {
        if (_interactPromptText == null)
            return;

        bool hasPrompt = target != null && !string.IsNullOrEmpty(target.InteractPrompt);
        _interactPromptText.enabled = hasPrompt;
        if (hasPrompt)
            _interactPromptText.text = target.InteractPrompt;
    }

    private void ShowProgress(float progress)
    {
        if (_progressText != null)
            _progressText.text = $"{Mathf.RoundToInt(progress)}% / 100%";
    }
}

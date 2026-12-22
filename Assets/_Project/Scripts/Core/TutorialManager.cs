using System;
using UnityEngine;

/// <summary>
/// 新手教學 4 步驟：① 按 V 切換視角 ② WASD 走到車庫外的發光位置，再按空白鍵跳一下（2026-12-22）③ 走到教學菸怪旁 ④ 左鍵擊敗它。
/// 每一步只能做目前教到的動作（滑鼠視角全程可用；第 2 步起移動、跳躍、奔跑可用；E、道具整個教學都鎖住）。
/// 教學期間 HP 歸零不進結算：HP 補滿、暴露值歸零，留在原地從當下那一步繼續。
/// 由 PhaseManager 呼叫 BeginTutorial()；完成後呼叫 PhaseManager.NotifyTutorialFinished() 進入第一階段。
/// 缺少場景物件時的替代方式：沒有發光位置 → 走幾公尺就算完成；沒有教學菸怪 → 跳過第 3、4 步。
/// 規格見 docs/INTERFACES.md 第 5 節。
/// </summary>
public class TutorialManager : MonoBehaviour
{
    /// <summary>場景中唯一的 TutorialManager。</summary>
    public static TutorialManager Instance { get; private set; }

    // 鎖操作、任務提示用的 key
    private const string LockKey = "Tutorial";

    // 教學開始時鎖住的操作（ViewToggle 第 1 步就可用；Look 全程可用）
    private static readonly PlayerAction[] LockedAtStart =
    {
        PlayerAction.Move, PlayerAction.Jump, PlayerAction.Run,
        PlayerAction.Attack, PlayerAction.Interact, PlayerAction.UseItem,
    };

    [Header("場景引用（B 在 GameScene 拖進來）")]
    [Tooltip("第 2 步：車庫外的發光位置（空物件，放在地面高度）。留空 = 走幾公尺就算完成")]
    [SerializeField] private Transform _moveTarget;

    [Tooltip("第 3、4 步：教學菸怪（場景裡的一隻 SmokeMonster_Small）。留空 = 跳過第 3、4 步")]
    [SerializeField] private SmokeMonster _tutorialMonster;

    [Tooltip("目標發光提示（TutorialMarker.prefab）。留空 = 不顯示發光")]
    [SerializeField] private GameObject _markerPrefab;

    [Header("判定範圍（公尺，水平距離）")]
    [Tooltip("第 2 步：走到發光位置多近算到達【暫定】")]
    [SerializeField] private float _moveTargetRadius = 1.5f;

    [Tooltip("第 3 步：走到教學菸怪多近算完成【暫定】")]
    [SerializeField] private float _approachRadius = 3f;

    [Tooltip("沒有設定發光位置時：第 2 步從起點走多遠算完成")]
    [SerializeField] private float _fallbackMoveDistance = 3f;

    [Header("任務提示文字")]
    [Tooltip("第 1 步的任務提示")]
    [SerializeField] private string _switchViewHint = "按 V 鍵切換視角";
    [Tooltip("第 2 步的任務提示")]
    [SerializeField] private string _moveHint = "試著按 WASD 走走看看吧！\n按 Shift 可以跑步喔！";
    [Tooltip("第 2 步走到發光位置後的任務提示：要跳一次才會進入第 3 步")]
    [SerializeField] private string _jumpHint = "按 空白鍵 跳跳看！";
    [Tooltip("第 3 步的任務提示")]
    [SerializeField] private string _approachHint = "試著走到小煙怪旁邊！";
    [Tooltip("第 4 步的任務提示")]
    [SerializeField] private string _attackHint = "按下左鍵消滅菸怪！";

    private TutorialStep _currentStep = TutorialStep.None;
    private PlayerController _playerController;
    private PlayerHealth _playerHealth;
    private ExposureSystem _exposureSystem;
    private PhaseManager _subscribedPhaseManager;
    private GameObject _marker;
    private bool _lastFirstPerson;
    private Vector3 _moveStartPosition;
    private bool _waitingForJump; // 第 2 步已經走到，正在等玩家跳一下

    /// <summary>目前的教學步驟。</summary>
    public TutorialStep CurrentStep => _currentStep;

    /// <summary>教學是否進行中。</summary>
    public bool IsActive => _currentStep != TutorialStep.None && _currentStep != TutorialStep.Done;

    /// <summary>第 2 步的目標位置（B 的發光效果可以讀）。</summary>
    public Transform MoveTarget => _moveTarget;

    /// <summary>目標發光提示的 Prefab（開場接受路線借用來指出車庫外的方向）。</summary>
    public GameObject MarkerPrefab => _markerPrefab;

    /// <summary>教學菸怪（B 的發光效果可以讀）。</summary>
    public SmokeMonster TutorialMonster => _tutorialMonster;

    /// <summary>教學步驟改變時觸發。參數：新步驟。B 依步驟切換發光提示。</summary>
    public event Action<TutorialStep> OnStepChanged;

    /// <summary>教學完成時觸發。</summary>
    public event Action OnTutorialFinished;

    /// <summary>教學期間 HP 歸零、補滿後從當下那一步繼續時觸發（B 可以重新播發光提示）。</summary>
    public event Action OnTutorialRestarted;

    /// <summary>
    /// 每次進入 Play 時先清掉 static 的 Instance。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[TutorialManager] 場景中有超過一個 TutorialManager，請只保留一個。", this);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>【只給 PhaseManager】開始新手教學（從第 1 步）。</summary>
    public void BeginTutorial()
    {
        if (IsActive)
        {
            return;
        }

        _playerController = FindFirstObjectByType<PlayerController>();
        if (_playerController == null)
        {
            Debug.LogWarning("[TutorialManager] 場景裡找不到 PlayerController，跳過新手教學。", this);
            _currentStep = TutorialStep.SwitchView;
            Finish();
            return;
        }
        _playerHealth = FindFirstObjectByType<PlayerHealth>();
        _exposureSystem = FindFirstObjectByType<ExposureSystem>();

        _lastFirstPerson = _playerController.IsFirstPerson;
        _playerController.OnViewModeChanged += HandleViewModeChanged;
        _playerController.OnJumped += HandleJumped;
        if (_playerHealth != null)
        {
            _playerHealth.OnDied += HandlePlayerDied;
        }
        _subscribedPhaseManager = PhaseManager.Instance;
        if (_subscribedPhaseManager != null)
        {
            _subscribedPhaseManager.OnPhaseChanged += HandlePhaseChanged;
        }

        foreach (PlayerAction action in LockedAtStart)
        {
            _playerController.SetActionLocked(action, LockKey, true);
        }

        EnterStep(TutorialStep.SwitchView);
    }

    /// <summary>
    /// 【只給 A 的 DevTools】直接完成教學（走正式的完成流程）。沒打掉的教學菸怪會收起來。
    /// 教學沒有在進行時回傳 false。
    /// </summary>
    public bool DevCompleteTutorial()
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || !gameManager.DevMode || !IsActive)
        {
            return false;
        }

        Debug.Log("[TutorialManager] 開發者直接完成新手教學。", this);
        if (_tutorialMonster != null && !_tutorialMonster.IsDefeated)
        {
            _tutorialMonster.gameObject.SetActive(false);
        }
        Finish();
        return true;
    }

    /// <summary>
    /// 【只給 PhaseManager（A19）】從第三階段起點開始（重新挑戰、開發者一開場就跳）時呼叫：
    /// 教學不會進行，把車庫裡沒打掉的教學菸怪收起來（不留煙霧、不出現在場上）。
    /// </summary>
    public void HideTutorialMonsterForPhase3Start()
    {
        if (_tutorialMonster != null && !_tutorialMonster.IsDefeated)
        {
            _tutorialMonster.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (!IsActive || _playerController == null)
        {
            return;
        }

        // 暫停選單、暫停計時（對話、過場）期間不判定
        GameManager gameManager = GameManager.Instance;
        if (gameManager != null && (gameManager.State != GameState.Playing || gameManager.IsTimerPaused))
        {
            return;
        }

        UpdateMarkerPosition();

        switch (_currentStep)
        {
            case TutorialStep.Move:
                if (_waitingForJump)
                {
                    break; // 等玩家按空白鍵（HandleJumped）
                }
                bool arrived = _moveTarget != null
                    ? HorizontalDistance(_moveTarget.position) <= _moveTargetRadius
                    : HorizontalDistance(_moveStartPosition) >= _fallbackMoveDistance;
                if (arrived)
                {
                    _waitingForJump = true;
                    TaskHint.SetTask(LockKey, _jumpHint);
                    Debug.Log("[TutorialManager] 已走到目標，等玩家跳一下（" + _jumpHint + "）", this);
                }
                break;

            case TutorialStep.ApproachMonster:
                if (IsMonsterGone())
                {
                    Finish();
                }
                else if (HorizontalDistance(_tutorialMonster.transform.position) <= _approachRadius)
                {
                    EnterStep(TutorialStep.Attack);
                }
                break;

            case TutorialStep.Attack:
                if (IsMonsterGone())
                {
                    Finish();
                }
                break;
        }
    }

    private void EnterStep(TutorialStep step)
    {
        // 沒有教學菸怪：第 3、4 步無法進行，直接完成
        if (step == TutorialStep.ApproachMonster && IsMonsterGone())
        {
            Debug.LogWarning("[TutorialManager] 沒有設定教學菸怪（或已經不在），跳過第 3、4 步。", this);
            Finish();
            return;
        }

        _currentStep = step;
        _waitingForJump = false;
        string hint = _switchViewHint;
        switch (step)
        {
            case TutorialStep.Move:
                hint = _moveHint;
                // 解鎖 WASD 時，空白（跳躍）、Shift（奔跑）一起解鎖
                _playerController.SetActionLocked(PlayerAction.Move, LockKey, false);
                _playerController.SetActionLocked(PlayerAction.Jump, LockKey, false);
                _playerController.SetActionLocked(PlayerAction.Run, LockKey, false);
                _moveStartPosition = _playerController.transform.position;
                if (_moveTarget == null)
                {
                    Debug.LogWarning("[TutorialManager] 沒有設定發光位置，第 2 步改成走 " + _fallbackMoveDistance + " 公尺就算完成。", this);
                }
                break;
            case TutorialStep.ApproachMonster:
                hint = _approachHint;
                break;
            case TutorialStep.Attack:
                hint = _attackHint;
                _playerController.SetActionLocked(PlayerAction.Attack, LockKey, false);
                break;
        }

        UpdateMarkerPosition();
        TaskHint.SetTask(LockKey, hint);
        Debug.Log("[TutorialManager] 教學步驟：" + step + "（" + hint + "）", this);
        OnStepChanged?.Invoke(step);
    }

    /// <summary>教學完成：解鎖全部操作、收掉提示與發光 → PhaseManager 進入第一階段。</summary>
    private void Finish()
    {
        if (!IsActive)
        {
            return;
        }

        _currentStep = TutorialStep.Done;
        Cleanup();
        Debug.Log("[TutorialManager] 新手教學完成。", this);
        OnStepChanged?.Invoke(TutorialStep.Done);
        OnTutorialFinished?.Invoke();

        if (PhaseManager.Instance != null)
        {
            PhaseManager.Instance.NotifyTutorialFinished();
        }
    }

    /// <summary>解鎖操作、清掉任務提示與發光、取消監聽。</summary>
    private void Cleanup()
    {
        if (_playerController != null)
        {
            foreach (PlayerAction action in LockedAtStart)
            {
                _playerController.SetActionLocked(action, LockKey, false);
            }
        }
        TaskHint.ClearTask(LockKey);
        if (_marker != null)
        {
            _marker.SetActive(false);
        }
        Unsubscribe();
    }

    private void Unsubscribe()
    {
        if (_playerController != null)
        {
            _playerController.OnViewModeChanged -= HandleViewModeChanged;
            _playerController.OnJumped -= HandleJumped;
        }
        if (_playerHealth != null)
        {
            _playerHealth.OnDied -= HandlePlayerDied;
        }
        if (_subscribedPhaseManager != null)
        {
            _subscribedPhaseManager.OnPhaseChanged -= HandlePhaseChanged;
            _subscribedPhaseManager = null;
        }
    }

    private void HandleViewModeChanged(bool firstPerson)
    {
        // 只有視角「真的改變」才算（PlayerController 啟動時也會發一次事件）
        bool changed = firstPerson != _lastFirstPerson;
        _lastFirstPerson = firstPerson;
        if (changed && _currentStep == TutorialStep.SwitchView)
        {
            EnterStep(TutorialStep.Move);
        }
    }

    /// <summary>第 2 步走到之後，玩家跳了一下 → 進入第 3 步。</summary>
    private void HandleJumped()
    {
        if (_waitingForJump && _currentStep == TutorialStep.Move)
        {
            EnterStep(TutorialStep.ApproachMonster);
        }
    }

    private void HandlePlayerDied()
    {
        if (!IsActive || _playerHealth == null)
        {
            return;
        }

        // 不進結算：補滿、留在原地，從當下那一步繼續
        _playerHealth.ResetHp(_playerHealth.MaxHp);
        if (_exposureSystem != null)
        {
            _exposureSystem.ResetExposure();
        }
        Debug.Log("[TutorialManager] 教學中 HP 歸零：補滿後從步驟 " + _currentStep + " 繼續。", this);
        OnTutorialRestarted?.Invoke();
    }

    /// <summary>教學還沒做完階段就被別的流程切走時，把鎖和提示收乾淨。</summary>
    private void HandlePhaseChanged(GamePhase phase)
    {
        if (phase == GamePhase.Tutorial || !IsActive)
        {
            return;
        }

        _currentStep = TutorialStep.Done;
        Cleanup();
    }

    /// <summary>教學菸怪沒有指定、已被擊敗或已消失。</summary>
    private bool IsMonsterGone()
    {
        return _tutorialMonster == null || _tutorialMonster.IsDefeated || !_tutorialMonster.gameObject.activeInHierarchy;
    }

    private float HorizontalDistance(Vector3 point)
    {
        Vector3 offset = point - _playerController.transform.position;
        offset.y = 0f;
        return offset.magnitude;
    }

    /// <summary>發光提示：第 2 步在發光位置，第 3、4 步跟著教學菸怪；其他步驟隱藏。</summary>
    private void UpdateMarkerPosition()
    {
        Transform target = null;
        if (_currentStep == TutorialStep.Move)
        {
            target = _moveTarget;
        }
        else if ((_currentStep == TutorialStep.ApproachMonster || _currentStep == TutorialStep.Attack) && !IsMonsterGone())
        {
            target = _tutorialMonster.transform;
        }

        if (target == null)
        {
            if (_marker != null)
            {
                _marker.SetActive(false);
            }
            return;
        }

        if (_marker == null)
        {
            if (_markerPrefab == null)
            {
                return;
            }
            _marker = Instantiate(_markerPrefab);
        }
        _marker.transform.position = target.position;
        _marker.SetActive(true);
    }

    private void OnValidate()
    {
        _moveTargetRadius = Mathf.Max(0.1f, _moveTargetRadius);
        _approachRadius = Mathf.Max(0.1f, _approachRadius);
        _fallbackMoveDistance = Mathf.Max(0.5f, _fallbackMoveDistance);
        if (string.IsNullOrEmpty(_switchViewHint) || string.IsNullOrEmpty(_moveHint) || string.IsNullOrEmpty(_jumpHint)
            || string.IsNullOrEmpty(_approachHint) || string.IsNullOrEmpty(_attackHint))
        {
            Debug.LogWarning("[TutorialManager] 有任務提示文字是空的。", this);
        }
    }
}

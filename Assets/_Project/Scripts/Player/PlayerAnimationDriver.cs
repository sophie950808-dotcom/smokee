using UnityEngine;

/// <summary>
/// （ANI01–ANI04）玩家動畫的「司機」：讀取各系統的狀態與事件，設定 Animator 的動畫參數。掛在 Player 根物件。
/// - 只讀取、不改任何遊戲數值與判定時間（攻擊、噴霧在按下那一幀就判定，動畫只是外觀）。
/// - 找不到 Animator（玩家還沒放正式模型）時什麼都不做、不會出錯；ART01 放入模型後自動生效。
/// - 暫停（timeScale = 0）時 Animator 自己停住；頓幀時跟著變慢；中斷狀態（對話等）速度為 0 自然回到待機、不咳嗽。
/// 動畫參數與 Controller 見 Assets/_Project/Models/Animations/Player/PlayerAnimator.controller（PlayerAnimationTools 建立）。
/// </summary>
public class PlayerAnimationDriver : MonoBehaviour
{
    private const string ParamMoveX = "MoveX";
    private const string ParamMoveZ = "MoveZ";
    private const string ParamGrounded = "Grounded";
    private const string ParamJump = "Jump";
    private const string ParamPunch = "Punch";
    private const string ParamCough = "Cough";
    private const string ParamSmoke = "Smoke";
    private const string ParamSpray = "Spray";
    private const string ParamSnuffing = "Snuffing";
    private const string ParamFaint = "Faint";
    private const string ParamHoldingItem = "HoldingItem";
    private const string UpperBodyLayer = "UpperBody";
    private const string LeftHandLayer = "LeftHandHold";

    [Header("動畫")]
    [Tooltip("玩家的 Animator Controller（PlayerAnimator.controller）。有指定時，啟動時自動套用到模型的 Animator")]
    [SerializeField] private RuntimeAnimatorController _animatorController;
    [Tooltip("玩家模型的 Animator。留空會自動找子物件（ART01 放入模型後）")]
    [SerializeField] private Animator _animator;

    [Header("移動")]
    [Tooltip("移動動畫參數變化的平滑時間（秒）")]
    [SerializeField] private float _moveDampTime = 0.1f;
    [Tooltip("離開地面超過幾秒才播「在空中」（避免走斜坡、樓梯時一直閃到空中動作）")]
    [SerializeField] private float _airborneDelay = 0.15f;

    [Header("咳嗽")]
    [Tooltip("暴露值停在 100 時，每幾秒咳一次（到 100 的瞬間先咳一次）")]
    [SerializeField] private float _coughInterval = 4f;

    [Header("捏熄")]
    [Tooltip("故事一捏熄演出時，捏熄動作播幾秒")]
    [SerializeField] private float _storySnuffSeconds = 1.1f;

    private PlayerController _playerController;
    private CharacterController _characterController;
    private PlayerAttack _playerAttack;
    private PlayerEffects _playerEffects;
    private ExposureSystem _exposure;
    private PlayerInteractor _interactor;
    private PlayerHandProps _handProps;
    private RouteManager _routeManager;

    private float _airborneTime;
    private float _coughTimer;
    private bool _wasCoughing;
    private bool _qteSnuffing;
    private float _storySnuffUntil;
    private bool _isFainted;

    /// <summary>有可用的 Animator 與 Controller（= 有正式模型）。false 時所有動畫功能都不做事。</summary>
    public bool IsReady => _animator != null && _animator.runtimeAnimatorController != null;

    /// <summary>
    /// 【給 B 的開場接受路線】讓 player 播暈倒動畫（香菸同時掉到地上）。
    /// 回傳 true = 已播動畫，呼叫的一方不要再旋轉玩家物件；false = 沒有模型或動畫，請照原本的方式演出。
    /// </summary>
    public static bool TryPlayFaint(Transform player)
    {
        if (player == null)
        {
            return false;
        }

        PlayerAnimationDriver driver = player.GetComponentInParent<PlayerAnimationDriver>();
        return driver != null && driver.PlayFaint();
    }

    /// <summary>播暈倒動畫（之後停在倒地，直到場景重新載入）。沒有模型時回傳 false。</summary>
    public bool PlayFaint()
    {
        if (!IsReady)
        {
            return false;
        }

        _isFainted = true;
        // 倒地時上半身、左手的動作都停掉（例如還在吸菸），只留全身的暈倒動作
        SetLayerWeight(UpperBodyLayer, 0f);
        SetLayerWeight(LeftHandLayer, 0f);
        _animator.SetTrigger(ParamFaint);
        if (_handProps != null) _handProps.DropCigarette();
        return true;
    }

    private void Awake()
    {
        _playerController = GetComponent<PlayerController>();
        _characterController = GetComponent<CharacterController>();
        _playerAttack = GetComponent<PlayerAttack>();
        _playerEffects = GetComponent<PlayerEffects>();
        _exposure = GetComponent<ExposureSystem>();
        _interactor = GetComponent<PlayerInteractor>();
        _handProps = GetComponent<PlayerHandProps>();

        if (_animator == null)
        {
            _animator = GetComponentInChildren<Animator>();
        }
        if (_animator != null)
        {
            if (_animatorController != null)
            {
                _animator.runtimeAnimatorController = _animatorController;
            }
            _animator.applyRootMotion = false; // 移動完全由 CharacterController 決定
        }
    }

    private void OnEnable()
    {
        if (_playerController != null) _playerController.OnJumped += HandleJumped;
        if (_playerAttack != null) _playerAttack.OnAttack += HandleAttack;
        if (_playerEffects != null) _playerEffects.OnSprayFired += HandleSprayFired;
        if (_interactor != null) _interactor.OnQteModeChanged += HandleQteModeChanged;
        StoryLocationController.OnPlayerSnuff += HandleStorySnuff;
    }

    private void OnDisable()
    {
        if (_playerController != null) _playerController.OnJumped -= HandleJumped;
        if (_playerAttack != null) _playerAttack.OnAttack -= HandleAttack;
        if (_playerEffects != null) _playerEffects.OnSprayFired -= HandleSprayFired;
        if (_interactor != null) _interactor.OnQteModeChanged -= HandleQteModeChanged;
        StoryLocationController.OnPlayerSnuff -= HandleStorySnuff;
        _qteSnuffing = false;
    }

    private void Start()
    {
        // RouteManager 在 Awake 建立 Instance，所以在 Start 才訂閱
        _routeManager = RouteManager.Instance;
        if (_routeManager != null) _routeManager.OnRouteChosen += HandleRouteChosen;
    }

    private void OnDestroy()
    {
        if (_routeManager != null) _routeManager.OnRouteChosen -= HandleRouteChosen;
    }

    private void Update()
    {
        if (!IsReady)
        {
            return;
        }

        UpdateMove();
        UpdateGrounded();
        UpdateCough();
        UpdateHeldItem();
        UpdateUpperBodyLayerWeight();
        _animator.SetBool(ParamSnuffing, _qteSnuffing || Time.time < _storySnuffUntil);
    }

    /// <summary>
    /// UpperBody 層在 Empty 待機狀態時把權重歸 0，避免 Override 層鎖死雙手，讓走路／跑步時雙手自然擺動（跟一般 NPC 一樣）。
    /// 出拳、噴霧、咳嗽、抽菸時會立刻拉回 1 播放上半身動作。
    /// </summary>
    private void UpdateUpperBodyLayerWeight()
    {
        int upperIdx = _animator.GetLayerIndex(UpperBodyLayer);
        if (upperIdx < 0) return;

        if (_isFainted)
        {
            _animator.SetLayerWeight(upperIdx, 0f);
            return;
        }

        AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(upperIdx);
        bool inTransition = _animator.IsInTransition(upperIdx);
        bool isPlayingAction = !state.IsName("Empty") || inTransition;
        float targetWeight = isPlayingAction ? 1f : 0f;
        float current = _animator.GetLayerWeight(upperIdx);
        _animator.SetLayerWeight(upperIdx, Mathf.MoveTowards(current, targetWeight, Time.deltaTime * 12f));
    }

    /// <summary>
    /// 走路 = 1、跑步 = 2（和 Blend Tree 的位置相同）。依「相對玩家面向」的方向播前進、後退、左右側走。
    /// 【A 修改，2026-12-22】恢復側走與後退：12/16 曾改成固定只播正面走路（MoveX 永遠是 0），所以側走動畫不見了。
    /// </summary>
    private void UpdateMove()
    {
        Vector3 local = Vector3.zero;
        if (_playerController != null && _playerController.MoveSpeed > 0f)
        {
            local = transform.InverseTransformDirection(_playerController.HorizontalVelocity) / _playerController.MoveSpeed;
            local.y = 0f;

            float magnitude = local.magnitude;
            float runMultiplier = _playerController.RunMultiplier;
            if (magnitude > 1f && runMultiplier > 1.01f)
            {
                // 走路速度（1）～跑步速度（runMultiplier）對應到 1～2
                float mapped = 1f + (magnitude - 1f) / (runMultiplier - 1f);
                local *= mapped / magnitude;
            }
        }

        _animator.SetFloat(ParamMoveX, local.x, _moveDampTime, Time.deltaTime);
        _animator.SetFloat(ParamMoveZ, local.z, _moveDampTime, Time.deltaTime);
    }

    private void UpdateGrounded()
    {
        // 角色控制器被其他系統關掉時（開場演出、傳送）當作在地面，不要播空中動作
        bool controllerOff = _characterController == null || !_characterController.enabled
                             || _playerController == null || !_playerController.enabled;
        bool grounded = controllerOff || _playerController.IsGrounded;

        _airborneTime = grounded ? 0f : _airborneTime + Time.deltaTime;
        _animator.SetBool(ParamGrounded, _airborneTime < _airborneDelay);
    }

    private void UpdateCough()
    {
        GameManager gameManager = GameManager.Instance;
        bool interrupted = gameManager != null && gameManager.IsInterrupted;
        bool coughing = _exposure != null && _exposure.IsMaxed && !interrupted && !_isFainted;

        if (!coughing)
        {
            _wasCoughing = false;
            return;
        }

        if (!_wasCoughing)
        {
            _wasCoughing = true;
            _coughTimer = 0f; // 到 100（或中斷結束）的瞬間先咳一次
        }

        _coughTimer -= Time.deltaTime;
        if (_coughTimer <= 0f)
        {
            SetLayerWeight(UpperBodyLayer, 1f);
            _animator.SetTrigger(ParamCough);
            _coughTimer = Mathf.Max(0.5f, _coughInterval);
        }
    }

    /// <summary>第三階段：道具顯示在手上，但走路時保持一般自然雙手擺動（不鎖死舉起左手）。</summary>
    private void UpdateHeldItem()
    {
        bool isPhase3 = PhaseManager.Instance != null && PhaseManager.Instance.CurrentPhase == GamePhase.Phase3;
        ItemType? held = isPhase3 && Inventory.Instance != null && !_isFainted ? Inventory.Instance.SelectedItem : null;

        if (_handProps != null)
        {
            _handProps.SetHeldItem(held);
            _handProps.SetHiddenByView(_playerController != null && _playerController.IsModelHidden);
        }
        // #4 玩家走路維持自然擺手，不啟用 LeftHandHold 舉手層
        SetLayerWeight(LeftHandLayer, 0f);
        _animator.SetBool(ParamHoldingItem, false);
    }

    private void HandleJumped()
    {
        if (IsReady) _animator.SetTrigger(ParamJump);
    }

    private void HandleAttack()
    {
        if (IsReady)
        {
            SetLayerWeight(UpperBodyLayer, 1f);
            _animator.SetTrigger(ParamPunch);
        }
    }

    private void HandleSprayFired(Vector3 start, Vector3 end, bool hitBoss)
    {
        if (IsReady)
        {
            SetLayerWeight(UpperBodyLayer, 1f);
            _animator.SetTrigger(ParamSpray);
        }
    }

    private void HandleQteModeChanged(bool active)
    {
        _qteSnuffing = active;
    }

    private void HandleStorySnuff(Transform smoker)
    {
        _storySnuffUntil = Time.time + Mathf.Max(0.1f, _storySnuffSeconds);
    }

    private void HandleRouteChosen(OpeningRoute route)
    {
        if (route != OpeningRoute.AcceptSmoke || !IsReady)
        {
            return;
        }

        // 接受香菸：香菸出現在手上，吸一口
        if (_handProps != null) _handProps.SetCigaretteVisible(true);
        SetLayerWeight(UpperBodyLayer, 1f);
        _animator.SetTrigger(ParamSmoke);
    }

    private void SetLayerWeight(string layerName, float weight)
    {
        int index = _animator.GetLayerIndex(layerName);
        if (index >= 0)
        {
            _animator.SetLayerWeight(index, weight);
        }
    }
}

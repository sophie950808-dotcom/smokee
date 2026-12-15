using System;
using UnityEngine;

/// <summary>
/// （ANI05）NPC 共用動畫：吸菸（拿著菸待機 ＋ 隨機吸一口）、遞菸、走路跑步，以及給 B 的 ANI06 用的通用動作欄位。
/// 掛在 NPC 的根物件；模型（含 Animator）放在底下任何一層。B 只要呼叫方法，不用直接操作 Animator。
/// - 找不到 Animator、Humanoid Avatar 或 Controller 時什麼都不做（NPC 還是膠囊時不會出錯）。
/// - 走、跑：自己量根物件的移動速度自動切換，移動仍由 B 或 A 的程式直接移動位置（Root Motion 關閉）。
/// - 香菸：找底下的 HeldCigarette（沒有就用 _cigarettePrefab 生一支），移到右手骨頭下的 PropSocket_R。
///   香菸掉到地上（HeldCigarette.Drop / DropAllUnder）之後自動停止吸菸動作。
/// 動畫與參數由選單 Tools/Smokee/A - ANI05 2. 建立 NPC Animator Controller 產生。
/// </summary>
public class NpcAnimationDriver : MonoBehaviour
{
    /// <summary>停止吸菸時，手上的香菸怎麼處理。</summary>
    public enum CigaretteEnd
    {
        /// <summary>掉到地上變菸蒂（HeldCigarette.Drop）。</summary>
        Drop,
        /// <summary>藏起來（之後可以再顯示）。</summary>
        Hide,
        /// <summary>繼續拿在手上（只停止吸菸動作）。</summary>
        Keep
    }

    // Animator 參數名稱（和 NpcAnimationTools 相同）
    private const string ParamSpeed = "Speed";
    private const string ParamSmoking = "Smoking";
    private const string ParamPuff = "Puff";
    private const string ParamOffering = "Offering";
    private const string ParamSmokeSpeed = "SmokeSpeed";
    private const string ParamActionOnce = "ActionOnce";
    private const string ParamActionLoop = "ActionLoop";
    private const string UpperLayerName = "UpperBody";
    private const string StateSmokeHold = "SmokeHold";
    private const string StateSmokePuff = "SmokePuff";
    private const string PlaceholderOnce = "NpcAction_Once";
    private const string PlaceholderLoop = "NpcAction_Loop";

    [Header("參照（留空 = 自動找）")]
    [Tooltip("模型的 Animator（留空 = 找子物件裡第一個）")]
    [SerializeField] private Animator _animator;

    [Tooltip("NPC 的 Animator Controller（NpcAnimator.controller）。留空 = 沿用模型上原本的 Controller（那樣吸菸、遞菸不會動）")]
    [SerializeField] private RuntimeAnimatorController _controller;

    [Tooltip("身上沒有 HeldCigarette 時要生成的香菸（Item_Cigarette）。留空 = 不生成")]
    [SerializeField] private GameObject _cigarettePrefab;

    [Header("開始時")]
    [Tooltip("一開始就吸菸（故事裡的吸菸者）。開場朋友請關掉，由 B 的程式呼叫 StartSmoking")]
    [SerializeField] private bool _smokeOnStart = true;

    [Tooltip("一開始就顯示手上的香菸")]
    [SerializeField] private bool _cigaretteVisibleOnStart = true;

    [Header("香菸在右手的位置（公尺、度；會抵銷手骨的縮放）")]
    [Tooltip("插座 PropSocket_R 相對右手骨頭的位置（和玩家 PlayerHandProps 預設相同）")]
    [SerializeField] private Vector3 _socketPosition = new Vector3(0f, 0.07f, 0.02f);
    [SerializeField] private Vector3 _socketEuler = Vector3.zero;
    [Tooltip("香菸相對插座的位置")]
    [SerializeField] private Vector3 _cigarettePosition = Vector3.zero;
    [SerializeField] private Vector3 _cigaretteEuler = Vector3.zero;
    [Tooltip("遞菸時香菸相對插座的角度（讓香菸朝向對方）")]
    [SerializeField] private Vector3 _offerCigaretteEuler = Vector3.zero;

    [Header("嘴巴位置（吐煙特效用，相對頭骨，公尺）")]
    [SerializeField] private Vector3 _mouthOffset = new Vector3(0f, 0.06f, 0.11f);

    [Header("吸菸的自然度")]
    [Tooltip("每隔幾秒吸一口（隨機，最小～最大）")]
    [SerializeField] private Vector2 _puffIntervalRange = new Vector2(4f, 8f);
    [Tooltip("吸菸動作的播放速度（每位 NPC 開始時隨機一次，最小～最大）")]
    [SerializeField] private Vector2 _smokeSpeedRange = new Vector2(0.9f, 1.1f);
    [Tooltip("吸一口播到多少（0～1）時算吐煙")]
    [Range(0.5f, 1f)]
    [SerializeField] private float _exhaleAtNormalizedTime = 0.95f;

    [Header("走路、跑步")]
    [Tooltip("速度參數的平滑時間（秒）")]
    [SerializeField] private float _speedDampTime = 0.15f;
    [Tooltip("一幀移動超過這個距離（公尺）視為瞬間移動，不算走路")]
    [SerializeField] private float _teleportDistance = 2f;

    [Header("遞菸")]
    [Tooltip("遞菸時轉向對象的秒數（0 = 不轉）")]
    [SerializeField] private float _offerTurnSeconds = 0.35f;

    /// <summary>吐煙的那一刻（吸一口播完）。參數：這位 NPC。給 B 的 V02 吐煙特效對時間。</summary>
    public event Action<NpcAnimationDriver> OnExhale;

    /// <summary>有 Animator、Humanoid Avatar 與 NPC Controller（= 有正式模型，動作會播）。</summary>
    public bool IsReady { get; private set; }

    /// <summary>正在吸菸。</summary>
    public bool IsSmoking { get; private set; }

    /// <summary>正在遞菸（手伸出去）。</summary>
    public bool IsOffering { get; private set; }

    /// <summary>手上還有香菸（還沒掉到地上）。</summary>
    public bool HasCigarette => _cigarette != null && _cigarette.transform.IsChildOf(transform);

    /// <summary>香菸前端（點燃端）的位置；沒有香菸時 null。</summary>
    public Transform CigaretteTip => HasCigarette ? (_cigaretteTip != null ? _cigaretteTip : _cigarette.transform) : null;

    /// <summary>嘴巴的位置（頭骨下的 MouthPoint）；沒有模型時 null。</summary>
    public Transform MouthPoint { get; private set; }

    private HeldCigarette _cigarette;
    private Transform _cigaretteTip;
    private Transform _rightHand;
    private Transform _socket;
    private AnimatorOverrideController _override;
    private int _upperLayer = -1;
    private int _smokeHoldHash;
    private int _smokePuffHash;
    private float _puffTimer;
    private float _smokeSpeed = 1f;
    private bool _exhaleSent;
    private bool _hadCigarette;
    private Vector3 _lastPosition;
    private bool _hasLastPosition;
    private Transform _offerTarget;
    private float _offerTurnTimer;
    private Action _actionFinished;
    private bool _actionOncePlaying;
    private bool _actionEntered;
    private float _actionTimeout;
    private SmokerNPC _smokerNpc;
    private bool _setupPending;
    private bool _animatorWasActive;

    private void Awake()
    {
        _smokeHoldHash = Animator.StringToHash(StateSmokeHold);
        _smokePuffHash = Animator.StringToHash(StateSmokePuff);
        _smokerNpc = GetComponentInParent<SmokerNPC>();

        if (_animator == null)
        {
            _animator = GetComponentInChildren<Animator>(true);
        }
        // 模型被藏起來（例如第三階段吸菸者在第一、二階段）時，等模型出現再設定（藏起來的 Animator 拿不到骨頭）
        if (_animator != null && !_animator.isActiveAndEnabled)
        {
            _setupPending = true;
            FindCigaretteOnly();
            return;
        }
        Setup();
    }

    private void Start()
    {
        // 第三階段吸菸者：由 SmokerNPC 決定什麼時候開始抽（BOSS 戰開始）
        if (_smokerNpc != null)
        {
            if (_smokerNpc.IsSmoking) StartSmoking();
            return;
        }
        if (_smokeOnStart && HasCigarette)
        {
            StartSmoking();
        }
    }

    private void OnEnable()
    {
        _hasLastPosition = false;
        if (_smokerNpc != null)
        {
            _smokerNpc.OnBeganSmoking += HandleSmokerBeganSmoking;
        }
        // 故事流程會把 NPC 關掉再打開：Animator 重新開始時參數會回到預設，這裡補回目前的狀態
        ReapplyAnimatorState();
    }

    private void OnDisable()
    {
        if (_smokerNpc != null)
        {
            _smokerNpc.OnBeganSmoking -= HandleSmokerBeganSmoking;
        }
    }

    private void HandleSmokerBeganSmoking(SmokerNPC smoker)
    {
        StartSmoking();
    }

    /// <summary>Animator 能不能用（有模型、而且模型沒被藏起來）。</summary>
    private bool AnimatorLive => IsReady && _animator != null && _animator.isActiveAndEnabled;

    /// <summary>把目前的狀態（吸菸、遞菸、速度）重新寫進 Animator。</summary>
    private void ReapplyAnimatorState()
    {
        if (!AnimatorLive)
        {
            return;
        }
        _animator.SetFloat(ParamSmokeSpeed, _smokeSpeed);
        _animator.SetBool(ParamSmoking, IsSmoking);
        _animator.SetBool(ParamOffering, IsOffering);
        if (IsSmoking && !IsOffering)
        {
            _animator.Play(_smokeHoldHash, _upperLayer, UnityEngine.Random.value);
        }
    }

    /// <summary>找 Animator、套 Controller、建立香菸插座與嘴巴位置。重複呼叫只會補還沒做的部分。</summary>
    private void Setup()
    {
        if (_animator == null)
        {
            _animator = GetComponentInChildren<Animator>(true);
        }

        IsReady = false;
        if (_animator == null || _animator.avatar == null || !_animator.avatar.isHuman)
        {
            FindCigaretteOnly();
            return;
        }

        _animator.applyRootMotion = false;
        if (_controller != null)
        {
            _override = new AnimatorOverrideController(_controller) { name = _controller.name + "（" + name + "）" };
            _animator.runtimeAnimatorController = _override;
        }
        if (_animator.runtimeAnimatorController == null || !HasParameter(ParamSmoking))
        {
            FindCigaretteOnly();
            return;
        }

        _upperLayer = _animator.GetLayerIndex(UpperLayerName);
        _rightHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
        Transform head = _animator.GetBoneTransform(HumanBodyBones.Head);
        if (_rightHand == null || _upperLayer < 0)
        {
            FindCigaretteOnly();
            return;
        }

        // 用自己的插座名稱：PropSocket_R 可能已經放著故事道具（D09–D12 的畫、手機、地圖），不能動它的位置
        _socket = CreateChild(_rightHand, "CigaretteSocket_R");
        ApplyScaledOffset(_socket, _rightHand, _socketPosition, _socketEuler);
        if (head != null)
        {
            MouthPoint = CreateChild(head, "MouthPoint");
            ApplyScaledOffset(MouthPoint, head, _mouthOffset, Vector3.zero);
        }

        // 每位 NPC 吸菸的速度稍微不同
        _smokeSpeed = UnityEngine.Random.Range(_smokeSpeedRange.x, _smokeSpeedRange.y);
        _animator.SetFloat(ParamSmokeSpeed, _smokeSpeed);

        FindCigaretteOnly();
        if (_cigarette != null)
        {
            _cigarette.transform.SetParent(_socket, false);
            ApplyCigarettePose(false);
        }
        IsReady = true;
    }

    /// <summary>找手上的香菸；沒有時依 _cigarettePrefab 生成。設定一開始的顯示狀態。</summary>
    private void FindCigaretteOnly()
    {
        if (_cigarette == null)
        {
            _cigarette = GetComponentInChildren<HeldCigarette>(true);
        }
        if (_cigarette == null && _cigarettePrefab != null)
        {
            GameObject spawned = Instantiate(_cigarettePrefab, transform, false);
            spawned.name = "HeldCigarette";
            _cigarette = spawned.GetComponent<HeldCigarette>();
            if (_cigarette == null)
            {
                Destroy(spawned);
            }
        }
        if (_cigarette != null)
        {
            foreach (Collider c in _cigarette.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
            }
            Transform tip = _cigarette.transform.Find("SmokePoint");
            _cigaretteTip = tip != null ? tip : _cigarette.transform;
            _cigarette.gameObject.SetActive(_cigaretteVisibleOnStart);
        }
        _hadCigarette = HasCigarette;
    }

    private void Update()
    {
        // 香菸被別人的程式丟到地上（故事結局、第三階段捏熄）→ 停止吸菸、遞菸動作
        bool has = HasCigarette;
        if (_hadCigarette && !has)
        {
            if (IsSmoking) StopSmoking(CigaretteEnd.Keep);
            if (IsOffering) EndOffer(false);
        }
        _hadCigarette = has;

        // 模型第一次出現 → 補做設定；之後每次從藏起來變成出現 → 補回狀態
        bool active = _animator != null && _animator.isActiveAndEnabled;
        if (active && _setupPending)
        {
            _setupPending = false;
            Setup();
            ReapplyAnimatorState();
        }
        else if (active && !_animatorWasActive)
        {
            ReapplyAnimatorState();
        }
        _animatorWasActive = active;

        if (!AnimatorLive)
        {
            return;
        }

        UpdatePuff();
        UpdateOfferTurn();
        UpdateActionOnce();
    }

    private void LateUpdate()
    {
        if (!AnimatorLive)
        {
            return;
        }

        // 量根物件的水平移動速度 → 待機／走／跑
        Vector3 position = transform.position;
        float speed = 0f;
        if (_hasLastPosition && Time.deltaTime > 0f)
        {
            Vector3 delta = position - _lastPosition;
            delta.y = 0f;
            if (delta.magnitude < _teleportDistance)
            {
                speed = delta.magnitude / Time.deltaTime;
            }
        }
        _lastPosition = position;
        _hasLastPosition = true;
        if (Time.deltaTime > 0f)
        {
            _animator.SetFloat(ParamSpeed, speed, _speedDampTime, Time.deltaTime);
        }
    }

    /// <summary>開始吸菸（循環）：顯示香菸，從隨機的位置開始播，之後每隔隨機秒數吸一口。沒有香菸時不做事。</summary>
    public void StartSmoking()
    {
        if (!HasCigarette)
        {
            return;
        }
        SetCigaretteVisible(true);
        if (IsSmoking)
        {
            return;
        }
        IsSmoking = true;
        _puffTimer = UnityEngine.Random.Range(_puffIntervalRange.x, _puffIntervalRange.y) * UnityEngine.Random.value;
        if (!AnimatorLive)
        {
            return;
        }
        _animator.SetBool(ParamSmoking, true);
        if (!IsOffering)
        {
            // 從循環的隨機位置開始，多位 NPC 才不會同步
            _animator.CrossFade(_smokeHoldHash, 0.1f, _upperLayer, UnityEngine.Random.value);
        }
    }

    /// <summary>停止吸菸，香菸依 end 處理（掉到地上、藏起來、繼續拿著）。</summary>
    public void StopSmoking(CigaretteEnd end)
    {
        IsSmoking = false;
        if (AnimatorLive)
        {
            _animator.SetBool(ParamSmoking, false);
            _animator.ResetTrigger(ParamPuff);
        }

        switch (end)
        {
            case CigaretteEnd.Drop:
                DropCigarette();
                break;
            case CigaretteEnd.Hide:
                SetCigaretteVisible(false);
                break;
        }
    }

    /// <summary>
    /// 遞菸：轉向 target（null = 不轉），伸手把香菸遞出去並停在伸出的姿勢，直到呼叫 EndOffer。
    /// 遞菸期間不會吸一口。沒有香菸時一樣會伸手（空手）。
    /// </summary>
    public void OfferCigarette(Transform target)
    {
        IsOffering = true;
        _offerTarget = target;
        _offerTurnTimer = target != null ? _offerTurnSeconds : 0f;
        if (HasCigarette)
        {
            SetCigaretteVisible(true);
        }
        if (!AnimatorLive)
        {
            return;
        }
        _animator.ResetTrigger(ParamPuff);
        _animator.SetBool(ParamOffering, true);
        ApplyCigarettePose(true);
    }

    /// <summary>收回遞菸的手。keepSmoking = true：之後接著吸菸；false：之後只拿著（或空手）待機。</summary>
    public void EndOffer(bool keepSmoking)
    {
        IsOffering = false;
        _offerTarget = null;
        if (AnimatorLive)
        {
            _animator.SetBool(ParamOffering, false);
            ApplyCigarettePose(false);
        }
        if (keepSmoking)
        {
            StartSmoking();
        }
    }

    /// <summary>顯示或藏起手上的香菸（掉到地上之後不會再出現）。</summary>
    public void SetCigaretteVisible(bool visible)
    {
        if (HasCigarette && _cigarette.gameObject.activeSelf != visible)
        {
            _cigarette.gameObject.SetActive(visible);
        }
    }

    /// <summary>手上的香菸掉到地上變菸蒂（用 HeldCigarette.Drop），並停止吸菸動作。</summary>
    public void DropCigarette()
    {
        if (!HasCigarette)
        {
            return;
        }
        if (!_cigarette.gameObject.activeSelf)
        {
            _cigarette.gameObject.SetActive(true);
        }
        _cigarette.Drop();
        IsSmoking = false;
        if (AnimatorLive)
        {
            _animator.SetBool(ParamSmoking, false);
        }
    }

    /// <summary>
    /// 【給 B 的 ANI06】播一個上半身動作（求救、說話、交付道具…）。loop = false：播一次後回到原本狀態並呼叫 onFinished；
    /// loop = true：一直播到 StopAction。動畫片段放在 B 自己的資料夾即可，不用改 A 的 Controller。沒有模型時直接呼叫 onFinished。
    /// </summary>
    public void PlayAction(AnimationClip clip, bool loop, Action onFinished = null)
    {
        if (!AnimatorLive || _override == null || clip == null)
        {
            onFinished?.Invoke();
            return;
        }

        if (loop)
        {
            _override[PlaceholderLoop] = clip;
            _animator.SetBool(ParamActionLoop, true);
            onFinished?.Invoke();
            return;
        }

        _override[PlaceholderOnce] = clip;
        _actionFinished = onFinished;
        _actionOncePlaying = true;
        _actionEntered = false;
        _actionTimeout = clip.length + 1.5f;
        _animator.SetTrigger(ParamActionOnce);
    }

    /// <summary>【給 B 的 ANI06】停止 PlayAction(…, loop: true) 播的循環動作。</summary>
    public void StopAction()
    {
        if (AnimatorLive)
        {
            _animator.SetBool(ParamActionLoop, false);
        }
    }

    /// <summary>【只給 A 的 DevTools 測試場景】香菸已經掉到地上時，再生成一支新的拿在手上。</summary>
    public void DevRespawnCigarette()
    {
        if (HasCigarette || _cigarettePrefab == null)
        {
            return;
        }
        _cigarette = null;
        bool visible = _cigaretteVisibleOnStart;
        _cigaretteVisibleOnStart = true;
        FindCigaretteOnly();
        _cigaretteVisibleOnStart = visible;
        if (_cigarette != null && _socket != null)
        {
            _cigarette.transform.SetParent(_socket, false);
            ApplyCigarettePose(IsOffering);
        }
    }

    private void UpdatePuff()
    {
        AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(_upperLayer);

        // 吸一口播到 _exhaleAtNormalizedTime → 吐煙
        if (state.shortNameHash == _smokePuffHash)
        {
            if (!_exhaleSent && state.normalizedTime >= _exhaleAtNormalizedTime)
            {
                _exhaleSent = true;
                OnExhale?.Invoke(this);
            }
            return;
        }
        _exhaleSent = false;

        if (!IsSmoking || IsOffering || state.shortNameHash != _smokeHoldHash || _animator.IsInTransition(_upperLayer))
        {
            return;
        }

        _puffTimer -= Time.deltaTime;
        if (_puffTimer <= 0f)
        {
            _puffTimer = UnityEngine.Random.Range(_puffIntervalRange.x, _puffIntervalRange.y);
            _animator.SetTrigger(ParamPuff);
        }
    }

    private void UpdateOfferTurn()
    {
        if (!IsOffering || _offerTarget == null || _offerTurnTimer <= 0f)
        {
            return;
        }
        Vector3 to = _offerTarget.position - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.01f)
        {
            _offerTurnTimer = 0f;
            return;
        }
        float t = Mathf.Clamp01(Time.deltaTime / Mathf.Max(0.01f, _offerTurnTimer));
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), t);
        _offerTurnTimer -= Time.deltaTime;
    }

    private void UpdateActionOnce()
    {
        if (!_actionOncePlaying)
        {
            return;
        }
        _actionTimeout -= Time.deltaTime;
        bool inAction = _animator.GetCurrentAnimatorStateInfo(_upperLayer).IsName("ActionOnce")
                        || (_animator.IsInTransition(_upperLayer) && _animator.GetNextAnimatorStateInfo(_upperLayer).IsName("ActionOnce"));
        if (inAction)
        {
            _actionEntered = true;
            return;
        }
        // 進去過、又離開了 → 播完；或等太久（例如被別的動作蓋掉）也算結束
        if (_actionEntered || _actionTimeout <= 0f)
        {
            _actionOncePlaying = false;
            _animator.ResetTrigger(ParamActionOnce);
            Action done = _actionFinished;
            _actionFinished = null;
            done?.Invoke();
        }
    }

    private void ApplyCigarettePose(bool offering)
    {
        if (!HasCigarette || _socket == null || _cigarette.transform.parent != _socket)
        {
            return;
        }
        _cigarette.transform.localPosition = _cigarettePosition;
        _cigarette.transform.localRotation = Quaternion.Euler(offering ? _offerCigaretteEuler : _cigaretteEuler);
        _cigarette.transform.localScale = Vector3.one;
    }

    private bool HasParameter(string parameterName)
    {
        foreach (AnimatorControllerParameter parameter in _animator.parameters)
        {
            if (parameter.name == parameterName)
            {
                return true;
            }
        }
        return false;
    }

    private static Transform CreateChild(Transform parent, string childName)
    {
        Transform existing = parent.Find(childName);
        if (existing != null)
        {
            return existing;
        }
        GameObject go = new GameObject(childName);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    /// <summary>骨頭可能帶有縮放，插座反向抵銷：位置一律是公尺、子物件維持原本大小。</summary>
    private static void ApplyScaledOffset(Transform child, Transform bone, Vector3 positionMeters, Vector3 euler)
    {
        float scale = Mathf.Max(0.0001f, bone.lossyScale.x);
        child.localPosition = positionMeters / scale;
        child.localRotation = Quaternion.Euler(euler);
        child.localScale = Vector3.one / scale;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // 執行中改 Inspector 的位置數值時即時套用（方便邊看邊調）
        if (Application.isPlaying && IsReady)
        {
            ApplyScaledOffset(_socket, _rightHand, _socketPosition, _socketEuler);
            if (MouthPoint != null)
            {
                ApplyScaledOffset(MouthPoint, MouthPoint.parent, _mouthOffset, Vector3.zero);
            }
            ApplyCigarettePose(IsOffering);
        }
    }
#endif
}

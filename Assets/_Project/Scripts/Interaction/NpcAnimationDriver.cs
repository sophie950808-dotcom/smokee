using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>（ANI07–09）開場路人動手的方式。</summary>
public enum NpcAttackKind
{
    /// <summary>沒有（不會動手）。</summary>
    None = 0,
    /// <summary>老奶奶揮拐杖（ANI07）。</summary>
    Cane = 1,
    /// <summary>小朋友丟棒棒糖（ANI08）。</summary>
    Lollipop = 2,
    /// <summary>媽媽揮衣架（ANI09）。</summary>
    Hanger = 3
}

/// <summary>（ANI07–09）動手動作的關鍵時間點，給音效、鏡頭震動、玩家倒地對時間。</summary>
public enum NpcAttackMoment
{
    /// <summary>拐杖、衣架揮到命中的那一刻。</summary>
    Impact,
    /// <summary>棒棒糖離開手的那一刻。</summary>
    Release,
    /// <summary>棒棒糖飛到對象身上的那一刻。</summary>
    ProjectileHit,
    /// <summary>動作播完（回到待機）。</summary>
    Finished
}

/// <summary>
/// （ANI05）NPC 共用動畫：吸菸（拿著菸待機 ＋ 隨機吸一口）、遞菸、走路跑步，以及給 B 的 ANI06 用的通用動作欄位。
/// （ANI07–09）開場路人動手：SwingCane 揮拐杖、ThrowLollipop 丟棒棒糖、SwingHanger 揮衣架（道具綁在右手 AttackSocket_R）。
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
    private const string ParamAttack = "Attack";
    private const string ParamAttackType = "AttackType";
    private const string ParamAttackSpeed = "AttackSpeed";
    private const string StateSwingCane = "SwingCane";
    private const string StateThrowLollipop = "ThrowLollipop";
    private const string StateSwingHanger = "SwingHanger";
    private const string AttackPropPrefix = "AttackProp_";

    /// <summary>（ANI07–09）每一種動手方式的設定。</summary>
    [Serializable]
    public class AttackSettings
    {
        [Tooltip("動作播放速度（1 = 原速；老奶奶慢一點、小朋友快一點）")]
        public float Speed = 1f;
        [Tooltip("關鍵時間點（0～1，動作播到這裡）：拐杖、衣架 = 命中；棒棒糖 = 放手")]
        [Range(0.05f, 0.95f)] public float KeyTime = 0.43f;
        [Tooltip("建議和對象保持的距離（公尺）。B 的開場程式跑到這個距離才動手")]
        public float AttackDistance = 1.1f;
        [Tooltip("道具相對握把插座的位置（公尺）")]
        public Vector3 PropPosition = Vector3.zero;
        [Tooltip("道具相對握把插座的角度（度）")]
        public Vector3 PropEuler = Vector3.zero;

        /// <summary>建立一份預設設定（Unity 序列化用）。</summary>
        public AttackSettings()
        {
        }

        /// <summary>建立一份設定。</summary>
        public AttackSettings(float speed, float keyTime, float attackDistance, Vector3 propEuler)
        {
            Speed = speed;
            KeyTime = keyTime;
            AttackDistance = attackDistance;
            PropEuler = propEuler;
        }
    }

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
    [Tooltip("（12/16）吸菸中走路時，暫時收起上半身的拿菸姿勢，讓手臂跟著走路擺動（香菸還在右手）；停下來再回到拿菸、吸一口")]
    [SerializeField] private bool _relaxArmsWhileWalking = true;
    [Tooltip("速度超過這個值（公尺／秒）開始算走路、收起拿菸姿勢")]
    [SerializeField] private float _relaxArmsStartSpeed = 0.5f;
    [Tooltip("速度低於這個值（公尺／秒）算停下、回到拿菸姿勢（比上面小，避免來回切換）")]
    [SerializeField] private float _relaxArmsStopSpeed = 0.25f;
    [Tooltip("（12/16）上半身沒有動作時，上半身層權重降到 0（手臂交給待機／走路動畫）；有動作時升回 1。這是淡入淡出的秒數")]
    [SerializeField] private float _upperWeightFadeSeconds = 0.2f;

    [Header("講話（2026-12-17）")]
    [Tooltip("這位 NPC 在對話裡的說話者名稱（例：女孩、朋友 A、老奶奶）。對話框目前的說話者是他時播講話動畫。留空 = 不播。空白不影響比對；多個名稱用、分隔")]
    [SerializeField] private string _speakerName = "";
    [Tooltip("講話動畫（隨機選一個循環播放）。由選單「A - 12/17 一鍵設定」填入 Talking1、Talking2")]
    [SerializeField] private AnimationClip[] _talkClips = new AnimationClip[0];

    [Header("走路動畫替換（2026-12-17）")]
    [Tooltip("用這個動畫取代走路與跑步（例：老奶奶用 OldManWalk）。留空 = 用一般的走路、跑步")]
    [SerializeField] private AnimationClip _walkClipOverride;

    [Header("跟隨玩家的速度（2026-12-17，給故事 NPC 跟隨用）")]
    [Tooltip("離玩家近時的走路速度（公尺／秒）。0 = 不使用，照故事程式原本的速度（例：老奶奶 1.2）")]
    [SerializeField] private float _nearFollowSpeed = 0f;
    [Tooltip("離玩家多遠（公尺）以內開始變慢；再遠 3 公尺以上就用原本的快速度")]
    [SerializeField] private float _nearFollowDistance = 6f;

    /// <summary>（2026-12-17）有設定「靠近玩家時走慢」。</summary>
    public bool UsesNearFollowSpeed => _nearFollowSpeed > 0f;

    /// <summary>（2026-12-17）走慢時大約要多花的秒數（故事程式加長等待時間用）。</summary>
    public float NearFollowExtraSeconds => _nearFollowSpeed > 0f ? (_nearFollowDistance + 3f) / _nearFollowSpeed : 0f;

    /// <summary>（2026-12-17）依離玩家的距離調整跟隨速度：遠的時候用 normalSpeed，靠近時慢慢降到 _nearFollowSpeed。</summary>
    public float AdjustFollowSpeed(float distanceToPlayer, float normalSpeed)
    {
        if (_nearFollowSpeed <= 0f)
        {
            return normalSpeed;
        }
        float t = Mathf.InverseLerp(_nearFollowDistance, _nearFollowDistance + 3f, distanceToPlayer);
        return Mathf.Lerp(Mathf.Min(_nearFollowSpeed, normalSpeed), normalSpeed, t);
    }

    /// <summary>（2026-12-17）npc 身上有 NpcAnimationDriver 時依距離調整速度，沒有時回傳 normalSpeed。</summary>
    public static float AdjustFollowSpeed(Transform npc, float distanceToPlayer, float normalSpeed)
    {
        NpcAnimationDriver driver = npc != null ? npc.GetComponent<NpcAnimationDriver>() : null;
        return driver != null ? driver.AdjustFollowSpeed(distanceToPlayer, normalSpeed) : normalSpeed;
    }

    [Header("遞菸")]
    [Tooltip("遞菸時轉向對象的秒數（0 = 不轉）")]
    [SerializeField] private float _offerTurnSeconds = 0.35f;

    [Header("動手（ANI07–09：拐杖、棒棒糖、衣架）")]
    [Tooltip("手上的道具。留空 = 自動找底下名稱以 AttackProp_ 開頭的物件。會移到右手骨頭下的 AttackSocket_R")]
    [SerializeField] private Transform _attackProp;
    [Tooltip("動手方式。None = 依道具名稱自動判斷（名稱含 Cane／Lollipop／Hanger）")]
    [SerializeField] private NpcAttackKind _attackKind = NpcAttackKind.None;
    [Tooltip("一開始就把道具拿在手上（顯示）")]
    [SerializeField] private bool _attackPropVisibleOnStart = true;
    [Tooltip("（2026-12-17）道具拿在左手（例：老奶奶右手拿藏寶圖、左手拿拐杖）。不勾 = 右手")]
    [SerializeField] private bool _attackPropLeftHand = false;
    [Tooltip("動手前轉向對象的秒數（0 = 不轉）")]
    [SerializeField] private float _attackTurnSeconds = 0.25f;
    [SerializeField] private AttackSettings _cane = new AttackSettings(0.8f, 0.43f, 1.1f, new Vector3(0f, 0f, 180f));
    [SerializeField] private AttackSettings _lollipop = new AttackSettings(1.1f, 0.40f, 3f, Vector3.zero);
    [SerializeField] private AttackSettings _hanger = new AttackSettings(1f, 0.43f, 1f, Vector3.zero);

    [Header("命中時的鏡頭震動（A28 CameraShake；0 = 不震）")]
    [SerializeField] private float _impactShakeSeconds = 0.15f;
    [SerializeField] private float _impactShakeAmplitude = 0.05f;

    [Header("丟棒棒糖的飛行")]
    [Tooltip("飛行速度（公尺／秒）")]
    [SerializeField] private float _throwSpeed = 6f;
    [Tooltip("拋物線最高點比直線高多少（公尺）")]
    [SerializeField] private float _throwArcHeight = 0.6f;
    [Tooltip("瞄準對象腳底往上多高（公尺，大約胸口）")]
    [SerializeField] private float _throwAimHeight = 1.1f;
    [Tooltip("飛行時每秒旋轉幾度")]
    [SerializeField] private float _throwSpinDegrees = 720f;
    [Tooltip("打到後往回彈的水平速度（公尺／秒）")]
    [SerializeField] private float _bounceBackSpeed = 1.2f;
    [Tooltip("打到後往上彈的速度（公尺／秒）")]
    [SerializeField] private float _bounceUpSpeed = 1.5f;
    [Tooltip("掉到地上後停留幾秒再消失")]
    [SerializeField] private float _groundLingerSeconds = 5f;

    /// <summary>吐煙的那一刻（吸一口播完）。參數：這位 NPC。給 B 的 V02 吐煙特效對時間。</summary>
    public event Action<NpcAnimationDriver> OnExhale;

    /// <summary>（ANI07–09）動手動作的關鍵時間點（命中、放手、棒棒糖打到、播完）。參數：這位 NPC、哪一個時間點。</summary>
    public event Action<NpcAnimationDriver, NpcAttackMoment> OnAttackMoment;

    /// <summary>（ANI07–09）這位 NPC 的動手方式（依設定或道具名稱判斷）。</summary>
    public NpcAttackKind AttackKind { get; private set; }

    /// <summary>（ANI07–09）正在播動手動作。</summary>
    public bool IsAttacking { get; private set; }

    /// <summary>（ANI07–09）有模型、Controller 有動手的狀態、知道動手方式 → 呼叫 PlayAttack 會播動畫。</summary>
    public bool CanAttack => AnimatorLive && _hasAttackStates && AttackKind != NpcAttackKind.None;

    /// <summary>（ANI07–09）建議和對象保持的距離（公尺）；不會動手時是 0。</summary>
    public float AttackDistance => AttackKind == NpcAttackKind.None ? 0f : SettingsFor(AttackKind).AttackDistance;

    /// <summary>（ANI07–09）手上的道具（沒有時 null）。</summary>
    public Transform AttackProp => _attackProp;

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
    private int _emptyHash; // 上半身層的空狀態（沒有動作）
    private int _smokeHoldHash;
    private int _smokePuffHash;
    private float _puffTimer;
    private float _smokeSpeed = 1f;
    private bool _exhaleSent;
    private bool _hadCigarette;
    private Vector3 _lastPosition;
    private bool _hasLastPosition;
    private bool _armsRelaxed; // 吸菸中正在走路：上半身暫時不播拿菸姿勢
    private Transform _offerTarget;
    private float _offerTurnTimer;
    private Action _actionFinished;
    private bool _actionOncePlaying;
    private bool _actionEntered;
    private float _actionTimeout;
    private SmokerNPC _smokerNpc;
    private bool _talking;
    private bool _setupPending;
    private bool _animatorWasActive;

    // ANI07–09 動手
    private bool _hasAttackStates;
    private Transform _attackSocket;
    private Transform _attackTarget;
    private float _attackTurnTimer;
    private NpcAttackKind _currentAttack;
    private int _currentAttackHash;
    private float _currentKeyTime;
    private bool _attackEntered;
    private bool _attackKeySent;
    private float _attackTimeout;
    private Action _attackOnHit;
    private Action _attackOnFinished;
    private readonly List<ThrownProp> _thrownProps = new List<ThrownProp>();

    private void Awake()
    {
        _smokeHoldHash = Animator.StringToHash(StateSmokeHold);
        _emptyHash = Animator.StringToHash("Empty");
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
        _animator.SetBool(ParamSmoking, IsSmoking && !_armsRelaxed);
        _animator.SetBool(ParamOffering, IsOffering);
        if (IsSmoking && !IsOffering && !_armsRelaxed)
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
            ApplyWalkClipOverride();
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

        // ANI07–09：動手的道具綁到右手握把位置
        _hasAttackStates = HasParameter(ParamAttack);
        FindAttackPropOnly();
        if (_attackProp != null)
        {
            _attackSocket = CreateChild(AttackHand, AttackSocketName);
            ApplyGripSocket();
            BindAttackProp();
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
            // 動手到一半模型被藏起來 → 直接當作播完，等待的程式才不會卡住
            if (IsAttacking)
            {
                SendAttackKeyMoment();
                FinishAttack();
            }
            return;
        }

        UpdatePuff();
        UpdateOfferTurn();
        UpdateActionOnce();
        UpdateAttack();
        UpdateTalking();
        UpdateUpperLayerWeight();
    }

    /// <summary>
    /// （2026-12-17）在 target 上加一個 NpcAnimationDriver，Controller 沿用 source（可為 null = 沿用模型原本的 Controller）。
    /// 給 B 的 SmokingRoomOccupants 複製出來的「走去吸菸室替身」用，讓替身走路有動畫。target 底下要已經放好角色模型。
    /// </summary>
    public static NpcAnimationDriver AddCopyOf(NpcAnimationDriver source, GameObject target, bool smokeOnStart)
    {
        if (target == null)
        {
            return null;
        }
        bool wasActive = target.activeSelf;
        target.SetActive(false); // 先關掉，設定完欄位再打開，Awake 才會用到正確的 Controller
        NpcAnimationDriver driver = target.AddComponent<NpcAnimationDriver>();
        driver._controller = source != null ? source._controller : null;
        driver._smokeOnStart = smokeOnStart;
        driver._cigaretteVisibleOnStart = true;
        target.SetActive(wasActive);
        return driver;
    }

    /// <summary>（2026-12-17）是不是正在講話（對話框目前的說話者是這位 NPC）。</summary>
    public bool IsTalking => _talking;

    /// <summary>（2026-12-17）對話框目前的說話者是這位 NPC → 循環播講話動畫（上半身）；不是 → 回到原本的待機或拿菸姿勢。</summary>
    private void UpdateTalking()
    {
        bool want = !IsOffering && !IsAttacking && !_actionOncePlaying && IsCurrentSpeaker();
        if (want == _talking)
        {
            return;
        }
        _talking = want;
        if (want)
        {
            AnimationClip clip = PickTalkClip();
            if (clip == null)
            {
                _talking = false;
                return;
            }
            _animator.ResetTrigger(ParamPuff);
            PlayAction(clip, true);
        }
        else
        {
            StopAction();
        }
    }

    private bool IsCurrentSpeaker()
    {
        if (string.IsNullOrWhiteSpace(_speakerName) || _talkClips == null || _talkClips.Length == 0)
        {
            return false;
        }
        DialogueUI ui = DialogueUI.Instance;
        if (ui == null || !ui.IsShowing)
        {
            return false;
        }
        string speaker = NormalizeName(ui.CurrentSpeaker);
        if (speaker.Length == 0)
        {
            return false;
        }
        foreach (string candidate in _speakerName.Split('、', ',', '，'))
        {
            string name = NormalizeName(candidate);
            if (name == speaker || (SpeakerAliases.TryGetValue(name, out string alias) && alias == speaker))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>（2026-12-17）C 把故事角色改了名字（對話裡的說話者），舊的說話者名稱也要認得。</summary>
    private static readonly System.Collections.Generic.Dictionary<string, string> SpeakerAliases =
        new System.Collections.Generic.Dictionary<string, string>
        {
            { "小男孩", "小明" },
            { "女孩", "小梅" },
            { "老奶奶", "胡奶奶" },
            { "阿公", "堂爺爺" },
        };

    private static string NormalizeName(string value)
    {
        return string.IsNullOrEmpty(value) ? string.Empty : value.Replace(" ", "").Replace("　", "").Trim();
    }

    private AnimationClip PickTalkClip()
    {
        int count = 0;
        foreach (AnimationClip c in _talkClips)
        {
            if (c != null) count++;
        }
        if (count == 0)
        {
            return null;
        }
        int pick = UnityEngine.Random.Range(0, count);
        foreach (AnimationClip c in _talkClips)
        {
            if (c == null) continue;
            if (pick-- == 0) return c;
        }
        return null;
    }

    /// <summary>（2026-12-17）_walkClipOverride 有設定時，把 Controller 裡的走路、跑步動畫換成它（例：老奶奶 OldManWalk）。</summary>
    private void ApplyWalkClipOverride()
    {
        if (_override == null || _walkClipOverride == null)
        {
            return;
        }
        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(_override.overridesCount);
        _override.GetOverrides(overrides);
        for (int i = 0; i < overrides.Count; i++)
        {
            AnimationClip original = overrides[i].Key;
            if (original != null && (original.name == "Walking" || original.name == "Running"))
            {
                overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(original, _walkClipOverride);
            }
        }
        _override.ApplyOverrides(overrides);
    }

    /// <summary>
    /// （12/16）上半身層停在空狀態（Empty，或正要切到 Empty）時權重慢慢降到 0，手臂交給全身層的待機／走路動畫；
    /// 有上半身動作（吸菸、遞菸、ANI06、動手）時升回 1。
    /// 原因：上半身層權重一直是 1，空狀態又沒有動畫且不寫回預設值，人形骨架的手臂會停在彎曲的固定姿勢，走路時不擺。
    /// </summary>
    private void UpdateUpperLayerWeight()
    {
        if (_upperLayer < 0)
        {
            return;
        }
        bool toEmpty = _animator.IsInTransition(_upperLayer)
            ? _animator.GetNextAnimatorStateInfo(_upperLayer).shortNameHash == _emptyHash
            : _animator.GetCurrentAnimatorStateInfo(_upperLayer).shortNameHash == _emptyHash;
        float target = toEmpty ? 0f : 1f;
        float step = _upperWeightFadeSeconds > 0f ? Time.deltaTime / _upperWeightFadeSeconds : 1f;
        float weight = _animator.GetLayerWeight(_upperLayer);
        if (!Mathf.Approximately(weight, target))
        {
            _animator.SetLayerWeight(_upperLayer, Mathf.MoveTowards(weight, target, step));
        }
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
        UpdateWalkingArms();
        UpdateWalkingCanePose();
    }

    /// <summary>
    /// 故事三老奶奶左手拿拐杖待機／走路時，把拐杖穩定垂直朝下（微微前傾 8° 拄地），
    /// 避免跟著走路擺手翻轉亂翹或穿進身體；動手揮拐杖（IsAttacking）時交回動畫控制。
    /// </summary>
    private void UpdateWalkingCanePose()
    {
        if (!_attackPropLeftHand || AttackKind != NpcAttackKind.Cane || IsAttacking) return;
        if (_attackProp == null || _attackSocket == null || !_attackProp.gameObject.activeInHierarchy) return;

        Vector3 forward = transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        forward.Normalize();

        // 拐杖頭朝上、杖尖垂直朝下（微微往前方傾 8° 貼地），並將握把對齊左手掌心
        Vector3 caneUp = (Vector3.up - forward * 0.14f).normalized;
        Vector3 caneForward = Vector3.Cross(transform.right, caneUp).normalized;
        if (caneForward.sqrMagnitude < 0.001f) caneForward = forward;
        _attackProp.position = _attackSocket.position;
        _attackProp.rotation = Quaternion.LookRotation(caneForward, caneUp);
    }

    /// <summary>
    /// （12/16）吸菸中走路 → 上半身回到全身的走路動作（手臂擺動，香菸還拿在右手）；停下 → 回到拿菸姿勢。
    /// 遞菸、動手時不處理。吸一口只在拿菸姿勢時才會發生，所以走路時不會吸。
    /// </summary>
    private void UpdateWalkingArms()
    {
        bool relax = false;
        if (_relaxArmsWhileWalking && IsSmoking && !IsOffering && !IsAttacking)
        {
            float speed = _animator.GetFloat(ParamSpeed);
            relax = _armsRelaxed ? speed > _relaxArmsStopSpeed : speed > _relaxArmsStartSpeed;
        }
        if (relax == _armsRelaxed)
        {
            return;
        }
        _armsRelaxed = relax;
        if (!IsSmoking)
        {
            return;
        }
        _animator.SetBool(ParamSmoking, !relax);
        if (relax)
        {
            _animator.ResetTrigger(ParamPuff);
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
        _armsRelaxed = false; // 走路中的話，下一幀 UpdateWalkingArms 會再收起拿菸姿勢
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
        _armsRelaxed = false;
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

    // ───────────────────────────── ANI07–09：動手 ─────────────────────────────

    /// <summary>
    /// 【ANI07】老奶奶揮拐杖：轉向 target，播揮拐杖動作。onHit：揮到命中的那一刻；onFinished：動作播完。
    /// 回傳 true = 會播動畫；false = 沒有模型或 Controller（onHit、onFinished 會立刻被呼叫，不會出錯）。
    /// </summary>
    public bool SwingCane(Transform target, Action onHit = null, Action onFinished = null)
    {
        return StartAttack(NpcAttackKind.Cane, target, onHit, onFinished);
    }

    /// <summary>
    /// 【ANI08】小朋友丟棒棒糖：轉向 target，播丟的動作；放手時手上的棒棒糖沿拋物線飛向 target，
    /// 打到後彈開掉到地上、停留幾秒後消失。onHit：棒棒糖打到 target 的那一刻；onFinished：動作播完。回傳值同 SwingCane。
    /// </summary>
    public bool ThrowLollipop(Transform target, Action onHit = null, Action onFinished = null)
    {
        return StartAttack(NpcAttackKind.Lollipop, target, onHit, onFinished);
    }

    /// <summary>【ANI09】媽媽揮衣架：轉向 target，播揮衣架動作。onHit、onFinished、回傳值同 SwingCane。</summary>
    public bool SwingHanger(Transform target, Action onHit = null, Action onFinished = null)
    {
        return StartAttack(NpcAttackKind.Hanger, target, onHit, onFinished);
    }

    /// <summary>依這位 NPC 的動手方式（AttackKind）播放：拐杖 → SwingCane、棒棒糖 → ThrowLollipop、衣架 → SwingHanger。</summary>
    public bool PlayAttack(Transform target, Action onHit = null, Action onFinished = null)
    {
        return StartAttack(AttackKind, target, onHit, onFinished);
    }

    /// <summary>
    /// 【給 B 的 OpeningSequence】npc（路人根物件）有 NpcAnimationDriver 而且能動手時，播它的動手動作並回傳 true；
    /// 否則回傳 false、什麼都不做（請改用原本的演出）。
    /// </summary>
    public static bool TryPlayAttack(Transform npc, Transform target, Action onHit, Action onFinished = null)
    {
        NpcAnimationDriver driver = npc != null ? npc.GetComponentInChildren<NpcAnimationDriver>(true) : null;
        if (driver == null || !driver.CanAttack || driver.IsAttacking)
        {
            return false;
        }
        return driver.PlayAttack(target, onHit, onFinished);
    }

    /// <summary>【給 B 的 OpeningSequence】npc 能動手時回傳建議的動手距離（公尺），否則回傳 fallback。</summary>
    public static float GetAttackDistance(Transform npc, float fallback)
    {
        NpcAnimationDriver driver = npc != null ? npc.GetComponentInChildren<NpcAnimationDriver>(true) : null;
        return driver != null && driver.CanAttack ? driver.AttackDistance : fallback;
    }

    /// <summary>換一個手上的道具（null = 拿掉）。kind = None 時依道具名稱判斷動手方式。</summary>
    public void SetAttackProp(Transform prop, NpcAttackKind kind = NpcAttackKind.None)
    {
        _attackProp = prop;
        _attackKind = kind;
        AttackKind = ResolveAttackKind();
        if (_attackProp == null || AttackHand == null)
        {
            return;
        }
        if (_attackSocket == null)
        {
            _attackSocket = CreateChild(AttackHand, AttackSocketName);
            ApplyGripSocket();
        }
        BindAttackProp();
    }

    /// <summary>手上的道具重新顯示（丟出去的棒棒糖會再拿一支），並清掉還在場上的棒棒糖。</summary>
    public void ResetAttackProp()
    {
        foreach (ThrownProp thrown in _thrownProps)
        {
            if (thrown != null)
            {
                Destroy(thrown.gameObject);
            }
        }
        _thrownProps.Clear();
        if (_attackProp != null)
        {
            _attackProp.gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// 算出右手「握住東西」的位置與方向（相對右手骨頭）：位置在手掌中央偏掌心，
    /// 方向的 +Y 朝大拇指那一側（從小指往食指）、+Z 朝手指方向。Editor 的分析工具也用這個。
    /// </summary>
    public static bool ComputeRightGrip(Animator animator, out Vector3 localPosition, out Quaternion localRotation)
    {
        return ComputeGrip(animator, false, out localPosition, out localRotation);
    }

    /// <summary>（2026-12-17）右手或左手的握把位置（左手 = 右手的鏡像算法）。</summary>
    public static bool ComputeGrip(Animator animator, bool left, out Vector3 localPosition, out Quaternion localRotation)
    {
        localPosition = Vector3.zero;
        localRotation = Quaternion.identity;
        Transform hand = animator != null ? animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand) : null;
        if (hand == null)
        {
            return false;
        }
        Transform middle = animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
        Transform index = animator.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
        Transform little = animator.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
        Transform lowerArm = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);

        Vector3 finger = middle != null ? middle.position - hand.position
            : lowerArm != null ? (hand.position - lowerArm.position) * 0.35f : hand.up * 0.09f;
        float handLength = finger.magnitude;
        if (handLength < 0.0001f)
        {
            return false;
        }
        finger /= handLength;

        Vector3 side = index != null && little != null ? index.position - little.position : hand.forward;
        side = Vector3.ProjectOnPlane(side, finger);
        if (side.sqrMagnitude < 0.000001f)
        {
            side = Vector3.ProjectOnPlane(Vector3.up, finger);
        }
        side.Normalize();
        Vector3 palm = left ? Vector3.Cross(side, finger) : Vector3.Cross(finger, side); // 掌心朝的方向（左手鏡像）

        Vector3 gripWorld = hand.position + finger * (handLength * 0.95f) + palm * (handLength * 0.35f);
        localPosition = hand.InverseTransformPoint(gripWorld);
        localRotation = Quaternion.Inverse(hand.rotation) * Quaternion.LookRotation(finger, side);
        return true;
    }

    private bool StartAttack(NpcAttackKind kind, Transform target, Action onHit, Action onFinished)
    {
        if (kind == NpcAttackKind.None || !AnimatorLive || !_hasAttackStates)
        {
            if (kind != NpcAttackKind.None && IsReady && !_hasAttackStates)
            {
                Debug.LogWarning("[NpcAnimationDriver] NpcAnimator.controller 還沒有動手的狀態，請執行 Tools/Smokee/A - ANI07-09 2。", this);
            }
            onHit?.Invoke();
            onFinished?.Invoke();
            return false;
        }
        if (IsAttacking)
        {
            Debug.LogWarning("[NpcAnimationDriver] " + name + " 正在動手，這次呼叫略過。", this);
            return false;
        }

        if (IsOffering)
        {
            EndOffer(IsSmoking);
        }
        if (_attackProp != null && kind == AttackKind)
        {
            _attackProp.gameObject.SetActive(true);
        }

        AttackSettings settings = SettingsFor(kind);
        IsAttacking = true;
        _currentAttack = kind;
        _currentAttackHash = Animator.StringToHash(StateNameFor(kind));
        _currentKeyTime = Mathf.Clamp(settings.KeyTime, 0.05f, 0.95f);
        _attackEntered = false;
        _attackKeySent = false;
        _attackOnHit = onHit;
        _attackOnFinished = onFinished;
        _attackTarget = target;
        _attackTurnTimer = target != null ? _attackTurnSeconds : 0f;
        float speed = Mathf.Max(0.1f, settings.Speed);
        _attackTimeout = 4f / speed + 1.5f;

        _animator.ResetTrigger(ParamPuff);
        _animator.SetFloat(ParamAttackSpeed, speed);
        _animator.SetInteger(ParamAttackType, (int)kind);
        _animator.SetTrigger(ParamAttack);
        return true;
    }

    private void UpdateAttack()
    {
        if (!IsAttacking)
        {
            return;
        }
        _attackTimeout -= Time.deltaTime;

        // 轉向對象
        if (_attackTarget != null && _attackTurnTimer > 0f)
        {
            Vector3 to = _attackTarget.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
            {
                float t = Mathf.Clamp01(Time.deltaTime / Mathf.Max(0.01f, _attackTurnTimer));
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), t);
            }
            _attackTurnTimer -= Time.deltaTime;
        }

        AnimatorStateInfo current = _animator.GetCurrentAnimatorStateInfo(_upperLayer);
        bool inTransition = _animator.IsInTransition(_upperLayer);
        AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(_upperLayer);
        bool inCurrent = current.shortNameHash == _currentAttackHash;
        bool inNext = inTransition && next.shortNameHash == _currentAttackHash;
        if (inCurrent || inNext)
        {
            _attackEntered = true;
            _animator.ResetTrigger(ParamAttack);
            float normalized = inCurrent ? current.normalizedTime : next.normalizedTime;
            if (normalized >= _currentKeyTime)
            {
                SendAttackKeyMoment();
            }
            return;
        }

        // 進去過、又離開了 → 播完；或等太久（例如被別的動作蓋掉）也算結束
        if (_attackEntered || _attackTimeout <= 0f)
        {
            SendAttackKeyMoment();
            FinishAttack();
        }
    }

    /// <summary>關鍵時間點：拐杖、衣架 = 命中；棒棒糖 = 放手並丟出去（打到時才算命中）。只送一次。</summary>
    private void SendAttackKeyMoment()
    {
        if (_attackKeySent)
        {
            return;
        }
        _attackKeySent = true;

        if (_currentAttack != NpcAttackKind.Lollipop)
        {
            RaiseHit(NpcAttackMoment.Impact, _attackOnHit);
            _attackOnHit = null;
            return;
        }

        OnAttackMoment?.Invoke(this, NpcAttackMoment.Release);
        Action onHit = _attackOnHit;
        _attackOnHit = null;
        if (!LaunchLollipop(_attackTarget, onHit))
        {
            // 手上沒有棒棒糖可以丟 → 放手當下就算打到
            RaiseHit(NpcAttackMoment.ProjectileHit, onHit);
        }
    }

    private void RaiseHit(NpcAttackMoment moment, Action onHit)
    {
        if (_impactShakeAmplitude > 0f && _impactShakeSeconds > 0f)
        {
            CameraShake shake = CameraShake.Instance != null ? CameraShake.Instance : CameraShake.EnsureOnMainCamera();
            if (shake != null)
            {
                shake.Shake(_impactShakeSeconds, _impactShakeAmplitude);
            }
        }
        OnAttackMoment?.Invoke(this, moment);
        onHit?.Invoke();
    }

    private void FinishAttack()
    {
        if (!IsAttacking)
        {
            return;
        }
        IsAttacking = false;
        _attackTarget = null;
        if (AnimatorLive)
        {
            _animator.ResetTrigger(ParamAttack);
        }
        Action done = _attackOnFinished;
        _attackOnFinished = null;
        OnAttackMoment?.Invoke(this, NpcAttackMoment.Finished);
        done?.Invoke();
    }

    /// <summary>把手上的棒棒糖複製一支丟出去（手上那支藏起來）。手上沒有道具時回傳 false。</summary>
    private bool LaunchLollipop(Transform target, Action onHit)
    {
        if (_attackProp == null || !_attackProp.gameObject.activeInHierarchy)
        {
            return false;
        }
        GameObject copy = Instantiate(_attackProp.gameObject, _attackProp.position, _attackProp.rotation);
        copy.name = _attackProp.name + "_Thrown";
        copy.transform.localScale = _attackProp.lossyScale;
        _attackProp.gameObject.SetActive(false);

        ThrownProp thrown = copy.AddComponent<ThrownProp>();
        _thrownProps.RemoveAll(t => t == null);
        _thrownProps.Add(thrown);
        Vector3 fallbackEnd = transform.position + transform.forward * 3f + Vector3.up * _throwAimHeight;
        thrown.Launch(target, fallbackEnd, _throwAimHeight, _throwSpeed, _throwArcHeight, _throwSpinDegrees,
            _bounceBackSpeed, _bounceUpSpeed, _groundLingerSeconds,
            () => RaiseHit(NpcAttackMoment.ProjectileHit, onHit));
        return true;
    }

    /// <summary>找手上的道具（沒指定時找名稱以 AttackProp_ 開頭的子物件），判斷動手方式，關掉碰撞。</summary>
    private void FindAttackPropOnly()
    {
        if (_attackProp == null)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child != transform && child.name.StartsWith(AttackPropPrefix, StringComparison.Ordinal))
                {
                    _attackProp = child;
                    break;
                }
            }
        }
        AttackKind = ResolveAttackKind();
        if (_attackProp != null)
        {
            foreach (Collider c in _attackProp.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
            }
            _attackProp.gameObject.SetActive(_attackPropVisibleOnStart);
        }
    }

    private NpcAttackKind ResolveAttackKind()
    {
        if (_attackKind != NpcAttackKind.None)
        {
            return _attackKind;
        }
        if (_attackProp == null)
        {
            return NpcAttackKind.None;
        }
        string propName = _attackProp.name;
        if (propName.IndexOf("Cane", StringComparison.OrdinalIgnoreCase) >= 0) return NpcAttackKind.Cane;
        if (propName.IndexOf("Lollipop", StringComparison.OrdinalIgnoreCase) >= 0) return NpcAttackKind.Lollipop;
        if (propName.IndexOf("Hanger", StringComparison.OrdinalIgnoreCase) >= 0) return NpcAttackKind.Hanger;
        return NpcAttackKind.None;
    }

    /// <summary>握把插座放到右手掌心，並抵銷手骨的縮放（插座底下 1 單位 = 1 公尺）。</summary>
    private Transform AttackHand => _attackPropLeftHand && _animator != null
        ? _animator.GetBoneTransform(HumanBodyBones.LeftHand)
        : _rightHand;

    private string AttackSocketName => _attackPropLeftHand ? "AttackSocket_L" : "AttackSocket_R";

    private void ApplyGripSocket()
    {
        Transform hand = AttackHand;
        if (_attackSocket == null || hand == null)
        {
            return;
        }
        if (ComputeGrip(_animator, _attackPropLeftHand, out Vector3 localPosition, out Quaternion localRotation))
        {
            _attackSocket.localPosition = localPosition;
            _attackSocket.localRotation = localRotation;
        }
        float scale = Mathf.Max(0.0001f, hand.lossyScale.x);
        _attackSocket.localScale = Vector3.one / scale;
    }

    private void BindAttackProp()
    {
        if (_attackProp == null || _attackSocket == null)
        {
            return;
        }
        if (_attackProp.parent != _attackSocket)
        {
            _attackProp.SetParent(_attackSocket, false);
        }
        ApplyAttackPropPose();
    }

    private void ApplyAttackPropPose()
    {
        if (_attackProp == null || _attackSocket == null || _attackProp.parent != _attackSocket || AttackKind == NpcAttackKind.None)
        {
            return;
        }
        AttackSettings settings = SettingsFor(AttackKind);
        _attackProp.localPosition = settings.PropPosition;
        _attackProp.localRotation = Quaternion.Euler(settings.PropEuler);
        _attackProp.localScale = Vector3.one;
    }

    private AttackSettings SettingsFor(NpcAttackKind kind)
    {
        switch (kind)
        {
            case NpcAttackKind.Lollipop: return _lollipop;
            case NpcAttackKind.Hanger: return _hanger;
            default: return _cane;
        }
    }

    private static string StateNameFor(NpcAttackKind kind)
    {
        switch (kind)
        {
            case NpcAttackKind.Lollipop: return StateThrowLollipop;
            case NpcAttackKind.Hanger: return StateSwingHanger;
            default: return StateSwingCane;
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

        if (!IsSmoking || IsOffering || _talking || state.shortNameHash != _smokeHoldHash || _animator.IsInTransition(_upperLayer))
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
            ApplyAttackPropPose();
        }
    }
#endif
}

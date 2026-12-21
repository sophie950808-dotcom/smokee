using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 玩家控制：移動、奔跑、跳躍、滑鼠視角、第一／第三人稱切換、第三人稱鏡頭防穿牆。
/// 規格見 docs/INTERFACES.md 第 5 節。
/// 角色左右轉向 = 整個 Player 轉；上下看 = CameraPivot 轉。
/// 場景只用一台 Main Camera，本腳本每幀把它移到正確位置（攝影機不用放在 Player 底下）。
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("要控制的攝影機。留空會自動抓場景裡 Tag 為 MainCamera 的攝影機")]
    [SerializeField] private Camera _camera;

    [Tooltip("鏡頭轉軸，放在眼睛高度（Player 的子物件）。第一人稱時鏡頭就在這個位置")]
    [SerializeField] private Transform _cameraPivot;

    [Tooltip("第一人稱時要隱藏的身體模型（Renderer）")]
    [SerializeField] private Renderer[] _bodyRenderers;

    [Header("第一人稱手臂（2026-12-17）")]
    [Tooltip("（2026-12-17）第一人稱只顯示一雙跟著鏡頭的手（揮拳、噴霧、捏熄看得到），身體隱藏但保留影子。不勾 = 舊做法，什麼都看不到")]
    [SerializeField] private bool _showArmsInFirstPerson = true;
    [Tooltip("第一人稱手臂相對鏡頭的位置（x 右、y 上、z 前，公尺）。手太低看不到就把 y 調大；看到肩膀就把 z 調小（更往後）")]
    [SerializeField] private Vector3 _firstPersonArmsOffset = new Vector3(0f, 0.05f, -0.15f);
    [Tooltip("待機、走路時右手拳頭相對鏡頭的位置（x 右、y 上、z 前，公尺）；左手自動左右對稱。拳頭看不到就把 y 調大或 z 調大")]
    [SerializeField] private Vector3 _guardFistOffset = new Vector3(0.24f, -0.22f, 0.45f);
    [Tooltip("（2026-12-20）第一人稱拿貼片：貼片中心比指尖再往前多少公尺（越大越前面）")]
    [SerializeField] private float _patchForward = 0.02f;
    [Tooltip("（2026-12-20）第一人稱拿貼片：貼片離手指表面多少公尺，往鏡頭方向（太小會穿進手指）")]
    [SerializeField] private float _patchLift = 0.02f;
    [Tooltip("待機時呼吸起伏的幅度（公尺）")]
    [SerializeField] private float _guardBreathAmount = 0.012f;
    [Tooltip("走路、跑步時拳頭上下晃動的幅度（公尺）")]
    [SerializeField] private float _guardWalkBobAmount = 0.025f;

    [Header("移動")]
    [Tooltip("走路速度（公尺／秒）")]
    [SerializeField] private float _moveSpeed = 4f;

    [Tooltip("按住左 Shift 奔跑時的速度倍率，例如 1.6 = 走路速度的 1.6 倍")]
    [SerializeField] private float _runMultiplier = 1.6f;

    [Tooltip("跳躍高度（公尺）")]
    [SerializeField] private float _jumpHeight = 1.2f;

    [Tooltip("重力強度（正數，越大掉越快）。現實約 9.8，遊戲常用 15～25 比較俐落")]
    [SerializeField] private float _gravity = 20f;

    [Header("視角")]
    [Tooltip("滑鼠靈敏度（每移動 1 像素轉幾度）")]
    [SerializeField] private float _mouseSensitivity = 0.1f;

    [Tooltip("往上看的最大角度（度）")]
    [SerializeField] private float _maxLookUp = 70f;

    [Tooltip("往下看的最大角度（度）")]
    [SerializeField] private float _maxLookDown = 60f;

    [Tooltip("勾選 = 遊戲開始時是第一人稱")]
    [SerializeField] private bool _startInFirstPerson = false;

    [Header("第三人稱鏡頭")]
    [Tooltip("鏡頭在角色後方的距離（公尺）")]
    [SerializeField] private float _thirdPersonDistance = 4f;

    [Tooltip("第三人稱時鏡頭比眼睛再高多少（公尺）")]
    [SerializeField] private float _thirdPersonHeightOffset = 0.3f;

    [Tooltip("防穿牆偵測球的半徑。越大越早拉近，越不容易看到牆裡面")]
    [SerializeField] private float _cameraCollisionRadius = 0.25f;

    [Tooltip("鏡頭被牆擠近時，最近只會到這個距離")]
    [SerializeField] private float _minCameraDistance = 0.3f;

    [Tooltip("哪些 Layer 會擋住鏡頭。預設全部（玩家自己的碰撞體會自動忽略）")]
    [SerializeField] private LayerMask _cameraCollisionMask = ~0;

    [Tooltip("鏡頭被牆擠到離頭部這麼近（公尺）以內時，暫時隱藏自己的模型，避免鏡頭切進身體看到臉")]
    [SerializeField] private float _hideBodyDistance = 0.9f;

    [Header("滾輪縮放（第三人稱；第三階段滾輪用來切換道具，不縮放）")]
    [Tooltip("滾輪拉近時，鏡頭最近離角色幾公尺")]
    [SerializeField] private float _minZoomDistance = 1.5f;

    [Tooltip("滾輪拉遠時，鏡頭最遠離角色幾公尺")]
    [SerializeField] private float _maxZoomDistance = 7f;

    [Tooltip("滾輪每滾一格改變幾公尺")]
    [SerializeField] private float _zoomStep = 0.5f;

    [Tooltip("縮放的平滑速度，越大越快")]
    [SerializeField] private float _zoomSmoothSpeed = 10f;

    /// <summary>目前是否為第一人稱。</summary>
    public bool IsFirstPerson => _isFirstPerson;

    /// <summary>自己的模型現在是否被隱藏（第一人稱，或第三人稱鏡頭被牆擠得太近）。手上道具跟著隱藏用。</summary>
    public bool IsModelHidden => _isFirstPerson || _hiddenByCamera;

    /// <summary>
    /// 玩家現在能不能操作：沒有任何系統用 SetControlLock／SetControlEnabled(false) 鎖住，而且不在暫停中。
    /// PlayerAttack、PlayerInteractor 用這個判斷能不能攻擊／互動。
    /// </summary>
    public bool IsControlEnabled => CanControl;

    /// <summary>切換第一／第三人稱時觸發。參數：是否第一人稱。</summary>
    public event Action<bool> OnViewModeChanged;

    /// <summary>（ANI01）角色是否站在地面上（角色控制器關閉時為 false）。只給動畫等外觀讀取。</summary>
    public bool IsGrounded => _controller != null && _controller.enabled && _controller.isGrounded;

    /// <summary>（ANI01）上一幀實際的水平移動速度（世界座標，公尺／秒；撞牆時會變小）。只給動畫等外觀讀取。</summary>
    public Vector3 HorizontalVelocity => _horizontalVelocity;

    /// <summary>（ANI01）走路速度（公尺／秒，Inspector 的 _moveSpeed）。</summary>
    public float MoveSpeed => _moveSpeed;

    /// <summary>（ANI01）奔跑速度倍率（Inspector 的 _runMultiplier）。</summary>
    public float RunMultiplier => _runMultiplier;

    /// <summary>（ANI01）玩家按空白鍵起跳的那一幀觸發（動畫播起跳用）。</summary>
    public event Action OnJumped;

    // SetControlEnabled（舊方法）使用的 key
    private const string DefaultControlKey = "Default";

    private CharacterController _controller;
    private bool _isFirstPerson;
    private bool _isPaused;
    private readonly HashSet<string> _controlLocks = new HashSet<string>();
    private readonly Dictionary<PlayerAction, HashSet<string>> _actionLocks = new Dictionary<PlayerAction, HashSet<string>>();
    private Transform _cameraOverride;
    private GameManager _gameManager;
    private float _yaw;
    private float _pitch;
    private float _verticalVelocity;
    private Vector3 _horizontalVelocity; // ANI01：只記錄給動畫讀，不參與移動計算
    private readonly Dictionary<string, float> _speedModifiers = new Dictionary<string, float>();
    private readonly RaycastHit[] _cameraHits = new RaycastHit[16];
    private float _targetZoomDistance = -1f;
    private float _currentZoomDistance = -1f;
    private bool _hiddenByCamera;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _targetZoomDistance = Mathf.Clamp(_thirdPersonDistance, _minZoomDistance, _maxZoomDistance);
        _currentZoomDistance = _targetZoomDistance;

        if (_camera == null)
        {
            _camera = Camera.main;
        }

        if (_camera == null)
        {
            Debug.LogWarning("PlayerController：找不到攝影機。請在 Inspector 指定，或確認場景裡有 Tag 為 MainCamera 的攝影機。", this);
        }

        if (_cameraPivot == null)
        {
            Debug.LogWarning("PlayerController：沒有指定 CameraPivot，視角功能無法運作。", this);
        }

        _yaw = transform.eulerAngles.y;
    }

    private void Start()
    {
        SetFirstPerson(_startInFirstPerson);

        // 監聽 GameManager 的暫停事件（測試場景沒有 GameManager 時就略過）
        _gameManager = GameManager.Instance;
        if (_gameManager != null)
        {
            _gameManager.OnPauseChanged += HandlePauseChanged;
            _isPaused = _gameManager.State == GameState.Paused;
        }

        ApplyCursorState();
    }

    private void OnDestroy()
    {
        if (_armsRoot != null)
        {
            Destroy(_armsRoot);
        }
        _srcPose?.Dispose();
        _dstPose?.Dispose();
        if (_gameManager != null)
        {
            _gameManager.OnPauseChanged -= HandlePauseChanged;
        }
    }

    private void Update()
    {
        if (CanControl)
        {
            if (IsActionAllowed(PlayerAction.Look))
            {
                HandleLook();
            }
            if (IsActionAllowed(PlayerAction.ViewToggle))
            {
                HandleViewToggle();
            }
            if (IsActionAllowed(PlayerAction.Look))
            {
                HandleZoom();
            }
        }

        HandleMovement();
    }

    /// <summary>玩家現在能不能操作：沒有任何控制鎖，而且不在暫停中。</summary>
    private bool CanControl => _controlLocks.Count == 0 && !_isPaused;

    private void LateUpdate()
    {
        UpdateCameraPosition();
        UpdateFirstPersonArms();
    }

    // ───── 2026-12-17：第一人稱只看得到手 ─────
    // 做法：複製一份玩家模型當「手臂模型」，每一幀照抄原本模型的骨架動作，再整個貼到鏡頭前（跟著鏡頭轉，抬頭低頭都一樣），
    // 頭縮到看不見；原本的身體改成「只有影子」。開場演出等把 PlayerController 關掉時，全部還原成完整身體。
    private float _savedNearClip = -1f;
    private Animator _modelAnimator;
    private GameObject _armsRoot;
    private Transform _armsModel;
    private Transform _armsHead;
    private Transform _modelHead;
    private readonly List<Transform> _armsSourceBones = new List<Transform>();
    private readonly List<Transform> _armsCloneBones = new List<Transform>();
    private readonly Dictionary<Renderer, UnityEngine.Rendering.ShadowCastingMode> _savedShadowModes = new Dictionary<Renderer, UnityEngine.Rendering.ShadowCastingMode>();

    private bool ArmsModeActive => _isFirstPerson && _cameraOverride == null && _showArmsInFirstPerson && isActiveAndEnabled && FindModelAnimator() != null;

    private Animator FindModelAnimator()
    {
        if (_modelAnimator == null)
        {
            Animator animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman && animator.avatar != null)
            {
                _modelAnimator = animator;
            }
        }
        return _modelAnimator;
    }

    private void UpdateFirstPersonArms()
    {
        if (!ArmsModeActive || _camera == null || !ArmsAllowedNow())
        {
            SetArmsVisible(false);
            return;
        }
        if (_armsRoot == null && !BuildArms())
        {
            return;
        }
        SetArmsVisible(true);

        // 1. 照抄原本模型的姿勢（用 Humanoid 肌肉）。待機是自然張開的手。
        //    噴霧拿在左手時：第三人稱噴霧動畫是右手按壓，把右手的手指動作搬到左手，右手放鬆
        if (_srcPose != null && _dstPose != null)
        {
            _srcPose.GetHumanPose(ref _humanPose);
            bool itemLeft = _handPropsForArms == null || _handPropsForArms.ItemsInLeftHand;
            if (itemLeft && Time.time - _sprayStart < SpraySeconds)
            {
                foreach (Vector2Int pair in _fingerMirror)
                {
                    _humanPose.muscles[pair.y] = _humanPose.muscles[pair.x];
                    _humanPose.muscles[pair.x] = 0f;
                }
            }
            _dstPose.SetHumanPose(ref _humanPose);
        }
        if (_srcHips != null && _dstHips != null)
        {
            _dstHips.localPosition = _srcHips.localPosition;
            _dstHips.localRotation = _srcHips.localRotation;
        }
        if (_armsHead != null) _armsHead.localScale = Vector3.one * 0.001f;

        // 2. 把「玩家身體（頭部位置、身體朝向）」整個搬到鏡頭上：鏡頭轉，手跟著轉
        Transform model = _modelAnimator.transform;
        Vector3 headPos = _modelHead != null ? _modelHead.position : model.position + Vector3.up * 1.6f;
        Quaternion camRot = _camera.transform.rotation;
        Quaternion delta = camRot * Quaternion.Inverse(transform.rotation);
        Vector3 anchor = _camera.transform.position + camRot * _firstPersonArmsOffset;
        _armsModel.SetPositionAndRotation(anchor + delta * (model.position - headPos), delta * model.rotation);
        _armsModel.localScale = model.lossyScale;
        ApplyPunchBody(anchor, camRot);

        // 3. 手上道具（選中的道具、香菸）
        SyncArmsProps();

        // 4. 手臂：待機握拳 + 程式做的出拳、噴霧、使用道具、捏菸動作
        ApplyArmsPose(camRot);
        PlaceFirstPersonPatch();
    }

    /// <summary>
    /// 2026-12-20：第一人稱的貼片直接放在指尖上、正面朝向鏡頭。
    /// 原本的位置是配合第三人稱的手勢調的，第一人稱手腕角度不同，會跑到手腕。第三人稱不受影響。
    /// </summary>
    private void PlaceFirstPersonPatch()
    {
        if (_armsPatch == null || !_armsPatch.activeSelf || _handPropsForArms == null) return;
        bool left = _handPropsForArms.ItemsInLeftHand;
        Transform hand = CloneBone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        Transform finger = CloneBone(left ? HumanBodyBones.LeftIndexDistal : HumanBodyBones.RightIndexDistal);
        if (finger == null) finger = CloneBone(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
        if (hand == null || finger == null) return;

        Vector3 forward = (finger.position - hand.position).normalized;
        Vector3 toCamera = (_camera.transform.position - finger.position).normalized + _camera.transform.up;
        Vector3 normal = Vector3.ProjectOnPlane(toCamera, forward);
        if (forward.sqrMagnitude < 0.5f || normal.sqrMagnitude < 0.0001f) return;
        normal.Normalize();
        // 貼片模型平放，+Y 是正面，中心點在背面
        _armsPatch.transform.SetPositionAndRotation(
            finger.position + forward * _patchForward + normal * _patchLift,
            Quaternion.LookRotation(forward, normal));
    }

    /// <summary>演出、對話、暫停時不顯示手；捏菸（QTE、故事捏熄）時照常顯示。</summary>
    private bool ArmsAllowedNow()
    {
        if (_qteSnuffing || Time.time < _storySnuffUntil) return true;
        if (!CanControl) return false;
        if (_cameraPivot != null && Vector3.Distance(_camera.transform.position, _cameraPivot.position) > 0.3f) return false;
        return true;
    }

    // ───── 2026-12-17：第一人稱手臂動作（全部用程式做，不用第三人稱動畫） ─────
    private readonly Dictionary<Transform, Transform> _armsBoneMap = new Dictionary<Transform, Transform>();
    private HumanPoseHandler _srcPose;
    private HumanPoseHandler _dstPose;
    private HumanPose _humanPose;
    private readonly List<Vector2Int> _fingerMirror = new List<Vector2Int>(); // x = 右手手指肌肉、y = 對應的左手
    private Transform _srcHips;
    private Transform _dstHips;
    private PlayerHandProps _handPropsForArms;
    private GameObject _armsCigarette, _armsPatch, _armsGum, _armsSpray;
    private PlayerAttack _armsAttack;
    private PlayerEffects _armsEffects;
    private PlayerInteractor _armsInteractor;
    private float _punchStart = -10f;
    private bool _punchLeft;
    private float _sprayStart = -10f;
    private float _useStart = -10f;
    private bool _qteSnuffing;
    private float _storySnuffUntil = -10f;
    private float _snuffBlend;

    private const float PunchSeconds = 0.42f;
    private const float SpraySeconds = 0.7f;
    private const float UseSeconds = 0.9f;

    private void SubscribeArmsEvents(bool subscribe)
    {
        if (_armsAttack == null) _armsAttack = GetComponent<PlayerAttack>();
        if (_armsEffects == null) _armsEffects = GetComponent<PlayerEffects>();
        if (_armsInteractor == null) _armsInteractor = GetComponent<PlayerInteractor>();
        if (subscribe)
        {
            if (_armsAttack != null) _armsAttack.OnAttack += HandleArmsPunch;
            if (_armsEffects != null) _armsEffects.OnSprayFired += HandleArmsSpray;
            if (_armsEffects != null) _armsEffects.OnItemUsed += HandleArmsItemUsed;
            if (_armsInteractor != null) _armsInteractor.OnQteModeChanged += HandleArmsQte;
            StoryLocationController.OnPlayerSnuff += HandleArmsStorySnuff;
        }
        else
        {
            if (_armsAttack != null) _armsAttack.OnAttack -= HandleArmsPunch;
            if (_armsEffects != null) _armsEffects.OnSprayFired -= HandleArmsSpray;
            if (_armsEffects != null) _armsEffects.OnItemUsed -= HandleArmsItemUsed;
            if (_armsInteractor != null) _armsInteractor.OnQteModeChanged -= HandleArmsQte;
            StoryLocationController.OnPlayerSnuff -= HandleArmsStorySnuff;
            _qteSnuffing = false;
        }
    }

    private void HandleArmsPunch()
    {
        // 左右手輪流出拳；拿著道具的那隻手不出拳
        bool itemHandBusy = _handPropsForArms != null && _handPropsForArms.HeldItem.HasValue;
        bool itemLeft = _handPropsForArms == null || _handPropsForArms.ItemsInLeftHand;
        _punchLeft = itemHandBusy ? !itemLeft : !_punchLeft;
        _punchStart = Time.time;
    }

    private void HandleArmsSpray(Vector3 start, Vector3 end, bool hitBoss)
    {
        _sprayStart = Time.time;
    }

    private void HandleArmsItemUsed(ItemType item)
    {
        if (item != ItemType.NicotineSpray) _useStart = Time.time;
    }

    private void HandleArmsQte(bool active)
    {
        _qteSnuffing = active;
    }

    private void HandleArmsStorySnuff(Transform smoker)
    {
        _storySnuffUntil = Time.time + 1.4f;
    }

    private void SyncArmsProps()
    {
        if (_handPropsForArms == null) return;
        ItemType? held = _handPropsForArms.HeldItem;
        SetPropActive(_armsCigarette, _handPropsForArms.CigaretteObject != null && _handPropsForArms.IsCigaretteVisible);
        SetPropActive(_armsPatch, held == ItemType.NicotinePatch);
        SetPropActive(_armsGum, held == ItemType.NicotineGum);
        SetPropActive(_armsSpray, held == ItemType.NicotineSpray);

        // 2026-12-20：一開場就是第一人稱時，手臂複製得比 PlayerHandProps 擺道具還早，道具會停在錯的位置。
        // 改成每幀照抄原本道具的位置與角度（Play 中調 PlayerHandProps 也會馬上看到）
        CopyPropPose(_handPropsForArms.CigaretteObject, _armsCigarette);
        CopyPropPose(_handPropsForArms.PatchObject, _armsPatch);
        CopyPropPose(_handPropsForArms.GumObject, _armsGum);
        CopyPropPose(_handPropsForArms.SprayObject, _armsSpray);
    }

    /// <summary>道具和它的插座（PropSocket_L／R）都照抄。</summary>
    private static void CopyPropPose(GameObject source, GameObject clone)
    {
        if (source == null || clone == null) return;
        CopyLocalPose(source.transform, clone.transform);
        CopyLocalPose(source.transform.parent, clone.transform.parent);
    }

    private static void CopyLocalPose(Transform source, Transform clone)
    {
        if (source == null || clone == null) return;
        clone.localPosition = source.localPosition;
        clone.localRotation = source.localRotation;
        clone.localScale = source.localScale;
    }

    private static void SetPropActive(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active) go.SetActive(active);
    }

    private static float Bell(float t01)
    {
        // 0 → 1 → 0：前 30% 快速出去，後面慢慢收回
        if (t01 <= 0f || t01 >= 1f) return 0f;
        if (t01 < 0.3f)
        {
            float a = t01 / 0.3f;
            return 1f - (1f - a) * (1f - a);
        }
        float b = (t01 - 0.3f) / 0.7f;
        return 1f - b * b * (3f - 2f * b);
    }

    private Vector3 GuardFistFor(float side)
    {
        return new Vector3(_guardFistOffset.x * side, _guardFistOffset.y, _guardFistOffset.z);
    }

    /// <summary>出拳的兩段動作（都是 0–1）：windup = 往後收、punch = 手臂往前打直。</summary>
    private void EvaluatePunch(out float windup, out float punch)
    {
        windup = 0f;
        punch = 0f;
        float t = (Time.time - _punchStart) / PunchSeconds;
        if (t < 0f || t >= 1f) return;
        if (t < 0.18f)
        {
            windup = Mathf.SmoothStep(0f, 1f, t / 0.18f);
        }
        else if (t < 0.38f)
        {
            float a = (t - 0.18f) / 0.2f;
            windup = 1f - a;
            punch = 1f - (1f - a) * (1f - a) * (1f - a); // 一開始最快，打到底才停
        }
        else if (t < 0.52f)
        {
            punch = 1f; // 打直停一下，看得清楚
        }
        else
        {
            punch = 1f - Mathf.SmoothStep(0f, 1f, (t - 0.52f) / 0.48f);
        }
    }

    /// <summary>
    /// 出拳時身體跟著轉、肩膀往前送。手臂長度固定，只移動拳頭會很快就伸到底（看起來像沒動），
    /// 肩膀往前手臂才伸得出去。肩膀位置每幀先還原成原本模型的，不會越送越遠。
    /// </summary>
    private void ApplyPunchBody(Vector3 neck, Quaternion camRot)
    {
        RestoreArmRoot(HumanBodyBones.LeftUpperArm);
        RestoreArmRoot(HumanBodyBones.RightUpperArm);

        EvaluatePunch(out float windup, out float punch);
        if (windup <= 0f && punch <= 0f) return;

        float side = _punchLeft ? -1f : 1f;
        float twist = (windup * 12f - punch * 32f) * side; // 打右拳時身體往左轉
        _armsModel.RotateAround(neck, camRot * Vector3.up, twist);

        Transform shoulder = CloneBone(_punchLeft ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        if (shoulder != null)
        {
            shoulder.position += camRot * new Vector3(-0.03f * side, 0.02f, 0.16f) * punch;
        }
    }

    private void RestoreArmRoot(HumanBodyBones bone)
    {
        Transform src = _modelAnimator.GetBoneTransform(bone);
        Transform dst = CloneBone(bone);
        if (src != null && dst != null) dst.localPosition = src.localPosition;
    }

    private void ApplyArmsPose(Quaternion camRot)
    {
        float now = Time.time;
        bool itemLeft = _handPropsForArms == null || _handPropsForArms.ItemsInLeftHand;

        // 呼吸感：待機慢慢起伏；走路、跑步依速度上下晃
        Vector3 flatVel = _horizontalVelocity;
        flatVel.y = 0f;
        float speed01 = Mathf.Clamp01(flatVel.magnitude / Mathf.Max(0.01f, _moveSpeed));
        float breath = Mathf.Sin(now * 2.2f) * _guardBreathAmount * (1f - speed01);
        float bobR = Mathf.Sin(now * 9f) * _guardWalkBobAmount * speed01;
        float bobL = Mathf.Sin(now * 9f + Mathf.PI) * _guardWalkBobAmount * speed01;
        float sway = Mathf.Cos(now * 4.5f) * _guardWalkBobAmount * 0.5f * speed01;

        Vector3 right = new Vector3(_guardFistOffset.x + sway, _guardFistOffset.y + breath + bobR, _guardFistOffset.z);
        Vector3 left = new Vector3(-_guardFistOffset.x + sway, _guardFistOffset.y + breath + bobL, _guardFistOffset.z);

        // 出拳（2026-12-20 改）：從走路時手的位置 → 往後收 → 快速往畫面中間打直 → 收回；另一隻手稍微往後拉
        EvaluatePunch(out float windup, out float punch);
        if (windup > 0f || punch > 0f)
        {
            float side = _punchLeft ? -1f : 1f;
            Vector3 fist = _punchLeft ? left : right;
            fist = Vector3.Lerp(fist, GuardFistFor(side) + new Vector3(0.05f * side, -0.03f, -0.16f), windup);
            fist = Vector3.Lerp(fist, new Vector3(0.04f * side, -0.07f, 0.85f), punch);
            Vector3 pullBack = new Vector3(0f, -0.02f, -0.08f) * punch;
            if (_punchLeft) { left = fist; right += pullBack; }
            else { right = fist; left += pullBack; }
        }

        // 噴霧：拿道具的手舉到畫面中間前方
        float spray = Bell((now - _sprayStart) / SpraySeconds);
        if (spray > 0f)
        {
            Vector3 aim = new Vector3(itemLeft ? -0.1f : 0.1f, -0.1f, 0.6f);
            if (itemLeft) left = Vector3.Lerp(left, aim, spray);
            else right = Vector3.Lerp(right, aim, spray);
        }

        // 使用貼片、口香糖：拿道具的手往嘴巴（畫面下方中間）靠近
        float use = Bell((now - _useStart) / UseSeconds);
        if (use > 0f)
        {
            Vector3 mouth = new Vector3(itemLeft ? -0.04f : 0.04f, -0.16f, 0.24f);
            if (itemLeft) left = Vector3.Lerp(left, mouth, use);
            else right = Vector3.Lerp(right, mouth, use);
        }

        // 捏菸蒂：右手伸到前下方，一下一下捏
        bool snuffing = _qteSnuffing || now < _storySnuffUntil;
        _snuffBlend = Mathf.MoveTowards(_snuffBlend, snuffing ? 1f : 0f, Time.deltaTime * 6f);
        if (_snuffBlend > 0f)
        {
            Vector3 pinch = new Vector3(0.06f, -0.3f + Mathf.Sin(now * 16f) * 0.03f, 0.55f);
            right = Vector3.Lerp(right, pinch, _snuffBlend);
        }

        Vector3 camPos = _camera.transform.position;
        PoseArm(false, camPos + camRot * right, camPos + camRot * new Vector3(0.5f, -0.6f, -0.1f));
        PoseArm(true, camPos + camRot * left, camPos + camRot * new Vector3(-0.5f, -0.6f, -0.1f));
    }

    private Transform CloneBone(HumanBodyBones bone)
    {
        Transform src = _modelAnimator.GetBoneTransform(bone);
        return src != null && _armsBoneMap.TryGetValue(src, out Transform dst) ? dst : null;
    }

    /// <summary>用「兩節骨頭 IK」把手臂擺到 target（拳頭位置），手腕打直、指節朝前。</summary>
    private void PoseArm(bool left, Vector3 target, Vector3 elbowHint)
    {
        Transform upperArm = CloneBone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        Transform lowerArm = CloneBone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
        Transform hand = CloneBone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        if (upperArm == null || lowerArm == null || hand == null) return;

        Vector3 shoulder = upperArm.position;
        float a = Vector3.Distance(shoulder, lowerArm.position);
        float b = Vector3.Distance(lowerArm.position, hand.position);
        Vector3 toTarget = target - shoulder;
        float c = Mathf.Clamp(toTarget.magnitude, 0.01f, a + b - 0.001f);
        Vector3 dir = toTarget.normalized;
        float x = (a * a - b * b + c * c) / (2f * c);
        float h = Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
        Vector3 bend = Vector3.ProjectOnPlane(elbowHint - shoulder, dir);
        bend = bend.sqrMagnitude > 0.0001f ? bend.normalized : Vector3.down;
        Vector3 elbow = shoulder + dir * x + bend * h;
        Vector3 reach = shoulder + dir * c;

        upperArm.rotation = Quaternion.FromToRotation(lowerArm.position - shoulder, elbow - shoulder) * upperArm.rotation;
        lowerArm.rotation = Quaternion.FromToRotation(hand.position - lowerArm.position, reach - lowerArm.position) * lowerArm.rotation;

        // 手腕打直：手指方向和前臂同方向
        Transform index = CloneBone(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
        if (index != null)
        {
            Vector3 fingerDir = index.position - hand.position;
            Vector3 wantDir = (reach - lowerArm.position).normalized;
            if (fingerDir.sqrMagnitude > 0.000001f)
            {
                hand.rotation = Quaternion.FromToRotation(fingerDir, wantDir) * hand.rotation;
            }
        }
    }

    private bool BuildArms()
    {
        Animator animator = FindModelAnimator();
        if (animator == null) return false;
        _modelHead = animator.GetBoneTransform(HumanBodyBones.Head);

        _armsRoot = new GameObject("FirstPersonArms（執行時產生）");
        _armsRoot.SetActive(false); // 先關著再複製，複製品身上的程式才不會先跑起來
        GameObject clone = Instantiate(animator.gameObject, _armsRoot.transform);
        clone.name = "ArmsModel";
        _armsModel = clone.transform;

        // 拿掉所有程式、動畫、碰撞、手上道具、特效，只留蒙皮網格
        foreach (MonoBehaviour mb in clone.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (Animator a in clone.GetComponentsInChildren<Animator>(true)) DestroyImmediate(a);
        foreach (Collider c in clone.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        foreach (Rigidbody rb in clone.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
        foreach (ParticleSystem ps in clone.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
        foreach (Renderer r in clone.GetComponentsInChildren<Renderer>(true))
        {
            if (r is SkinnedMeshRenderer skinned)
            {
                skinned.enabled = true;
                skinned.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                skinned.updateWhenOffscreen = true;
            }
            else
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 手上道具：顯示與否由 SyncArmsProps 決定
            }
        }

        // 原本模型和複製品的骨架一一對應（同樣的階層順序）
        Transform[] src = animator.GetComponentsInChildren<Transform>(true);
        Transform[] dst = clone.GetComponentsInChildren<Transform>(true);
        _armsSourceBones.Clear();
        _armsCloneBones.Clear();
        _armsBoneMap.Clear();
        int count = Mathf.Min(src.Length, dst.Length);
        for (int i = 1; i < count; i++)
        {
            _armsSourceBones.Add(src[i]);
            _armsBoneMap[src[i]] = dst[i];
            _armsCloneBones.Add(dst[i]);
            if (src[i] == _modelHead) _armsHead = dst[i];
        }

        // 姿勢複製器（Humanoid 肌肉）＋ 拳頭要彎的手指肌肉
        _srcPose = new HumanPoseHandler(animator.avatar, animator.transform);
        _dstPose = new HumanPoseHandler(animator.avatar, clone.transform);
        _humanPose = new HumanPose();
        _fingerMirror.Clear();
        string[] muscleNames = HumanTrait.MuscleName;
        for (int i = 0; i < muscleNames.Length; i++)
        {
            string m = muscleNames[i];
            if (!m.StartsWith("Right ")) continue;
            if (!(m.Contains("Thumb") || m.Contains("Index") || m.Contains("Middle") || m.Contains("Ring") || m.Contains("Little"))) continue;
            int leftIndex = Array.IndexOf(muscleNames, "Left " + m.Substring(6));
            if (leftIndex >= 0) _fingerMirror.Add(new Vector2Int(i, leftIndex));
        }
        _srcHips = animator.GetBoneTransform(HumanBodyBones.Hips);
        _dstHips = _srcHips != null && _armsBoneMap.TryGetValue(_srcHips, out Transform hips) ? hips : null;

        // 手上道具的複製品
        _handPropsForArms = GetComponent<PlayerHandProps>();
        if (_handPropsForArms != null)
        {
            _armsCigarette = ClonedObject(_handPropsForArms.CigaretteObject);
            _armsPatch = ClonedObject(_handPropsForArms.PatchObject);
            _armsGum = ClonedObject(_handPropsForArms.GumObject);
            _armsSpray = ClonedObject(_handPropsForArms.SprayObject);
        }
        return true;
    }

    private GameObject ClonedObject(GameObject original)
    {
        return original != null && _armsBoneMap.TryGetValue(original.transform, out Transform t) ? t.gameObject : null;
    }

    private void SetArmsVisible(bool visible)
    {
        if (_armsRoot != null && _armsRoot.activeSelf != visible) _armsRoot.SetActive(visible);
    }

    /// <summary>
    /// 開啟或關閉玩家操作。false = 停止移動與視角，並解鎖滑鼠游標（例如開問答 UI、開場演出）；
    /// true = 恢復操作並鎖定游標。關閉時仍有重力，角色不會浮在空中。
    /// </summary>
    public void SetControlEnabled(bool enabled)
    {
        // 舊方法保留給 B、C 現有程式：等於用 "Default" 這個 key 上鎖／解鎖
        SetControlLock(DefaultControlKey, !enabled);
    }

    /// <summary>
    /// 用自己的 key 鎖住或放開全部操作，例如 ("Dialogue", true)。
    /// 鎖住時停止移動與視角並解鎖游標；所有 key 都放開才恢復，不會互相覆蓋。
    /// </summary>
    public void SetControlLock(string key, bool locked)
    {
        if (string.IsNullOrEmpty(key))
        {
            return;
        }

        if (locked)
        {
            _controlLocks.Add(key);
        }
        else
        {
            _controlLocks.Remove(key);
        }
        ApplyCursorState();
    }

    /// <summary>
    /// 只鎖住或放開一種操作（新手教學、QTE 用），例如 (PlayerAction.Move, "Tutorial", true)。
    /// 同一種操作可以被多個 key 鎖住，全部放開才可以用。
    /// </summary>
    public void SetActionLocked(PlayerAction action, string key, bool locked)
    {
        if (string.IsNullOrEmpty(key))
        {
            return;
        }

        if (!_actionLocks.TryGetValue(action, out HashSet<string> keys))
        {
            keys = new HashSet<string>();
            _actionLocks[action] = keys;
        }

        if (locked)
        {
            keys.Add(key);
        }
        else
        {
            keys.Remove(key);
        }
    }

    /// <summary>
    /// 這種操作現在能不能用：整體可以操作（IsControlEnabled），而且這種操作沒被個別鎖住。
    /// C 的背包切換／使用道具前先檢查 PlayerAction.UseItem。
    /// </summary>
    public bool IsActionAllowed(PlayerAction action)
    {
        if (!CanControl)
        {
            return false;
        }

        return !_actionLocks.TryGetValue(action, out HashSet<string> keys) || keys.Count == 0;
    }

    /// <summary>
    /// 把玩家瞬間移動到指定位置與方向（B 的 StoryTeleporter 用）。
    /// CharacterController 啟用時不能直接改 position，這裡會先停用再啟用。
    /// </summary>
    public void TeleportTo(Vector3 position, Quaternion rotation)
    {
        bool wasEnabled = _controller.enabled;
        _controller.enabled = false;

        _yaw = rotation.eulerAngles.y;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, _yaw, 0f));
        _verticalVelocity = 0f;

        _controller.enabled = wasEnabled;
    }

    /// <summary>
    /// 過場動畫用：Main Camera 改成每幀跟著指定的點（位置與旋轉），不再跟著玩家。
    /// 傳 null 等於 ClearCameraOverride()。
    /// </summary>
    public void SetCameraOverride(Transform cameraPoint)
    {
        _cameraOverride = cameraPoint;
        if (_cameraOverride != null) SetArmsVisible(false);
        ApplyBodyVisibility();
    }

    /// <summary>取消過場鏡頭，Main Camera 回到跟著玩家。</summary>
    public void ClearCameraOverride()
    {
        _cameraOverride = null;
        ApplyBodyVisibility();
    }

    /// <summary>
    /// 設定一個速度倍率，例如 ("Gum", 1.5f)、("MaxExposure", 0.7f)。
    /// 同一個 key 再設定會覆蓋舊值；所有倍率相乘。
    /// </summary>
    public void SetSpeedModifier(string key, float multiplier)
    {
        if (string.IsNullOrEmpty(key))
        {
            return;
        }

        _speedModifiers[key] = multiplier;
    }

    /// <summary>移除一個速度倍率。key 不存在時不做任何事。</summary>
    public void RemoveSpeedModifier(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return;
        }

        _speedModifiers.Remove(key);
    }

    private void HandleLook()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || _cameraPivot == null)
        {
            return;
        }

        // 滑鼠位移是「這一幀移動了幾像素」，本身就和幀率無關，不用乘 deltaTime
        Vector2 delta = mouse.delta.ReadValue() * _mouseSensitivity;
        _yaw += delta.x;
        _pitch = Mathf.Clamp(_pitch - delta.y, -_maxLookUp, _maxLookDown);

        // 角色永遠面向鏡頭的水平方向
        transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
    }

    /// <summary>（2026-12-17）滾輪縮放第三人稱鏡頭距離。第三階段滾輪留給道具切換，不縮放；視窗開著時也不縮放。</summary>
    private void HandleZoom()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || _isFirstPerson)
        {
            return;
        }
        if (PhaseManager.Instance != null && PhaseManager.Instance.CurrentPhase == GamePhase.Phase3)
        {
            return;
        }
        if (_gameManager != null && _gameManager.IsInterrupted)
        {
            return;
        }

        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) < 0.01f)
        {
            return;
        }
        // 往前滾 = 拉近，往後滾 = 拉遠
        _targetZoomDistance = Mathf.Clamp(_targetZoomDistance - Mathf.Sign(scroll) * _zoomStep, _minZoomDistance, _maxZoomDistance);
    }

    private void HandleViewToggle()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.vKey.wasPressedThisFrame)
        {
            SetFirstPerson(!_isFirstPerson);
        }
    }

    private void HandleMovement()
    {
        // 角色控制器被其他系統暫時關掉時（例如 B 的傳送）不移動，避免 Unity 印錯誤（I3）
        if (!_controller.enabled)
        {
            _horizontalVelocity = Vector3.zero;
            return;
        }

        Vector2 input = Vector2.zero;
        bool isRunning = false;
        bool jumpPressed = false;

        Keyboard keyboard = Keyboard.current;
        if (CanControl && keyboard != null)
        {
            if (IsActionAllowed(PlayerAction.Move))
            {
                if (keyboard.wKey.isPressed) input.y += 1f;
                if (keyboard.sKey.isPressed) input.y -= 1f;
                if (keyboard.dKey.isPressed) input.x += 1f;
                if (keyboard.aKey.isPressed) input.x -= 1f;
            }
            isRunning = IsActionAllowed(PlayerAction.Run) && keyboard.leftShiftKey.isPressed;
            jumpPressed = IsActionAllowed(PlayerAction.Jump) && keyboard.spaceKey.wasPressedThisFrame;
        }

        // 斜走不會比直走快
        input = Vector2.ClampMagnitude(input, 1f);

        // 角色已經面向鏡頭水平方向，所以用角色自己的前方／右方就是「相對鏡頭」
        Vector3 moveDirection = transform.forward * input.y + transform.right * input.x;
        float speed = _moveSpeed * (isRunning ? _runMultiplier : 1f) * GetSpeedMultiplier();

        bool isGrounded = _controller.isGrounded;
        if (isGrounded && _verticalVelocity < 0f)
        {
            // 給一點向下的力，讓角色穩穩貼地（下坡時不會一跳一跳）
            _verticalVelocity = -2f;
        }

        if (isGrounded && jumpPressed)
        {
            // 物理公式：要跳到高度 h，起跳速度 = √(2gh)
            _verticalVelocity = Mathf.Sqrt(2f * _gravity * _jumpHeight);
            OnJumped?.Invoke();
        }

        _verticalVelocity -= _gravity * Time.deltaTime;

        Vector3 velocity = moveDirection * speed;
        velocity.y = _verticalVelocity;
        _controller.Move(velocity * Time.deltaTime);

        // ANI01：記錄實際移動速度給動畫（只讀出結果，不影響上面的移動）
        Vector3 actual = _controller.velocity;
        _horizontalVelocity = new Vector3(actual.x, 0f, actual.z);

        // 撞到天花板時停止往上
        if ((_controller.collisionFlags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
        {
            _verticalVelocity = 0f;
        }
    }

    private void UpdateCameraPosition()
    {
        if (_camera == null)
        {
            return;
        }

        if (_cameraOverride != null)
        {
            _camera.transform.SetPositionAndRotation(_cameraOverride.position, _cameraOverride.rotation);
            return;
        }

        if (_cameraPivot == null)
        {
            return;
        }

        Vector3 pivotPosition = _cameraPivot.position;
        Quaternion lookRotation = _cameraPivot.rotation;

        if (_isFirstPerson)
        {
            _camera.transform.SetPositionAndRotation(pivotPosition, lookRotation);
            if (_showArmsInFirstPerson && _camera.nearClipPlane > 0.05f)
            {
                _savedNearClip = _camera.nearClipPlane;
                _camera.nearClipPlane = 0.05f; // 手離鏡頭很近，近裁切面太遠會把手切掉
            }
            SetHiddenByCamera(false);
            return;
        }

        if (_savedNearClip > 0f)
        {
            _camera.nearClipPlane = _savedNearClip;
            _savedNearClip = -1f;
        }
        Vector3 origin = pivotPosition + Vector3.up * _thirdPersonHeightOffset;
        Vector3 backward = lookRotation * Vector3.back;
        if (_targetZoomDistance < 0f)
        {
            _targetZoomDistance = Mathf.Clamp(_thirdPersonDistance, _minZoomDistance, _maxZoomDistance);
            _currentZoomDistance = _targetZoomDistance;
        }
        _currentZoomDistance = Mathf.Lerp(_currentZoomDistance, _targetZoomDistance, 1f - Mathf.Exp(-_zoomSmoothSpeed * Time.unscaledDeltaTime));
        float maxDistance = _currentZoomDistance;
        float distance = maxDistance;

        // 從頭部往鏡頭方向射一顆小球，碰到牆就把鏡頭拉到牆前面
        int hitCount = Physics.SphereCastNonAlloc(
            origin, _cameraCollisionRadius, backward, _cameraHits,
            maxDistance, _cameraCollisionMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = _cameraHits[i];

            // 忽略玩家自己的碰撞體
            if (hit.collider.transform.IsChildOf(transform))
            {
                continue;
            }

            // 起點就已經重疊的碰撞體（distance 為 0）：2026-12-17 改成用細射線再量一次，不再直接忽略（以前會讓鏡頭跑到牆後面）
            if (hit.distance <= 0f)
            {
                if (hit.collider.Raycast(new Ray(origin, backward), out RaycastHit rayHit, maxDistance))
                {
                    distance = Mathf.Min(distance, Mathf.Max(0f, rayHit.distance - _cameraCollisionRadius));
                }
                else
                {
                    // 頭部就在碰撞體裡面：鏡頭貼近頭部
                    distance = 0f;
                }
                continue;
            }

            distance = Mathf.Min(distance, hit.distance);
        }

        distance = Mathf.Max(distance, _minCameraDistance);
        _camera.transform.SetPositionAndRotation(origin + backward * distance, lookRotation);

        // 鏡頭太靠近頭部時隱藏自己的模型，避免從身體裡面看到臉
        SetHiddenByCamera(distance < _hideBodyDistance);
    }

    private void SetHiddenByCamera(bool hidden)
    {
        if (_hiddenByCamera == hidden)
        {
            return;
        }
        _hiddenByCamera = hidden;
        ApplyBodyVisibility();
    }

    private void ApplyBodyVisibility()
    {
        // 2026-12-17：第一人稱（手臂模式）時身體「只有影子」：看不到身體，但地上的影子是完整的人（有頭）
        // 過場鏡頭（_cameraOverride != null）時顯示完整玩家身體，讓特寫鏡頭看得到主角本人
        bool shadowOnly = ArmsModeActive;
        bool visible = shadowOnly || _cameraOverride != null || (!_isFirstPerson && !_hiddenByCamera);
        foreach (Renderer bodyRenderer in BodyRenderersForView())
        {
            if (bodyRenderer == null) continue;
            if (!_savedShadowModes.ContainsKey(bodyRenderer)) _savedShadowModes[bodyRenderer] = bodyRenderer.shadowCastingMode;
            bodyRenderer.enabled = visible;
            bodyRenderer.shadowCastingMode = shadowOnly
                ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                : _savedShadowModes[bodyRenderer];
        }
    }

    private IEnumerable<Renderer> BodyRenderersForView()
    {
        if (_bodyRenderers != null)
        {
            foreach (Renderer r in _bodyRenderers) yield return r;
        }
        Animator animator = FindModelAnimator();
        if (animator != null)
        {
            foreach (SkinnedMeshRenderer r in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (_bodyRenderers == null || Array.IndexOf(_bodyRenderers, r) < 0) yield return r;
            }
        }
    }

    /// <summary>還原成完整身體（有影子、看得到），手臂模型藏起來。PlayerController 被關掉時（開場演出等）用。</summary>
    private void RestoreFullBody()
    {
        SetArmsVisible(false);
        foreach (KeyValuePair<Renderer, UnityEngine.Rendering.ShadowCastingMode> pair in _savedShadowModes)
        {
            if (pair.Key != null) pair.Key.shadowCastingMode = pair.Value;
        }
        if (_camera != null && _savedNearClip > 0f)
        {
            _camera.nearClipPlane = _savedNearClip;
            _savedNearClip = -1f;
        }
    }

    private void SetFirstPerson(bool firstPerson)
    {
        _isFirstPerson = firstPerson;
        ApplyBodyVisibility();

        OnViewModeChanged?.Invoke(firstPerson);
    }

    private void OnDisable()
    {
        // ANI01：被其他系統關掉時（例如開場演出）不要留下舊的移動速度，動畫才會回到待機
        _horizontalVelocity = Vector3.zero;
        // 2026-12-17：演出期間鏡頭不在玩家眼睛，身體要完整顯示（不能只剩影子、也不能出現手臂模型）
        RestoreFullBody();
        SubscribeArmsEvents(false);
    }

    private void OnEnable()
    {
        // 2026-12-17：演出結束、重新打開時，依目前視角重新套用（第一人稱 = 身體只剩影子 + 手臂模型）
        ApplyBodyVisibility();
        SubscribeArmsEvents(true);
    }

    private void HandlePauseChanged(bool paused)
    {
        // 暫停狀態和 SetControlEnabled 分開記錄：
        // 例如問答 UI 開著時按暫停再繼續，玩家仍然維持「不能操作、游標解鎖」
        _isPaused = paused;
        ApplyCursorState();
    }

    private void ApplyCursorState()
    {
        bool canControl = CanControl;
        Cursor.lockState = canControl ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !canControl;
    }

    private float GetSpeedMultiplier()
    {
        float multiplier = 1f;
        foreach (float value in _speedModifiers.Values)
        {
            multiplier *= value;
        }

        return multiplier;
    }
}

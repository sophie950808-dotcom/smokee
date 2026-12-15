using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 【只給測試場景 TestScene_A_PlayerAnim 使用】（ANI01–ANI04 第三段）
/// 用按鍵切換玩家動畫，確認每個動作的樣子。角色原地播放（不會真的走動），跳躍時模擬真的離地高度。
/// 不讀 E、Esc、Q；不碰 GameManager、背包或任何遊戲數值。
/// 按鍵：WASD 走、加 Shift 跑；空白鍵 跳；左鍵 揮拳；C 咳嗽；T 吸菸；G 噴霧；按住 F 捏熄連打；
/// K 暈倒、R 站起來；1 貼片、2 口嚼錠、3 噴霧、0 空手；方向鍵 轉動、拉近鏡頭。
/// </summary>
public class PlayerAnimTestDriver : MonoBehaviour
{
    // 動畫參數名稱（和 PlayerAnimationTools 建立的 Animator Controller 相同）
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
    private const string ParamRevive = "Revive";
    private const string ParamHoldingItem = "HoldingItem";

    [Header("參照")]
    [Tooltip("P01 模型的 Animator")]
    [SerializeField] private Animator _animator;
    [Tooltip("手上道具（同一個物件上的 PlayerHandProps）")]
    [SerializeField] private PlayerHandProps _handProps;
    [Tooltip("跳躍時往上移動的模型物件（P01 外觀的根物件）")]
    [SerializeField] private Transform _visualRoot;
    [Tooltip("測試鏡頭")]
    [SerializeField] private Camera _camera;

    [Header("模擬遊戲數值（和 PlayerController、PlayerAttack、PlayerEffects 預設值相同）")]
    [Tooltip("跳躍高度（公尺），PlayerController._jumpHeight")]
    [SerializeField] private float _jumpHeight = 1.2f;
    [Tooltip("重力，PlayerController._gravity")]
    [SerializeField] private float _gravity = 20f;
    [Tooltip("攻擊冷卻（秒），PlayerAttack._cooldown")]
    [SerializeField] private float _punchCooldown = 0.5f;
    [Tooltip("移動參數變化的平滑時間（秒）")]
    [SerializeField] private float _moveDampTime = 0.1f;

    [Header("鏡頭")]
    [Tooltip("鏡頭看向角色的高度（公尺）")]
    [SerializeField] private float _lookHeight = 1f;
    [Tooltip("鏡頭距離（公尺）")]
    [SerializeField] private float _cameraDistance = 3.5f;
    [Tooltip("鏡頭繞角色的角度（度），0 = 從正前方看")]
    [SerializeField] private float _cameraYaw = 20f;

    private float _height;
    private float _verticalVelocity;
    private float _nextPunchTime;

    private void Start()
    {
        if (_animator == null)
        {
            _animator = GetComponentInChildren<Animator>();
        }
        if (_handProps == null)
        {
            _handProps = GetComponent<PlayerHandProps>();
        }
        if (_animator == null || _animator.runtimeAnimatorController == null)
        {
            Debug.LogWarning("[PlayerAnimTestDriver] 找不到 Animator 或沒有指定 Animator Controller。請先執行選單 A - ANI 2。", this);
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard == null || _animator == null)
        {
            return;
        }

        UpdateMove(keyboard);
        UpdateJump(keyboard);
        UpdateActions(keyboard, mouse);
        UpdateHeldItem(keyboard);
        UpdateCamera(keyboard);
    }

    private void UpdateMove(Keyboard keyboard)
    {
        Vector2 input = Vector2.zero;
        if (keyboard.wKey.isPressed) input.y += 1f;
        if (keyboard.sKey.isPressed) input.y -= 1f;
        if (keyboard.dKey.isPressed) input.x += 1f;
        if (keyboard.aKey.isPressed) input.x -= 1f;
        input = Vector2.ClampMagnitude(input, 1f);

        // 走路 = 1、跑步 = 2（和 Animator 的 Blend Tree 位置相同）
        float scale = keyboard.leftShiftKey.isPressed ? 2f : 1f;
        _animator.SetFloat(ParamMoveX, input.x * scale, _moveDampTime, Time.deltaTime);
        _animator.SetFloat(ParamMoveZ, input.y * scale, _moveDampTime, Time.deltaTime);
    }

    private void UpdateJump(Keyboard keyboard)
    {
        bool grounded = _height <= 0f && _verticalVelocity <= 0f;
        if (grounded && keyboard.spaceKey.wasPressedThisFrame)
        {
            // 和 PlayerController 相同的公式：起跳速度 = √(2gh)
            _verticalVelocity = Mathf.Sqrt(2f * _gravity * _jumpHeight);
            _animator.SetTrigger(ParamJump);
        }

        if (_height > 0f || _verticalVelocity > 0f)
        {
            _verticalVelocity -= _gravity * Time.deltaTime;
            _height += _verticalVelocity * Time.deltaTime;
            if (_height <= 0f)
            {
                _height = 0f;
                _verticalVelocity = 0f;
            }
        }

        _animator.SetBool(ParamGrounded, _height <= 0f);
        if (_visualRoot != null)
        {
            _visualRoot.localPosition = new Vector3(0f, _height, 0f);
        }
    }

    private void UpdateActions(Keyboard keyboard, Mouse mouse)
    {
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && Time.time >= _nextPunchTime)
        {
            _nextPunchTime = Time.time + _punchCooldown;
            _animator.SetTrigger(ParamPunch);
        }

        if (keyboard.cKey.wasPressedThisFrame)
        {
            _animator.SetTrigger(ParamCough);
        }

        if (keyboard.tKey.wasPressedThisFrame)
        {
            if (_handProps != null) _handProps.SetCigaretteVisible(true);
            _animator.SetTrigger(ParamSmoke);
        }

        if (keyboard.gKey.wasPressedThisFrame)
        {
            // 遊戲中按 3 會先選中噴霧再使用，所以手上也換成噴霧
            SetHeldItem(ItemType.NicotineSpray);
            _animator.SetTrigger(ParamSpray);
        }

        _animator.SetBool(ParamSnuffing, keyboard.fKey.isPressed);

        if (keyboard.kKey.wasPressedThisFrame)
        {
            _animator.SetTrigger(ParamFaint);
        }

        if (keyboard.rKey.wasPressedThisFrame)
        {
            _animator.SetTrigger(ParamRevive);
            if (_handProps != null) _handProps.SetCigaretteVisible(false);
        }
    }

    private void UpdateHeldItem(Keyboard keyboard)
    {
        if (keyboard.digit1Key.wasPressedThisFrame) SetHeldItem(ItemType.NicotinePatch);
        if (keyboard.digit2Key.wasPressedThisFrame) SetHeldItem(ItemType.NicotineGum);
        if (keyboard.digit3Key.wasPressedThisFrame) SetHeldItem(ItemType.NicotineSpray);
        if (keyboard.digit0Key.wasPressedThisFrame) SetHeldItem(null);
    }

    private void SetHeldItem(ItemType? item)
    {
        if (_handProps != null) _handProps.SetHeldItem(item);
        _animator.SetBool(ParamHoldingItem, item.HasValue);
    }

    private void UpdateCamera(Keyboard keyboard)
    {
        if (_camera == null)
        {
            return;
        }

        if (keyboard.leftArrowKey.isPressed) _cameraYaw -= 90f * Time.deltaTime;
        if (keyboard.rightArrowKey.isPressed) _cameraYaw += 90f * Time.deltaTime;
        if (keyboard.upArrowKey.isPressed) _cameraDistance = Mathf.Max(1f, _cameraDistance - 2f * Time.deltaTime);
        if (keyboard.downArrowKey.isPressed) _cameraDistance = Mathf.Min(8f, _cameraDistance + 2f * Time.deltaTime);

        Vector3 target = transform.position + Vector3.up * _lookHeight;
        Vector3 offset = Quaternion.Euler(-12f, _cameraYaw, 0f) * Vector3.forward * _cameraDistance;
        _camera.transform.position = target + offset;
        _camera.transform.LookAt(target);
    }

    private void OnGUI()
    {
        GUI.Label(new Rect(10, 10, 640, 140),
            "WASD 走（+Shift 跑）｜空白鍵 跳｜左鍵 揮拳｜C 咳嗽｜T 吸菸｜G 噴霧｜按住 F 捏熄\n" +
            "K 暈倒｜R 站起來｜1 貼片｜2 口嚼錠｜3 噴霧｜0 空手｜方向鍵 轉動、拉近鏡頭");
    }
}

using System;
using UnityEngine;

/// <summary>
/// 吸菸室旁的藏寶圖寶箱（新版，不可沿用 C 的舊問答 ChestController）。實作 IInteractable。
/// - 拿到藏寶圖之前寶箱不存在：_visualRoot（模型與碰撞體）隱藏，看不到、碰不到、不能按 E。
/// - 按 E：淨化 &lt; 600 → 提示「路上好像還有還沒消除的煙怪」，之後可以再試；
///   ≥ 600 → 打開 → 給噴霧 → 進入第三階段（順序固定，第三階段快照裡才會有噴霧）。只能打開一次。
/// - 第三階段不是從寶箱進入時（開發者跳關、重新挑戰），寶箱直接顯示為已打開。
/// 腳本掛在根物件、一直啟用（Instance 一直找得到）。規格見 docs/INTERFACES.md 第 13 節。
/// </summary>
public class TreasureChest : MonoBehaviour, IInteractable
{
    /// <summary>場景中唯一的寶箱。</summary>
    public static TreasureChest Instance { get; private set; }

    [Header("引用")]
    [Tooltip("寶箱的模型與碰撞體（放在子物件，不能是這個物件本身）。拿到藏寶圖之前隱藏")]
    [SerializeField] private GameObject _visualRoot;

    [Tooltip("計算互動距離的位置。留空用寶箱本身")]
    [SerializeField] private Transform _interactPoint;

    [Header("規則")]
    [Tooltip("打開寶箱需要的淨化值（整數，600 = 60%）")]
    [SerializeField] private int _requiredUnits = 600;

    [Header("文字")]
    [Tooltip("靠近時的互動提示")]
    [SerializeField] private string _prompt = "按 E 開啟寶箱";

    [Tooltip("淨化不足時的短暫提示")]
    [SerializeField] private string _lockedMessage = "路上好像還有還沒消除的煙怪";

    [Tooltip("淨化不足的提示顯示幾秒")]
    [SerializeField] private float _lockedMessageSeconds = 2.5f;

    private bool _isRevealed = false;
    private bool _isOpened = false;
    private PhaseManager _subscribedPhaseManager;

    /// <summary>寶箱是否已出現（= 拿到藏寶圖）。C 的小地圖用來顯示寶箱。</summary>
    public bool IsRevealed => _isRevealed;

    /// <summary>寶箱是否已經打開。</summary>
    public bool IsOpened => _isOpened;

    /// <summary>寶箱出現時觸發（B 可以播出現特效）。這時 IsOpened 為 true 代表要直接顯示打開的樣子。</summary>
    public event Action OnChestRevealed;

    /// <summary>玩家打開寶箱時觸發（B 開箱動畫、音效）。</summary>
    public event Action OnChestOpened;

    /// <summary>淨化不足、按 E 被擋時觸發。</summary>
    public event Action OnChestLocked;

    /// <summary>HUD 顯示的提示。</summary>
    public string InteractPrompt => _prompt;

    /// <summary>拿到藏寶圖、而且還沒打開時才能互動。</summary>
    public bool CanInteract => _isRevealed && !_isOpened;

    /// <summary>計算互動距離的位置。</summary>
    public Transform InteractPoint => _interactPoint != null ? _interactPoint : transform;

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
            Debug.LogWarning("[TreasureChest] 場景中有超過一個 TreasureChest，請只保留一個。", this);
            return;
        }
        Instance = this;

        // 拿到藏寶圖之前寶箱不存在
        if (_visualRoot == null)
        {
            Debug.LogWarning("[TreasureChest] 沒有設定 _visualRoot，拿到藏寶圖前寶箱不會隱藏。", this);
        }
        else if (_visualRoot == gameObject)
        {
            Debug.LogWarning("[TreasureChest] _visualRoot 不能是寶箱根物件本身，請改成子物件。", this);
            _visualRoot = null;
        }
        else
        {
            _visualRoot.SetActive(false);
        }
    }

    private void Start()
    {
        if (Instance != this)
        {
            return;
        }

        _subscribedPhaseManager = PhaseManager.Instance;
        if (_subscribedPhaseManager == null)
        {
            Debug.LogWarning("[TreasureChest] 場景裡沒有 PhaseManager，寶箱不會出現。", this);
            return;
        }

        _subscribedPhaseManager.OnTreasureMapObtained += Reveal;
        _subscribedPhaseManager.OnPhaseChanged += HandlePhaseChanged;

        // 寶箱比較晚才出現在場景時，補上目前的狀態
        HandlePhaseChanged(_subscribedPhaseManager.CurrentPhase);
        if (_subscribedPhaseManager.HasTreasureMap)
        {
            Reveal();
        }
    }

    private void OnDestroy()
    {
        if (_subscribedPhaseManager != null)
        {
            _subscribedPhaseManager.OnTreasureMapObtained -= Reveal;
            _subscribedPhaseManager.OnPhaseChanged -= HandlePhaseChanged;
        }
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>玩家按 E 時呼叫（PlayerInteractor；開發者按鍵 O 也走這裡）。</summary>
    public void Interact()
    {
        if (!CanInteract)
        {
            return;
        }

        GameManager gameManager = GameManager.Instance;
        PhaseManager phaseManager = PhaseManager.Instance;
        if (gameManager == null || phaseManager == null || gameManager.State != GameState.Playing
            || phaseManager.CurrentPhase != GamePhase.Phase2)
        {
            Debug.LogWarning("[TreasureChest] 只有遊戲進行中的第二階段才能打開寶箱，已忽略。", this);
            return;
        }

        // 一律用整數比較，避免小數誤差
        if (gameManager.PurificationUnits < _requiredUnits)
        {
            TaskHint.ShowToast(_lockedMessage, _lockedMessageSeconds);
            Debug.Log("[TreasureChest] 淨化 " + gameManager.PurificationUnits + " / " + _requiredUnits
                      + "，打不開：" + _lockedMessage, this);
            OnChestLocked?.Invoke();
            return;
        }

        // 先標記已打開，避免任何事件裡又呼叫一次
        _isOpened = true;
        Debug.Log("[TreasureChest] 寶箱打開。", this);
        OnChestOpened?.Invoke();

        // 順序很重要（A27，GDD 6.7）：噴霧加進背包 → 道具取得畫面 → 玩家關掉後才進入第三階段（進入時存快照，裡面會有噴霧）。
        // C19 的畫面還沒接上時，ItemRewards 會立刻呼叫 HandleSprayPresentClosed。
        ItemRewards.Grant(ItemType.NicotineSpray, HandleSprayPresentClosed);
    }

    /// <summary>（A27）噴霧的道具取得畫面關掉後 → 進入第三階段（BOSS 登場）。</summary>
    private void HandleSprayPresentClosed()
    {
        PhaseManager phaseManager = PhaseManager.Instance;
        if (phaseManager == null || phaseManager.CurrentPhase != GamePhase.Phase2)
        {
            // 畫面開著時場景被換掉、或已經用開發者按鍵跳到第三階段
            Debug.Log("[TreasureChest] 道具取得畫面關掉時已經不在第二階段，不再進入第三階段。", this);
            return;
        }

        phaseManager.EnterPhase3();
    }

    /// <summary>拿到藏寶圖：顯示模型與碰撞體。</summary>
    private void Reveal()
    {
        if (_isRevealed)
        {
            return;
        }

        _isRevealed = true;
        if (_visualRoot != null)
        {
            _visualRoot.SetActive(true);
        }
        OnChestRevealed?.Invoke();
    }

    /// <summary>沒有經過寶箱就到第三階段（開發者跳關、重新挑戰）：直接顯示為已打開。</summary>
    private void HandlePhaseChanged(GamePhase phase)
    {
        if (phase != GamePhase.Phase3 || _isOpened)
        {
            return;
        }

        _isOpened = true;
        Reveal();
    }

    private void OnValidate()
    {
        _requiredUnits = Mathf.Clamp(_requiredUnits, 0, GameManager.PurificationMax);
        _lockedMessageSeconds = Mathf.Max(0.5f, _lockedMessageSeconds);
    }
}

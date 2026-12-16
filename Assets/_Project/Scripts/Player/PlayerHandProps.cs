using UnityEngine;

/// <summary>
/// （ANI03／ANI04）玩家手上的道具：在模型的左手、右手骨頭底下建立道具插座（PropSocket_L／PropSocket_R），
/// 放香菸（D01）與三種道具（貼片、口嚼錠、噴霧），平常隱藏，需要時才顯示。
/// - 骨頭用 Animator.GetBoneTransform(HumanBodyBones.LeftHand／RightHand) 取得（不寫死骨頭名稱）。
/// - 插座的位置是「公尺」、角度是「度」，在 Play 中改 Inspector 會立刻看到效果
///   （Play 結束後數值會還原：請先在元件右上角 ⋮ → Copy Component，停止 Play 後 Paste Component Values）。
/// - 找不到 Animator 或模型不是 Humanoid 時什麼都不做、不會出錯（玩家還沒放正式模型時）。
/// - 只有外觀，沒有碰撞體，不影響任何遊戲數值。
/// </summary>
public class PlayerHandProps : MonoBehaviour
{
    [Header("參照")]
    [Tooltip("玩家模型的 Animator（Humanoid）。留空會自動找子物件")]
    [SerializeField] private Animator _animator;

    [Header("道具 Prefab（Assets/_Project/Prefabs/Items/）")]
    [Tooltip("香菸 Item_Cigarette（吸菸動畫用）")]
    [SerializeField] private GameObject _cigarettePrefab;
    [Tooltip("尼古丁貼片 Item_NicotinePatch")]
    [SerializeField] private GameObject _patchPrefab;
    [Tooltip("尼古丁口嚼錠 Item_NicotineGum")]
    [SerializeField] private GameObject _gumPrefab;
    [Tooltip("尼古丁戒菸噴霧 Item_NicotineSpray")]
    [SerializeField] private GameObject _sprayPrefab;

    [Header("哪隻手")]
    [Tooltip("道具（貼片、口嚼錠、噴霧）拿在左手。取消勾選 = 右手")]
    [SerializeField] private bool _itemsInLeftHand = true;
    [Tooltip("香菸拿在右手。取消勾選 = 左手（要和吸菸動畫舉起的那隻手一樣）")]
    [SerializeField] private bool _cigaretteInRightHand = true;

    [Header("左手插座（相對手骨頭；位置單位公尺）")]
    [Tooltip("插座離手骨頭的位置（公尺），骨頭自己的座標軸")]
    [SerializeField] private Vector3 _leftSocketPosition = new Vector3(0f, 0.07f, 0.02f);
    [Tooltip("插座的旋轉角度（度）")]
    [SerializeField] private Vector3 _leftSocketEuler = Vector3.zero;

    [Header("右手插座（相對手骨頭；位置單位公尺）")]
    [Tooltip("插座離手骨頭的位置（公尺），骨頭自己的座標軸")]
    [SerializeField] private Vector3 _rightSocketPosition = new Vector3(0f, 0.07f, 0.02f);
    [Tooltip("插座的旋轉角度（度）")]
    [SerializeField] private Vector3 _rightSocketEuler = Vector3.zero;

    // 預設值是 A 在 TestScene_A_PlayerAnim 用 P01 看著調的（2026-12-15）；換模型（ART01）後可能要重調
    [Header("各道具自己的位置與角度（相對插座；位置單位公尺）")]
    [Tooltip("貼片的位置（公尺）")]
    [SerializeField] private Vector3 _patchPosition = new Vector3(-0.044f, -0.04f, 0.029f);
    [Tooltip("貼片的角度（度）")]
    [SerializeField] private Vector3 _patchEuler = new Vector3(-67.08f, -19.207f, 17.272f);
    [Tooltip("口嚼錠的位置（公尺）")]
    [SerializeField] private Vector3 _gumPosition = new Vector3(0.007f, -0.061f, 0.008f);
    [Tooltip("口嚼錠的角度（度）")]
    [SerializeField] private Vector3 _gumEuler = Vector3.zero;
    [Tooltip("噴霧瓶的位置（公尺）")]
    [SerializeField] private Vector3 _sprayPosition = new Vector3(-0.008f, -0.059f, 0.005f);
    [Tooltip("噴霧瓶的角度（度）")]
    [SerializeField] private Vector3 _sprayEuler = new Vector3(-108.367f, 7.581f, -97.294f);
    [Tooltip("香菸的位置（公尺）")]
    [SerializeField] private Vector3 _cigarettePosition = Vector3.zero;
    [Tooltip("香菸的角度（度）")]
    [SerializeField] private Vector3 _cigaretteEuler = Vector3.zero;

    private Transform _leftHand;
    private Transform _rightHand;
    private Transform _leftSocket;
    private Transform _rightSocket;
    private GameObject _cigarette;
    private GameObject _patch;
    private GameObject _gum;
    private GameObject _spray;
    private ItemType? _heldItem;
    private bool _cigaretteVisible;
    private bool _isReady;
    private bool _hiddenByView;
    private Vector3[] _lastItemOffsets; // 上次套用的道具位置／角度：數值有改才重新套用（不會蓋掉在 Scene 視窗手動轉的結果）

    /// <summary>找到 Humanoid 模型的雙手、插座已建立。false 時所有方法都不做事。</summary>
    public bool IsReady => _isReady;

    /// <summary>目前手上拿的道具（null = 空手）。不包含香菸。</summary>
    public ItemType? HeldItem => _heldItem;

    /// <summary>香菸現在是否顯示在手上。</summary>
    public bool IsCigaretteVisible => _cigaretteVisible;

    /// <summary>（2026-12-17，第一人稱手臂用）道具拿在左手。</summary>
    public bool ItemsInLeftHand => _itemsInLeftHand;
    /// <summary>（2026-12-17，第一人稱手臂用）香菸拿在右手。</summary>
    public bool CigaretteInRightHand => _cigaretteInRightHand;
    /// <summary>（2026-12-17，第一人稱手臂用）手上道具物件（可能是 null）。</summary>
    public GameObject CigaretteObject => _cigarette;
    /// <summary>（2026-12-17）尼古丁貼片物件。</summary>
    public GameObject PatchObject => _patch;
    /// <summary>（2026-12-17）尼古丁口香糖物件。</summary>
    public GameObject GumObject => _gum;
    /// <summary>（2026-12-17）尼古丁噴霧物件。</summary>
    public GameObject SprayObject => _spray;

    /// <summary>噴霧瓶口（Item_NicotineSpray 的 SprayMuzzle）；沒有噴霧瓶時是 null。可給 PlayerEffects 當噴霧特效起點。</summary>
    public Transform SprayMuzzle { get; private set; }

    private void Awake()
    {
        if (_animator == null)
        {
            _animator = GetComponentInChildren<Animator>();
        }

        if (_animator == null || !_animator.isHuman)
        {
            return; // 還沒有正式模型：安靜地不做事
        }

        _leftHand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
        _rightHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
        if (_leftHand == null || _rightHand == null)
        {
            Debug.LogWarning("[PlayerHandProps] 模型找不到左手或右手骨頭，手上道具不會顯示。", this);
            return;
        }

        _leftSocket = CreateSocket("PropSocket_L", _leftHand);
        _rightSocket = CreateSocket("PropSocket_R", _rightHand);

        Transform itemSocket = _itemsInLeftHand ? _leftSocket : _rightSocket;
        Transform cigaretteSocket = _cigaretteInRightHand ? _rightSocket : _leftSocket;
        _cigarette = CreateProp(_cigarettePrefab, cigaretteSocket);
        _patch = CreateProp(_patchPrefab, itemSocket);
        _gum = CreateProp(_gumPrefab, itemSocket);
        _spray = CreateProp(_sprayPrefab, itemSocket);
        if (_spray != null)
        {
            SprayMuzzle = FindChild(_spray.transform, "SprayMuzzle");
        }

        _isReady = true;
        ApplySocketOffsets();
        RefreshVisibility();
    }

    private void LateUpdate()
    {
        // 每幀套用一次，Play 中調整 Inspector 數值可以立刻看到
        if (_isReady)
        {
            ApplySocketOffsets();
            ApplyItemOffsetsIfChanged();
        }
    }

    /// <summary>
    /// 每個道具相對插座的位置與角度。只有 Inspector 數值改變時才套用：
    /// Play 中在 Scene 視窗直接旋轉道具，結果會保留，方便看著調再把數字抄回 Inspector。
    /// </summary>
    private void ApplyItemOffsetsIfChanged()
    {
        Vector3[] current =
        {
            _patchPosition, _patchEuler, _gumPosition, _gumEuler,
            _sprayPosition, _sprayEuler, _cigarettePosition, _cigaretteEuler
        };

        bool changed = _lastItemOffsets == null;
        for (int i = 0; !changed && i < current.Length; i++)
        {
            changed = current[i] != _lastItemOffsets[i];
        }
        if (!changed)
        {
            return;
        }

        _lastItemOffsets = current;
        ApplyItemOffset(_patch, _patchPosition, _patchEuler);
        ApplyItemOffset(_gum, _gumPosition, _gumEuler);
        ApplyItemOffset(_spray, _sprayPosition, _sprayEuler);
        ApplyItemOffset(_cigarette, _cigarettePosition, _cigaretteEuler);
    }

    private static void ApplyItemOffset(GameObject item, Vector3 positionMeters, Vector3 euler)
    {
        if (item == null)
        {
            return;
        }

        // 插座已經抵銷了手骨頭的縮放，所以這裡的位置就是公尺
        item.transform.localPosition = positionMeters;
        item.transform.localRotation = Quaternion.Euler(euler);
    }

    /// <summary>設定手上拿的道具（null = 空手）。只換外觀，不影響背包與道具效果。</summary>
    public void SetHeldItem(ItemType? item)
    {
        _heldItem = item;
        RefreshVisibility();
    }

    /// <summary>顯示或隱藏手上的香菸（吸菸動畫用）。</summary>
    public void SetCigaretteVisible(bool visible)
    {
        _cigaretteVisible = visible;
        RefreshVisibility();
    }

    /// <summary>（第一人稱用）true = 手上所有道具一起隱藏（身體被藏起來時，道具不會浮在鏡頭前）。</summary>
    public void SetHiddenByView(bool hidden)
    {
        if (_hiddenByView == hidden)
        {
            return;
        }

        _hiddenByView = hidden;
        RefreshVisibility();
    }

    /// <summary>手上的香菸掉到地上變成菸蒂（用 HeldCigarette 的掉落演出）。之後不會再顯示香菸。</summary>
    public void DropCigarette()
    {
        if (_cigarette == null)
        {
            return;
        }

        GameObject cigarette = _cigarette;
        _cigarette = null;
        _cigaretteVisible = false;
        if (!cigarette.activeSelf)
        {
            Destroy(cigarette); // 沒拿在手上：直接移除
            return;
        }

        HeldCigarette held = cigarette.GetComponent<HeldCigarette>();
        if (held != null)
        {
            held.Drop();
        }
        else
        {
            Destroy(cigarette);
        }
    }

    private void RefreshVisibility()
    {
        if (!_isReady)
        {
            return;
        }

        bool show = !_hiddenByView;
        SetActive(_cigarette, show && _cigaretteVisible);
        SetActive(_patch, show && _heldItem == ItemType.NicotinePatch);
        SetActive(_gum, show && _heldItem == ItemType.NicotineGum);
        SetActive(_spray, show && _heldItem == ItemType.NicotineSpray);
    }

    private void ApplySocketOffsets()
    {
        ApplyOffset(_leftSocket, _leftHand, _leftSocketPosition, _leftSocketEuler);
        ApplyOffset(_rightSocket, _rightHand, _rightSocketPosition, _rightSocketEuler);
    }

    /// <summary>
    /// 手骨頭可能帶有縮放（模型縮小 0.84、FBX 單位換算），所以插座反向抵銷縮放：
    /// 道具維持原本的大小，位置數值也一律是公尺。
    /// </summary>
    private static void ApplyOffset(Transform socket, Transform hand, Vector3 positionMeters, Vector3 euler)
    {
        if (socket == null || hand == null)
        {
            return;
        }

        float scale = Mathf.Max(0.0001f, hand.lossyScale.x);
        socket.localPosition = positionMeters / scale;
        socket.localRotation = Quaternion.Euler(euler);
        socket.localScale = Vector3.one / scale;
    }

    private static Transform CreateSocket(string socketName, Transform hand)
    {
        Transform existing = hand.Find(socketName);
        if (existing != null)
        {
            return existing;
        }

        GameObject socket = new GameObject(socketName);
        socket.transform.SetParent(hand, false);
        return socket.transform;
    }

    private static GameObject CreateProp(GameObject prefab, Transform socket)
    {
        if (prefab == null || socket == null)
        {
            return null;
        }

        GameObject prop = Instantiate(prefab, socket, false);
        prop.name = prefab.name;
        prop.transform.localPosition = Vector3.zero;
        prop.transform.localRotation = Quaternion.identity;
        prop.SetActive(false);

        // 只要外觀：如果道具 Prefab 之後加了碰撞體，這裡關掉，避免擋到玩家或互動判定
        foreach (Collider collider in prop.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
        }

        return prop;
    }

    private static Transform FindChild(Transform root, string childName)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == childName)
            {
                return child;
            }
        }

        return null;
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active)
        {
            target.SetActive(active);
        }
    }
}

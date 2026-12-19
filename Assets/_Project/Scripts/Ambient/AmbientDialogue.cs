using System;
using System.Collections;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 掛在每位路人／NPC 身上的環境對話元件（B25，INTERFACES.md 第 30 節）。
/// 玩家走近 3 公尺內延遲 0.2–0.6 秒觸發氣泡、顯示 4 秒後進入 15–30 秒冷卻；
/// 離開 4 公尺或進入劇情／對話／小互動時自動隱藏。
/// 自動支援 C27 的 AmbientDialogueBubble Prefab；未設定時使用內建暫代頭頂氣泡。
/// </summary>
public class AmbientDialogue : MonoBehaviour
{
    [Header("NPC 類型與氣泡位置")]
    [SerializeField] private AmbientNpcType _npcType = AmbientNpcType.Passerby;

    [Tooltip("氣泡顯示在 NPC 頭頂的高度偏移")]
    [SerializeField] private Vector3 _bubbleOffset = new Vector3(0f, 2.3f, 0f);

    [Tooltip("個別觸發距離覆寫（0 = 使用 Manager 預設 3 公尺）")]
    [SerializeField] private float _triggerRadiusOverride = 0f;

    private enum BubbleState { Idle, PendingDelay, Showing, WaitingForLeave }

    private BubbleState _state = BubbleState.Idle;
    private float _stateTimer = 0f;

    // C27 外部氣泡實例（透過反射呼叫，C27 未合併前也能正常編譯）
    private GameObject _externalBubbleGo;
    private MonoBehaviour _externalBubbleComp;
    private MethodInfo _externalShowMethod;
    private MethodInfo _externalHideMethod;

    // 內建暫代頭頂氣泡（C27 尚未設定 Prefab 時使用）
    private GameObject _fallbackRoot;
    private RectTransform _fallbackCanvasRect;
    private RectTransform _fallbackPanelRect;
    private CanvasGroup _fallbackGroup;
    private TMP_Text _fallbackText;
    private Coroutine _fallbackRoutine;

    public AmbientNpcType NpcType
    {
        get => _npcType;
        set => _npcType = value;
    }

    public Vector3 BubbleOffset
    {
        get => _bubbleOffset;
        set => _bubbleOffset = value;
    }

    private void Awake()
    {
        // B26 街道環境 NPC 自動補掛走路／待機動作（提示型站原地轉頭看玩家，其餘 6 位小範圍散步）
        if (transform.parent != null && transform.parent.name == "AmbientNPCs_B26" && GetComponent<AmbientNpcWanderAndIdle>() == null)
        {
            var mover = gameObject.AddComponent<AmbientNpcWanderAndIdle>();
            mover.canWander = _npcType != AmbientNpcType.Hint;
        }
    }

    private void OnDisable()
    {
        ForceHide();
    }

    private void OnDestroy()
    {
        ForceHide();
        if (_fallbackRoot != null) Destroy(_fallbackRoot);
        if (_externalBubbleGo != null) Destroy(_externalBubbleGo);
    }

    private void Update()
    {
        AmbientDialogueManager manager = AmbientDialogueManager.Instance;
        if (manager == null) return;

        Transform player = manager.GetPlayerTransform();
        if (player == null) return;

        float dist = HorizontalDistance(transform.position, player.position);
        float triggerRadius = _triggerRadiusOverride > 0f ? _triggerRadiusOverride : manager.TriggerRadius;
        float leaveRadius = Mathf.Max(triggerRadius + 0.5f, manager.LeaveRadius);
        float renderDist = manager.RenderDistance;

        if (Time.time < _suppressedUntil) return;

        switch (_state)
        {
            case BubbleState.WaitingForLeave:
                // 顯示完 6 秒淡出後不自動跳下一句；只要玩家走出離開範圍就立刻歸零，再次靠近立刻重新觸發
                if (dist > leaveRadius)
                {
                    _state = BubbleState.Idle;
                }
                break;

            case BubbleState.Idle:
                if (dist <= triggerRadius && manager.CanStartNewBubble(this))
                {
                    _state = BubbleState.PendingDelay;
                    _stateTimer = manager.GetRandomTriggerDelay();
                }
                break;

            case BubbleState.PendingDelay:
                if (dist > leaveRadius || !manager.CanStartNewBubble(this))
                {
                    _state = BubbleState.Idle;
                    break;
                }
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f)
                {
                    if (manager.TryRequestDialogue(this, _npcType, out AmbientDialogueEntry entry))
                    {
                        ShowBubble(entry.Text, manager);
                    }
                    else
                    {
                        _state = BubbleState.Idle;
                    }
                }
                break;

            case BubbleState.Showing:
                if (dist > leaveRadius || dist > renderDist)
                {
                    // 走出範圍立刻隱藏並回到 Idle，再次靠近可立刻觸發
                    HideBubbleVisuals();
                    manager.NotifyBubbleHidden(this);
                    _state = BubbleState.Idle;
                }
                else if (!manager.IsAmbientAllowed())
                {
                    HideBubbleVisuals();
                    manager.NotifyBubbleHidden(this);
                    _state = BubbleState.Idle;
                }
                break;
        }
    }

    private void LateUpdate()
    {
        if (_fallbackRoot != null && _fallbackRoot.activeSelf && _fallbackPanelRect != null)
        {
            UpdateFallbackScreenPosition();
        }
        // 【A 修改 B 的檔案，2026-12-17】氣泡跑掉：原本固定在 NPC 底下 (0, 2.3, 0)，會跟著 NPC 的縮放（身高平衡、
        // 呼吸起伏）和轉身一起動，矮的人氣泡太高、高的人插進頭裡。改成每幀放在頭頂骨頭上方固定距離（世界座標）
        if (_externalBubbleGo != null && _externalBubbleGo.activeInHierarchy)
        {
            if (!_headSearched)
            {
                _headSearched = true;
                _headBone = TargetMarker.FindHeadBone(transform);
            }
            Vector3 top = _headBone != null
                ? TargetMarker.HeadTop(_headBone) + Vector3.up * 0.25f
                : transform.position + Vector3.up * _bubbleOffset.y;
            _externalBubbleGo.transform.position = top;
        }
    }

    private float _suppressedUntil = -1f;

    /// <summary>【A 新增，2026-12-20】被玩家打到、正在喊痛時：立刻收起環境台詞，seconds 秒內不說話，兩個氣泡才不會疊在一起。</summary>
    public void SuppressFor(float seconds)
    {
        ForceHide();
        if (_externalBubbleGo != null) _externalBubbleGo.SetActive(false); // 不等淡出
        _suppressedUntil = Time.time + seconds;
    }

    private Transform _headBone;
    private bool _headSearched;

    /// <summary>由 AmbientDialogueManager 在中斷／劇情／小互動開始時強制隱藏氣泡。</summary>
    public void ForceHide()
    {
        if (_state == BubbleState.Showing || _state == BubbleState.PendingDelay)
        {
            AmbientDialogueManager manager = AmbientDialogueManager.Instance;
            HideBubbleVisuals();
            if (manager != null)
            {
                manager.NotifyBubbleHidden(this);
            }
            _state = BubbleState.Idle;
        }
    }

    private void ShowBubble(string text, AmbientDialogueManager manager)
    {
        _state = BubbleState.Showing;

        // 1. 若已設定 C27 的 AmbientDialogueBubble Prefab，優先透過反射呼叫
        if (manager.BubblePrefab != null && TryShowExternalBubble(text, manager))
        {
            return;
        }

        // 2. 否則使用內建暫代頭頂氣泡（淡入 0.2s → 顯示 6s → 淡出 0.3s）
        EnsureFallbackBubble(manager.FallbackFont);
        if (_fallbackRoutine != null) StopCoroutine(_fallbackRoutine);
        _fallbackRoutine = StartCoroutine(FallbackBubbleRoutine(text, manager));
    }

    private void FinishDisplayAndWaitLeave(AmbientDialogueManager manager)
    {
        HideBubbleVisuals();
        if (manager != null)
        {
            manager.NotifyBubbleHidden(this);
        }
        _state = BubbleState.WaitingForLeave;
    }

    private void HideBubbleVisuals()
    {
        if (_externalBubbleComp != null && _externalHideMethod != null)
        {
            try { _externalHideMethod.Invoke(_externalBubbleComp, null); } catch { }
        }

        if (_fallbackRoutine != null)
        {
            StopCoroutine(_fallbackRoutine);
            _fallbackRoutine = null;
        }
        if (_fallbackRoot != null)
        {
            _fallbackRoot.SetActive(false);
        }
    }

    private bool TryShowExternalBubble(string text, AmbientDialogueManager manager)
    {
        if (_externalBubbleGo == null)
        {
            _externalBubbleGo = Instantiate(manager.BubblePrefab, transform);
            _externalBubbleGo.transform.localPosition = _bubbleOffset;
            _externalBubbleGo.transform.localRotation = Quaternion.identity;

            foreach (MonoBehaviour mb in _externalBubbleGo.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                Type t = mb.GetType();
                if (t.Name != "AmbientDialogueBubble") continue;

                _externalBubbleComp = mb;
                _externalShowMethod = t.GetMethod("Show", BindingFlags.Public | BindingFlags.Instance, null,
                    new[] { typeof(string), typeof(float), typeof(Action) }, null);
                _externalHideMethod = t.GetMethod("Hide", BindingFlags.Public | BindingFlags.Instance, null,
                    Type.EmptyTypes, null);
                break;
            }
        }

        if (_externalBubbleComp == null || _externalShowMethod == null)
        {
            return false;
        }

        _externalBubbleGo.SetActive(true);
        Action onHidden = () =>
        {
            if (_state == BubbleState.Showing)
            {
                FinishDisplayAndWaitLeave(AmbientDialogueManager.Instance);
            }
        };

        try
        {
            _externalShowMethod.Invoke(_externalBubbleComp, new object[] { text, manager.DisplayDuration, onHidden });
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void EnsureFallbackBubble(TMP_FontAsset font)
    {
        if (_fallbackRoot != null) return;

        _fallbackRoot = new GameObject("AmbientBubbleFallback_" + gameObject.name);
        Canvas canvas = _fallbackRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 115;

        CanvasScaler scaler = _fallbackRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _fallbackCanvasRect = _fallbackRoot.GetComponent<RectTransform>();

        GameObject panel = new GameObject("BubbleBg", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
        panel.transform.SetParent(_fallbackRoot.transform, false);
        _fallbackPanelRect = panel.GetComponent<RectTransform>();
        _fallbackPanelRect.sizeDelta = new Vector2(360f, 76f);

        Image bg = panel.GetComponent<Image>();
        bg.color = new Color(0.08f, 0.12f, 0.16f, 0.88f);
        bg.raycastTarget = false;

        _fallbackGroup = panel.GetComponent<CanvasGroup>();
        _fallbackGroup.alpha = 0f;
        _fallbackGroup.blocksRaycasts = false;
        _fallbackGroup.interactable = false;

        GameObject textGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(panel.transform, false);
        RectTransform trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(16f, 8f);
        trt.offsetMax = new Vector2(-16f, -8f);

        TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 22f;
        tmp.color = Color.white;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        _fallbackText = tmp;

        _fallbackRoot.SetActive(false);
    }

    private IEnumerator FallbackBubbleRoutine(string text, AmbientDialogueManager manager)
    {
        _fallbackText.text = text;
        _fallbackRoot.SetActive(true);
        UpdateFallbackScreenPosition();

        float fadeIn = Mathf.Max(0.01f, manager.FadeInSeconds);
        float hold = Mathf.Max(0.1f, manager.DisplayDuration);
        float fadeOut = Mathf.Max(0.01f, manager.FadeOutSeconds);

        float t = 0f;
        while (t < fadeIn)
        {
            t += Time.deltaTime;
            _fallbackGroup.alpha = Mathf.Clamp01(t / fadeIn);
            yield return null;
        }
        _fallbackGroup.alpha = 1f;

        float elapsed = 0f;
        while (elapsed < hold)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        t = 0f;
        while (t < fadeOut)
        {
            t += Time.deltaTime;
            _fallbackGroup.alpha = 1f - Mathf.Clamp01(t / fadeOut);
            yield return null;
        }

        _fallbackGroup.alpha = 0f;
        _fallbackRoot.SetActive(false);
        _fallbackRoutine = null;
        FinishDisplayAndWaitLeave(manager);
    }

    private void UpdateFallbackScreenPosition()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            _fallbackPanelRect.gameObject.SetActive(false);
            return;
        }

        Vector3 screen = cam.WorldToScreenPoint(transform.position + _bubbleOffset);
        bool inFront = screen.z > 0f;
        _fallbackPanelRect.gameObject.SetActive(inFront);
        if (inFront)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_fallbackCanvasRect, screen, null, out Vector2 local);
            _fallbackPanelRect.anchoredPosition = local;
        }
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}

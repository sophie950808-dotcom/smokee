using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 通用對話播放器；不保存故事流程，也不直接修改游標。
/// （I3，A 依組長決定修改）只用滑鼠左鍵翻下一句；對話中只鎖移動等操作，可以轉視角、游標保持鎖定；
/// 有說話者時在對話框左上角顯示大頭貼（旁白不顯示）。
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class DialogueUI : MonoBehaviour
{
    [Header("可替換的 UI 元件")]
    [Tooltip("只有這個子物件會在對話結束時隱藏；根物件須保持啟用。")]
    [SerializeField] private GameObject _dialoguePanel;
    [Tooltip("角色名稱文字；旁白時隱藏。")]
    [SerializeField] private TMP_Text _speakerText;
    [Tooltip("當前一句的台詞文字。")]
    [SerializeField] private TMP_Text _dialogueText;

    [Header("大頭貼（I3）")]
    [Tooltip("對話框左上角的大頭貼；旁白時隱藏。留空 = 不顯示大頭貼。")]
    [SerializeField] private Image _portraitImage;
    [Tooltip("台詞沒有設定大頭貼時，用這個顏色的方塊代替。")]
    [SerializeField] private Color _portraitPlaceholderColor = new Color(0.55f, 0.55f, 0.55f, 1f);

    private const string LockKey = "Dialogue";
    // I3：對話中鎖住的操作（轉視角、切換視角不鎖；逐項鎖住所以游標保持鎖定）
    private static readonly PlayerAction[] LockedActions =
    {
        PlayerAction.Move, PlayerAction.Jump, PlayerAction.Run,
        PlayerAction.Attack, PlayerAction.Interact, PlayerAction.UseItem,
    };
    private DialogueLine[] _lines;
    private int _index;
    private int _shownFrame;
    private int _advancedFrame = -1;
    private Action _onFinished;
    private PlayerController _lockedPlayer;
    private GameManager _lockedManager;
    private bool _releasePending;

    /// <summary>場景中唯一的對話播放器。</summary>
    public static DialogueUI Instance { get; private set; }
    /// <summary>目前是否正在顯示對話。</summary>
    public bool IsShowing { get; private set; }
    /// <summary>目前這一句的說話者名稱（供 B 組對話眼神對望與講話動作使用）。</summary>
    public string CurrentSpeaker => IsShowing && _lines != null && _index >= 0 && _index < _lines.Length ? _lines[_index].Speaker : string.Empty;
    /// <summary>開始播放非空對話後通知。</summary>
    public event Action OnDialogueStarted;
    /// <summary>全部播放完、隱藏面板後通知。</summary>
    public event Action OnDialogueFinished;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        if (Instance && Instance != this)
        {
            Debug.LogError("DialogueUI：場景只允許一個對話播放器。", this);
            enabled = false;
            return;
        }
        Instance = this;
        ApplyPaperLayout();
        if (_dialoguePanel) _dialoguePanel.SetActive(false);
    }

    /// <summary>播放一組角色台詞；完成後回呼一次。空資料立即完成。</summary>
    public void Show(IReadOnlyList<DialogueLine> lines, Action onFinished)
    {
        if (!isActiveAndEnabled || Instance != this)
            throw new InvalidOperationException("DialogueUI 必須啟用且為場景中的唯一實例。");
        if (IsShowing)
            throw new InvalidOperationException("請等目前對話完成後再 Show，避免覆蓋尚未完成的回呼。");
        if (!_dialoguePanel || _dialoguePanel == gameObject || !_speakerText || !_dialogueText)
            throw new InvalidOperationException("DialogueUI 的子面板、角色名稱或台詞引用尚未正確設定。");

        if (lines == null || lines.Count == 0)
        {
            onFinished?.Invoke();
            return;
        }
        // 右鍵回看：距離上一段對話結束太久就清掉紀錄
        if (Time.unscaledTime - _lastHiddenTime > HistoryResetSeconds) _history.Clear();
        _reviewOffset = 0;
        _lines = new DialogueLine[lines.Count];
        for (int i = 0; i < lines.Count; i++) _lines[i] = lines[i];
        _onFinished = onFinished;
        _index = 0;
        _shownFrame = Time.frameCount;
        _releasePending = false;
        _lockedPlayer = _lockedPlayer ? _lockedPlayer : FindFirstObjectByType<PlayerController>();
        _lockedManager = _lockedManager ? _lockedManager : GameManager.Instance;
        SetPlayerLocks(true);
        if (_lockedManager) _lockedManager.SetTimerPaused(LockKey, true);
        IsShowing = true;
        DisplayLine();
        _dialoguePanel.SetActive(true);
        OnDialogueStarted?.Invoke();
    }

    /// <summary>使用資料檔播放對話；正式資料可於 C11 補入。</summary>
    public void Show(DialogueData data, Action onFinished)
    {
        Show(data ? data.Lines : null, onFinished);
    }

    private void Update()
    {
        if (!IsShowing || Time.timeScale == 0 || Time.frameCount == _shownFrame
            || Time.frameCount == _advancedFrame) return;
        // 唯一的輸入入口：不再同時訂閱 Button.onClick。（I3：只用滑鼠左鍵，空白鍵不翻頁）
        bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        if (click)
        {
            // 正在回看上一句時，左鍵先往回走到目前這句，不會跳過
            if (_reviewOffset > 0) { _advancedFrame = Time.frameCount; _reviewOffset--; ShowHistoryLine(); return; }
            Advance();
            return;
        }
        // 2026-12-17（A 修改）：滑鼠右鍵回到上一句。
        // 改成「回看紀錄」：故事常把一段對話拆成好幾次 Show（每段、甚至每句分開送），原本只能在同一次 Show 裡回上一句，
        // 所以開場、故事很多地方按右鍵沒反應。現在記住最近顯示過的台詞，右鍵一路往回看（只是顯示，不會重播流程），左鍵再走回來。
        bool back = Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
        if (back && _reviewOffset < _history.Count - 1)
        {
            _advancedFrame = Time.frameCount;
            _reviewOffset++;
            ShowHistoryLine();
        }
    }

    // ───── 2026-12-17（A 新增）：右鍵回看紀錄 ─────
    private const int HistoryMax = 40;
    private const float HistoryResetSeconds = 8f; // 兩段對話中間隔太久（換了別的劇情）就不接著回看
    private readonly System.Collections.Generic.List<DialogueLine> _history = new System.Collections.Generic.List<DialogueLine>();
    private int _reviewOffset;
    private float _lastHiddenTime = -999f;

    private void PushHistory(DialogueLine line)
    {
        _history.Add(line);
        if (_history.Count > HistoryMax) _history.RemoveAt(0);
    }

    /// <summary>顯示紀錄裡的某一句（_reviewOffset = 0 是目前這句）。只換畫面上的字與頭像，不觸發音效或流程。</summary>
    private void ShowHistoryLine()
    {
        int i = _history.Count - 1 - _reviewOffset;
        if (i < 0 || i >= _history.Count) return;
        if (TryGetComponent<UDialogueBabble>(out var babble)) babble.Stop();
        ApplyLineVisual(_history[i]);
    }

    private void Advance()
    {
        if (TryGetComponent<UDialogueBabble>(out var babble)) babble.Stop();
        _advancedFrame = Time.frameCount;
        if (++_index < _lines.Length)
        {
            DisplayLine();
            return;
        }
        Action callback = _onFinished;
        _onFinished = null;
        _lines = null;
        IsShowing = false;
        _lastHiddenTime = Time.unscaledTime;
        _reviewOffset = 0;
        _dialoguePanel.SetActive(false);
        _releasePending = true;
        // 先清理再通知，讓回呼可安全地 Show 下一組。
        try { OnDialogueFinished?.Invoke(); }
        finally { callback?.Invoke(); }
    }

    private void DisplayLine()
    {
        DialogueLine line = _lines[_index];
        PushHistory(line);
        _reviewOffset = 0;
        _speakerText.text = UStoryNames.Display(line.Speaker);
        if((_speakerText.text=="胡奶奶"||line.Speaker=="老奶奶")&&!string.IsNullOrEmpty(line.Text)&&line.Text.Contains("咳"))StoryAudioPlayer.Instance?.PlayCough();
        ApplyLineVisual(line);
        if (Application.isPlaying) UDialogueBabble.Attach(gameObject).Play(line.Speaker, line.Text);
    }

    /// <summary>（2026-12-17 A 拆出）把一句台詞畫到對話框上（名字、內容、頭像、版面）。</summary>
    private void ApplyLineVisual(DialogueLine line)
    {
        _speakerText.text = UStoryNames.Display(line.Speaker);
        _speakerText.gameObject.SetActive(!string.IsNullOrEmpty(line.Speaker));
        _dialogueText.text = line.Text ?? string.Empty;

        // I3：有說話者才顯示大頭貼；沒有圖片時用代替色方塊
        if (_portraitImage)
        {
            bool hasSpeaker = !string.IsNullOrEmpty(line.Speaker);
            _portraitImage.gameObject.SetActive(hasSpeaker);
            Sprite face=line.Portrait?line.Portrait:UArtPortraitCatalog.Resolve(line.Speaker);
            _portraitImage.sprite=face;_portraitImage.preserveAspect=true;
            _portraitImage.color=Color.white;_portraitImage.gameObject.SetActive(hasSpeaker&&face);
        }
        ApplyPaperLayout();
    }

    /// <summary>正式對話只佔畫面下方，保留上方遊戲畫面與角色。</summary>
    public void ApplyPaperLayout()
    {
        if(!_dialoguePanel)return;var panel=_dialoguePanel.transform as RectTransform;if(!panel)return;
        const float width=1320;bool hasName=_speakerText&&!string.IsNullOrWhiteSpace(_speakerText.text);bool hasFace=_portraitImage&&(_portraitImage.sprite||!Application.isPlaying);
        float left=hasFace?-width/2+158:-width/2+32,bodyWidth=width/2-32-left;
        float bodyHeight=48;if(_dialogueText){_dialogueText.fontSize=30;_dialogueText.enableAutoSizing=false;_dialogueText.margin=Vector4.zero;bodyHeight=Mathf.Clamp(_dialogueText.GetPreferredValues(_dialogueText.text,bodyWidth,Mathf.Infinity).y+8,44,216);}
        float height=Mathf.Clamp(bodyHeight+(hasName?108:76),160,324);
        panel.anchorMin=panel.anchorMax=new Vector2(.5f,0);panel.pivot=new Vector2(.5f,0);panel.sizeDelta=new Vector2(width,height);panel.anchoredPosition=new Vector2(0,32);
        var background=panel.GetComponent<Image>();if(background){background.sprite=UArtTheme.Art("flat-panel");background.type=Image.Type.Sliced;background.color=new Color(1,1,1,.78f);}
        void Place(RectTransform r,Vector2 size,Vector2 pos){r.SetParent(panel,false);r.localScale=Vector3.one;r.localRotation=Quaternion.identity;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.sizeDelta=size;r.anchoredPosition=pos;}
        foreach(Image image in panel.GetComponentsInChildren<Image>(true))if(image!=background&&image!=_portraitImage)image.enabled=false;
        if(_portraitImage)Place(_portraitImage.rectTransform,new Vector2(112,112),new Vector2(-width/2+82,8));
        float center=left+bodyWidth/2,top=height/2-(hasName?62:24);
        if(_speakerText){Place(_speakerText.rectTransform,new Vector2(bodyWidth,38),new Vector2(center,height/2-28));_speakerText.alignment=TextAlignmentOptions.Left;_speakerText.color=UArtTheme.Ink;_speakerText.fontSize=26;_speakerText.enableAutoSizing=false;}
        if(_dialogueText){Place(_dialogueText.rectTransform,new Vector2(bodyWidth,bodyHeight),new Vector2(center,top-bodyHeight/2));_dialogueText.alignment=TextAlignmentOptions.TopLeft;_dialogueText.color=UArtTheme.Ink;_dialogueText.fontSize=30;_dialogueText.lineSpacing=3;_dialogueText.enableAutoSizing=true;_dialogueText.fontSizeMax=30;_dialogueText.fontSizeMin=26;_dialogueText.margin=Vector4.zero;}
        foreach(TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(true))if(text!=_speakerText&&text!=_dialogueText&&!text.GetComponentInParent<Button>())
        {Place(text.rectTransform,new Vector2(bodyWidth,40),new Vector2(center,-height/2+25));text.text="左鍵：下一句　右鍵：上一句";text.alignment=TextAlignmentOptions.Right;text.fontSize=22;text.enableAutoSizing=false;text.overflowMode=TextOverflowModes.Overflow;text.color=UArtTheme.Ink;text.margin=new Vector4(0,2,8,2);text.gameObject.SetActive(true);}

    }

    // I3：逐項鎖住／放開玩家操作（不用 SetControlLock，避免解鎖游標、鎖住轉視角）
    private void SetPlayerLocks(bool locked)
    {
        if (!_lockedPlayer) return;
        foreach (PlayerAction action in LockedActions)
            _lockedPlayer.SetActionLocked(action, LockKey, locked);
    }

    private void LateUpdate()
    {
        // 保留控制鎖至本幀所有 Update 完成，避免最後一次翻頁也變成攻擊或跳躍。
        if (_releasePending && !IsShowing) ReleaseLocks();
    }

    private void ReleaseLocks()
    {
        SetPlayerLocks(false);
        if (_lockedManager) _lockedManager.SetTimerPaused(LockKey, false);
        _lockedPlayer = null;
        _lockedManager = null;
        _releasePending = false;
    }

    private void OnDisable()
    {
        if (TryGetComponent<UDialogueBabble>(out var babble)) babble.Stop();
        // 被移除或停用代表中止，不把未播放完畢誤報為完成。
        IsShowing = false;
        _onFinished = null;
        _lines = null;
        if (_dialoguePanel) _dialoguePanel.SetActive(false);
        ReleaseLocks();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}

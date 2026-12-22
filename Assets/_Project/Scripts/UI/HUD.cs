using TMPro;
using UnityEngine.UI;
using UnityEngine;

/// <summary>顯示玩家血量、第一階段起的用時與淨化進度。</summary>
public class HUD : MonoBehaviour
{
    [Header("場景資料")]
    [Tooltip("拖入場景中的玩家血量元件。")]
    [SerializeField] private PlayerHealth _playerHealth;
    [Tooltip("拖入玩家身上的互動元件。留空會自動在場景裡找。")]          // [I1 整合]
    [SerializeField] private PlayerInteractor _playerInteractor;

    [Header("介面文字")]
    [Tooltip("顯示目前血量與最大血量。")]
    [SerializeField] private TMP_Text _hpText;
    [Tooltip("以分、秒顯示第一階段開始後的核心用時；開場與教學顯示零。")]
    [SerializeField] private TMP_Text _timeText;
    [Tooltip("顯示目前淨化百分比與目標。")]
    [SerializeField] private TMP_Text _progressText;
    [Tooltip("顯示互動提示，例如「按 E 開啟寶箱」。沒有可互動物件時隱藏。")]  // [I1 整合]
    [SerializeField] private TMP_Text _interactPromptText;

    [Tooltip("顯示 TaskHint 提供的目前任務；空文字時隱藏。")]
    [SerializeField] private TMP_Text _taskText;
    [Tooltip("顯示短暫提示，包含 B12 拒絕警示；不覆蓋持續任務。")]
    [SerializeField] private TMP_Text _toastText;

    [SerializeField] private Image _artHpFill,_artProgressFill;
    [SerializeField] private UHealthHearts _heartHealth;
    private void Awake(){ApplyLightLayout();}
    /// <summary>物品欄上方愛心、右上計時與右側城市乾淨度水瓶，保留原有核心資料接線。</summary>
    public void ApplyLightLayout()
    {
        var canvas=GetComponentInChildren<Canvas>(true);if(!canvas)canvas=GetComponentInParent<Canvas>();if(!canvas)return;
        var parent=canvas.transform;
        foreach(Image image in GetComponentsInChildren<Image>(true))if(!image.name.StartsWith("UArtHUD"))image.enabled=false;
        foreach(var text in GetComponentsInChildren<TMP_Text>(true))if(text!=_hpText&&text!=_timeText&&text!=_progressText&&text!=_taskText&&text!=_toastText&&text!=_interactPromptText&&!text.name.StartsWith("UArtTextShadow"))text.enabled=false;
        void Label(TMP_Text text,Vector2 anchor,Vector2 pivot,Vector2 size,Vector2 pos,float font,TextAlignmentOptions align)
        {if(!text)return;var r=text.rectTransform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=anchor;r.pivot=pivot;r.sizeDelta=size;r.anchoredPosition=pos;text.fontSize=font;text.enableAutoSizing=false;text.alignment=align;text.color=new Color(1,1,1,.9f);text.margin=Vector4.zero;UArtTheme.Plain(text);}
        Label(_hpText,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(720,38),new Vector2(0,-62),22,TextAlignmentOptions.Center);
        Label(_timeText,Vector2.one,Vector2.one,new Vector2(230,64),new Vector2(-34,-25),44,TextAlignmentOptions.Right);if(_timeText)_timeText.color=new Color(1,1,1,.65f);
        Label(_progressText,new Vector2(1,.58f),new Vector2(1,.5f),new Vector2(230,86),new Vector2(-18,-126),26,TextAlignmentOptions.Center);
        Label(_taskText,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(1100,76),new Vector2(0,-154),34,TextAlignmentOptions.Center);
        Label(_toastText,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(1420,80),new Vector2(0,284),32,TextAlignmentOptions.Center);
        Label(_interactPromptText,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(1000,44),new Vector2(0,232),28,TextAlignmentOptions.Center);
        Image Make(string name,Vector2 size,Vector2 pos,Color color,Vector2 anchor)
        {var found=parent.Find(name);var image=found?found.GetComponent<Image>():CUIBuilder.Image(parent,name,size,pos,color);var r=image.rectTransform;r.anchorMin=r.anchorMax=anchor;r.pivot=new Vector2(.5f,.5f);r.sizeDelta=size;r.anchoredPosition=pos;image.color=color;image.raycastTarget=false;return image;}
        if(_hpText)_hpText.gameObject.SetActive(false);
        foreach(string old in new[]{"UArtHUDHealthTrack","UArtHUDHealthFill","UArtHUDHealthGlass"})
        {var found=parent.Find(old);if(found)found.gameObject.SetActive(false);}
        var heartRoot=parent.Find("UArtHUDHearts") as RectTransform;
        if(!heartRoot)heartRoot=CUIBuilder.Rect(parent,"UArtHUDHearts",new Vector2(172,24),Vector2.zero);
        heartRoot.anchorMin=heartRoot.anchorMax=heartRoot.pivot=new Vector2(.5f,0);
        heartRoot.sizeDelta=new Vector2(172,24);heartRoot.anchoredPosition=new Vector2(0,152);
        _heartHealth=heartRoot.GetComponent<UHealthHearts>();if(!_heartHealth)_heartHealth=heartRoot.gameObject.AddComponent<UHealthHearts>();
        _heartHealth.raycastTarget=false;
        if(_playerHealth)_heartHealth.SetHealth(_playerHealth.CurrentHp,_playerHealth.MaxHp);
        var bottle=Make("UArtHUDBottleMask",new Vector2(88,178),new Vector2(-132,0),Color.white,new Vector2(1,.58f));bottle.sprite=UArtTheme.Art("bottle-mask");bottle.type=Image.Type.Simple;var mask=bottle.GetComponent<Mask>();if(!mask)mask=bottle.gameObject.AddComponent<Mask>();mask.showMaskGraphic=false;
        var water=bottle.transform.Find("UArtHUDWater");_artProgressFill=water?water.GetComponent<Image>():CUIBuilder.Image(bottle.transform,"UArtHUDWater",new Vector2(88,178),Vector2.zero,new Color(.36f,.74f,.83f,.85f));_artProgressFill.sprite=CUIBuilder.SolidSprite;_artProgressFill.type=Image.Type.Filled;_artProgressFill.fillMethod=Image.FillMethod.Vertical;_artProgressFill.fillOrigin=0;_artProgressFill.raycastTarget=false;if(!water)_artProgressFill.fillAmount=0;
        var outline=Make("UArtHUDBottleOutline",new Vector2(88,178),new Vector2(-132,0),Color.white,new Vector2(1,.58f));outline.sprite=UArtTheme.Art("bottle-outline");outline.type=Image.Type.Simple;
    }
    private float _toastRemaining;
    private GameManager _gameManager;
    private int _displayedSeconds = -1;

    private void OnEnable()
    {
        if (_playerHealth == null)                                   // [I1 整合] 欄位空著時自動找玩家
            _playerHealth = FindFirstObjectByType<PlayerHealth>();

        if (_playerHealth != null)
        {
            _playerHealth.OnHpChanged += ShowHealth;
            ShowHealth(_playerHealth.CurrentHp, _playerHealth.MaxHp);
        }

        BindGameManager(GameManager.Instance);
        TaskHint.OnTaskChanged += ShowTask;
        TaskHint.OnToast += ShowToast;
        ShowTask(TaskHint.CurrentTask);
        ClearToast();

        if (_playerInteractor == null)                               // [I1 整合] 互動提示
            _playerInteractor = FindFirstObjectByType<PlayerInteractor>();

        if (_playerInteractor != null)
        {
            _playerInteractor.OnFocusChanged += ShowInteractPrompt;
            _playerInteractor.OnQteModeChanged += HandleQteModeChanged;
            ShowInteractPrompt(_playerInteractor.CurrentTarget);
        }
        else
            ShowInteractPrompt(null);
    }

    private void Start()
    {
        // 場景中所有物件完成 Awake 後，讀取初始血量。
        if (_playerHealth != null)
            ShowHealth(_playerHealth.CurrentHp, _playerHealth.MaxHp);

        if (_playerInteractor != null)                               // [I1 整合] 啟動時先讀一次目前的互動目標
            ShowInteractPrompt(_playerInteractor.CurrentTarget);

        ShowTask(TaskHint.CurrentTask);
    }

    private void Update()
    {
        GameManager manager = GameManager.Instance;
        if(_artProgressFill&&manager)_artProgressFill.fillAmount=Mathf.MoveTowards(_artProgressFill.fillAmount,Mathf.Clamp01(manager.PurificationProgress/100f),Time.unscaledDeltaTime*.22f);
        if (manager != _gameManager)
            BindGameManager(manager);

        if (_toastRemaining > 0f)
        {
            _toastRemaining -= Time.unscaledDeltaTime;
            if (_toastRemaining <= 0f) ClearToast();
        }

        // BOSS 戰期間隱藏重複的任務大標題（上方已有 BOSS 血條與精簡單行剩餘吸菸者提示），
        // 並在對話框或小遊戲開啟時隱藏底部愛心血條，避免透出或擋住介面。
        PhaseManager phaseNow = PhaseManager.Instance;
        if (_taskText != null)
        {
            bool hideTaskInBoss = phaseNow != null && (phaseNow.CurrentPhase == GamePhase.Phase3 || phaseNow.CurrentPhase == GamePhase.Ending);
            bool hasTask = !string.IsNullOrEmpty(TaskHint.CurrentTask);
            _taskText.gameObject.SetActive(hasTask && !hideTaskInBoss);
        }
        if (_heartHealth != null)
        {
            bool hideHearts = (DialogueUI.Instance != null && DialogueUI.Instance.IsShowing)
                || (MiniGameHost.Instance != null && MiniGameHost.Instance.IsPlaying)
                || (MedicalRecordUI.Instance != null && MedicalRecordUI.Instance.IsShowing)
                || (phaseNow != null && (phaseNow.CurrentPhase == GamePhase.Opening || phaseNow.CurrentPhase == GamePhase.Ending));
            if (_heartHealth.gameObject.activeSelf == hideHearts)
            {
                _heartHealth.gameObject.SetActive(!hideHearts);
            }
        }

        if (_timeText == null) return;

        PhaseManager phase = PhaseManager.Instance;
        bool beforePhase1 = phase == null || phase.CurrentPhase == GamePhase.Opening
            || phase.CurrentPhase == GamePhase.Tutorial;
        int seconds = manager == null || beforePhase1 ? 0 : Mathf.Max(0, Mathf.FloorToInt(manager.ElapsedTime));
        if (seconds == _displayedSeconds)
            return;

        _displayedSeconds = seconds;
        _timeText.text = $"{seconds / 60:00}:{seconds % 60:00}";
    }

    private void OnDisable()
    {
        if (_playerHealth != null)
            _playerHealth.OnHpChanged -= ShowHealth;

        if (_playerInteractor != null)                               // [I1 整合]
        {
            _playerInteractor.OnFocusChanged -= ShowInteractPrompt;
            _playerInteractor.OnQteModeChanged -= HandleQteModeChanged;
        }

        TaskHint.OnTaskChanged -= ShowTask;
        TaskHint.OnToast -= ShowToast;
        ClearToast();
        BindGameManager(null);
    }

    private void BindGameManager(GameManager manager)
    {
        if (_gameManager != null)
            _gameManager.OnProgressChanged -= ShowProgress;

        _gameManager = manager;
        _displayedSeconds = -1;

        if (manager != null)
        {
            manager.OnProgressChanged += ShowProgress;
            ShowProgress(manager.PurificationProgress);
        }
    }

    private void ShowTask(string text)
    {
        if (_taskText == null) return;
        _taskText.text = text=="到吸菸室旁的寶箱看看"||text=="到吸煙室旁的寶箱看看" ? "到吸煙室「裡」看看吧" : text??"";
        _taskText.enabled = !string.IsNullOrEmpty(text);
    }

    private void ShowToast(string text, float seconds)
    {
        if (_toastText == null || string.IsNullOrEmpty(text)) return;
        _toastText.text = text;
        _toastText.enabled = true;
        _toastRemaining = Mathf.Max(0.1f, seconds);
    }

    private void ClearToast()
    {
        _toastRemaining = 0f;
        if (_toastText == null) return;
        _toastText.text = "";
        _toastText.enabled = false;
    }

    private void ShowHealth(float current, float maximum)
    {
        if(!_heartHealth)ApplyLightLayout();if(_heartHealth)_heartHealth.SetHealth(current,maximum);
        if (_hpText != null)
            _hpText.text = $"{Mathf.RoundToInt(current)} / {Mathf.RoundToInt(maximum)}";
    }

    // 【A 修改 C 的檔案，2026-12-22】進入 QTE 時收掉「按「E」熄菸」，結束後恢復（避免玩家一直按 E）
    private void HandleQteModeChanged(bool inQte)
    {
        ShowInteractPrompt(_playerInteractor.CurrentTarget);
    }

    // [I1 整合] 有互動目標時顯示它的提示文字，沒有時隱藏
    private void ShowInteractPrompt(IInteractable target)
    {
        if (_interactPromptText == null)
            return;

        bool inQte = _playerInteractor != null && _playerInteractor.IsInQte;
        bool hasPrompt = !inQte && target != null && !string.IsNullOrEmpty(target.InteractPrompt);
        _interactPromptText.enabled = hasPrompt;
        if (hasPrompt)
            _interactPromptText.text = target.InteractPrompt;
    }

    private void ShowProgress(float progress)
    {
        if(!_artProgressFill)ApplyLightLayout();if(_artProgressFill&&!Application.isPlaying)_artProgressFill.fillAmount=Mathf.Clamp01(progress/100f);
        if (_progressText != null)
            _progressText.text = $"城市乾淨度\n{Mathf.RoundToInt(progress)}%";
    }
}

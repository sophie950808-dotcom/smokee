using System;
using System.Collections;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>C14 結算：讀取 A 提供的分數、等第、頭銜及重試資格，不重新計分。</summary>
public class ResultUI : MonoBehaviour
{
    [Serializable] public sealed class GradeLook
    {
        [Tooltip("S／A／B／C／D。")] public string Grade;
        [Tooltip("等第強調色。")] public Color Accent = Color.white;
        [Tooltip("等第專屬圖，可稍後替換美術。")] public Sprite Art;
    }
    [Header("版面")]
    [SerializeField, Tooltip("結算面板。")] private GameObject _panel;
    [SerializeField, Tooltip("勝敗標題。")] private TMP_Text _titleText;
    [SerializeField, Tooltip("用時、剩餘血量、總分。")] private TMP_Text _statsText;
    [SerializeField, Tooltip("等第文字。")] private TMP_Text _gradeText;
    [SerializeField, Tooltip("A 提供的頭銜。")] private TMP_Text _rankTitleText;
    [SerializeField, Tooltip("等第強調色塊。")] private Image _gradeAccent;
    [SerializeField, Tooltip("等第美術（可選）。")] private Image _gradeArtwork;
    [Header("操作")]
    [SerializeField, Tooltip("第三階段失敗時顯示。")] private Button _retryButton;
    [SerializeField, Tooltip("重新開始。")] private Button _restartButton;
    [SerializeField, Tooltip("返回主選單。")] private Button _menuButton;
    [SerializeField, Tooltip("勝利後前往 Credit。")] private Button _creditsButton;
    [SerializeField, Tooltip("同場景的 Credit 視圖。")] private CreditUI _creditUI;
    [Header("標題與等第外觀")]
    [SerializeField] private string _winTitle = "淨化完成";
    [SerializeField] private string _loseTitle = "任務結束";
    [SerializeField] private GradeLook[] _gradeLooks = new GradeLook[0];
    private GameManager _gameManager;
    private bool _lastWasWin;
    private GameObject _finale;
    private Coroutine _reveal;
    private bool _ready;
    private TMP_Text _continueHint;
    private AudioSource _bubbleSource;
    private AudioClip _bubble;
    /// <summary>目前是否顯示結算。</summary>
    public bool IsShowing => _panel && _panel.activeSelf;

    private void Awake() { Hide(); }
    private void OnEnable() { BindButtons(); BindGameManager(GameManager.Instance); }
    private void Update()
    {
        if (GameManager.Instance != _gameManager) BindGameManager(GameManager.Instance);
        if (_rankTitleText && IsShowing) _rankTitleText.color=Color.Lerp(new Color32(235,180,75,255),new Color32(255,239,173,255),.5f+.5f*Mathf.Sin(Time.unscaledTime*2));
        if (_ready && _lastWasWin && IsShowing && (!_creditUI || !_creditUI.IsShowing) && Mouse.current!=null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            // 按在重試／返回按鈕時只執行該按鈕，不同時前往結束頁。
            var data=new PointerEventData(EventSystem.current){position=Mouse.current.position.ReadValue()};
            var hits=new System.Collections.Generic.List<RaycastResult>();
            if(EventSystem.current)EventSystem.current.RaycastAll(data,hits);
            foreach(var hit in hits)if(hit.gameObject.GetComponentInParent<Button>())return;
            ShowFinale();
        }
    }
    private void OnDisable() { StopReveal(); BindGameManager(null); UnbindButtons(); }

    private void BindGameManager(GameManager manager)
    {
        if (_gameManager)
        {
            _gameManager.OnGameEnded -= ShowResult;
            _gameManager.OnPhase3Retry -= Hide;
        }
        _gameManager = manager;
        if (!manager) return;
        manager.OnGameEnded += ShowResult;
        manager.OnPhase3Retry += Hide;
        if (manager.State == GameState.Ended) ShowResult(manager.LastResult);
    }

    /// <summary>填入核心已計算的結果；失敗總分顯示破折號，不顯示暴露時間或重試次數。</summary>
    public void ShowResult(ScoreResult result)
    {
        _lastWasWin = result.IsWin;
        StopReveal();if(_finale)_finale.SetActive(false);
        if (_titleText) _titleText.text = result.IsWin ? "淨化成功" : "淨化失敗";
        if (_statsText) _statsText.text = FormatStats(result);
        if (_gradeText) _gradeText.text = string.IsNullOrEmpty(result.Grade) ? "—" : result.Grade;
        if (_rankTitleText) _rankTitleText.text = string.IsNullOrWhiteSpace(result.Title) ? "頭銜資料未提供" : result.Title;
        GradeLook look = Array.Find(_gradeLooks ?? Array.Empty<GradeLook>(), x => x != null && x.Grade == result.Grade);
        if (_gradeAccent) _gradeAccent.color = look != null ? UArtTheme.Paper : UArtTheme.Paper;
        if (_gradeText) _gradeText.color = UArtTheme.Ink;
        if (_gradeArtwork)
        {
            _gradeArtwork.preserveAspect=true;
            _gradeArtwork.sprite = UArtTheme.Art("grade-"+result.Grade); if(!_gradeArtwork.sprite) _gradeArtwork.sprite=look != null ? look.Art : null;
            _gradeArtwork.gameObject.SetActive(_gradeArtwork.sprite);
        }
        if (_retryButton)
        {
            _retryButton.gameObject.SetActive(!result.IsWin && result.CanRetryFromPhase3);
            var label=_retryButton.GetComponentInChildren<TMP_Text>(true);if(label)label.text="重新挑戰boss";
        }
        if (_creditsButton) _creditsButton.gameObject.SetActive(false);
        if(_creditsButton)_creditsButton.GetComponentInChildren<TMP_Text>().text="繼續";
        LayoutActions();
        if (_panel) _panel.SetActive(true);
        BindButtons();
        ApplyResultLayout(result.IsWin);
        if(Application.isPlaying)_reveal=StartCoroutine(RevealStats());
    }

    private void ApplyResultLayout(bool win)
    {
        if(!_panel)return;
        foreach(var image in _panel.GetComponentsInChildren<Image>(true))
            if(!image.GetComponentInParent<Button>() && image!=_gradeArtwork)image.enabled=false;
        foreach(var text in _panel.GetComponentsInChildren<TMP_Text>(true))
            if(text!=_titleText&&text!=_gradeText&&text!=_rankTitleText&&text!=_statsText&&text!=_continueHint&&!text.GetComponentInParent<Button>())text.gameObject.SetActive(false);
        if(_gradeAccent)_gradeAccent.enabled=false;
        if(_gradeArtwork)_gradeArtwork.gameObject.SetActive(false);
        var panel=_panel.GetComponent<RectTransform>();panel.anchorMin=Vector2.zero;panel.anchorMax=Vector2.one;panel.offsetMin=panel.offsetMax=Vector2.zero;
        UWorldBlurBackdrop.Ensure(_panel).RefreshBackground();
        void Place(TMP_Text text,float y,float height,float font,Color color)
        {if(!text)return;text.name="UArtResult"+text.GetInstanceID();var shadow=text.GetComponent<UArtPlainText>();if(shadow)shadow.enabled=false;var r=text.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(0,y);r.sizeDelta=new Vector2(1600,height);text.font=CubicFontThemeRuntime.Resolve(text.font);text.fontSize=font;text.enableAutoSizing=false;text.color=color;text.alignment=TextAlignmentOptions.Center;text.raycastTarget=false;}
        Place(_titleText,350,140,88,win?new Color32(184,242,213,255):new Color32(242,170,160,255));
        Place(_gradeText,205,145,112,new Color32(244,210,117,255));
        Place(_rankTitleText,70,72,40,new Color32(255,214,124,255));if(_rankTitleText)_rankTitleText.fontStyle=FontStyles.Bold;
        Place(_statsText,-105,230,34,Color.white);
        if(!_continueHint)_continueHint=CUIBuilder.Text(_panel.transform,"ResultContinueHint",new Vector2(1300,48),new Vector2(0,-270),"",24,CubicFontThemeRuntime.Resolve(null));
        _continueHint.text="";_continueHint.color=new Color(.8f,.86f,.82f);
    }

    private IEnumerator RevealStats()
    {
        _ready=false;
        if(!_bubbleSource){_bubbleSource=gameObject.AddComponent<AudioSource>();_bubbleSource.playOnAwake=false;_bubbleSource.spatialBlend=0;}
        if(!_bubble){var voice=ScriptableObject.CreateInstance<Babble.BabbleVoice>();voice.wave=Babble.BabbleWave.Sine;voice.pitch=630;voice.glide=5;voice.length=.055f;voice.muffle=.4f;_bubble=Babble.BabbleSynth.Blip(voice);Destroy(voice);}
        _statsText.ForceMeshUpdate();_statsText.maxVisibleCharacters=0;
        int count=_statsText.textInfo.characterCount;
        for(int i=0;i<count;i++)
        {
            _statsText.maxVisibleCharacters=i+1;
            char c=_statsText.textInfo.characterInfo[i].character;
            if(!char.IsWhiteSpace(c)){_bubbleSource.volume=GameSettings.SoundEffectsVolume;_bubbleSource.PlayOneShot(_bubble,.22f);}
            yield return new WaitForSecondsRealtime(c=='\n'?.45f:.065f);
        }
        _ready=true;_reveal=null;
        if(_continueHint)_continueHint.text=_lastWasWin?"點擊畫面任意處，前往結束畫面":"可重新挑戰，或返回主選單";
    }
    private void StopReveal(){if(_reveal!=null)StopCoroutine(_reveal);_reveal=null;_ready=false;if(_bubbleSource)_bubbleSource.Stop();if(_statsText)_statsText.maxVisibleCharacters=int.MaxValue;}
    private void OnDestroy(){if(_bubble)Destroy(_bubble);if(_finale)Destroy(_finale);}

    private void LayoutActions()
    {
        Button extra = _retryButton && _retryButton.gameObject.activeSelf ? _retryButton
            : _creditsButton && _creditsButton.gameObject.activeSelf ? _creditsButton : null;
        Button[] buttons = extra ? new[] { _restartButton, _menuButton, extra } : new[] { _restartButton, _menuButton };
        float width = 0;
        foreach (Button button in buttons) if (button) width += button.GetComponent<RectTransform>().sizeDelta.x;
        width += 60 * (buttons.Length - 1);
        float x = -width / 2;
        foreach (Button button in buttons)
        {
            if (!button) continue;
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(x + rect.sizeDelta.x / 2, -380);
            x += rect.sizeDelta.x + 60;
        }
    }

    /// <summary>獨立格式化顯示資料，便於檢查用時與失敗分數規則。</summary>
    public static string FormatStats(ScoreResult result)
    {
        int seconds = Mathf.Max(0, Mathf.RoundToInt(result.ClearTimeSeconds));
        string score = result.IsWin ? Mathf.RoundToInt(result.TotalScore).ToString() : "—";
        return $"用時　{seconds / 60:00}:{seconds % 60:00}\n剩餘血量　{Mathf.RoundToInt(result.RemainingHp)}\n總分　{score}";
    }

    /// <summary>重新挑戰時隱藏結果，不保留舊的 Credit 畫面。</summary>
    public void Hide()
    {
        StopReveal();
        if (_creditUI && _creditUI.IsShowing) _creditUI.Close();
        if (_panel) _panel.SetActive(false);if(_finale)_finale.SetActive(false);
    }
    /// <summary>呼叫 A 的重新開始流程。</summary>
    public void Restart() { if (_gameManager) _gameManager.RestartToOpening(); }
    /// <summary>呼叫 A 的主選單返回流程。</summary>
    public void ReturnToMenu() { if (_gameManager) _gameManager.ReturnToMainMenu(); }
    /// <summary>只在核心允許時呼叫第三階段重試。</summary>
    public void RetryPhase3()
    {
        if (_gameManager && _gameManager.CanRetryFromPhase3) _gameManager.RetryFromPhase3();
    }
    /// <summary>勝利後開啟 Credit；關閉後仍停留在結算。</summary>
    public void OpenCredits() {
        if(!_lastWasWin)return;
        if(!_creditUI)_creditUI=FindFirstObjectByType<CreditUI>(FindObjectsInactive.Include);
        if(!_creditUI)_creditUI=gameObject.AddComponent<CreditUI>();
        _creditUI.Show();
        foreach(var canvas in _creditUI.GetComponentsInChildren<Canvas>(true))canvas.sortingOrder=950;
    }

    /// <summary>勝利結算後前往結束頁，可查看團隊或返回主選單。</summary>
    public void ShowFinale()
    {
        if(!_lastWasWin)return;
        StopReveal();
        if(_panel)_panel.SetActive(false);
        if(!_finale){var canvas=CUIBuilder.Canvas(null,"UArtFinaleCanvas",900);_finale=canvas.gameObject;var background=UArtTheme.Background(canvas,"menu-world");background.color=new Color(.5f,.55f,.5f,1);var shade=CUIBuilder.Image(canvas,"UArtFinaleWash",new Vector2(1920,1080),Vector2.zero,new Color(.03f,.08f,.05f,.48f));shade.raycastTarget=false;
            var logo=CUIBuilder.Image(canvas,"UArtFinaleLogo",new Vector2(660,330),new Vector2(0,285),Color.white);logo.sprite=UArtTheme.Art("logo");logo.preserveAspect=true;logo.gameObject.AddComponent<UArtLogoBreath>();
            var title=CUIBuilder.Text(canvas,"UArtFinaleTitle",new Vector2(1600,100),new Vector2(0,20),"謝謝你，讓城市重新呼吸。",52,CubicFontThemeRuntime.Resolve(null));title.color=Color.white;
            var body=CUIBuilder.Text(canvas,"UArtFinaleMessage",new Vector2(1500,150),new Vector2(0,-110),"每一次選擇，都能為身邊的人留下一口清新的空氣。\n故事結束了，守護彼此的行動還在繼續。",30,CubicFontThemeRuntime.Resolve(null));body.color=Color.white;
            CUIBuilder.Button(canvas,"Credits",new Vector2(520,100),new Vector2(-290,-330),"製作團隊",CubicFontThemeRuntime.Resolve(null)).onClick.AddListener(OpenCredits);
            CUIBuilder.Button(canvas,"Return",new Vector2(520,100),new Vector2(290,-330),"返回主選單",CubicFontThemeRuntime.Resolve(null)).onClick.AddListener(ReturnToMenu);
        }_finale.SetActive(true);Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
    }

    private void BindButtons()
    {
        UnbindButtons();
        if (_retryButton) _retryButton.onClick.AddListener(RetryPhase3);
        if (_restartButton) _restartButton.onClick.AddListener(Restart);
        if (_menuButton) _menuButton.onClick.AddListener(ReturnToMenu);
        if (_creditsButton) _creditsButton.onClick.AddListener(ShowFinale);
    }
    private void UnbindButtons()
    {
        if (_retryButton) _retryButton.onClick.RemoveListener(RetryPhase3);
        if (_restartButton) _restartButton.onClick.RemoveListener(Restart);
        if (_menuButton) _menuButton.onClick.RemoveListener(ReturnToMenu);
        if (_creditsButton) _creditsButton.onClick.RemoveListener(ShowFinale);
    }
}

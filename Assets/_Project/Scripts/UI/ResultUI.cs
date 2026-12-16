using System;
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
    /// <summary>目前是否顯示結算。</summary>
    public bool IsShowing => _panel && _panel.activeSelf;

    private void Awake() { Hide(); }
    private void OnEnable() { BindButtons(); BindGameManager(GameManager.Instance); }
    private void Update()
    {
        if (GameManager.Instance != _gameManager) BindGameManager(GameManager.Instance);
    }
    private void OnDisable() { BindGameManager(null); UnbindButtons(); }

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
        if (_panel) UArtTheme.Background(_panel.transform,result.IsWin?"win-bg":"lose-bg");
        if (_titleText) _titleText.text = result.IsWin ? _winTitle : _loseTitle;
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
        if (_retryButton) _retryButton.gameObject.SetActive(!result.IsWin && result.CanRetryFromPhase3);
        if (_creditsButton) _creditsButton.gameObject.SetActive(result.IsWin && _creditUI);
        if(_creditsButton)_creditsButton.GetComponentInChildren<TMP_Text>().text="繼續";
        LayoutActions();
        if (_panel) _panel.SetActive(true);
        BindButtons();
    }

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
    public void OpenCredits() { if (_lastWasWin && _creditUI) _creditUI.Show(); }

    /// <summary>勝利結算後前往結束頁，可查看團隊或返回主選單。</summary>
    public void ShowFinale()
    {
        if(!_lastWasWin)return;
        if(!_finale){var canvas=CUIBuilder.Canvas(transform,"UArtFinaleCanvas",650);_finale=canvas.gameObject;var background=UArtTheme.Background(canvas,"menu-world");background.color=new Color(.5f,.55f,.5f,1);var shade=CUIBuilder.Image(canvas,"UArtFinaleWash",new Vector2(1920,1080),Vector2.zero,new Color(.03f,.08f,.05f,.48f));shade.raycastTarget=false;
            var logo=CUIBuilder.Image(canvas,"UArtFinaleLogo",new Vector2(660,330),new Vector2(0,285),Color.white);logo.sprite=UArtTheme.Art("logo");logo.preserveAspect=true;logo.gameObject.AddComponent<UArtLogoBreath>();
            var title=CUIBuilder.Text(canvas,"UArtFinaleTitle",new Vector2(1600,100),new Vector2(0,20),"謝謝你，讓城市重新呼吸。",52,CubicFontThemeRuntime.Resolve(null));title.color=Color.white;
            var body=CUIBuilder.Text(canvas,"UArtFinaleMessage",new Vector2(1500,150),new Vector2(0,-110),"每一次選擇，都能為身邊的人留下一口清新的空氣。\n故事結束了，守護彼此的行動還在繼續。",30,CubicFontThemeRuntime.Resolve(null));body.color=Color.white;
            CUIBuilder.Button(canvas,"Credits",new Vector2(520,100),new Vector2(-290,-330),"製作團隊",CubicFontThemeRuntime.Resolve(null)).onClick.AddListener(OpenCredits);
            CUIBuilder.Button(canvas,"Return",new Vector2(520,100),new Vector2(290,-330),"返回主選單",CubicFontThemeRuntime.Resolve(null)).onClick.AddListener(ReturnToMenu);
        }_finale.SetActive(true);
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

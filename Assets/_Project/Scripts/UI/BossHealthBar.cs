using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>讀取真實 BOSS 血量；登場完成顯示、受傷回血同步、歸零隱藏。</summary>
public sealed class BossHealthBar : MonoBehaviour
{
    [Header("介面引用")]
    [Tooltip("血條子面板。")]
    [SerializeField] private GameObject _panel;
    [Tooltip("血量填色。")]
    [SerializeField] private Image _fill;
    [Tooltip("目前血量與最大血量。")]
    [SerializeField] private TMP_Text _healthText;
    [Tooltip("剩餘菸源與回血提示。")]
    [SerializeField] private TMP_Text _regenText;
    private BossHealth _boss;
    private PhaseManager _phase;
    private GameManager _manager;
    private void Awake() { ApplyLightLayout();if (_panel) _panel.SetActive(false); }
    /// <summary>與玩家同樣的試管血條，Boss 用紫色區分；不顯示大面板。</summary>
    public void ApplyLightLayout()
    {
        if(!_panel||!_fill)return;
        var panel=_panel.GetComponent<RectTransform>();panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(.5f,1);panel.anchoredPosition=new Vector2(0,-232);panel.sizeDelta=new Vector2(720,96);
        foreach(var image in _panel.GetComponentsInChildren<Image>(true))image.enabled=false;
        Image Make(string name,Vector2 size,Vector2 pos,Color color)
        {
            var found=panel.Find(name);var image=found?found.GetComponent<Image>():CUIBuilder.Image(panel,name,size,pos,color);
            var r=image.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,1);r.anchoredPosition=pos;r.sizeDelta=size;image.color=color;image.enabled=true;image.raycastTarget=false;return image;
        }
        var track=Make("UArtBossHealthTrack",new Vector2(628,42),new Vector2(0,-34),new Color(.14f,.10f,.19f,.88f));track.sprite=UArtTheme.Art("health-tube");track.type=Image.Type.Sliced;
        float previousFill=_fill.fillAmount;_fill=Make("UArtBossHealthFill",new Vector2(620,34),new Vector2(0,-38),new Color32(151,95,193,255));var fillRect=_fill.rectTransform;fillRect.anchorMin=fillRect.anchorMax=fillRect.pivot=new Vector2(.5f,1);fillRect.anchoredPosition=new Vector2(0,-38);fillRect.sizeDelta=new Vector2(620,34);_fill.enabled=true;_fill.sprite=UArtTheme.Art("health-tube");_fill.type=Image.Type.Filled;_fill.fillMethod=Image.FillMethod.Horizontal;_fill.fillOrigin=0;_fill.fillAmount=previousFill;_fill.color=new Color32(151,95,193,255);_fill.transform.SetAsLastSibling();
        var glass=Make("UArtBossHealthGlass",new Vector2(628,42),new Vector2(0,-34),Color.white);glass.sprite=UArtTheme.Art("health-glass");glass.type=Image.Type.Sliced;glass.transform.SetAsLastSibling();
        void Label(TMP_Text text,Vector2 pos,Vector2 size,float font)
        {if(!text)return;var r=text.rectTransform;r.SetParent(panel,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,1);r.anchoredPosition=pos;r.sizeDelta=size;text.font=CubicFontThemeRuntime.Resolve(text.font);text.fontSize=font;text.enableAutoSizing=false;text.alignment=TextAlignmentOptions.Center;text.margin=Vector4.zero;UArtTheme.Plain(text);text.transform.SetAsLastSibling();}
        var title=panel.Find("Title");if(title)Label(title.GetComponent<TMP_Text>(),Vector2.zero,new Vector2(700,32),26);
        Label(_healthText,new Vector2(0,-40),new Vector2(600,32),24);
        Label(_regenText,new Vector2(0,-78),new Vector2(700,32),22);
    }
    private void OnEnable() => Bind();
    private void LateUpdate()
    {
        Bind();
        BossController controller = BossController.Instance;
        bool introPlaying = BossIntroDirector.Instance != null && BossIntroDirector.Instance.IsPlaying;
        bool visible = !introPlaying && _boss && !_boss.IsDefeated && controller && controller.State != BossState.Inactive
            && controller.State != BossState.Defeated && _phase && _phase.CurrentPhase == GamePhase.Phase3
            && (!_manager || _manager.State == GameState.Playing || _manager.State == GameState.Paused);
        // 3.0：按下「開始挑戰」後才顯示血條，登場動畫與關卡介紹期間先隱藏。
        if (_panel) _panel.SetActive(visible);
        if (!visible && _panel) _panel.SetActive(false);
        if (_boss) SetHealth(_boss.CurrentHp, _boss.MaxHp);
        if (_regenText && _boss) _regenText.text = "剩餘菸源 " + SmokerNPC.SmokingCount + " 位｜回血 " + _boss.RegenPerSecond.ToString("0.#") + " HP／秒";
    }
    private void Bind()
    {
        if (_boss != BossHealth.Instance)
        {
            if (_boss) { _boss.OnBossHpChanged -= SetHealth; _boss.OnBossDefeated -= Hide; }
            _boss = BossHealth.Instance;
            if (_boss) { _boss.OnBossHpChanged += SetHealth; _boss.OnBossDefeated += Hide; SetHealth(_boss.CurrentHp, _boss.MaxHp); }
        }
        if (_phase != PhaseManager.Instance)
        {
            if (_phase) { _phase.OnPhaseChanged -= PhaseChanged; }
            _phase = PhaseManager.Instance;
            if (_phase) { _phase.OnPhaseChanged += PhaseChanged; }
        }
        if (_manager != GameManager.Instance)
        {
            if (_manager) _manager.OnPhase3Retry -= Hide;
            _manager = GameManager.Instance;
            if (_manager) _manager.OnPhase3Retry += Hide;
        }
    }
    private void PhaseChanged(GamePhase phase) { if (phase == GamePhase.Phase3) Show(); else Hide(); }
    private void Show() { if (_panel && _boss && !_boss.IsDefeated) _panel.SetActive(true); }
    private void Hide() { if (_panel) _panel.SetActive(false); }
    private void SetHealth(float current, float maximum)
    {
        if (_fill) _fill.fillAmount = maximum > 0 ? Mathf.Clamp01(current / maximum) : 0;
        if (_healthText) _healthText.text = current.ToString("0.#") + " / " + maximum.ToString("0.#") + " HP";
    }
    private void OnDisable()
    {
        if (_boss) { _boss.OnBossHpChanged -= SetHealth; _boss.OnBossDefeated -= Hide; }
        if (_phase) { _phase.OnPhaseChanged -= PhaseChanged; }
        if (_manager) _manager.OnPhase3Retry -= Hide;
        _boss = null; _phase = null; _manager = null; Hide();
    }
}

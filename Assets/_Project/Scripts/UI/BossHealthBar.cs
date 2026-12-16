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
    private void Awake() { if (_panel) _panel.SetActive(false); }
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

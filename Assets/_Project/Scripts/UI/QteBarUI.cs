using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>只顯示 A 的 QTE 進度及剩餘時間；不讀按鍵、不保存判定狀態。</summary>
public sealed class QteBarUI : MonoBehaviour
{
    [Header("介面引用")]
    [Tooltip("顯示與隱藏的子面板。")]
    [SerializeField] private GameObject _panel;
    [Tooltip("連打次數填色。")]
    [SerializeField] private Image _pressFill;
    [Tooltip("剩餘時間填色。")]
    [SerializeField] private Image _timeFill;
    [Tooltip("NPC 與按鍵提示。")]
    [SerializeField] private TMP_Text _title;
    [Tooltip("已按次數與目標次數。")]
    [SerializeField] private TMP_Text _pressText;
    [Tooltip("核心的剩餘秒數。")]
    [SerializeField] private TMP_Text _timeText;
    private void OnEnable()
    {
        SmokerNPC.OnQteStarted += Started;
        SmokerNPC.OnQteProgress += Progress;
        SmokerNPC.OnQteEnded += Ended;
        Refresh();
    }
    private void LateUpdate() => Refresh();
    private void Started(SmokerNPC npc) => Refresh();
    private void Progress(SmokerNPC npc, int presses, int required) => Refresh();
    private void Ended(SmokerNPC npc, bool success) => Clear();
    private void Refresh()
    {
        SmokerNPC npc = SmokerNPC.ActiveQte;
        if (!npc || !npc.isActiveAndEnabled) { Clear(); return; }
        if (_panel) _panel.SetActive(true);
        if (_title) _title.text = npc.DisplayName + "｜連打 E 捏熄菸蒂";
        if (_pressText) _pressText.text = npc.QtePresses + " / " + npc.QteRequired + " 次";
        if (_timeText) _timeText.text = "剩餘 " + Mathf.Max(0, npc.QteTimeRemaining).ToString("F1") + " 秒";
        if (_pressFill) _pressFill.fillAmount = Mathf.Clamp01((float)npc.QtePresses / Mathf.Max(1, npc.QteRequired));
        if (_timeFill) _timeFill.fillAmount = Mathf.Clamp01(npc.QteTimeRemaining / Mathf.Max(0.001f, npc.QteDuration));
    }
    private void Clear()
    {
        if (_panel) _panel.SetActive(false);
        if (_pressFill) _pressFill.fillAmount = 0;
        if (_timeFill) _timeFill.fillAmount = 0;
        if (_pressText) _pressText.text = string.Empty;
        if (_timeText) _timeText.text = string.Empty;
    }
    private void OnDisable()
    {
        SmokerNPC.OnQteStarted -= Started;
        SmokerNPC.OnQteProgress -= Progress;
        SmokerNPC.OnQteEnded -= Ended;
        Clear();
    }
}

#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>TestScene_C 專用的 Play Mode 驗證；使用真實核心，尚未完成的 B 事件僅模擬 TaskHint 輸入。</summary>
public sealed class C10HUDTest : MonoBehaviour
{
    private readonly List<string> _results = new List<string>();
    private GameManager _manager;
    private PhaseManager _phase;
    private HUD _hud;
    [Header("C10 測試畫面")]
    [Tooltip("顯示驗證進度與結果；只供 TestScene_C 使用。")]
    [SerializeField] private TMP_Text _status;
    private bool _started;
    private bool _finished;
    private float _originalGap;
    private const string TestSource = "C10.Test";

    /// <summary>從 Game 畫面按鈕或 Editor 選單開始 C10 驗證；每輪 Play 只執行一次。</summary>
    public void RunChecks()
    {
        if (_started)
        {
            if (_finished && _status) _status.text = "C10：本輪已驗證，請停止後重新按 Play 再測。";
            return;
        }
        _started = true;
        if (_status) _status.text = "C10：驗證中，請稍候……";
        StartCoroutine(CheckSequence());
    }

    private IEnumerator CheckSequence()
    {
        IEnumerator sequence = Sequence();
        while (true)
        {
            object current;
            try
            {
                if (!sequence.MoveNext()) break;
                current = sequence.Current;
            }
            catch (Exception error)
            {
                _results.Add("FAIL: " + error);
                Debug.LogError("C10_CHECK_FAILED: " + error);
                Finish();
                yield break;
            }
            yield return current;
        }
        _results.Add("C10_CHECK_COMPLETE");
        Debug.Log("C10_CHECK_COMPLETE: " + string.Join("\n", _results));
        Finish();
    }

    private IEnumerator Sequence()
    {
        Require(SceneManager.GetActiveScene().path == "Assets/_Project/Scenes/TestScene_C.unity", "限定 TestScene_C");
        _manager = GameManager.Instance;
        _phase = PhaseManager.Instance;
        _hud = FindFirstObjectByType<HUD>();
        Require(_manager && _phase && _hud, "沿用既有核心與 HUD");
        Require(_manager.State == GameState.Opening && _phase.CurrentPhase == GamePhase.Opening,
            "全新 Play Mode，未執行其他測試");
        _originalGap = new SerializedObject(_phase).FindProperty("_storyGapSeconds").floatValue;
        // 只縮短本輪 Play 的空檔，不儲存場景或修改 A 的腳本。
        var config = new SerializedObject(_phase);
        config.FindProperty("_storyGapSeconds").floatValue = 0.2f;
        config.ApplyModifiedPropertiesWithoutUndo();
        TMP_Text time = Text("_timeText");
        TMP_Text task = Text("_taskText");
        TMP_Text toast = Text("_toastText");
        TMP_Text progress = Text("_progressText");
        Require(task && toast && time && progress, "四個 C10 顯示欄位已綁定");
        _phase.BeginTutorialPhase();
        // TestScene_C 沒有教學佈置；四步驗證顯示通道，不假稱跑過 A12 操作判定。
        foreach (string hint in new[] { "按 V 鍵切換視角", "試著按 WASD 走走看看吧！", "試著走到小煙怪旁邊！", "按下左鍵消滅菸怪！" })
        {
            TaskHint.SetTask(TestSource, hint);
            yield return null;
            Require(task.enabled && task.text == hint, "教學提示通道（模擬）：" + hint);
        }
        yield return new WaitForSecondsRealtime(1.1f);
        Require(time.text == "00:00" && _manager.ElapsedTime >= 1, "教學 HUD 不計入正式用時");
        TaskHint.ClearTask(TestSource);
        _phase.NotifyTutorialFinished();
        yield return null;
        Require(_phase.CurrentPhase == GamePhase.Phase1 && _manager.ElapsedTime < 0.5f, "第一階段核心用時歸零");
        Require(task.text == TaskHint.CurrentTask && task.text.Contains("消滅"), "第一階段真實任務");
        yield return new WaitForSecondsRealtime(1.15f);
        Require(time.text == FormatTime(_manager.ElapsedTime), "用時向上顯示整秒，直接讀核心");
        _manager.SetPaused(true);
        float paused = _manager.ElapsedTime;
        TaskHint.ShowToast("C10 暫停短暫提示", 0.15f);
        yield return new WaitForSecondsRealtime(0.3f);
        Require(_manager.ElapsedTime == paused && !toast.enabled, "暫停不累計，短暫提示以真實時間消失");
        _manager.SetPaused(false);
        _manager.SetTimerPaused(TestSource, true);
        yield return null;
        paused = _manager.ElapsedTime;
        yield return new WaitForSecondsRealtime(0.3f);
        Require(_manager.ElapsedTime == paused, "過場計時鎖停止用時");
        _manager.SetTimerPaused(TestSource, false);
        yield return new WaitForSecondsRealtime(0.15f);
        Require(_manager.ElapsedTime > paused, "解除過場後用時繼續");

        PlayerHealth health = typeof(HUD).GetField("_playerHealth", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_hud) as PlayerHealth;
        Require(health, "保留既有 HP 引用");
        health.TakeDamage(10);
        Require(Text("_hpText").text == $"{Mathf.RoundToInt(health.CurrentHp)} / {Mathf.RoundToInt(health.MaxHp)}", "HP 事件更新保留");
        Inventory inventory = Inventory.Instance;
        Require(inventory, "保留既有背包");
        int count = inventory.GetCount(ItemType.NicotinePatch);
        ItemRewards.Grant(ItemType.NicotinePatch);
        Require(inventory.GetCount(ItemType.NicotinePatch) == count + 1, "背包獎勵通道保留");
        Require(Text("_interactPromptText"), "保留既有互動提示引用");

        _manager.AddPurification(200);
        yield return null;
        Require(progress.text == "20% / 100%" && _phase.CurrentPhase == GamePhase.Phase2, "20% 里程碑與第二階段真實提示");
        Require(task.text == TaskHint.CurrentTask, "第二階段任務同步");
        foreach (string hint in new[] { "消滅周圍的煙怪", "靠近吸菸者，按 E 互動", "清除街道上剩餘的煙怪" })
        {
            TaskHint.SetTask("StoryEvent", hint);
            yield return null;
            Require(task.text == hint && task.enabled, "NPC 提示通道（模擬）" + hint);
        }
        TaskHint.ClearTask("StoryEvent");
        Require(task.text == TaskHint.CurrentTask, "事件結束恢復底層任務");
        _phase.ReportEventAccepted(0);
        _phase.ReportEventCompleted(0);
        yield return new WaitForSecondsRealtime(0.35f);
        Require(_phase.CurrentEventIndex == 1 && !_phase.IsInEventGap, "核心事件空檔至事件二");
        _phase.ReportHelpRefused(1);
        Require(toast.enabled && toast.text.Contains("城市"), "B12 未接時核心拒絕台詞顯示");
        _phase.NotifyRefusalNpcLineFinished();
        Require(toast.enabled && toast.text.Contains("生命危險"), "核心拒絕警示接上 Toast");
        Require(task.text == TaskHint.CurrentTask, "警示不覆蓋持續任務");
        _phase.ReportEventAccepted(1);
        Require(!_phase.IsHelpRefused, "接受後核心拒絕解除");
        _phase.ReportEventCompleted(1);
        yield return new WaitForSecondsRealtime(0.35f);
        _phase.ReportEventAccepted(2);
        _phase.ReportEventCompleted(2);
        Require(_phase.HasTreasureMap && task.text == TaskHint.CurrentTask && task.text.Contains("吸菸室"), "三事件後真實藏寶圖任務");
        _manager.AddPurification(400);
        _phase.EnterPhase3();
        yield return null;
        Require(_phase.CurrentPhase == GamePhase.Phase3 && progress.text == "60% / 100%", "第三階段固定 60% 讀取核心");
        _manager.AddPurification(40);
        Require(progress.text == "60% / 100%", "第三階段淨化不自行累加");
        TaskHint.SetTask(TestSource, "捏熄吸菸者的菸，打倒大煙怪！");
        Require(task.text == TaskHint.CurrentTask, "BOSS 提示通道（模擬；未建立 C12）");
        _hud.enabled = false;
        TaskHint.SetTask(TestSource, "C10 重新啟用任務");
        TaskHint.ShowToast("停用時不應殘留", 3);
        _hud.enabled = true;
        yield return null;
        Require(task.text == TaskHint.CurrentTask && !toast.enabled, "重啟 HUD 恢復當前任務且不留舊 Toast");
        TaskHint.SetTask(TestSource, "");
        Require(task.enabled == !string.IsNullOrEmpty(TaskHint.CurrentTask), "空任務隱藏／恢復底層任務");
        _manager.NotifyBossDefeated();
        yield return null;
        Require(progress.text == "100% / 100%", "BOSS 完成通知後顯示 100%");
        paused = _manager.ElapsedTime;
        yield return new WaitForSecondsRealtime(0.2f);
        Require(_manager.ElapsedTime == paused, "BOSS 被打倒後核心停止計時");
    }

    private TMP_Text Text(string field) => typeof(HUD).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_hud) as TMP_Text;
    private static string FormatTime(float elapsed)
    {
        int seconds = Mathf.FloorToInt(elapsed);
        return $"{seconds / 60:00}:{seconds % 60:00}";
    }
    private void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _results.Add("PASS: " + message);
    }
    private void Finish()
    {
        _finished = true;
        Cleanup();
        if (_status)
        {
            bool passed = _results.Contains("C10_CHECK_COMPLETE");
            _status.text = passed ? "C10 驗證通過：39 項檢查完成。停止後可重新測試。"
                : "C10 驗證未通過，請查看 Console 第一條紅字。";
        }
        System.IO.File.WriteAllLines("/tmp/C10-HUD-checks.txt", _results);
    }
    private void Cleanup()
    {
        TaskHint.ClearTask(TestSource);
        if (_manager)
        {
            _manager.SetTimerPaused(TestSource, false);
            if (_manager.State == GameState.Paused) _manager.SetPaused(false);
        }
        if (_phase)
        {
            var config = new SerializedObject(_phase);
            config.FindProperty("_storyGapSeconds").floatValue = _originalGap;
            config.ApplyModifiedPropertiesWithoutUndo();
        }
    }
    private void OnDisable()
    {
        if (!_finished) Cleanup();
    }
}
#endif

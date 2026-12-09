#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

/// <summary>TestScene_C 的 C13 操作與測試；只操作自有場景中的測試實例，不修改共用資產。</summary>
[DefaultExecutionOrder(-200)]
public sealed class C13MiniMapTest : MonoBehaviour
{
    [Header("測試引用")]
    [Tooltip("既有玩家，不建立第二個玩家。")]
    [SerializeField] private PlayerController _player;
    [Tooltip("C13 小地圖實例。")]
    [SerializeField] private MiniMap _map;
    [Tooltip("小地圖標記區。")]
    [SerializeField] private RectTransform _plot;
    [Tooltip("小地圖面板。")]
    [SerializeField] private RectTransform _panel;
    [Tooltip("固定小地圖感應區。")]
    [SerializeField] private RectTransform _hitArea;
    [Tooltip("測試起點與測試物件。")]
    [SerializeField] private Transform _origin;
    [Tooltip("測試吸菸室定位。")]
    [SerializeField] private Transform _room;
    [Tooltip("測試場景的兩隻菸怪。")]
    [SerializeField] private SmokeMonster[] _monsters;
    [Tooltip("既有小菸怪 Prefab，只供在本輪 Play 測試生成。")]
    [SerializeField] private GameObject _monsterPrefab;
    [Tooltip("測試場景中的唯一寶箱。")]
    [SerializeField] private TreasureChest _chest;
    [Tooltip("四位吸菸 NPC 測試實例。")]
    [SerializeField] private SmokerNPC[] _smokers;
    [Tooltip("測試操作狀態文字。")]
    [SerializeField] private TMP_Text _status;
    [Tooltip("進入 C13 測試模式時暫時隱藏的舊 UI。")]
    [SerializeField] private GameObject[] _otherViews;
    private readonly List<string> _results = new List<string>();
    private bool[] _viewStates;
    private bool _busy;
    private bool _waitingRules;
    private float _originalGap;
    private bool _originalDev;
    private GameManager _manager;
    private PhaseManager _phase;
    private Keyboard _keyboard, _oldKeyboard;
    private Mouse _mouse, _oldMouse;
    private BaseInputModule _module;
    private bool _moduleEnabled;
    private const string ControlKey = "C13.TestView";

    private void Start()
    {
        _viewStates = new bool[_otherViews.Length];
        for (int i = 0; i < _otherViews.Length; i++)
        {
            if (!_otherViews[i]) continue;
            _viewStates[i] = _otherViews[i].activeSelf;
            _otherViews[i].SetActive(false);
        }
        _manager = GameManager.Instance;
        _phase = PhaseManager.Instance;
        _originalGap = new SerializedObject(_phase).FindProperty("_storyGapSeconds").floatValue;
        _originalDev = _manager.DevMode;
        _phase.OnRulesIntroRequested += HoldRules;
        _player.SetControlLock(ControlKey, true);
        _player.TeleportTo(_origin.position, Quaternion.identity);
        _status.text = "C13：右上角小地圖。按住 Tab 或滑鼠移入可放大。先按自動驗證，或用下方按鈕展示。";
    }
    private void HoldRules() => _waitingRules = true;

    /// <summary>展示玩家轉向後的地圖旋轉。</summary>
    public void RotatePlayer()
    {
        if (_busy) return;
        _player.TeleportTo(_player.transform.position, Quaternion.Euler(0, _player.transform.eulerAngles.y + 90, 0));
        _status.text = "已轉向 90 度；玩家箭頭保持朝上，其他標記相對轉動。";
    }
    /// <summary>向目前面向移動五公尺，觀察標記相對位置。</summary>
    public void MovePlayer()
    {
        if (_busy) return;
        _player.TeleportTo(_player.transform.position + _player.transform.forward * 5, _player.transform.rotation);
        _status.text = "玩家前進 5 公尺；小地圖以玩家為中心更新。";
    }
    /// <summary>開啟／關閉測試菸怪實例，驗證清單同步。</summary>
    public void ToggleMonster()
    {
        if (_busy || !_monsters[0]) return;
        _monsters[0].gameObject.SetActive(!_monsters[0].gameObject.activeSelf);
        _status.text = "已切換測試菸怪；紅色 M 標記應同步增加或消失。";
    }
    /// <summary>依序展示拿到藏寶圖、NPC 出現、開始抽菸與熄菸。</summary>
    public void AdvanceDemo()
    {
        if (_busy) return;
        if (!_phase.HasTreasureMap) { StartCoroutine(PrepareDemo()); return; }
        if (_phase.CurrentPhase == GamePhase.Phase2)
        {
            _phase.EnterPhase3();
            _status.text = "第三階段：NPC 已出現，但規則尚未關閉，灰色 N 代表尚未抽菸。再次點下一階段開始抽菸。";
        }
        else if (_waitingRules)
        {
            _waitingRules = false;
            _phase.NotifyRulesIntroClosed();
            _status.text = "NPC 已開始抽菸：橘色 N。再次點下一階段，使用核心測試方法熄菸。";
        }
        else
        {
            EnableDevForTest();
            foreach (SmokerNPC npc in _smokers) if (npc) npc.DevSnuff();
            _status.text = "已呼叫核心測試熄菸，綠色 n 代表已熄菸；未測試 QTE。";
        }
    }
    /// <summary>離開 C13 測試畫面，還原既有測試面板；重新 Play 可回到 C13。</summary>
    public void ExitPreview()
    {
        if (_busy) return;
        _map.gameObject.SetActive(false);
        gameObject.SetActive(false);
    }
    private IEnumerator PrepareDemo()
    {
        _busy = true;
        yield return PrepareChest();
        RestoreGap();
        _busy = false;
        _status.text = "已走核心三事件完成回報，取得藏寶圖，黃色 T 寶箱出現。再次點下一階段讓 NPC 出現。";
    }
    private IEnumerator PrepareChest()
    {
        var data = new SerializedObject(_phase);
        data.FindProperty("_storyGapSeconds").floatValue = 0.1f;
        data.ApplyModifiedPropertiesWithoutUndo();
        if (_phase.CurrentPhase == GamePhase.Opening) _phase.BeginTutorialPhase();
        if (_phase.CurrentPhase == GamePhase.Tutorial) _phase.NotifyTutorialFinished();
        if (_phase.CurrentPhase == GamePhase.Phase1) _manager.AddPurification(200);
        for (int i = _phase.CurrentEventIndex; i < 3; i++)
        {
            _phase.ReportEventAccepted(i);
            _phase.ReportEventCompleted(i);
            if (i < 2) yield return new WaitForSecondsRealtime(0.2f);
        }
    }

    /// <summary>在全新一輪 Play 驗證實際物件清單、狀態、座標及 Tab／滑鼠放大。</summary>
    public void RunChecks()
    {
        if (_busy) return;
        if (_manager.State != GameState.Opening || _phase.CurrentPhase != GamePhase.Opening)
        {
            _status.text = "請先停止，再重新按 Play，然後先執行 C13 自動驗證。";
            return;
        }
        _busy = true;
        _results.Clear();
        StartCoroutine(CheckSequence());
    }
    private IEnumerator CheckSequence()
    {
        var stack = new Stack<IEnumerator>(); stack.Push(Verify());
        while (stack.Count > 0)
        {
            bool moved = false; object current = null; Exception failure = null;
            try { moved = stack.Peek().MoveNext(); if (moved) current = stack.Peek().Current; }
            catch (Exception error) { failure = error; }
            if (failure != null)
            {
                _results.Add("FAIL: " + failure);
                _status.text = "C13 驗證未通過，請查看 Console。";
                Debug.LogError($"C13_AUTOTEST_FAIL: check={_results.Count}; details=C13-checks.txt", this);
                FinishChecks(); yield break;
            }
            if (!moved) { stack.Pop(); continue; }
            if (current is IEnumerator nested) { stack.Push(nested); continue; }
            yield return current;
        }
        _results.Add("C13_AUTOTEST_PASS: live registries, coordinates, rotation, range, lifecycle, chest reveal, NPC states, Tab and hover.");
        _status.text = "C13 驗證通過。可移動、轉向及按住 Tab；請停止再 Play 以重新展示。";
        Debug.Log(_results[_results.Count - 1], this);
        FinishChecks();
    }
    private IEnumerator Verify()
    {
        PrepareInput();
        yield return Frames();
        Require(Count("Monster_") == 2, "兩隻真實菸怪標記");
        Require(Count("Room_") == 1, "吸菸室標記");
        Require(Count("Chest_") == 0 && !_chest.IsRevealed, "未拿藏寶圖不洩漏寶箱");
        Require(Count("Smoker_") == 0 && _smokers.All(n => !n.IsVisible), "第一二階段隱藏吸菸 NPC");
        RectTransform front = Marker("Monster", _monsters[0]);
        Require(front.anchoredPosition.y > 0 && Mathf.Abs(front.anchoredPosition.x) < 1, "玩家前方投影到地圖上方");
        _player.TeleportTo(_origin.position, Quaternion.Euler(0, 90, 0));
        yield return Frames();
        Require(front.anchoredPosition.x < 0 && Mathf.Abs(front.anchoredPosition.y) < 1, "面東時北方標記轉到左側");
        _player.TeleportTo(_origin.position + Vector3.forward * 5, Quaternion.identity);
        yield return Frames();
        float movedY = front.anchoredPosition.y;
        _player.TeleportTo(_origin.position, Quaternion.identity);
        yield return Frames();
        Require(front.anchoredPosition.y > movedY, "以玩家為中心追蹤移動");
        Vector3 location = _monsters[0].transform.position;
        _monsters[0].transform.position += Vector3.right * 10000;
        yield return Frames();
        Require(!front.gameObject.activeSelf, "範圍外標記隱藏");
        _monsters[0].transform.position = location;
        _monsters[0].gameObject.SetActive(false);
        yield return Frames();
        Require(Count("Monster_") == 1, "停用物件清除標記");
        _monsters[0].gameObject.SetActive(true);
        yield return Frames();
        Require(Count("Monster_") == 2, "重新啟用重建標記且不重複");
        _monsters[1].TakeHit(3);
        yield return Frames();
        Require(_monsters[1].IsDefeated && Count("Monster_") == 1, "菸怪敗北立即移除，不等延遲銷毀");
        GameObject spawned = Instantiate(_monsterPrefab, _origin.position + new Vector3(6, 0, 8), Quaternion.identity);
        yield return Frames();
        Require(Count("Monster_") == 2, "動態生成自動加入");
        Destroy(spawned);
        yield return Frames();
        Require(Count("Monster_") == 1, "動態銷毀自動移除");
        yield return TestExpansion();
        _manager.SetPaused(true);
        yield return Frames();
        Require(Count("Monster_") == 1, "暫停時標記仍可正常顯示");
        _manager.SetPaused(false);
        yield return PrepareChest();
        yield return Frames();
        Require(_phase.HasTreasureMap && _chest.IsRevealed && Count("Chest_") == 1, "核心三事件完成後揭露寶箱");
        Require(Count("Smoker_") == 0, "第二階段仍不顯示吸菸 NPC");
        _phase.EnterPhase3();
        yield return Frames();
        Require(_waitingRules && _smokers.All(n => n.IsVisible && !n.IsSmoking && !n.IsSnuffed), "第三階段登場但尚未抽菸");
        Require(Count("Smoker_") == 4 && _smokers.All(n => Label("Smoker", n) == "N"), "四位未開抽 NPC 正常顯示");
        Color idle = Marker("Smoker", _smokers[0]).GetComponent<Image>().color;
        _waitingRules = false;
        _phase.NotifyRulesIntroClosed();
        yield return Frames();
        Require(_smokers.All(n => n.IsSmoking) && Marker("Smoker", _smokers[0]).GetComponent<Image>().color != idle, "核心開抽後圖示改為橘色");
        EnableDevForTest();
        _smokers[0].DevSnuff();
        yield return Frames();
        Require(_smokers[0].IsSnuffed && Label("Smoker", _smokers[0]) == "n", "核心熄菸後變成 n，不混淆未開抽");
        _map.enabled = false;
        yield return Frames();
        Require(Count("Monster_") == 0 && Count("Smoker_") == 0, "停用時清理標記");
        _map.enabled = true;
        yield return Frames();
        Require(Count("Monster_") == 1 && Count("Chest_") == 1 && Count("Smoker_") == 4, "重啟從現況恢復且不重複");
        Require(!new[] { "C9Target_A", "C9Target_B" }.Any(name => _plot.Cast<Transform>().Any(t => t.name.Contains(name))), "不建立求救 NPC 標記");
    }
    private IEnumerator TestExpansion()
    {
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Tab));
        yield return Frames();
        Require(_map.IsExpanded && _panel.sizeDelta.x > _hitArea.sizeDelta.x, "按住 Tab 放大");
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
        yield return Frames();
        Require(!_map.IsExpanded, "放開 Tab 縮回");
        Vector2 compact = RectTransformUtility.WorldToScreenPoint(null, _hitArea.TransformPoint(_hitArea.rect.center));
        InputSystem.QueueStateEvent(_mouse, new MouseState { position = compact });
        yield return Frames();
        Require(_map.IsExpanded, "滑鼠移入小地圖放大");
        InputSystem.QueueStateEvent(_mouse, new MouseState { position = RectTransformUtility.WorldToScreenPoint(null, _panel.position) });
        yield return Frames();
        Require(_map.IsExpanded, "移入放大地圖保持放大，不來回閃爍");
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Tab));
        InputSystem.QueueStateEvent(_mouse, new MouseState { position = Vector2.zero });
        yield return Frames();
        Require(_map.IsExpanded, "滑鼠離開但仍按 Tab 時維持放大");
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
        yield return Frames();
        Require(!_map.IsExpanded, "兩個條件都解除才縮回");
    }
    private IEnumerator Frames() { yield return null; yield return null; yield return null; }
    private int Count(string prefix) => _plot.Cast<Transform>().Count(t => t.name.StartsWith(prefix));
    private RectTransform Marker(string prefix, UnityEngine.Object source) => (RectTransform)_plot.Find(prefix + "_" + source.GetInstanceID());
    private string Label(string prefix, UnityEngine.Object source) => Marker(prefix, source).GetComponentInChildren<TMP_Text>().text;
    private void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _results.Add("PASS: " + message);
    }
    private void EnableDevForTest()
    {
        var data = new SerializedObject(_manager); data.FindProperty("_devMode").boolValue = true; data.ApplyModifiedPropertiesWithoutUndo();
    }
    private void RestoreGap()
    {
        if (!_phase) return;
        var data = new SerializedObject(_phase); data.FindProperty("_storyGapSeconds").floatValue = _originalGap; data.ApplyModifiedPropertiesWithoutUndo();
    }
    private void PrepareInput()
    {
        _oldMouse = Mouse.current; _oldKeyboard = Keyboard.current;
        _module = EventSystem.current ? EventSystem.current.currentInputModule : null;
        _moduleEnabled = _module && _module.enabled;
        if (_module) _module.enabled = false;
        _mouse = InputSystem.AddDevice<Mouse>("C13TestMouse");
        _keyboard = InputSystem.AddDevice<Keyboard>("C13TestKeyboard");
        InputSystem.QueueStateEvent(_mouse, new MouseState { position = Vector2.zero });
        InputSystem.onAfterUpdate += PinInput;
    }
    private void PinInput()
    {
        if (_mouse != null && _mouse.added) _mouse.MakeCurrent();
        if (_keyboard != null && _keyboard.added) _keyboard.MakeCurrent();
    }
    private void CleanupInput()
    {
        InputSystem.onAfterUpdate -= PinInput;
        if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse);
        if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
        _mouse = null; _keyboard = null;
        if (_oldMouse != null && _oldMouse.added) _oldMouse.MakeCurrent();
        if (_oldKeyboard != null && _oldKeyboard.added) _oldKeyboard.MakeCurrent();
        if (_module) _module.enabled = _moduleEnabled;
        RestoreGap();
    }
    private void FinishChecks()
    {
        CleanupInput(); _busy = false;
        if (_manager.State == GameState.Paused) _manager.SetPaused(false);
        System.IO.File.WriteAllLines(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "C13-checks.txt"), _results);
    }
    private void OnDisable()
    {
        StopAllCoroutines(); CleanupInput();
        if (_player) _player.SetControlLock(ControlKey, false);
        if (_phase) _phase.OnRulesIntroRequested -= HoldRules;
        if (_waitingRules && _phase) _phase.NotifyRulesIntroClosed();
        if (_manager)
        {
            var data = new SerializedObject(_manager); data.FindProperty("_devMode").boolValue = _originalDev; data.ApplyModifiedPropertiesWithoutUndo();
        }
        if (_viewStates != null)
            for (int i = 0; i < _otherViews.Length; i++) if (_otherViews[i]) _otherViews[i].SetActive(_viewStates[i]);
    }
}
#endif

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

/// <summary>TestScene_C 專用的 C11 台詞選段、播放與驗證；不處理任務、獎勵或故事流程。</summary>
public sealed class C11DialoguePreview : MonoBehaviour
{
    [Header("沿用 C8 對話框")]
    [Tooltip("場景中既有的唯一 DialogueUI。")]
    [SerializeField] private DialogueUI _ui;
    [Tooltip("既有的角色名稱欄位。")]
    [SerializeField] private TMP_Text _speaker;
    [Tooltip("既有的台詞欄位。")]
    [SerializeField] private TMP_Text _text;
    [Header("正式分段資料與審稿註記")]
    [Tooltip("交給 B 串接的 DialogueData；不在預覽時改寫。")]
    [SerializeField] private DialogueData[] _dialogues;
    [Tooltip("每段名稱，順序與資料相同。")]
    [SerializeField] private string[] _titles;
    [Tooltip("來源、補寫與串接註記。")]
    [SerializeField] private string[] _notes;
    [Header("測試畫面")]
    [Tooltip("選中的段落名稱。")]
    [SerializeField] private TMP_Text _selection;
    [Tooltip("選中段落的資料註記。")]
    [SerializeField] private TMP_Text _note;
    [Tooltip("播放及測試結果。")]
    [SerializeField] private TMP_Text _status;
    [Tooltip("播放中停用選段按鈕，避免翻頁時切換資料。")]
    [SerializeField] private Button[] _buttons;
    [Tooltip("僅在本輪 Play 暫時隱藏的舊測試面板；停止時還原，不影響既有腳本。")]
    [SerializeField] private GameObject[] _otherTestViews;
    private bool[] _wasActive;
    private int _selected;
    private bool _testing;
    private Coroutine _checks;
    private Mouse _testMouse;
    private Keyboard _testKeyboard;
    private Mouse _previousMouse;
    private Keyboard _previousKeyboard;
    private BaseInputModule _inputModule;
    private bool _inputEnabled;
    private bool _ownsTestInput;
    private bool _pausedByTest;
    private bool _ownsDialogue;
    private Mouse _backgroundMouse;
    private int _lineUnderTest = -1;
    private int _inputUpdates;
    private readonly List<string> _results = new List<string>();

    private void Start()
    {
        _wasActive = new bool[_otherTestViews.Length];
        for (int i = 0; i < _otherTestViews.Length; i++)
        {
            if (!_otherTestViews[i]) continue;
            _wasActive[i] = _otherTestViews[i].activeSelf;
            _otherTestViews[i].SetActive(false);
        }
        RefreshSelection();
        _status.text = "選段後按「播放這段」，用左鍵或空白鍵翻頁；也可執行自動驗證。";
    }

    private void Update()
    {
        bool interactable = !_testing && _ui && !_ui.IsShowing && Time.timeScale > 0;
        foreach (Button button in _buttons)
            if (button && button.interactable != interactable) button.interactable = interactable;
    }

    /// <summary>選擇上一段台詞。</summary>
    public void Previous() => Select(-1);
    /// <summary>選擇下一段台詞。</summary>
    public void Next() => Select(1);
    private void Select(int direction)
    {
        if (_testing || !_ui || _ui.IsShowing || _dialogues.Length == 0) return;
        _selected = (_selected + direction + _dialogues.Length) % _dialogues.Length;
        RefreshSelection();
    }
    private void RefreshSelection()
    {
        if (_dialogues.Length == 0) return;
        _selection.text = $"{_selected + 1:00} / {_dialogues.Length:00}　{_titles[_selected]}";
        _note.text = _notes[_selected];
    }

    /// <summary>用既有 DialogueUI 播放目前選段；左鍵或空白鍵翻頁。</summary>
    public void PlaySelected()
    {
        if (_testing || !_ui || _ui.IsShowing || Time.timeScale == 0 || _dialogues.Length == 0) return;
        _status.text = "播放中：左鍵或空白鍵下一句。";
        _ui.Show(_dialogues[_selected], () =>
        {
            if (this && _status) _status.text = "播放完成。可以重播，或選擇上一段／下一段。";
        });
    }

    /// <summary>逐句驗證 19 份真實資料的內容、字型、版面、輸入、回呼與對話鎖。</summary>
    public void RunChecks()
    {
        if (_testing || !_ui || _ui.IsShowing || Time.timeScale == 0) return;
        _testing = true;
        _results.Clear();
        _status.text = "C11 自動驗證中，請暫時不要操作鍵盤與滑鼠。";
        _checks = StartCoroutine(CheckSequence());
    }

    private IEnumerator CheckSequence()
    {
        // 展開巢狀 IEnumerator，讓任何一層驗證錯誤都能回報並清理合成輸入。
        var stack = new Stack<IEnumerator>();
        stack.Push(VerifyAll());
        while (stack.Count > 0)
        {
            object value = null;
            bool moved = false;
            Exception failure = null;
            try { moved = stack.Peek().MoveNext(); if (moved) value = stack.Peek().Current; }
            catch (Exception error) { failure = error; }
            if (failure != null)
            {
                _results.Add("FAIL: " + failure);
                _status.text = "C11 驗證未通過，請查看 Console 第一條紅字。";
                // Unity Editor 的中文字型在錯誤狀態列曾觸發 TextCore 斷言；中文詳情仍寫入結果檔。
                Debug.LogError($"C11_AUTOTEST_FAIL: assetIndex={_selected}, lineIndex={_lineUnderTest}, check={_results.Count}, exception={failure.GetType().Name}. Details: C11-checks.txt", this);
                CompleteChecks();
                yield break;
            }
            if (!moved) { stack.Pop(); continue; }
            if (value is IEnumerator nested) { stack.Push(nested); continue; }
            yield return value;
        }
        _status.text = "C11 驗證通過：19 段、41 句；可選段播放並審稿。";
        _results.Add("C11_AUTOTEST_PASS: 19 assets, 41 lines, glyphs, overflow, speakers, click/space, background-input stress, pause, timer, control lock and callbacks.");
        Debug.Log(_results[_results.Count - 1], this);
        CompleteChecks();
    }

    private IEnumerator VerifyAll()
    {
        Require(_dialogues.Length == 19 && _titles.Length == 19 && _notes.Length == 19, "19 份分段資料與註記");
        GameManager manager = GameManager.Instance;
        PhaseManager phase = PhaseManager.Instance;
        Require(manager && phase, "沿用既有核心");
        if (manager.State == GameState.Opening) phase.BeginTutorialPhase();
        Require(manager.State == GameState.Playing && !manager.IsTimerPaused, "計時測試起點可運作");
        PlayerController player = FindFirstObjectByType<PlayerController>();
        Require(player, "沿用既有玩家");
        Inventory inventory = Inventory.Instance;
        int patch = inventory ? inventory.GetCount(ItemType.NicotinePatch) : 0;
        int gum = inventory ? inventory.GetCount(ItemType.NicotineGum) : 0;
        int spray = inventory ? inventory.GetCount(ItemType.NicotineSpray) : 0;
        float purification = manager.PurificationProgress;
        GamePhase originalPhase = phase.CurrentPhase;
        PrepareInput();
        yield return null;
        int totalLines = 0;
        for (int n = 0; n < _dialogues.Length; n++)
        {
            _selected = n;
            RefreshSelection();
            DialogueData data = _dialogues[n];
            Require(data && data.Lines != null && data.Lines.Count > 0, "有效資產 " + _titles[n]);
            int callbacks = 0;
            _ui.Show(data, () => callbacks++);
            _ownsDialogue = true;
            Require(_ui.IsShowing && manager.IsTimerPaused && manager.TimerPauseKeys.Contains("Dialogue"), "對話計時鎖 " + data.name);
            Require(!player.IsActionAllowed(PlayerAction.Move), "對話鎖住移動 " + data.name);
            float elapsed = manager.ElapsedTime;
            for (int i = 0; i < data.Lines.Count; i++)
            {
                yield return null;
                _lineUnderTest = i;
                DialogueLine line = data.Lines[i];
                Require(!string.IsNullOrWhiteSpace(line.Text), "非空台詞 " + data.name + "/" + i);
                Require(_text.text == line.Text && _speaker.text == (line.Speaker ?? ""), "順序與角色 " + data.name + "/" + i);
                Require(_speaker.gameObject.activeSelf == !string.IsNullOrEmpty(line.Speaker), "旁白角色隱藏 " + data.name + "/" + i);
                _text.ForceMeshUpdate();
                _speaker.ForceMeshUpdate(true);
                Require(!_text.isTextOverflowing && !_speaker.isTextOverflowing, "台詞版面不溢出 " + data.name + "/" + i);
                Require(_text.font.HasCharacters(line.Text, out uint[] missingText, true, true), "台詞字型完整 " + data.name + "/" + i + " " + string.Join(",", missingText ?? Array.Empty<uint>()));
                Require(string.IsNullOrEmpty(line.Speaker) || _speaker.font.HasCharacters(line.Speaker), "角色字型完整 " + data.name + "/" + i);
                if (n == 0 && i == 0)
                {
                    manager.SetPaused(true);
                    _pausedByTest = true;
                    yield return PressSpace();
                    Require(_ui.IsShowing && callbacks == 0, "暫停期間不能翻頁");
                    manager.SetPaused(false);
                    _pausedByTest = false;
                }
                Require(manager.ElapsedTime == elapsed, "播放期間不計時 " + data.name + "/" + i);
                if ((totalLines++ % 2) == 0) yield return PressSpace();
                else yield return Click();
                Require(callbacks == (i == data.Lines.Count - 1 ? 1 : 0), "完成回呼恰好一次 " + data.name + "/" + i + $"（預期 {(i == data.Lines.Count - 1 ? 1 : 0)}，實際 {callbacks}，對話顯示 {_ui.IsShowing}）");
            }
            yield return null;
            Require(!_ui.IsShowing && !manager.TimerPauseKeys.Contains("Dialogue"), "結束釋放對話鎖 " + data.name);
            _ownsDialogue = false;
        }
        Require(totalLines == 41, "41 句完整播放");
        Require(_inputUpdates > 0, "背景滑鼠事件干擾期間仍完整播放");
        Require(manager.PurificationProgress == purification && phase.CurrentPhase == originalPhase, "預覽不改淨化與任務階段");
        Require(!inventory || (inventory.GetCount(ItemType.NicotinePatch) == patch && inventory.GetCount(ItemType.NicotineGum) == gum
            && inventory.GetCount(ItemType.NicotineSpray) == spray), "播放交付台詞不自行發道具");
        float elapsedAfter = manager.ElapsedTime;
        yield return new WaitForSecondsRealtime(0.15f);
        Require(manager.ElapsedTime > elapsedAfter, "全部播放結束後計時恢復");
    }

    private void PrepareInput()
    {
        _previousMouse = Mouse.current;
        _previousKeyboard = Keyboard.current;
        _inputModule = EventSystem.current ? EventSystem.current.currentInputModule : null;
        _inputEnabled = _inputModule && _inputModule.enabled;
        _ownsTestInput = true;
        if (_inputModule) _inputModule.enabled = false;
        _testMouse = InputSystem.AddDevice<Mouse>("C11TestMouse");
        _testKeyboard = InputSystem.AddDevice<Keyboard>("C11TestKeyboard");
        _backgroundMouse = InputSystem.AddDevice<Mouse>("C11BackgroundMouse");
        _inputUpdates = 0;
        InputSystem.onBeforeUpdate += QueueBackgroundInput;
        InputSystem.onAfterUpdate += PinTestInput;
    }
    private void QueueBackgroundInput()
    {
        // 每次輸入更新刻意插入另一隻滑鼠的移動，重現 Mouse.current 被切走的情境。
        if (_backgroundMouse == null || !_backgroundMouse.added) return;
        _inputUpdates++;
        InputSystem.QueueStateEvent(_backgroundMouse, new MouseState
        {
            position = new Vector2(_inputUpdates % 100, 0),
            delta = Vector2.right
        });
    }

    private void PinTestInput()
    {
        // 原生裝置事件處理完後，確保本輪測試的 DialogueUI 只讀到合成輸入。
        if (_testMouse != null && _testMouse.added) _testMouse.MakeCurrent();
        if (_testKeyboard != null && _testKeyboard.added) _testKeyboard.MakeCurrent();
    }

    private IEnumerator PressSpace()
    {
        _testKeyboard.MakeCurrent();
        InputSystem.QueueStateEvent(_testKeyboard, new KeyboardState(Key.Space));
        yield return null;
        InputSystem.QueueStateEvent(_testKeyboard, new KeyboardState());
        yield return null;
    }
    private IEnumerator Click()
    {
        _testMouse.MakeCurrent();
        InputSystem.QueueStateEvent(_testMouse, new MouseState().WithButton(MouseButton.Left));
        yield return null;
        InputSystem.QueueStateEvent(_testMouse, new MouseState());
        yield return null;
    }
    private void Require(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
        _results.Add("PASS: " + label);
    }
    private void CompleteChecks()
    {
        CleanupInput();
        _testing = false;
        _checks = null;
#if UNITY_EDITOR
        System.IO.File.WriteAllLines(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "C11-checks.txt"), _results);
#endif
    }
    private void CleanupInput()
    {
        if (_pausedByTest && GameManager.Instance) GameManager.Instance.SetPaused(false);
        _pausedByTest = false;
        if (_ownsDialogue && _ui && _ui.IsShowing)
        {
            // 驗證中止時取消自己開啟的對話，避免玩家與計時鎖留住。
            _ui.enabled = false;
            _ui.enabled = true;
        }
        _ownsDialogue = false;
        if (!_ownsTestInput) return;
        InputSystem.onBeforeUpdate -= QueueBackgroundInput;
        InputSystem.onAfterUpdate -= PinTestInput;
        if (_backgroundMouse != null && _backgroundMouse.added) InputSystem.RemoveDevice(_backgroundMouse);
        if (_testMouse != null && _testMouse.added) InputSystem.RemoveDevice(_testMouse);
        if (_testKeyboard != null && _testKeyboard.added) InputSystem.RemoveDevice(_testKeyboard);
        if (_previousMouse != null && _previousMouse.added) _previousMouse.MakeCurrent();
        if (_previousKeyboard != null && _previousKeyboard.added) _previousKeyboard.MakeCurrent();
        if (_inputModule) _inputModule.enabled = _inputEnabled;
        _ownsTestInput = false;
    }
    private void OnDisable()
    {
        if (_checks != null) StopCoroutine(_checks);
        _checks = null;
        CleanupInput();
        _testing = false;
        if (_wasActive == null) return;
        for (int i = 0; i < _otherTestViews.Length; i++)
            if (_otherTestViews[i]) _otherTestViews[i].SetActive(_wasActive[i]);
    }
}

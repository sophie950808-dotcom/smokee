using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 故事事件導演（B9、B20，對齊 INTERFACES.md 第 25 節）：
/// - 支援 3.0 可設定步驟序列（StoryEventData）：依序執行對話、旁白、選項、傳送、小互動、清菸怪、E 互動、就診紀錄、場景演出、交付、回街道並回報 PhaseManager。
/// - 若某段故事尚未在 Inspector 填入 StoryEventData，會自動沿用原本的 NPC 跑來求救流程，確保現有 GameScene 不中斷。
/// - 故事一、二已移除菸怪配置；只有故事三支援 ClearMonsters（淨化 0）。
/// - （A21）原本的開發者鍵 7／8／9 已移除，改用 A 的 DevHotkeys「Shift + 7／8／9」（PhaseManager.DevJumpToStory）。
/// </summary>
public class StoryEventDirector : MonoBehaviour
{
    public static StoryEventDirector Instance { get; private set; }

    [Header("3.0 故事步驟序列（B20：放入 StoryEventData 後自動走新版流程；留空則沿用舊版）")]
    public StoryEventData[] storyEventDatas;

    [Header("角色與地點參考")]
    public Transform player;
    public Transform streetReturnPoint;

    [Header("場景中的三位求助 NPC")]
    public GameObject boyStreetNPC;
    public GameObject girlStreetNPC;
    public GameObject grandmaStreetNPC;

    [Header("三個故事地點的傳送錨點")]
    public Transform storyPoint1;
    public Transform storyPoint2;
    public Transform storyPoint3;

    [Header("求救 NPC 登場設定")]
    public float arriveSeconds = 2.0f;
    public float spawnMinDistance = 8f;
    public float spawnMaxDistance = 11f;
    public float stopDistance = 2.2f;
    public float edgeMarginDegrees = 8f;

    private bool isEventActive = false;
    private int currentStoryIndex = 1; // 1–3（對 PhaseManager 傳 currentStoryIndex - 1）
    private readonly float[] footOffsets = new float[4] { 0.9f, 0.9f, 0.9f, 0.9f };

    private bool keepNpcInFront = false;
    private bool isRefused = false;
    private bool _justPlayedRefusalLine = false;

    // 記住進故事前玩家在街道上的原始位置，故事結束後保證傳送回原地
    private bool _hasSavedStreetPose = false;
    private Vector3 _savedStreetPos;
    private Quaternion _savedStreetRot;

    // 步驟序列備援 OnGUI 選項視窗（C18 ChoiceUI 合併前使用）
    private bool _fallbackChoiceActive = false;
    private string _fallbackChoicePrompt = "";
    private List<string> _fallbackChoiceOptions;
    private Action<int> _fallbackChoiceCallback;

    // 步驟序列備援 OnGUI 暫代視窗（C19 道具取得／C20 小互動合併前使用）
    private bool _fallbackNoticeActive = false;
    private string _fallbackNoticeTitle = "";
    private string _fallbackNoticeBody = "";
    private string _fallbackNoticeButton = "確認";
    // 【D12，A 經使用者授權修改】提示視窗的圖片（例如藏寶圖）；null = 不顯示圖片
    private Texture2D _fallbackNoticeImage;
    private Action _fallbackNoticeCallback;

    // B23 故事三：抓時機按空白鍵調小阿公手機音量小遊戲狀態
    private bool _volumeGameActive = false;
    private float _volumeCursor = 0f;       // 0 ~ 1 左右來回滑動
    private float _volumeZoneMin = 0.36f;   // 綠色安靜區左緣
    private float _volumeZoneMax = 0.64f;   // 綠色安靜區右緣
    private int _volumeHits = 0;
    private int _volumeHitsRequired = 2;
    private string _volumeFeedback = "等指標滑進綠色「安靜區」時，按下 [ Space 空白鍵 ]！";

    private PhaseManager subscribedPhaseManager;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (subscribedPhaseManager != null)
        {
            subscribedPhaseManager.OnStoryEventRequested -= HandleStoryEventRequested;
            subscribedPhaseManager.OnRefusalNpcLine -= HandleRefusalNpcLine;
        }
        if (Instance == this) Instance = null;
    }

    private void HandleStoryEventRequested(int phaseIndex)
    {
        TriggerStoryEvent(phaseIndex + 1);
    }

    /// <summary>
    /// B24（INTERFACES 第 4、26 節）：接收 PhaseManager 的拒絕台詞通知。
    /// 若選項回應剛播放完同一句台詞，立刻回報 NotifyRefusalNpcLineFinished() 讓警告字幕馬上出現（不重複播）；
    /// 否則透過 DialogueUI 播完該台詞再回報。
    /// </summary>
    private void HandleRefusalNpcLine(int eventIndex, string line)
    {
        if (_justPlayedRefusalLine)
        {
            _justPlayedRefusalLine = false;
            PhaseManager.Instance?.NotifyRefusalNpcLineFinished();
            return;
        }

        StartCoroutine(PlayRefusalLineThenNotifyRoutine(eventIndex, line));
    }

    private IEnumerator PlayRefusalLineThenNotifyRoutine(int eventIndex, string line)
    {
        if (!string.IsNullOrWhiteSpace(line))
        {
            List<DialogueLine> lines = new List<DialogueLine>
            {
                new DialogueLine { Speaker = GetNpcDisplayName(eventIndex + 1), Text = line }
            };
            yield return RunDialogueStep(null, lines);
        }
        PhaseManager.Instance?.NotifyRefusalNpcLineFinished();
    }

    private void Start()
    {
        subscribedPhaseManager = PhaseManager.Instance;
        if (subscribedPhaseManager != null)
        {
            subscribedPhaseManager.OnStoryEventRequested += HandleStoryEventRequested;
            subscribedPhaseManager.OnRefusalNpcLine += HandleRefusalNpcLine;
        }

        if (player == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            player = pObj != null ? pObj.transform : FindFirstObjectByType<PlayerController>()?.transform;
        }

        for (int i = 1; i <= 3; i++)
        {
            GameObject npc = GetNpc(i);
            if (npc == null) continue;
            Transform t = npc.transform;
            if (Physics.Raycast(t.position + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 5f))
                footOffsets[i] = t.position.y - hit.point.y;
            else
                footOffsets[i] = Mathf.Max(0.1f, t.lossyScale.y);
            npc.SetActive(false);
        }
    }

    private static string GetNpcDisplayName(int oneBased)
    {
        if (oneBased == 1) return "小男孩";
        if (oneBased == 2) return "女孩";
        return "老奶奶";
    }

    private GameObject GetNpc(int index)
    {
        if (index == 1) return boyStreetNPC;
        if (index == 2) return girlStreetNPC;
        return grandmaStreetNPC;
    }

    private Transform GetDefaultStoryPoint(int index)
    {
        if (index == 1) return storyPoint1;
        if (index == 2) return storyPoint2;
        return storyPoint3;
    }

    private StoryEventData FindStoryEventData(int zeroBasedEventIndex)
    {
        if (storyEventDatas == null) return null;
        for (int i = 0; i < storyEventDatas.Length; i++)
        {
            StoryEventData data = storyEventDatas[i];
            if (data != null && data.EventIndex == zeroBasedEventIndex && data.Steps != null && data.Steps.Count > 0)
            {
                return data;
            }
        }
        return null;
    }

    /// <summary>啟動第 1／2／3 段故事事件。</summary>
    public void TriggerStoryEvent(int index)
    {
        if (isEventActive) return;
        currentStoryIndex = Mathf.Clamp(index, 1, 3);
        isEventActive = true;
        isRefused = false;
        keepNpcInFront = false;

        StoryEventData data = FindStoryEventData(currentStoryIndex - 1);
        if (data != null)
        {
            StartCoroutine(RunStorySequenceRoutine(data));
        }
        else
        {
            StartCoroutine(NPCRunToPlayerRoutine(currentStoryIndex));
        }
    }

    // ═══════════════════════════ B20：3.0 步驟序列引擎（INTERFACES 第 25 節） ═══════════════════════════

    private IEnumerator RunStorySequenceRoutine(StoryEventData data)
    {
        int eventIndex = data.EventIndex;
        int oneBased = eventIndex + 1;
        bool completedReported = false;

        if (!string.IsNullOrWhiteSpace(data.Title))
        {
            TaskHint.SetTask("StoryEvent", data.Title);
        }

        for (int i = 0; i < data.Steps.Count; i++)
        {
            StoryStep step = data.Steps[i];
            if (step == null) continue;

            // 對話、旁白、選項、小互動、就診紀錄、過場演出、給道具期間一律隱藏底部任務提示，不殘留舊提示
            bool hideHintDuringStep =
                step.Type == StoryStepType.Dialogue ||
                step.Type == StoryStepType.Narration ||
                step.Type == StoryStepType.Choice ||
                step.Type == StoryStepType.MiniGame ||
                step.Type == StoryStepType.MedicalRecord ||
                step.Type == StoryStepType.SceneAction ||
                step.Type == StoryStepType.GiveItem ||
                step.Type == StoryStepType.Notice ||
                step.Type == StoryStepType.VolumeMiniGame;

            if (hideHintDuringStep)
            {
                TaskHint.SetTask("StoryEvent", " ");
            }
            else if (!string.IsNullOrWhiteSpace(step.TaskHint))
            {
                TaskHint.SetTask("StoryEvent", step.TaskHint);
            }

            switch (step.Type)
            {
                case StoryStepType.Dialogue:
                    yield return RunDialogueStep(step.Dialogue, step.InlineDialogue);
                    break;

                case StoryStepType.Narration:
                    yield return RunNarrationStep(step.Narration, step.InlineNarrationLines);
                    break;

                case StoryStepType.Choice:
                {
                    bool repeatChoice = false;
                    yield return RunChoiceStep(eventIndex, oneBased, step, () => repeatChoice = true);
                    if (repeatChoice)
                    {
                        i--; // 拒絕後回頭找 NPC 按 E → 重新執行同一個 Choice 步驟
                    }
                    break;
                }

                case StoryStepType.Teleport:
                    yield return RunTeleportStep(oneBased, step.TargetId);
                    break;

                case StoryStepType.MiniGame:
                    yield return RunMiniGameStep(step.MiniGame);
                    break;

                case StoryStepType.ApproachTarget:
                    yield return RunApproachTargetStep(oneBased, step.TargetId, step.ApproachDistance);
                    break;

                case StoryStepType.ClearMonsters:
                    yield return RunClearMonstersStep(step.TargetId, step.MonsterCount);
                    break;

                case StoryStepType.Interact:
                    yield return RunInteractStep(oneBased, step.TargetId, step.InteractPrompt, step.TaskHint);
                    break;

                case StoryStepType.MedicalRecord:
                    yield return RunMedicalRecordStep(step.Record);
                    break;

                case StoryStepType.SceneAction:
                    yield return RunSceneActionStep(oneBased, step.TargetId, step.ActionId);
                    break;

                case StoryStepType.RewardTalk:
                    yield return RunRewardTalkStep(oneBased, step);
                    break;

                case StoryStepType.GiveItem:
                    yield return RunGiveItemStep(step.RewardItem);
                    break;

                case StoryStepType.Notice:
                    yield return ShowFallbackNoticeRoutine(
                        string.IsNullOrEmpty(step.Prompt) ? "提示" : step.Prompt,
                        step.InteractPrompt ?? "",
                        "確認",
                        step.Image);
                    break;

                case StoryStepType.VolumeMiniGame:
                    yield return RunVolumeMiniGameStep();
                    break;

                case StoryStepType.ReturnToStreet:
                    yield return RunReturnToStreetStep(eventIndex, oneBased);
                    completedReported = true;
                    break;
            }

            // 每個步驟完成後立刻清掉這一步的任務提示（ReturnToStreet 已完整清掉 StoryEvent）
            if (!completedReported && !isRefused)
            {
                TaskHint.SetTask("StoryEvent", " ");
            }
        }

        // 若步驟序列沒有包含 ReturnToStreet，結束時仍安全回報完成並清理狀態
        if (!completedReported)
        {
            TaskHint.ClearTask("StoryEvent");
            isEventActive = false;
            isRefused = false;
            keepNpcInFront = false;
            GameObject npc = GetNpc(oneBased);
            if (npc != null) npc.SetActive(false);
            PhaseManager.Instance?.ReportEventCompleted(eventIndex);
        }
    }

    private IEnumerator RunDialogueStep(DialogueData data, List<DialogueLine> inlineLines)
    {
        DialogueUI dialogue = DialogueUI.Instance;
        if (dialogue == null || !dialogue.isActiveAndEnabled) yield break;
        while (dialogue.IsShowing) yield return null;

        bool done = false;
        if (data != null && data.Lines != null && data.Lines.Count > 0)
        {
            dialogue.Show(data, () => done = true);
        }
        else if (inlineLines != null && inlineLines.Count > 0)
        {
            dialogue.Show(inlineLines, () => done = true);
        }
        else
        {
            yield break;
        }

        while (!done) yield return null;
    }

    private IEnumerator RunNarrationStep(ScriptableObject narrationData, List<string> inlineLines)
    {
        bool done = false;
        if (TryShowNarrationUI(narrationData, inlineLines, () => done = true))
        {
            while (!done) yield return null;
            yield break;
        }

        // 備援：C18 尚未合併前使用 DialogueUI 旁白模式
        if (inlineLines != null && inlineLines.Count > 0)
        {
            List<DialogueLine> lines = new List<DialogueLine>(inlineLines.Count);
            for (int i = 0; i < inlineLines.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(inlineLines[i]))
                    lines.Add(new DialogueLine { Speaker = "", Text = inlineLines[i] });
            }
            yield return RunDialogueStep(null, lines);
        }
    }

    private IEnumerator RunChoiceStep(int eventIndex, int oneBased, StoryStep step, Action requestRepeat)
    {
        if (step.Options == null || step.Options.Count == 0) yield break;

        List<string> labels = new List<string>(step.Options.Count);
        for (int i = 0; i < step.Options.Count; i++)
        {
            labels.Add(string.IsNullOrEmpty(step.Options[i].Text) ? $"選項 {i + 1}" : step.Options[i].Text);
        }

        int selectedIndex = -1;
        if (!TryShowChoiceUI(step.Prompt, labels, idx => selectedIndex = idx))
        {
            // 備援：C18 尚未合併前使用簡易按鈕選單
            PlayerController pc = player != null ? player.GetComponent<PlayerController>() : FindFirstObjectByType<PlayerController>();
            if (pc != null) pc.SetControlLock("StoryChoice", true);
            _fallbackChoicePrompt = step.Prompt;
            _fallbackChoiceOptions = labels;
            _fallbackChoiceCallback = idx =>
            {
                _fallbackChoiceActive = false;
                if (pc != null) pc.SetControlLock("StoryChoice", false);
                selectedIndex = idx;
            };
            _fallbackChoiceActive = true;
        }

        while (selectedIndex < 0) yield return null;
        selectedIndex = Mathf.Clamp(selectedIndex, 0, step.Options.Count - 1);
        StoryChoiceOption chosen = step.Options[selectedIndex];

        if (chosen.Outcome == StoryChoiceOutcome.Accept)
        {
            keepNpcInFront = false;
            isRefused = false;
            if (PhaseManager.Instance != null)
            {
                PhaseManager.Instance.ReportEventAccepted(eventIndex);
            }
            yield return RunDialogueStep(chosen.Response, chosen.InlineResponse);
        }
        else if (chosen.Outcome == StoryChoiceOutcome.Refuse && (PhaseManager.Instance == null || PhaseManager.Instance.CanRefuse(eventIndex)))
        {
            bool hasResponse = (chosen.Response != null && chosen.Response.Lines != null && chosen.Response.Lines.Count > 0)
                || (chosen.InlineResponse != null && chosen.InlineResponse.Count > 0);
            if (hasResponse)
            {
                yield return RunDialogueStep(chosen.Response, chosen.InlineResponse);
                _justPlayedRefusalLine = true;
            }

            keepNpcInFront = false;
            isRefused = true;
            TaskHint.ClearTask("StoryEvent");
            SetArriveLock(false);
            SetPlayerControl(true);
            // 統一交給 A 的 PhaseManager／RefusalMonsterSpawner／ExposureSystem 處理補生菸怪與全城暴露值上升
            if (PhaseManager.Instance != null)
            {
                PhaseManager.Instance.ReportHelpRefused(eventIndex);
            }

            // NPC 跟隨玩家，等玩家回頭對 NPC 按 E 再重問同一個選項（再拒絕不會重新計算）
            StartCoroutine(RefusedFollowRoutine());

            GameObject npcObj = GetNpc(oneBased);
            bool reTalked = false;
            if (npcObj != null)
            {
                SimpleStoryNPC npcScript = npcObj.GetComponent<SimpleStoryNPC>();
                if (npcScript == null) npcScript = npcObj.AddComponent<SimpleStoryNPC>();
                npcScript.npcName = GetNpcDisplayName(oneBased);
                npcScript.ArmCustomInteract($"按 E 與 {npcScript.npcName} 對話", () => reTalked = true);
            }
            else
            {
                reTalked = true;
            }

            while (!reTalked) yield return null;
            requestRepeat?.Invoke();
        }
        else
        {
            // Continue：若剛才處於拒絕中，結束拒絕狀態
            if (isRefused)
            {
                keepNpcInFront = false;
                isRefused = false;
                if (PhaseManager.Instance != null)
                {
                    PhaseManager.Instance.ReportEventAccepted(eventIndex);
                }
            }
            yield return RunDialogueStep(chosen.Response, chosen.InlineResponse);
        }
    }

    private static string GetDefaultHelperMarkerId(int oneBased)
    {
        if (oneBased == 1) return "Story1_Boy";
        if (oneBased == 2) return "Story2_Girl";
        return "Story3_Grandma";
    }

    private void EnsureHelperMarker(GameObject npcObj, int oneBased)
    {
        if (npcObj == null) return;
        StoryActorMarker m = npcObj.GetComponent<StoryActorMarker>();
        if (m == null) m = npcObj.AddComponent<StoryActorMarker>();
        if (string.IsNullOrEmpty(m.Id)) m.Id = GetDefaultHelperMarkerId(oneBased);
    }

    private IEnumerator RunTeleportStep(int oneBased, string targetId)
    {
        StoryActorMarker marker = StoryActorMarker.Find(targetId);
        Transform dest = marker != null ? marker.transform : GetDefaultStoryPoint(oneBased);
        GameObject npcObj = GetNpc(oneBased);
        EnsureHelperMarker(npcObj, oneBased);
        Transform npcToBring = npcObj != null && npcObj.activeSelf ? npcObj.transform : null;

        if (StoryTeleporter.Instance == null || dest == null)
        {
            Debug.LogWarning($"[StoryEventDirector] 找不到 StoryTeleporter 或傳送目的地 ({targetId})。", this);
            yield break;
        }

        // 進故事前記住玩家在街上的原始位置，結束時傳送回這裡
        if (!_hasSavedStreetPose && player != null)
        {
            _savedStreetPos = player.position;
            _savedStreetRot = player.rotation;
            _hasSavedStreetPose = true;
        }

        SetFullLock(true);
        SetArriveLock(false);

        StoryLocationController slc = dest.GetComponent<StoryLocationController>();
        // 直接傳送到原本的固定空物件座標（storyPoint1／2／3；若有額外指定 playerLandingPoint 才改用它）
        Transform targetTransform = (slc != null && slc.playerLandingPoint != null) ? slc.playerLandingPoint : dest;
        Vector3 landPos = targetTransform.position;
        Quaternion landRot = targetTransform.rotation;

        bool arrived = false;
        StoryTeleporter.Instance.Teleport(player, landPos, landRot, npcToBring, () =>
        {
            if (slc != null) slc.PrepareLocationForSequence(oneBased, npcToBring);
            arrived = true;
        });
        while (!arrived) yield return null;

        SetPlayerControl(true);
        SetFullLock(false);
    }

    private IEnumerator RunMiniGameStep(MiniGameType miniGame)
    {
        bool finished = false;
        if (TryPlayMiniGameHost(miniGame, () => finished = true))
        {
            while (!finished) yield return null;
            yield break;
        }

        // 方案 A：C20 尚未合併前顯示簡單暫代視窗，讓測試者清楚知道流程已走到小互動
        string name = miniGame == MiniGameType.Coloring ? "全家福塗色"
            : (miniGame == MiniGameType.WordRebuild ? "打破話語的束縛（文字重組）"
            : (miniGame == MiniGameType.PhotoAlbum ? "整理金婚相簿" : "金婚相簿翻頁"));
        yield return ShowFallbackNoticeRoutine(
            $"【小互動：{name}】",
            "（此小互動畫面由組員 C 的 C20～C22 負責，合併後會自動替換成正式畫面）",
            "✔ 完成小互動（繼續流程）");
    }

    private IEnumerator RunApproachTargetStep(int oneBased, string targetId, float approachDistance)
    {
        StoryActorMarker marker = StoryActorMarker.Find(targetId);
        if (marker == null || player == null)
        {
            Debug.LogWarning($"[StoryEventDirector] 找不到 ApproachTarget 目標 (Id=\"{targetId}\")，自動略過。", this);
            yield break;
        }

        // 移動去找目標期間，讓求助 NPC（例如老奶奶）跟著玩家一起走
        bool reached = false;
        GameObject helperObj = GetNpc(oneBased);
        Coroutine followCo = (helperObj != null && helperObj.activeSelf)
            ? StartCoroutine(HelperFollowPlayerRoutine(helperObj, () => reached))
            : null;

        float distThreshold = Mathf.Max(1.0f, approachDistance);
        while (marker != null && player != null)
        {
            Vector3 diff = player.position - marker.transform.position;
            diff.y = 0f;
            if (diff.magnitude <= distThreshold) break;
            yield return null;
        }

        reached = true;
        if (followCo != null) StopCoroutine(followCo);
    }

    /// <summary>
    /// B23 故事三：抓時機按空白鍵調小阿公手機音量小遊戲（不設失敗懲罰，按中綠色安靜區 2 次即完成）。
    /// </summary>
    private IEnumerator RunVolumeMiniGameStep()
    {
        PlayerController pc = player != null ? player.GetComponent<PlayerController>() : FindFirstObjectByType<PlayerController>();
        if (pc != null) pc.SetControlLock("VolumeMiniGame", true);
        if (GameManager.Instance != null) GameManager.Instance.SetInterrupted("VolumeMiniGame", true);

        _volumeHits = 0;
        _volumeHitsRequired = 2;
        _volumeCursor = 0f;
        _volumeZoneMin = 0.36f;
        _volumeZoneMax = 0.64f;
        _volumeFeedback = "等指標滑進綠色「安靜區」時，按下 [ Space 空白鍵 ]！";
        _volumeGameActive = true;
        StoryAudioPlayer.Instance?.StartAiDrama(1f);

        float dir = 1f;
        float speed = 0.85f;
        // 避免按下 E 進入的那一幀誤觸空白鍵，先等 1 frame
        yield return null;

        while (_volumeHits < _volumeHitsRequired)
        {
            // 第二次速度稍微加快一點更有手感，但維持輕鬆好按
            float curSpeed = _volumeHits == 0 ? speed : speed * 1.15f;
            _volumeCursor += dir * curSpeed * Time.deltaTime;
            if (_volumeCursor >= 1f) { _volumeCursor = 1f; dir = -1f; }
            else if (_volumeCursor <= 0f) { _volumeCursor = 0f; dir = 1f; }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                if (_volumeCursor >= _volumeZoneMin && _volumeCursor <= _volumeZoneMax)
                {
                    _volumeHits++;
                    if (_volumeHits >= _volumeHitsRequired)
                    {
                        StoryAudioPlayer.Instance?.StopAiDrama();
                        _volumeFeedback = "✔ 音量已調到靜音！現在阿公聽得見奶奶了！";
                    }
                    else
                    {
                        StoryAudioPlayer.Instance?.SetAiDramaVolume(0.4f);
                        _volumeFeedback = $"✔ 成功降低音量！（{_volumeHits} / {_volumeHitsRequired}）再按一次調到靜音！";
                    }
                    yield return new WaitForSeconds(0.55f);
                }
                else
                {
                    _volumeFeedback = "差一點點！等白色指標進到綠色「安靜區」再按 [ Space ] 喔！";
                }
            }

            yield return null;
        }

        yield return new WaitForSeconds(0.5f);
        _volumeGameActive = false;

        if (GameManager.Instance != null) GameManager.Instance.SetInterrupted("VolumeMiniGame", false);
        if (pc != null) pc.SetControlLock("VolumeMiniGame", false);

        // SND02：阿公手機靜音後響起老奶奶哼歌與輕咳
        StoryAudioPlayer.Instance?.PlayGrandmaHum();
        StoryAudioPlayer.Instance?.PlayCough();
    }

    private IEnumerator ShowFallbackNoticeRoutine(string title, string body, string buttonText, Texture2D image = null)
    {
        _fallbackNoticeImage = image;
        PlayerController pc = player != null ? player.GetComponent<PlayerController>() : FindFirstObjectByType<PlayerController>();
        if (pc != null) pc.SetControlLock("StoryFallbackUI", true);
        if (GameManager.Instance != null) GameManager.Instance.SetInterrupted("StoryFallbackUI", true);

        bool done = false;
        _fallbackNoticeTitle = title;
        _fallbackNoticeBody = body;
        _fallbackNoticeButton = buttonText;
        _fallbackNoticeCallback = () =>
        {
            _fallbackNoticeActive = false;
            done = true;
        };
        _fallbackNoticeActive = true;

        while (!done) yield return null;

        _fallbackNoticeImage = null;
        if (GameManager.Instance != null) GameManager.Instance.SetInterrupted("StoryFallbackUI", false);
        if (pc != null) pc.SetControlLock("StoryFallbackUI", false);
    }

    private static string GetItemDisplayName(ItemType type)
    {
        switch (type)
        {
            case ItemType.NicotinePatch: return "尼古丁貼片";
            case ItemType.NicotineGum: return "尼古丁口嚼錠";
            case ItemType.NicotineSpray: return "尼古丁戒菸噴霧";
            default: return type.ToString();
        }
    }

    private IEnumerator RunClearMonstersStep(string targetId, int count)
    {
        if (SmokeMonsterSpawner.Instance == null || count <= 0) yield break;

        StoryActorMarker marker = StoryActorMarker.Find(targetId);
        List<SmokeMonster> spawned = SmokeMonsterSpawner.Instance.SpawnStoryMonstersAt(
            marker != null ? marker.transform : null,
            count,
            $"Story{currentStoryIndex}_Monster");

        while (spawned.Count > 0)
        {
            int alive = 0;
            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i] != null && !spawned[i].IsDefeated) alive++;
            }
            if (alive == 0) break;
            yield return new WaitForSeconds(0.25f);
        }
    }

    private IEnumerator WaitUntilInteractedWithoutOverlap(Func<bool> isDone, string farHint)
    {
        PlayerInteractor interactor = player != null
            ? player.GetComponent<PlayerInteractor>()
            : FindFirstObjectByType<PlayerInteractor>();

        bool lastFocused = false;
        if (!string.IsNullOrWhiteSpace(farHint))
            TaskHint.SetTask("StoryEvent", farHint);

        while (!isDone())
        {
            bool focused = interactor != null && interactor.CurrentTarget != null;
            if (focused != lastFocused)
            {
                lastFocused = focused;
                if (focused)
                {
                    // 靠近目標已顯示「按 E ...」時，用空白覆蓋任務提示（同時蓋住底層 Phase 提示），徹底避免重疊與重複
                    TaskHint.SetTask("StoryEvent", " ");
                }
                else if (!string.IsNullOrWhiteSpace(farHint))
                {
                    TaskHint.SetTask("StoryEvent", farHint);
                }
            }
            yield return null;
        }

        // 互動完成後若剛才是空白覆蓋，清掉空白
        if (lastFocused)
        {
            TaskHint.ClearTask("StoryEvent");
        }
    }

    private IEnumerator RunInteractStep(int oneBased, string targetId, string prompt, string stepTaskHint)
    {
        List<StoryActorMarker> markers = StoryActorMarker.FindAll(targetId);
        if (markers.Count == 0)
        {
            Debug.LogWarning($"[StoryEventDirector] 找不到 Interact 目標 StoryActorMarker (Id=\"{targetId}\")，自動略過避免卡關。", this);
            yield break;
        }

        // 若目標不是求助 NPC 本人，等待玩家走過去互動期間讓求助 NPC（例：小男孩）跟著玩家一起走
        GameObject helperObj = GetNpc(oneBased);
        bool helperShouldFollow = helperObj != null && helperObj.activeSelf;
        if (helperShouldFollow)
        {
            for (int i = 0; i < markers.Count; i++)
            {
                if (markers[i].gameObject == helperObj)
                {
                    helperShouldFollow = false;
                    break;
                }
            }
        }

        bool done = false;
        Coroutine followCo = helperShouldFollow ? StartCoroutine(HelperFollowPlayerRoutine(helperObj, () => done)) : null;

        bool multiTarget = markers.Count > 1;
        for (int i = 0; i < markers.Count; i++)
        {
            if (!markers[i].gameObject.activeSelf) markers[i].gameObject.SetActive(true);
            // 多個目標（例：朋友 A 與朋友 B）時，所有目標都可按 E 互動且頭上都顯示綠色箭頭
            markers[i].ArmInteract(prompt, () => done = true, showArrowAlways: multiTarget);
        }

        yield return WaitUntilInteractedWithoutOverlap(() => done, stepTaskHint);

        if (followCo != null) StopCoroutine(followCo);

        // 其中一個互動完成後，立刻解除全部目標的互動與箭頭
        for (int i = 0; i < markers.Count; i++)
        {
            if (markers[i] != null) markers[i].DisarmInteract();
        }
    }

    /// <summary>在故事場景中等待玩家去找吸菸者時，讓求助 NPC（例：小男孩、老奶奶）跟著玩家一起走（鎖定地面高度不沉入地底）。</summary>
    private IEnumerator HelperFollowPlayerRoutine(GameObject helperNpc, Func<bool> stopCondition)
    {
        if (helperNpc == null) yield break;

        CharacterController cc = helperNpc.GetComponent<CharacterController>();
        float fixedY = helperNpc.transform.position.y;

        while (!stopCondition() && helperNpc != null && player != null)
        {
            Vector3 to = player.position - helperNpc.transform.position;
            to.y = 0f;
            if (to.magnitude > 1.8f)
            {
                // 【A 修改 B 的檔案，2026-12-17】老奶奶等設定了「靠近玩家走慢」的 NPC：遠的時候快、靠近時慢
                float followSpeed = NpcAnimationDriver.AdjustFollowSpeed(helperNpc.transform, to.magnitude, 4.2f);
                Vector3 step = to.normalized * (followSpeed * Time.deltaTime);
                if (cc != null && cc.enabled)
                {
                    cc.Move(step);
                }
                else
                {
                    helperNpc.transform.position += step;
                }

                // 鎖定在原本站立的地面高度，避免圓柱體 NPC 被重力壓進地板
                Vector3 pos = helperNpc.transform.position;
                if (Mathf.Abs(pos.y - fixedY) > 0.001f)
                {
                    bool hadCc = cc != null && cc.enabled;
                    if (hadCc) cc.enabled = false;
                    pos.y = fixedY;
                    helperNpc.transform.position = pos;
                    if (hadCc) cc.enabled = true;
                }

                if (to.sqrMagnitude > 0.0001f)
                {
                    helperNpc.transform.rotation = Quaternion.Slerp(
                        helperNpc.transform.rotation,
                        Quaternion.LookRotation(to),
                        Time.deltaTime * 10f);
                }
            }
            else if (to.sqrMagnitude > 0.0001f)
            {
                // 【A 經使用者授權修改 B 的檔案，2026-12-15】停下來時也轉向玩家（換成角色模型後看得出正面背面）
                helperNpc.transform.rotation = Quaternion.Slerp(
                    helperNpc.transform.rotation,
                    Quaternion.LookRotation(to),
                    Time.deltaTime * 8f);
            }
            yield return null;
        }
    }

    private IEnumerator RunMedicalRecordStep(ScriptableObject recordData)
    {
        bool closed = false;
        if (TryShowMedicalRecordUI(recordData, () => closed = true))
        {
            while (!closed) yield return null;
            yield break;
        }

        // 方案 A：C19 就診紀錄畫面尚未合併前顯示暫代就診紀錄視窗
        yield return ShowFallbackNoticeRoutine(
            "【女孩的手機就診紀錄】",
            "日期：2026/10/12、2026/10/28、2026/11/15\n症狀：反覆咳嗽、胸悶、呼吸道過敏不適\n醫囑：建議避免接觸二手菸環境（正式手機畫面待 C19 整合）",
            "關閉紀錄（繼續對話）");
    }

    private IEnumerator RunSceneActionStep(int oneBased, string targetId, string actionId)
    {
        StoryLocationController slc = null;
        StoryActorMarker marker = StoryActorMarker.Find(targetId);
        if (marker != null) slc = marker.GetComponentInParent<StoryLocationController>();

        if (slc == null)
        {
            Transform defaultPoint = GetDefaultStoryPoint(oneBased);
            if (defaultPoint != null) slc = defaultPoint.GetComponent<StoryLocationController>();
        }

        if (slc != null)
        {
            yield return StartCoroutine(slc.PlaySceneAction(actionId));
        }
    }

    private IEnumerator RunRewardTalkStep(int oneBased, StoryStep step)
    {
        StoryActorMarker marker = StoryActorMarker.Find(step.TargetId);
        GameObject npcObj = marker != null ? marker.gameObject : GetNpc(oneBased);
        if (npcObj == null)
        {
            Debug.LogWarning($"[StoryEventDirector] 找不到 RewardTalk 目標 (Id=\"{step.TargetId}\")。", this);
            yield break;
        }

        // 若是街頭求救（NeedsHelp 且 NPC 還沒出現），讓 NPC 跑向玩家
        if (step.IconState == NpcIconState.NeedsHelp && !npcObj.activeSelf)
        {
            yield return StartCoroutine(RunNpcArriveOnlyRoutine(oneBased));
        }
        else if (!npcObj.activeSelf)
        {
            npcObj.SetActive(true);
        }

        if (marker == null)
        {
            marker = npcObj.GetComponent<StoryActorMarker>();
            if (marker == null) marker = npcObj.AddComponent<StoryActorMarker>();
        }

        marker.SetNpcIconState(step.IconState);

        bool interacted = false;
        marker.ArmInteract(step.InteractPrompt, () => interacted = true);
        yield return WaitUntilInteractedWithoutOverlap(() => interacted, step.TaskHint);

        marker.SetNpcIconState(NpcIconState.None);
        keepNpcInFront = false;
        SetArriveLock(false);

        if ((step.Dialogue != null && step.Dialogue.Lines != null && step.Dialogue.Lines.Count > 0)
            || (step.InlineDialogue != null && step.InlineDialogue.Count > 0))
        {
            yield return RunDialogueStep(step.Dialogue, step.InlineDialogue);
        }
    }

    private IEnumerator RunGiveItemStep(ItemType itemType)
    {
        bool closed = false;
        ItemRewards.Grant(itemType, () => closed = true);
        if (closed)
        {
            // 同步立刻回呼代表 C19 道具取得畫面還沒合併 → 顯示暫代道具取得視窗
            string itemName = GetItemDisplayName(itemType);
            string phaseNote = itemType != ItemType.NicotineSpray ? "\n此道具將於第三階段使用。" : "";
            yield return ShowFallbackNoticeRoutine(
                $"✦ 獲得新道具！{itemName} × 1 ✦",
                $"（正式道具取得畫面由組員 C 的 C19 負責，合併後會自動替換）\n使用時應依照醫療專業人員或產品使用說明正確使用。{phaseNote}",
                "確認（收進背包）");
        }
        else
        {
            while (!closed) yield return null;
        }
    }

    private IEnumerator RunReturnToStreetStep(int eventIndex, int oneBased)
    {
        Transform storyLoc = GetDefaultStoryPoint(oneBased);
        if (storyLoc != null)
        {
            StoryLocationController slc = storyLoc.GetComponent<StoryLocationController>();
            if (slc != null) slc.EndLocationForSequence();
        }

        SetFullLock(true);
        bool arrived = false;
        if (StoryTeleporter.Instance != null)
        {
            if (_hasSavedStreetPose)
            {
                StoryTeleporter.Instance.Teleport(player, _savedStreetPos, _savedStreetRot, null, () => arrived = true);
                while (!arrived) yield return null;
            }
            else if (streetReturnPoint != null)
            {
                StoryTeleporter.Instance.Teleport(player, streetReturnPoint, null, () => arrived = true);
                while (!arrived) yield return null;
            }
        }
        _hasSavedStreetPose = false;

        SetPlayerControl(true);
        SetFullLock(false);
        TaskHint.ClearTask("StoryEvent");
        isEventActive = false;
        isRefused = false;
        keepNpcInFront = false;

        GameObject npc = GetNpc(oneBased);
        if (npc != null) npc.SetActive(false);

        PhaseManager.Instance?.ReportEventCompleted(eventIndex);
    }

    // ═══════════════════════════ NPC 跑向玩家與舊版相容流程 ═══════════════════════════

    private Vector3 GetFlatCameraForward()
    {
        Camera cam = Camera.main;
        Vector3 f = cam != null ? cam.transform.forward : player.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.001f) f = player.forward;
        return f.normalized;
    }

    private const float StuckCheckSeconds = 0.4f;
    private const float StuckMinDistance = 0.15f;
    private const float PathCheckHeight = 0.8f;
    private const float PathCheckRadius = 0.4f;

    private bool IsPathClear(Vector3 fromGround, Vector3 toGround, GameObject npc)
    {
        Vector3 a = fromGround + Vector3.up * PathCheckHeight;
        Vector3 b = new Vector3(toGround.x, fromGround.y, toGround.z) + Vector3.up * PathCheckHeight;
        Vector3 dir = b - a;
        float dist = dir.magnitude;
        if (dist < 0.01f) return true;

        foreach (RaycastHit h in Physics.SphereCastAll(a, PathCheckRadius, dir / dist, dist, ~0, QueryTriggerInteraction.Ignore))
        {
            if (player != null && h.transform.IsChildOf(player)) continue;
            if (npc != null && h.transform.IsChildOf(npc.transform)) continue;
            return false;
        }
        return true;
    }

    private IEnumerator GlideToFrontRoutine(CharacterController cc, Transform npc, float speed, float footOffset, bool fromKeepInFront)
    {
        cc.enabled = false;
        float timeout = 3f;
        while (timeout > 0f && npc != null && (!fromKeepInFront || keepNpcInFront))
        {
            Vector3 target = player.position + GetFlatCameraForward() * stopDistance;
            Vector3 to = target - npc.position;
            to.y = 0f;
            if (to.magnitude <= 0.3f) break;

            Vector3 next = npc.position + Vector3.ClampMagnitude(to, Mathf.Max(1f, speed) * Time.deltaTime);
            float footY = npc.position.y - footOffset;
            float bestY = footY;
            float bestDiff = float.MaxValue;
            foreach (RaycastHit h in Physics.RaycastAll(next + Vector3.up * 3f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.transform.IsChildOf(npc) || (player != null && h.transform.IsChildOf(player))) continue;
                if (h.normal.y < 0.7f) continue;
                float diff = Mathf.Abs(h.point.y - footY);
                if (diff < bestDiff) { bestDiff = diff; bestY = h.point.y; }
            }
            if (bestDiff < 0.5f) next.y = bestY + footOffset;
            npc.position = next;
            npc.rotation = Quaternion.Slerp(npc.rotation, Quaternion.LookRotation(to), Time.deltaTime * 10f);

            timeout -= Time.deltaTime;
            yield return null;
        }
        if (npc != null && (!fromKeepInFront || keepNpcInFront)) cc.enabled = true;
    }

    private Vector3 FindEdgeSpawn(GameObject npc = null)
    {
        Camera cam = Camera.main;
        float halfHFov = 30f;
        if (cam != null)
        {
            float vFov = cam.fieldOfView * Mathf.Deg2Rad;
            halfHFov = Mathf.Atan(Mathf.Tan(vFov * 0.5f) * cam.aspect) * Mathf.Rad2Deg;
        }

        Vector3 flatForward = GetFlatCameraForward();
        float baseSide = UnityEngine.Random.value < 0.5f ? -1f : 1f;

        for (int i = 0; i < 30; i++)
        {
            float side = (i % 2 == 0) ? baseSide : -baseSide;
            float yaw = side * (halfHFov + edgeMarginDegrees + UnityEngine.Random.Range(0f, 10f));
            Vector3 dir = Quaternion.Euler(0, yaw, 0) * flatForward;
            float dist = UnityEngine.Random.Range(spawnMinDistance, spawnMaxDistance);
            Vector3 p = player.position + dir * dist;

            Vector3 origin = new Vector3(p.x, player.position.y + 3f, p.z);
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 8f)) continue;
            if (Mathf.Abs(hit.point.y - player.position.y) > 1.5f) continue;
            if (Physics.CheckSphere(hit.point + Vector3.up * 1.0f, 0.5f)) continue;
            Vector3 front = player.position + flatForward * stopDistance;
            if (!IsPathClear(hit.point, front, npc)) continue;
            return hit.point;
        }

        Vector3 fallback = player.position + (flatForward + Vector3.Cross(Vector3.up, flatForward)).normalized * spawnMinDistance;
        fallback.y = player.position.y;
        return fallback;
    }

    private GameObject EnsureNpc(int index)
    {
        GameObject npc = GetNpc(index);
        if (npc != null) return npc;

        npc = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        npc.name = "TempNPC_" + index;
        npc.transform.localScale = new Vector3(0.7f, index == 1 ? 0.6f : 0.9f, 0.7f);
        Color c = index == 1 ? Color.yellow : (index == 2 ? new Color(1f, 0.4f, 0.7f) : Color.magenta);
        npc.GetComponent<Renderer>().material.color = c;
        footOffsets[index] = npc.transform.localScale.y;
        if (index == 1) boyStreetNPC = npc;
        else if (index == 2) girlStreetNPC = npc;
        else grandmaStreetNPC = npc;
        Debug.LogWarning($"[StoryEventDirector] 事件 {index} 沒有指定 NPC，已臨時生成膠囊。");
        return npc;
    }

    private void MoveNpc(CharacterController cc, Transform npc, Vector3 toTarget, float speed)
    {
        // 【A 修改 B 的檔案，2026-12-17】老奶奶等設定了「靠近玩家走慢」的 NPC：遠的時候快、靠近時慢
        if (player != null)
        {
            Vector3 toPlayer = player.position - npc.position;
            toPlayer.y = 0f;
            speed = NpcAnimationDriver.AdjustFollowSpeed(npc, toPlayer.magnitude, speed);
        }
        Vector3 move = toTarget.normalized * speed;
        move.y = -9.8f;
        cc.Move(move * Time.deltaTime);
        if (toTarget.sqrMagnitude > 0.0001f)
            npc.rotation = Quaternion.Slerp(npc.rotation, Quaternion.LookRotation(toTarget), Time.deltaTime * 10f);
    }

    private IEnumerator RunNpcArriveOnlyRoutine(int index)
    {
        GameObject npc = EnsureNpc(index);
        SimpleStoryNPC existingSimple = npc.GetComponent<SimpleStoryNPC>();
        if (existingSimple != null) existingSimple.npcName = GetNpcDisplayName(index);

        CharacterController cc = npc.GetComponent<CharacterController>();
        if (cc == null)
        {
            CapsuleCollider cap = npc.GetComponent<CapsuleCollider>();
            cc = npc.AddComponent<CharacterController>();
            if (cap != null)
            {
                cc.radius = cap.radius;
                cc.height = cap.height;
                cc.center = cap.center;
            }
        }

        foreach (Renderer r in npc.GetComponentsInChildren<Renderer>(true)) r.enabled = true;

        SetArriveLock(true, lockInteract: true);

        Vector3 spawnGround = FindEdgeSpawn(npc);
        cc.enabled = false;
        npc.transform.position = spawnGround + Vector3.up * footOffsets[index];
        npc.SetActive(true);
        cc.enabled = true;

        // 確保 NPC 停在 PlayerInteractor 的 2.5m 互動範圍內（上限 1.7m）
        float effectiveStop = Mathf.Min(stopDistance, 1.7f);

        Vector3 firstTarget = player.position + GetFlatCameraForward() * effectiveStop;
        Vector3 first = firstTarget - npc.transform.position;
        first.y = 0f;
        float baseSpeed = Mathf.Max(0.1f, first.magnitude) / Mathf.Max(0.5f, arriveSeconds * 0.85f);

        float timeout = arriveSeconds + 3f;
        // 【A 修改 B 的檔案，2026-12-17】靠近玩家會走慢的 NPC（老奶奶）多給一點時間走到
        NpcAnimationDriver slowDriver = npc.GetComponent<NpcAnimationDriver>();
        if (slowDriver != null && slowDriver.UsesNearFollowSpeed) timeout += slowDriver.NearFollowExtraSeconds;
        float stuckTimer = 0f;
        Vector3 stuckCheckPos = npc.transform.position;
        while (timeout > 0f)
        {
            Vector3 target = player.position + GetFlatCameraForward() * effectiveStop;
            Vector3 to = target - npc.transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist <= 0.3f) break;

            float slow = Mathf.Clamp01(dist / 1.5f);
            MoveNpc(cc, npc.transform, to, baseSpeed * Mathf.Lerp(0.5f, 1f, slow));

            stuckTimer += Time.deltaTime;
            if (stuckTimer >= StuckCheckSeconds)
            {
                Vector3 moved = npc.transform.position - stuckCheckPos;
                moved.y = 0f;
                if (moved.magnitude < StuckMinDistance)
                {
                    yield return StartCoroutine(GlideToFrontRoutine(cc, npc.transform, baseSpeed, footOffsets[index], false));
                    break;
                }
                stuckTimer = 0f;
                stuckCheckPos = npc.transform.position;
            }

            timeout -= Time.deltaTime;
            yield return null;
        }

        Vector3 face = player.position - npc.transform.position;
        face.y = 0f;
        if (face.sqrMagnitude > 0.001f) npc.transform.rotation = Quaternion.LookRotation(face);

        // NPC 跑到位後解除移動與互動鎖，讓玩家一定可以靠近並按 E 互動
        SetArriveLock(false);

        keepNpcInFront = true;
        StartCoroutine(KeepNpcInFrontRoutine(cc, npc.transform, footOffsets[index]));
    }

    private IEnumerator NPCRunToPlayerRoutine(int index)
    {
        yield return StartCoroutine(RunNpcArriveOnlyRoutine(index));

        GameObject npc = GetNpc(index);
        if (npc != null)
        {
            SimpleStoryNPC script = npc.GetComponent<SimpleStoryNPC>();
            if (script == null) script = npc.AddComponent<SimpleStoryNPC>();
            script.InitNPC(index);
            script.ReadyToTalk();
        }
    }

    private IEnumerator KeepNpcInFrontRoutine(CharacterController cc, Transform npc, float footOffset)
    {
        float stuckTimer = 0f;
        Vector3 stuckCheckPos = npc.position;
        float effectiveStop = Mathf.Min(stopDistance, 1.7f);
        while (keepNpcInFront && npc != null && cc != null && cc.enabled)
        {
            Vector3 target = player.position + GetFlatCameraForward() * effectiveStop;
            Vector3 to = target - npc.position;
            to.y = 0f;
            if (to.magnitude > 0.5f)
            {
                MoveNpc(cc, npc, to, 7f);

                stuckTimer += Time.deltaTime;
                if (stuckTimer >= StuckCheckSeconds)
                {
                    Vector3 moved = npc.position - stuckCheckPos;
                    moved.y = 0f;
                    if (moved.magnitude < StuckMinDistance)
                        yield return StartCoroutine(GlideToFrontRoutine(cc, npc, 7f, footOffset, true));
                    stuckTimer = 0f;
                    stuckCheckPos = npc.position;
                }
            }
            else
            {
                stuckTimer = 0f;
                stuckCheckPos = npc.position;
                Vector3 face = player.position - npc.position;
                face.y = 0f;
                if (face.sqrMagnitude > 0.001f)
                    npc.rotation = Quaternion.Slerp(npc.rotation, Quaternion.LookRotation(face), Time.deltaTime * 8f);
            }
            yield return null;
        }
    }

    public void AcceptHelpAndProceed()
    {
        keepNpcInFront = false;
        isRefused = false;
        SetFullLock(true);
        SetArriveLock(false);
        PhaseManager.Instance?.ReportEventAccepted(currentStoryIndex - 1);

        Transform targetLoc = GetDefaultStoryPoint(currentStoryIndex);

        GameObject npcObj = GetNpc(currentStoryIndex);
        Transform npcToBring = npcObj != null ? npcObj.transform : null;
        CharacterController cc = npcToBring != null ? npcToBring.GetComponent<CharacterController>() : null;
        if (cc != null) cc.enabled = false;

        int storyIdx = currentStoryIndex;
        StoryTeleporter.Instance.Teleport(player, targetLoc, npcToBring, () =>
        {
            if (cc != null) cc.enabled = true;
            SetPlayerControl(true);
            SetFullLock(false);

            // B20：故事一、二已移除菸怪，SmokeMonsterSpawner 只在故事三生怪
            if (SmokeMonsterSpawner.Instance != null)
                SmokeMonsterSpawner.Instance.SpawnStoryMonsters(storyIdx);

            if (targetLoc != null)
            {
                StoryLocationController slc = targetLoc.GetComponent<StoryLocationController>();
                if (slc != null)
                {
                    if (npcToBring != null) slc.helperNPC = npcToBring;
                    slc.StartStoryMonitoring();
                }
            }
        });
    }

    public void RefuseHelpPunishment()
    {
        keepNpcInFront = false;
        isRefused = true;
        SetPlayerControl(true);
        SetArriveLock(false);
        PhaseManager.Instance?.ReportHelpRefused(currentStoryIndex - 1);

        StartCoroutine(RefusedFollowRoutine());
    }

    private IEnumerator RefusedFollowRoutine()
    {
        GameObject npc = GetNpc(currentStoryIndex);
        CharacterController cc = npc != null ? npc.GetComponent<CharacterController>() : null;

        while (isRefused && npc != null)
        {
            Vector3 to = player.position - npc.transform.position;
            to.y = 0f;
            if (to.magnitude > 2.0f && cc != null && cc.enabled)
                MoveNpc(cc, npc.transform, to, 4.5f);
            yield return null;
        }
    }

    public void ReturnToStreet()
    {
        SetFullLock(true);
        StoryTeleporter.Instance.Teleport(player, streetReturnPoint, null, () =>
        {
            SetPlayerControl(true);
            SetFullLock(false);
            isEventActive = false;
            isRefused = false;
            keepNpcInFront = false;
            GameObject npc = GetNpc(currentStoryIndex);
            if (npc != null) npc.SetActive(false);
            PhaseManager.Instance?.ReportEventCompleted(currentStoryIndex - 1);
        });
    }

    public void SetPlayerControl(bool enabled)
    {
        if (player == null) return;
        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc != null) pc.SetControlEnabled(enabled);
    }

    private const string ArriveLockKey = "StoryNpcArrive";
    private static readonly PlayerAction[] ArriveMoveActions =
    {
        PlayerAction.Move, PlayerAction.Jump, PlayerAction.Run,
        PlayerAction.Attack, PlayerAction.UseItem,
    };

    private void SetFullLock(bool locked)
    {
        if (player == null) return;
        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc == null) return;
        foreach (PlayerAction action in (PlayerAction[])Enum.GetValues(typeof(PlayerAction)))
            pc.SetActionLocked(action, "StoryTeleport", locked);
    }

    private void SetArriveLock(bool locked, bool lockInteract = true)
    {
        if (player == null) return;
        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc == null) return;
        for (int i = 0; i < ArriveMoveActions.Length; i++)
            pc.SetActionLocked(ArriveMoveActions[i], ArriveLockKey, locked);
        pc.SetActionLocked(PlayerAction.Interact, ArriveLockKey, locked && lockInteract);
    }

    // A21（A 代改）：原本的 7／8／9 跳關（沒判斷 devMode、和 DevHotkeys 撞鍵）已移除，
    // 改用 A 的 DevHotkeys「Shift + 7／8／9」→ PhaseManager.DevJumpToStory，走正式的 OnStoryEventRequested 流程。

    private void OnGUI()
    {
        if (_fallbackChoiceActive && _fallbackChoiceOptions != null)
        {
            float bw = Mathf.Min(720, Screen.width - 40);
            float bh = 110 + _fallbackChoiceOptions.Count * 54;
            float bx = (Screen.width - bw) / 2f;
            float by = (Screen.height - bh) / 2f;

            GUI.Box(new Rect(bx, by, bw, bh), "");
            GUIStyle titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            titleStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(bx + 20, by + 16, bw - 40, 56), _fallbackChoicePrompt ?? "", titleStyle);

            for (int i = 0; i < _fallbackChoiceOptions.Count; i++)
            {
                if (GUI.Button(new Rect(bx + 40, by + 84 + i * 54, bw - 80, 44), _fallbackChoiceOptions[i]))
                {
                    Action<int> cb = _fallbackChoiceCallback;
                    _fallbackChoiceCallback = null;
                    cb?.Invoke(i);
                    break;
                }
            }
        }

        if (_fallbackNoticeActive)
        {
            float bw = Mathf.Min(680, Screen.width - 40);
            float bh = 230;

            // 【D12】有圖片時：視窗加高，圖片放在標題下方，照原比例縮放（最大約 540 × 360，也不超過畫面高度的一半）
            float imgW = 0f, imgH = 0f;
            if (_fallbackNoticeImage != null && _fallbackNoticeImage.width > 0 && _fallbackNoticeImage.height > 0)
            {
                float aspect = (float)_fallbackNoticeImage.width / _fallbackNoticeImage.height;
                imgW = Mathf.Min(540f, bw - 60f);
                imgH = imgW / aspect;
                float maxH = Mathf.Min(360f, Screen.height * 0.5f);
                if (imgH > maxH) { imgH = maxH; imgW = imgH * aspect; }
                bh += imgH + 12f;
            }

            float bx = (Screen.width - bw) / 2f;
            float by = (Screen.height - bh) / 2f;

            GUI.Box(new Rect(bx, by, bw, bh), "");

            if (imgH > 0f)
            {
                GUI.DrawTexture(new Rect(bx + (bw - imgW) / 2f, by + 64, imgW, imgH), _fallbackNoticeImage, ScaleMode.ScaleToFit);
            }

            GUIStyle titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            titleStyle.normal.textColor = Color.yellow;
            GUI.Label(new Rect(bx + 20, by + 18, bw - 40, 40), _fallbackNoticeTitle, titleStyle);

            GUIStyle bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            bodyStyle.normal.textColor = Color.white;
            float bodyY = imgH > 0f ? by + 64 + imgH + 12f : by + 64;
            GUI.Label(new Rect(bx + 30, bodyY, bw - 60, 86), _fallbackNoticeBody, bodyStyle);

            if (GUI.Button(new Rect(bx + (bw - 260) / 2f, by + bh - 62, 260, 44), _fallbackNoticeButton))
            {
                Action cb = _fallbackNoticeCallback;
                _fallbackNoticeCallback = null;
                cb?.Invoke();
            }
        }

        if (_volumeGameActive)
        {
            float bw = Mathf.Min(640, Screen.width - 40);
            float bh = 230;
            float bx = (Screen.width - bw) / 2f;
            float by = (Screen.height - bh) / 2f;

            GUI.Box(new Rect(bx, by, bw, bh), "");

            int volPercent = _volumeHits == 0 ? 100 : (_volumeHits == 1 ? 50 : 0);
            string volLabel = volPercent == 0 ? "🔇 靜音 (0%)" : $"🔊 AI 短劇音量：{volPercent}%";

            GUIStyle headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            headerStyle.normal.textColor = Color.yellow;
            GUI.Label(new Rect(bx + 20, by + 16, bw - 40, 36), $"調小阿公的手機音量（{_volumeHits} / {_volumeHitsRequired}）  {volLabel}", headerStyle);

            // 進度條底槽
            float barX = bx + 48;
            float barY = by + 84;
            float barW = bw - 96;
            float barH = 38;
            Color oldColor = GUI.color;

            GUI.color = new Color(0.18f, 0.18f, 0.22f, 0.95f);
            GUI.DrawTexture(new Rect(barX, barY, barW, barH), Texture2D.whiteTexture);

            // 綠色安靜區
            GUI.color = new Color(0.2f, 0.85f, 0.4f, 0.95f);
            float zoneX = barX + barW * _volumeZoneMin;
            float zoneW = barW * (_volumeZoneMax - _volumeZoneMin);
            GUI.DrawTexture(new Rect(zoneX, barY, zoneW, barH), Texture2D.whiteTexture);

            // 左右滑動的白色指標
            GUI.color = Color.white;
            float cursorW = 10f;
            float cursorX = barX + barW * _volumeCursor - cursorW * 0.5f;
            GUI.DrawTexture(new Rect(cursorX, barY - 6, cursorW, barH + 12), Texture2D.whiteTexture);

            GUI.color = oldColor;

            GUIStyle hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            hintStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(bx + 24, by + 144, bw - 48, 64), _volumeFeedback, hintStyle);
        }
    }

    // ═══════════════════════════ C18／C19／C20 介面反射橋接（免編譯相依） ═══════════════════════════

    private static Type FindTypeByName(string typeName)
    {
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            Type t = assemblies[i].GetType(typeName, false);
            if (t != null) return t;
        }
        return null;
    }

    private static object GetSingletonInstance(string typeName, out Type uiType)
    {
        uiType = FindTypeByName(typeName);
        if (uiType == null) return null;
        PropertyInfo prop = uiType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        object inst = prop != null ? prop.GetValue(null) : null;
        if (inst == null || (inst is MonoBehaviour mb && !mb.isActiveAndEnabled)) return null;
        return inst;
    }

    private static bool TryShowChoiceUI(string prompt, IReadOnlyList<string> options, Action<int> onSelected)
    {
        object inst = GetSingletonInstance("ChoiceUI", out Type uiType);
        if (inst == null) return false;
        MethodInfo m = uiType.GetMethod("Show", BindingFlags.Public | BindingFlags.Instance, null,
            new[] { typeof(string), typeof(IReadOnlyList<string>), typeof(Action<int>) }, null);
        if (m == null) return false;
        m.Invoke(inst, new object[] { prompt ?? "", options, onSelected });
        return true;
    }

    private static bool TryShowNarrationUI(ScriptableObject narrationData, IReadOnlyList<string> inlineLines, Action onFinished)
    {
        object inst = GetSingletonInstance("NarrationUI", out Type uiType);
        if (inst == null) return false;

        if (narrationData != null)
        {
            MethodInfo mData = uiType.GetMethod("Show", BindingFlags.Public | BindingFlags.Instance, null,
                new[] { narrationData.GetType(), typeof(Action) }, null);
            if (mData != null)
            {
                mData.Invoke(inst, new object[] { narrationData, onFinished });
                return true;
            }
        }

        if (inlineLines != null && inlineLines.Count > 0)
        {
            Type styleType = FindTypeByName("NarrationStyle");
            if (styleType != null && styleType.IsEnum)
            {
                MethodInfo mLines = uiType.GetMethod("Show", BindingFlags.Public | BindingFlags.Instance, null,
                    new[] { typeof(IReadOnlyList<string>), styleType, typeof(Action) }, null);
                if (mLines != null)
                {
                    object style = Enum.Parse(styleType, "Subtitle");
                    mLines.Invoke(inst, new object[] { inlineLines, style, onFinished });
                    return true;
                }
            }
        }
        return false;
    }

    private static bool TryPlayMiniGameHost(MiniGameType miniGame, Action onFinished)
    {
        object inst = GetSingletonInstance("MiniGameHost", out Type uiType);
        if (inst == null) return false;
        MethodInfo m = uiType.GetMethod("Play", BindingFlags.Public | BindingFlags.Instance, null,
            new[] { typeof(MiniGameType), typeof(Action) }, null);
        if (m == null) return false;
        m.Invoke(inst, new object[] { miniGame, onFinished });
        return true;
    }

    private static bool TryShowMedicalRecordUI(ScriptableObject recordData, Action onClosed)
    {
        object inst = GetSingletonInstance("MedicalRecordUI", out Type uiType);
        if (inst == null || recordData == null) return false;
        MethodInfo m = uiType.GetMethod("Show", BindingFlags.Public | BindingFlags.Instance, null,
            new[] { recordData.GetType(), typeof(Action) }, null);
        if (m == null) return false;
        m.Invoke(inst, new object[] { recordData, onClosed });
        return true;
    }
}

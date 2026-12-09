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
/// - 開發者鍵 7／8／9 改用新版 Input System（Keyboard.current）。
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

    [Header("拒絕處罰設定（舊版相容）")]
    public int punishExtraMonsters = 2;
    public float smokeMaxAlpha = 0.75f;
    public float smokeGrowPerSecond = 0.08f;

    private bool isEventActive = false;
    private int currentStoryIndex = 1; // 1–3（對 PhaseManager 傳 currentStoryIndex - 1）
    private readonly float[] footOffsets = new float[4] { 0.9f, 0.9f, 0.9f, 0.9f };

    private bool keepNpcInFront = false;
    private bool isRefused = false;
    private float smokeAlpha = 0f;

    // 步驟序列備援 OnGUI 選項視窗（C18 ChoiceUI 合併前使用）
    private bool _fallbackChoiceActive = false;
    private string _fallbackChoicePrompt = "";
    private List<string> _fallbackChoiceOptions;
    private Action<int> _fallbackChoiceCallback;

    private PhaseManager subscribedPhaseManager;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (subscribedPhaseManager != null)
            subscribedPhaseManager.OnStoryEventRequested -= HandleStoryEventRequested;
        if (Instance == this) Instance = null;
    }

    private void HandleStoryEventRequested(int phaseIndex)
    {
        TriggerStoryEvent(phaseIndex + 1);
    }

    private void Start()
    {
        subscribedPhaseManager = PhaseManager.Instance;
        if (subscribedPhaseManager != null)
            subscribedPhaseManager.OnStoryEventRequested += HandleStoryEventRequested;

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
        smokeAlpha = 0f;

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

            if (!string.IsNullOrWhiteSpace(step.TaskHint))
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

                case StoryStepType.ClearMonsters:
                    yield return RunClearMonstersStep(step.TargetId, step.MonsterCount);
                    break;

                case StoryStepType.Interact:
                    yield return RunInteractStep(step.TargetId, step.InteractPrompt);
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

                case StoryStepType.ReturnToStreet:
                    yield return RunReturnToStreetStep(eventIndex, oneBased);
                    completedReported = true;
                    break;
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
            smokeAlpha = 0f;
            PhaseManager.Instance?.ReportEventAccepted(eventIndex);
            yield return RunDialogueStep(chosen.Response, chosen.InlineResponse);
        }
        else if (chosen.Outcome == StoryChoiceOutcome.Refuse && (PhaseManager.Instance == null || PhaseManager.Instance.CanRefuse(eventIndex)))
        {
            yield return RunDialogueStep(chosen.Response, chosen.InlineResponse);

            keepNpcInFront = false;
            isRefused = true;
            TaskHint.ClearTask("StoryEvent");
            SetArriveLock(false);
            SetPlayerControl(true);
            PhaseManager.Instance?.ReportHelpRefused(eventIndex);

            // NPC 跟隨玩家，等玩家回頭對 NPC 按 E 再重問同一個選項
            StartCoroutine(RefusedFollowRoutine());

            GameObject npcObj = GetNpc(oneBased);
            bool reTalked = false;
            if (npcObj != null)
            {
                SimpleStoryNPC npcScript = npcObj.GetComponent<SimpleStoryNPC>();
                if (npcScript == null) npcScript = npcObj.AddComponent<SimpleStoryNPC>();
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
            // Continue（故事一選項 3、故事三選項 2 等，不回報接受／拒絕）
            yield return RunDialogueStep(chosen.Response, chosen.InlineResponse);
        }
    }

    private IEnumerator RunTeleportStep(int oneBased, string targetId)
    {
        StoryActorMarker marker = StoryActorMarker.Find(targetId);
        Transform dest = marker != null ? marker.transform : GetDefaultStoryPoint(oneBased);
        GameObject npcObj = GetNpc(oneBased);
        Transform npcToBring = npcObj != null && npcObj.activeSelf ? npcObj.transform : null;

        if (StoryTeleporter.Instance == null || dest == null)
        {
            Debug.LogWarning($"[StoryEventDirector] 找不到 StoryTeleporter 或傳送目的地 ({targetId})。", this);
            yield break;
        }

        SetFullLock(true);
        SetArriveLock(false);

        bool arrived = false;
        StoryTeleporter.Instance.Teleport(player, dest, npcToBring, () => arrived = true);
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

        Debug.LogWarning($"[StoryEventDirector] 場景中尚未加入 MiniGameHost（C20），暫時略過小互動 {miniGame}。", this);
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

    private IEnumerator RunInteractStep(string targetId, string prompt)
    {
        StoryActorMarker marker = StoryActorMarker.Find(targetId);
        if (marker == null)
        {
            Debug.LogWarning($"[StoryEventDirector] 找不到 Interact 目標 StoryActorMarker (Id=\"{targetId}\")，自動略過避免卡關。", this);
            yield break;
        }

        if (!marker.gameObject.activeSelf) marker.gameObject.SetActive(true);

        bool done = false;
        marker.ArmInteract(prompt, () => done = true);
        while (!done) yield return null;
    }

    private IEnumerator RunMedicalRecordStep(ScriptableObject recordData)
    {
        bool closed = false;
        if (TryShowMedicalRecordUI(recordData, () => closed = true))
        {
            while (!closed) yield return null;
            yield break;
        }

        Debug.LogWarning("[StoryEventDirector] 場景中尚未加入 MedicalRecordUI（C19），暫時略過就診紀錄畫面。", this);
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
        while (!interacted) yield return null;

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
        while (!closed) yield return null;
    }

    private IEnumerator RunReturnToStreetStep(int eventIndex, int oneBased)
    {
        SetFullLock(true);
        bool arrived = false;
        if (StoryTeleporter.Instance != null && streetReturnPoint != null)
        {
            StoryTeleporter.Instance.Teleport(player, streetReturnPoint, null, () => arrived = true);
            while (!arrived) yield return null;
        }

        SetPlayerControl(true);
        SetFullLock(false);
        TaskHint.ClearTask("StoryEvent");
        isEventActive = false;
        isRefused = false;
        keepNpcInFront = false;
        smokeAlpha = 0f;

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
        Vector3 move = toTarget.normalized * speed;
        move.y = -9.8f;
        cc.Move(move * Time.deltaTime);
        if (toTarget.sqrMagnitude > 0.0001f)
            npc.rotation = Quaternion.Slerp(npc.rotation, Quaternion.LookRotation(toTarget), Time.deltaTime * 10f);
    }

    private IEnumerator RunNpcArriveOnlyRoutine(int index)
    {
        GameObject npc = EnsureNpc(index);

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

        Vector3 firstTarget = player.position + GetFlatCameraForward() * stopDistance;
        Vector3 first = firstTarget - npc.transform.position;
        first.y = 0f;
        float baseSpeed = Mathf.Max(0.1f, first.magnitude) / Mathf.Max(0.5f, arriveSeconds * 0.85f);

        float timeout = arriveSeconds + 3f;
        float stuckTimer = 0f;
        Vector3 stuckCheckPos = npc.transform.position;
        while (timeout > 0f)
        {
            Vector3 target = player.position + GetFlatCameraForward() * stopDistance;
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

        // NPC 跑到位後解鎖 Interact（E 鍵），讓 PlayerInteractor 可以互動，其餘移動仍暫時鎖住
        SetArriveLock(true, lockInteract: false);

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
        while (keepNpcInFront && npc != null && cc != null && cc.enabled)
        {
            Vector3 target = player.position + GetFlatCameraForward() * stopDistance;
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
        smokeAlpha = 0f;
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
            smokeAlpha = Mathf.Clamp(smokeAlpha + Time.deltaTime * smokeGrowPerSecond, 0f, smokeMaxAlpha);

            Vector3 to = player.position - npc.transform.position;
            to.y = 0f;
            if (to.magnitude > 2.6f && cc != null && cc.enabled)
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
            smokeAlpha = 0f;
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

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (kb.digit7Key.wasPressedThisFrame) TriggerStoryEvent(1);
        else if (kb.digit8Key.wasPressedThisFrame) TriggerStoryEvent(2);
        else if (kb.digit9Key.wasPressedThisFrame) TriggerStoryEvent(3);
    }

    private void OnGUI()
    {
        if (smokeAlpha > 0f)
        {
            Color old = GUI.color;
            GUI.color = new Color(0.25f, 0.25f, 0.22f, smokeAlpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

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

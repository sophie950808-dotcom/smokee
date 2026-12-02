using System.Collections;
using UnityEngine;

/// <summary>
/// 故事事件導演（三位求助 NPC 通用）：
/// 7=小男孩(強制)  8=女孩(可拒絕)  9=老奶奶(可拒絕)
/// NPC 從畫面邊緣跑進視野，終點會跟著鏡頭走；等待按 E 期間也會保持在鏡頭前方
/// </summary>
public class StoryEventDirector : MonoBehaviour
{
    public static StoryEventDirector Instance { get; private set; }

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

    [Header("拒絕處罰設定")]
    public int punishExtraMonsters = 2;
    public float smokeMaxAlpha = 0.75f;
    public float smokeGrowPerSecond = 0.08f;

    private bool isEventActive = false;
    private int currentStoryIndex = 1;
    private readonly float[] footOffsets = new float[4] { 0.9f, 0.9f, 0.9f, 0.9f };

    private bool keepNpcInFront = false;
    private bool isRefused = false;
    private float smokeAlpha = 0f;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // I3（A 接線）：聽 PhaseManager 的事件通知。A 的編號 0–2 = B 的編號 1–3
    private PhaseManager subscribedPhaseManager;

    private void OnDestroy()
    {
        if (subscribedPhaseManager != null)
            subscribedPhaseManager.OnStoryEventRequested -= HandleStoryEventRequested;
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
            player = GameObject.FindGameObjectWithTag("Player")?.transform;
            if (player == null) player = FindFirstObjectByType<PlayerController>()?.transform;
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

    public void TriggerStoryEvent(int index)
    {
        if (isEventActive) return;
        currentStoryIndex = index;
        isEventActive = true;
        isRefused = false;
        keepNpcInFront = false;
        smokeAlpha = 0f;
        StartCoroutine(NPCRunToPlayerRoutine(index));
    }

    private Vector3 GetFlatCameraForward()
    {
        Camera cam = Camera.main;
        Vector3 f = cam != null ? cam.transform.forward : player.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.001f) f = player.forward;
        return f.normalized;
    }

    // I3（A 修正 NPC 卡住）：NPC 卡住的判斷與保底
    private const float StuckCheckSeconds = 0.4f;   // 每隔幾秒檢查一次有沒有前進
    private const float StuckMinDistance = 0.15f;   // 這段時間前進不到這麼多公尺 = 卡住
    private const float PathCheckHeight = 0.8f;     // 檢查路線時，球的中心離地高度
    private const float PathCheckRadius = 0.4f;     // 檢查路線的球半徑（約 NPC 的粗細）

    /// <summary>I3：從出發點到終點之間，有沒有會擋住 NPC 的東西（忽略玩家、NPC 自己、觸發器）。</summary>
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

    /// <summary>
    /// I3：NPC 被擋住時的保底：暫時關掉角色控制器，直接滑到玩家鏡頭前方，到了再打開。
    /// fromKeepInFront = true 時（等待對話中），接下任務（keepNpcInFront 變 false）就立刻停止，不再打開控制器。
    /// </summary>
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
            // 貼著地面滑：找和目前腳底高度最接近的平地（忽略 NPC 自己與玩家，不會爬上車頂、圍籬）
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
        float baseSide = Random.value < 0.5f ? -1f : 1f;

        for (int i = 0; i < 30; i++)
        {
            float side = (i % 2 == 0) ? baseSide : -baseSide;
            float yaw = side * (halfHFov + edgeMarginDegrees + Random.Range(0f, 10f));
            Vector3 dir = Quaternion.Euler(0, yaw, 0) * flatForward;
            float dist = Random.Range(spawnMinDistance, spawnMaxDistance);
            Vector3 p = player.position + dir * dist;

            Vector3 origin = new Vector3(p.x, player.position.y + 3f, p.z);
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 8f)) continue;
            if (Mathf.Abs(hit.point.y - player.position.y) > 1.5f) continue;
            if (Physics.CheckSphere(hit.point + Vector3.up * 1.0f, 0.5f)) continue;
            // I3（A 修正 NPC 卡住）：出發點到玩家前方之間不能有東西擋住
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

    private IEnumerator NPCRunToPlayerRoutine(int index)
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

        // 跑步、等待對話期間先鎖住玩家移動（I3：只鎖移動等操作，可以轉視角、游標保持鎖定）
        SetArriveLock(true);

        Vector3 spawnGround = FindEdgeSpawn(npc);
        cc.enabled = false;
        npc.transform.position = spawnGround + Vector3.up * footOffsets[index];
        npc.SetActive(true);
        cc.enabled = true;

        SimpleStoryNPC script = npc.GetComponent<SimpleStoryNPC>();
        if (script == null) script = npc.AddComponent<SimpleStoryNPC>();
        script.InitNPC(index);

        Vector3 firstTarget = player.position + GetFlatCameraForward() * stopDistance;
        Vector3 first = firstTarget - npc.transform.position;
        first.y = 0f;
        float baseSpeed = Mathf.Max(0.1f, first.magnitude) / Mathf.Max(0.5f, arriveSeconds * 0.85f);

        float timeout = arriveSeconds + 3f;
        float stuckTimer = 0f;                              // I3（A 修正 NPC 卡住）
        Vector3 stuckCheckPos = npc.transform.position;
        while (timeout > 0f)
        {
            // 終點每一幀都跟著鏡頭正前方走
            Vector3 target = player.position + GetFlatCameraForward() * stopDistance;
            Vector3 to = target - npc.transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist <= 0.3f) break;

            float slow = Mathf.Clamp01(dist / 1.5f);
            MoveNpc(cc, npc.transform, to, baseSpeed * Mathf.Lerp(0.5f, 1f, slow));

            // I3（A 修正 NPC 卡住）：一段時間幾乎沒前進 → 直接滑到玩家前方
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

        script.ReadyToTalk();

        // 等待對話期間，玩家轉視角時 NPC 會移到鏡頭前方，保持在畫面裡
        keepNpcInFront = true;
        StartCoroutine(KeepNpcInFrontRoutine(cc, npc.transform, footOffsets[index]));
    }

    private IEnumerator KeepNpcInFrontRoutine(CharacterController cc, Transform npc, float footOffset)
    {
        float stuckTimer = 0f;                              // I3（A 修正 NPC 卡住）
        Vector3 stuckCheckPos = npc.position;
        while (keepNpcInFront && npc != null && cc != null && cc.enabled)
        {
            Vector3 target = player.position + GetFlatCameraForward() * stopDistance;
            Vector3 to = target - npc.position;
            to.y = 0f;
            if (to.magnitude > 0.5f)
            {
                MoveNpc(cc, npc, to, 7f);

                // I3（A 修正 NPC 卡住）：移動中一段時間幾乎沒前進 → 直接滑到玩家前方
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
        // I3：傳送期間鎖住全部操作（游標保持鎖定），放開 NPC 來時的部分鎖
        SetFullLock(true);
        SetArriveLock(false);
        PhaseManager.Instance?.ReportEventAccepted(currentStoryIndex - 1); // I3（A 接線）

        Transform targetLoc = storyPoint1;
        if (currentStoryIndex == 2) targetLoc = storyPoint2;
        else if (currentStoryIndex == 3) targetLoc = storyPoint3;

        GameObject npcObj = GetNpc(currentStoryIndex);
        Transform npcToBring = npcObj != null ? npcObj.transform : null;
        CharacterController cc = npcToBring != null ? npcToBring.GetComponent<CharacterController>() : null;
        if (cc != null) cc.enabled = false;

        int storyIdx = currentStoryIndex;
        StoryTeleporter.Instance.Teleport(player, targetLoc, npcToBring, () =>
        {
            if (cc != null) cc.enabled = true;
            SetPlayerControl(true);
            SetFullLock(false); // I3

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
        SetArriveLock(false); // I3：放開 NPC 來時的部分鎖
        // I3（A 接線）：「打不掉」與補生成菸怪改由 A 的 PhaseManager／RefusalMonsterSpawner 處理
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
        SetFullLock(true); // I3：傳送回街道期間鎖住全部操作（游標保持鎖定）
        StoryTeleporter.Instance.Teleport(player, streetReturnPoint, null, () =>
        {
            SetPlayerControl(true);
            SetFullLock(false); // I3
            isEventActive = false;
            isRefused = false;
            keepNpcInFront = false;
            smokeAlpha = 0f;
            GameObject npc = GetNpc(currentStoryIndex);
            if (npc != null) npc.SetActive(false);
            PhaseManager.Instance?.ReportEventCompleted(currentStoryIndex - 1); // I3（A 接線）
        });
    }

    public void SetPlayerControl(bool enabled)
    {
        if (player == null) return;
        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc != null) pc.SetControlEnabled(enabled);
    }

    // I3：NPC 跑來、等待對話期間只鎖這些操作（轉視角、切換視角可以用，游標保持鎖定）
    private const string ArriveLockKey = "StoryNpcArrive";
    private static readonly PlayerAction[] ArriveLockedActions =
    {
        PlayerAction.Move, PlayerAction.Jump, PlayerAction.Run,
        PlayerAction.Attack, PlayerAction.Interact, PlayerAction.UseItem,
    };

    /// <summary>I3：傳送期間鎖住或放開「所有操作」。逐項鎖住，所以游標保持鎖定（只有選擇按鈕時才解鎖游標）。</summary>
    private void SetFullLock(bool locked)
    {
        if (player == null) return;
        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc == null) return;
        foreach (PlayerAction action in (PlayerAction[])System.Enum.GetValues(typeof(PlayerAction)))
            pc.SetActionLocked(action, "StoryTeleport", locked);
    }

    /// <summary>I3：鎖住或放開 NPC 來時的部分操作（用自己的 key，不影響其他系統的鎖）。</summary>
    private void SetArriveLock(bool locked)
    {
        if (player == null) return;
        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc == null) return;
        foreach (PlayerAction action in ArriveLockedActions)
            pc.SetActionLocked(action, ArriveLockKey, locked);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Alpha7)) TriggerStoryEvent(1);
        else if (Input.GetKeyDown(KeyCode.Alpha8)) TriggerStoryEvent(2);
        else if (Input.GetKeyDown(KeyCode.Alpha9)) TriggerStoryEvent(3);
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

        if (isRefused)
        {
            string npcName = currentStoryIndex == 2 ? "女孩" : "老奶奶";
            GUIStyle s = new GUIStyle(GUI.skin.box);
            s.fontSize = 17;
            s.fontStyle = FontStyle.Bold;
            s.alignment = TextAnchor.MiddleCenter;
            s.wordWrap = true;
            s.normal.textColor = new Color(1f, 0.4f, 0.4f);
            float w = Mathf.Min(760, Screen.width - 40);
            GUI.Box(new Rect((Screen.width - w) / 2f, 90, w, 100),
                $"⚠ 因為無情地拒絕幫忙，導致城市煙霧瀰漫，持續下去將有生命危險……\n{npcName}：「再這樣下去整個城市都要是二手菸了啦……」\n菸怪無法消除！回頭靠近{npcName}按 [ E ] 接下任務", s);
        }
    }
}
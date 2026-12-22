using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 故事地點控制器（事件一~三通用）
/// 清掉本地點 3 隻怪 → 鎖定顯示淨化成功 → 解鎖(限制範圍) → 走近吸菸者按 E → 演出 → 求助 NPC 給道具 → 回街道
/// </summary>
public class StoryLocationController : MonoBehaviour, IInteractable
{
    public string InteractPrompt => $"按 E 勸阻{SmokerLabel}";
    public bool CanInteract => canInteract && !isCinematicPlaying && smokerNPC != null;
    public Transform InteractPoint => smokerNPC != null ? smokerNPC : transform;

    public void Interact()
    {
        if (!CanInteract) return;
        StartCoroutine(CinematicRoutine());
    }

    /// <summary>B20／B21／B22／B23：計算玩家傳送到本故事地點時的安全落點（在吸菸者前方、保證在區域內且不卡牆）。</summary>
    public void GetSafeLandingPose(out Vector3 pos, out Quaternion rot)
    {
        if (playerLandingPoint != null)
        {
            pos = playerLandingPoint.position;
            rot = playerLandingPoint.rotation;
            return;
        }

        if (smokerNPC != null)
        {
            Vector3 anchor = smokerNPC.position;
            Vector3 areaCenter = eventArea != null ? eventArea.position : transform.position;
            Vector3 toCenter = areaCenter - anchor;
            toCenter.y = 0f;
            Vector3 preferred = toCenter.sqrMagnitude > 0.25f ? toCenter.normalized : smokerNPC.forward;
            preferred.y = 0f;
            if (preferred.sqrMagnitude < 0.001f) preferred = Vector3.forward;
            preferred.Normalize();

            float[] angles = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 135f, -135f, 180f };
            Vector3 bestPos = anchor + preferred * 3.0f;
            bestPos.y = transform.position.y;

            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, angles[i], 0f) * preferred;
                Vector3 candidate = anchor + dir * 3.2f;
                candidate.y = transform.position.y;
                Vector3 clamped = ClampPositionInsideArea(candidate);
                clamped.y = transform.position.y;

                // 確認離吸菸者夠近但沒重疊，且沒有卡進牆壁
                Vector3 toNpc = anchor - clamped;
                toNpc.y = 0f;
                if (toNpc.magnitude < 1.6f) continue;

                if (!Physics.CheckSphere(clamped + Vector3.up * 1.0f, 0.45f, ~0, QueryTriggerInteraction.Ignore))
                {
                    bestPos = clamped;
                    break;
                }
            }

            pos = bestPos;
            Vector3 look = anchor - pos;
            look.y = 0f;
            rot = look.sqrMagnitude > 0.001f ? Quaternion.LookRotation(look) : transform.rotation;
            return;
        }

        pos = ClampPositionInsideArea(transform.position);
        rot = transform.rotation;
    }

    private int _currentStoryZeroBasedIndex = -1;

    /// <summary>B20／B21 步驟序列用：傳送到本故事地點時顯示吸菸者、開啟範圍限制並自動補齊 StoryActorMarker Id。</summary>
    public void PrepareLocationForSequence(int oneBasedStoryIndex, Transform helper)
    {
        _currentStoryZeroBasedIndex = oneBasedStoryIndex - 1;
        if (helper != null) helperNPC = helper;
        centerPoint = transform.position;
        isConfining = true;
        SetSmokerVisible(true);

        if (smokerNPC != null)
        {
            StoryActorMarker marker = smokerNPC.GetComponent<StoryActorMarker>();
            if (marker == null) marker = smokerNPC.gameObject.AddComponent<StoryActorMarker>();
            if (string.IsNullOrEmpty(marker.Id))
            {
                marker.Id = oneBasedStoryIndex == 1 ? "Story1_Dad"
                    : (oneBasedStoryIndex == 2 ? "Story2_Friends" : "Story3_Grandpa");
            }
        }

        // 故事二：朋友 B 也標記同一個 Story2_Friends，接近任一位朋友都可對話並顯示箭頭
        if (oneBasedStoryIndex == 2 && secondaryNPC != null)
        {
            StoryActorMarker markerB = secondaryNPC.GetComponent<StoryActorMarker>();
            if (markerB == null) markerB = secondaryNPC.gameObject.AddComponent<StoryActorMarker>();
            if (string.IsNullOrEmpty(markerB.Id))
            {
                markerB.Id = "Story2_Friends";
            }
        }

        // 【A 經使用者授權修改 B 的檔案，2026-12-15】故事二：兩位朋友一開始轉向玩家（換成角色模型後，場景預設的朝北看起來很怪）
        if (oneBasedStoryIndex == 2)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                FaceTowards(smokerNPC, pc.transform.position);
                FaceTowards(secondaryNPC, pc.transform.position);
            }
        }
    }

    /// <summary>讓 NPC 只在水平方向轉向 target（不會前傾後仰）。</summary>
    private static void FaceTowards(Transform npc, Vector3 target)
    {
        if (npc == null) return;
        Vector3 face = target - npc.position;
        face.y = 0f;
        if (face.sqrMagnitude > 0.001f) npc.rotation = Quaternion.LookRotation(face);
    }

    /// <summary>B20／B21 步驟序列用：返回街道時關閉範圍限制並隱藏吸菸者。</summary>
    public void EndLocationForSequence()
    {
        isConfining = false;
        canInteract = false;
        SetSmokerVisible(false);
    }

    /// <summary>
    /// （ANI04，A 代改）故事一 SceneAction「PlayerSnuff」：玩家捏熄吸菸者的菸的那一刻觸發（播玩家捏熄動作用）。
    /// 參數：吸菸者（smokerNPC）。只有外觀，不影響淨化與故事流程。
    /// </summary>
    public static event System.Action<Transform> OnPlayerSnuff;

    // ANI04（A 代改）：捏熄演出等多久再進下一步（秒），配合玩家捏熄動作的長度
    private const float PlayerSnuffSeconds = 1.2f;

    /// <summary>B20／B21／B22 步驟序列 SceneAction 用：鎖住玩家移動，讓吸菸者正常走路離開視野（不模糊淡出、不穿牆），離開後才恢復玩家自由移動。</summary>
    public IEnumerator PlaySceneAction(string actionId)
    {
        isCinematicPlaying = true;
        SetPlayerControl(false);

        // ANI04（A 代改，DECISIONS：故事一照企劃書 6.4 由玩家捏熄）：
        // 「PlayerSnuff」= 玩家捏熄菸蒂：停煙、香菸掉到地上變菸蒂、通知玩家播捏熄動作；吸菸者留在原地（不走開）
        if (actionId == "PlayerSnuff")
        {
            if (smokerSmoke != null) smokerSmoke.Stop();
            HeldCigarette.DropAllUnder(smokerNPC);
            OnPlayerSnuff?.Invoke(smokerNPC);
            yield return new WaitForSeconds(PlayerSnuffSeconds);

            SetPlayerControl(true);
            isCinematicPlaying = false;
            yield break;
        }

        if (smokerSmoke != null) smokerSmoke.Stop();
        if (secondarySmoke != null) secondarySmoke.Stop();
        HeldCigarette.DropAllUnder(smokerNPC);    // D01（A 代改）：手上的香菸掉到地上變菸蒂
        HeldCigarette.DropAllUnder(secondaryNPC);

        if (smokerNPC != null)
        {
            yield return StartCoroutine(WalkAwayNormallyRoutine(smokerNPC));
        }

        SetPlayerControl(true);
        isCinematicPlaying = false;
    }

    /// <summary>
    /// 吸菸者正常走路離開玩家視野（不穿牆、不掉地底、不模糊淡出）：
    /// 維持原本站立高度水平移動，若前方有牆會自動轉向避開，走到離開視野後才隱藏。
    /// </summary>
    private IEnumerator WalkAwayNormallyRoutine(Transform npc)
    {
        if (npc == null) yield break;

        Vector3 startPos = npc.position;
        float fixedY = startPos.y;
        CharacterController existingCc = npc.GetComponent<CharacterController>();
        bool ccWasEnabled = existingCc != null && existingCc.enabled;
        if (existingCc != null) existingCc.enabled = false;

        Animator npcAnim = npc.GetComponentInChildren<Animator>();
        SetNpcWalkingParam(npcAnim, true);

        // #7 找家裡的大門（IndoorFrontDoor）：讓爸爸／阿公走到門前、實木門片從門軸推開、走出門外並關門
        Transform frontDoor = FindChildByName(transform, "IndoorFrontDoor");
        if (frontDoor == null) frontDoor = FindChildByName(transform, "HomeFrontDoor");
        if (frontDoor != null)
        {
            Vector3 doorCenter = frontDoor.position;
            doorCenter.y = fixedY;
            Vector3 toDoor = doorCenter - npc.position;
            toDoor.y = 0f;
            Vector3 outDir = toDoor.sqrMagnitude > 0.04f ? toDoor.normalized : (-frontDoor.forward);
            // 目標設在門外 2.6 公尺處，讓角色完全走出大門外
            Vector3 outsideTarget = doorCenter + outDir * 2.6f;

            // 取得或建立左側門軸（DoorHinge），把門片、線板、門把一起平滑推開 88 度！
            Transform doorHinge = EnsureDoorHinge(frontDoor);
            Quaternion doorClosedRot = doorHinge != null ? doorHinge.localRotation : Quaternion.identity;
            Quaternion doorOpenRot = doorClosedRot * Quaternion.Euler(0f, 88f, 0f);
            bool doorOpened = false;

            float doorElapsed = 0f;
            float speedDoor = Mathf.Max(1.45f, walkAwaySpeed);
            // 【A 修改 B 的檔案，2026-12-17】家具沒有碰撞體，原本會直線穿過桌子：先用家具模型範圍算出繞路點，繞過桌子、沙發再走向門
            Vector3 doorApproach = doorCenter - outDir * 0.6f;
            List<Vector3> detour = PlanFurnitureDetour(npc, frontDoor, npc.position, doorApproach, fixedY);
            int detourIndex = 0;
            float doorTimeout = 5.0f + PathLength(npc.position, detour, doorApproach) / speedDoor;
            while (doorElapsed < doorTimeout && npc != null)
            {
                bool followingDetour = detourIndex < detour.Count;
                Vector3 goal = followingDetour ? detour[detourIndex] : outsideTarget;
                Vector3 toTarget = goal - npc.position;
                toTarget.y = 0f;
                if (followingDetour && toTarget.magnitude <= 0.25f)
                {
                    detourIndex++;
                    yield return null;
                    continue;
                }
                if (!followingDetour && toTarget.magnitude <= 0.35f) break;

                float distToDoor = Vector3.Distance(new Vector3(npc.position.x, 0f, npc.position.z), new Vector3(doorCenter.x, 0f, doorCenter.z));
                Vector3 stepDir = toTarget.normalized;
                if (!followingDetour && detour.Count == 0 && distToDoor > 2.0f && IsWallAhead(npc, stepDir, 0.7f))
                {
                    Vector3 alt = FindUnblockedDirection(npc, stepDir);
                    if (alt != Vector3.zero) stepDir = alt;
                }
                Vector3 nextPos = npc.position + stepDir * (speedDoor * Time.deltaTime);
                nextPos.y = fixedY;
                npc.position = nextPos;
                npc.rotation = Quaternion.Slerp(npc.rotation, Quaternion.LookRotation(stepDir), Time.deltaTime * 8f);

                // 靠近大門 2.6 公尺內自動推開大門
                if (distToDoor < 2.6f) doorOpened = true;
                if (doorHinge != null && doorOpened)
                {
                    doorHinge.localRotation = Quaternion.Slerp(doorHinge.localRotation, doorOpenRot, Time.deltaTime * 6f);
                }

                doorElapsed += Time.deltaTime;
                yield return null;
            }

            Vector3 handoffPos = outsideTarget;
            Quaternion handoffRot = Quaternion.LookRotation(outDir);

            SetNpcWalkingParam(npcAnim, false);
            if (npc != null)
            {
                npc.gameObject.SetActive(false);
                npc.position = startPos;
            }
            if (existingCc != null) existingCc.enabled = ccWasEnabled;

            // 走出家門後交棒給 SmokingRoomOccupants，讓爸爸／阿公繼續沿無碰撞最短路徑一路走到吸菸室！
            if (_currentStoryZeroBasedIndex >= 0 && SmokingRoomOccupants.Instance != null)
            {
                SmokingRoomOccupants.Instance.SpawnWalkingOccupant(_currentStoryZeroBasedIndex, handoffPos, handoffRot);
            }

            // 走出門後把門緩緩關回原狀
            if (doorHinge != null && doorOpened)
            {
                for (float c = 0f; c < 0.45f; c += Time.deltaTime)
                {
                    doorHinge.localRotation = Quaternion.Slerp(doorHinge.localRotation, doorClosedRot, c / 0.45f);
                    yield return null;
                }
                doorHinge.localRotation = doorClosedRot;
            }
            yield break;
        }

        // 故事二（戶外北友會朋友 A）：朝吸菸室方向避障起步走出視野，接著交棒繼續一路走到吸菸室！
        Vector3 walkDir = PickClearExitDirection(npc);
        GameObject srObj = GameObject.Find("SmokingRoom");
        if (srObj != null)
        {
            Vector3 toSr = srObj.transform.position - npc.position;
            toSr.y = 0f;
            if (toSr.sqrMagnitude > 1f)
            {
                Vector3 clearToSr = FindUnblockedDirection(npc, toSr.normalized);
                walkDir = clearToSr != Vector3.zero ? clearToSr : toSr.normalized;
            }
        }
        float total = Mathf.Max(1.5f, walkAwaySeconds);
        float speed = Mathf.Max(1.2f, walkAwaySpeed);

        // 先平順轉身面向離開方向
        if (walkDir.sqrMagnitude > 0.001f)
        {
            Quaternion startRot = npc.rotation;
            Quaternion targetRot = Quaternion.LookRotation(walkDir);
            for (float r = 0f; r < 0.45f; r += Time.deltaTime)
            {
                npc.rotation = Quaternion.Slerp(startRot, targetRot, r / 0.45f);
                yield return null;
            }
            npc.rotation = targetRot;
        }

        float elapsed = 0f;
        while (elapsed < total && npc != null)
        {
            if (exitWaypoint != null)
            {
                Vector3 toExit = exitWaypoint.position - npc.position;
                toExit.y = 0f;
                if (toExit.magnitude <= 0.6f) break;
                walkDir = toExit.normalized;
            }

            // 前方遇牆／圍籬／樹木時自動微調轉向尋找開闊路線，絕不穿牆
            if (IsWallAhead(npc, walkDir, 1.15f))
            {
                Vector3 altDir = FindUnblockedDirection(npc, walkDir);
                if (altDir != Vector3.zero)
                {
                    walkDir = altDir;
                }
                else
                {
                    break;
                }
            }

            Vector3 nextPos = npc.position + walkDir * (speed * Time.deltaTime);
            nextPos.y = fixedY;
            npc.position = nextPos;

            if (walkDir.sqrMagnitude > 0.001f)
            {
                npc.rotation = Quaternion.Slerp(npc.rotation, Quaternion.LookRotation(walkDir), Time.deltaTime * 8f);
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        // 離開視野後交棒給 SmokingRoomOccupants 繼續沿最短路徑走到吸菸室，並把原始座標歸位以防之後重開
        Vector3 exitWorldPos = npc != null ? npc.position : startPos;
        Quaternion exitWorldRot = npc != null ? npc.rotation : Quaternion.identity;

        SetNpcWalkingParam(npcAnim, false);
        if (npc != null && npc != transform && !transform.IsChildOf(npc))
        {
            npc.gameObject.SetActive(false);
            npc.position = startPos;
        }
        if (existingCc != null) existingCc.enabled = ccWasEnabled;

        if (_currentStoryZeroBasedIndex >= 0 && SmokingRoomOccupants.Instance != null)
        {
            SmokingRoomOccupants.Instance.SpawnWalkingOccupant(_currentStoryZeroBasedIndex, exitWorldPos, exitWorldRot);
        }
    }

    /// <summary>在 IndoorFrontDoor 左側建立真實門軸（DoorHinge），把門片、線板、門把一起平滑推開。</summary>
    private static Transform EnsureDoorHinge(Transform frontDoor)
    {
        Transform existing = frontDoor.Find("DoorHinge");
        if (existing != null) return existing;

        GameObject hingeGo = new GameObject("DoorHinge");
        hingeGo.transform.SetParent(frontDoor, false);
        hingeGo.transform.localPosition = new Vector3(-0.56f, 0f, 0f);
        hingeGo.transform.localRotation = Quaternion.identity;

        string[] leafParts = { "DoorLeaf", "Panel_Top", "Panel_Bot", "DoorKnob", "DoorPanel" };
        for (int i = 0; i < leafParts.Length; i++)
        {
            Transform part = frontDoor.Find(leafParts[i]);
            if (part != null)
            {
                part.SetParent(hingeGo.transform, true);
                Collider c = part.GetComponent<Collider>();
                if (c != null) c.enabled = false; // 讓角色能順暢穿過打開的門口
            }
        }
        return hingeGo.transform;
    }

    // ───── 【A 新增，2026-12-17】繞過家具的路線（家具沒有碰撞體，用模型範圍當障礙物） ─────

    private const float DetourClearance = 0.45f;

    /// <summary>從 start 走到 end，回傳中間要經過的繞路點（不含 start、end）；不用繞就回傳空清單。</summary>
    private List<Vector3> PlanFurnitureDetour(Transform npc, Transform door, Vector3 start, Vector3 end, float floorY)
    {
        List<Vector3> result = new List<Vector3>();
        List<Rect> boxes = CollectFurnitureBoxes(npc, door, floorY);
        if (boxes.Count == 0) return result;

        Vector2 s = new Vector2(start.x, start.z);
        Vector2 e = new Vector2(end.x, end.z);
        if (SegmentClear(s, e, boxes)) return result;

        // 節點：起點、終點、每個家具外擴後的四個角（角不能在別的家具裡）
        List<Vector2> nodes = new List<Vector2> { s, e };
        foreach (Rect r in boxes)
        {
            Vector2[] corners = { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax) };
            foreach (Vector2 c in corners)
            {
                if (!PointInsideAny(c, boxes)) nodes.Add(c);
            }
        }

        // 最短路徑（Dijkstra，節點很少）
        int n = nodes.Count;
        float[] dist = new float[n];
        int[] prev = new int[n];
        bool[] done = new bool[n];
        for (int i = 0; i < n; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
        dist[0] = 0f;
        for (int iter = 0; iter < n; iter++)
        {
            int u = -1;
            for (int i = 0; i < n; i++) if (!done[i] && dist[i] < float.MaxValue && (u < 0 || dist[i] < dist[u])) u = i;
            if (u < 0 || u == 1) break;
            done[u] = true;
            for (int v = 0; v < n; v++)
            {
                if (done[v] || v == u) continue;
                float d = dist[u] + Vector2.Distance(nodes[u], nodes[v]);
                if (d < dist[v] && SegmentClear(nodes[u], nodes[v], boxes))
                {
                    dist[v] = d;
                    prev[v] = u;
                }
            }
        }
        if (prev[1] < 0) return result; // 找不到路就照原本直走

        for (int v = prev[1]; v > 0; v = prev[v])
        {
            result.Insert(0, new Vector3(nodes[v].x, floorY, nodes[v].y));
        }
        return result;
    }

    /// <summary>本地點底下「像家具」的模型範圍（XZ 平面、外擴 DetourClearance，重疊的合併）。</summary>
    private List<Rect> CollectFurnitureBoxes(Transform npc, Transform door, float floorY)
    {
        List<Rect> boxes = new List<Rect>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
            Transform t = r.transform;
            if (npc != null && t.IsChildOf(npc)) continue;
            if (door != null && t.IsChildOf(door)) continue;
            if (player != null && t.IsChildOf(player)) continue;
            if (helperNPC != null && t.IsChildOf(helperNPC)) continue;
            if (secondaryNPC != null && t.IsChildOf(secondaryNPC)) continue;
            if (smokerNPC != null && t.IsChildOf(smokerNPC)) continue;
            Bounds b = r.bounds;
            // 家具：從地板附近開始、高過腳踝、不是整面牆或天花板、也不是整片地板
            if (b.min.y > floorY + 1.0f || b.max.y < floorY + 0.25f) continue;
            if (b.size.y > 1.9f) continue;
            if (b.size.x > 4f || b.size.z > 4f) continue;
            Rect rect = Rect.MinMaxRect(b.min.x - DetourClearance, b.min.z - DetourClearance, b.max.x + DetourClearance, b.max.z + DetourClearance);
            boxes.Add(rect);
        }

        // 重疊的合併成一塊（同一張桌子的桌面、桌腳、上面的小東西）
        bool merged = true;
        while (merged)
        {
            merged = false;
            for (int i = 0; i < boxes.Count && !merged; i++)
            {
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    if (!boxes[i].Overlaps(boxes[j])) continue;
                    Rect a = boxes[i], c = boxes[j];
                    boxes[i] = Rect.MinMaxRect(Mathf.Min(a.xMin, c.xMin), Mathf.Min(a.yMin, c.yMin), Mathf.Max(a.xMax, c.xMax), Mathf.Max(a.yMax, c.yMax));
                    boxes.RemoveAt(j);
                    merged = true;
                    break;
                }
            }
        }
        return boxes;
    }

    private static bool PointInsideAny(Vector2 p, List<Rect> boxes)
    {
        foreach (Rect r in boxes)
        {
            if (p.x > r.xMin + 0.01f && p.x < r.xMax - 0.01f && p.y > r.yMin + 0.01f && p.y < r.yMax - 0.01f) return true;
        }
        return false;
    }

    /// <summary>線段有沒有穿過任何一塊家具的內部（貼著邊走不算）。</summary>
    private static bool SegmentClear(Vector2 a, Vector2 b, List<Rect> boxes)
    {
        foreach (Rect r in boxes)
        {
            // 起點或終點在家具範圍內時（例如 NPC 本來就站在桌邊），不拿這塊家具擋
            if (PointInsideAny(a, new List<Rect> { r }) || PointInsideAny(b, new List<Rect> { r })) continue;
            Rect inner = Rect.MinMaxRect(r.xMin + 0.01f, r.yMin + 0.01f, r.xMax - 0.01f, r.yMax - 0.01f);
            if (SegmentHitsRect(a, b, inner)) return false;
        }
        return true;
    }

    private static bool SegmentHitsRect(Vector2 a, Vector2 b, Rect r)
    {
        // Liang–Barsky 線段裁切
        Vector2 d = b - a;
        float t0 = 0f, t1 = 1f;
        float[] p = { -d.x, d.x, -d.y, d.y };
        float[] q = { a.x - r.xMin, r.xMax - a.x, a.y - r.yMin, r.yMax - a.y };
        for (int i = 0; i < 4; i++)
        {
            if (Mathf.Abs(p[i]) < 1e-6f)
            {
                if (q[i] < 0f) return false;
                continue;
            }
            float t = q[i] / p[i];
            if (p[i] < 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
            else { if (t < t0) return false; if (t < t1) t1 = t; }
        }
        return t0 < t1;
    }

    private static float PathLength(Vector3 start, List<Vector3> points, Vector3 end)
    {
        float len = 0f;
        Vector3 cur = start;
        foreach (Vector3 pt in points) { len += Vector3.Distance(cur, pt); cur = pt; }
        return len + Vector3.Distance(cur, end);
    }

    private static Transform FindChildByName(Transform root, string targetName)
    {
        if (root == null) return null;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t != null && t.name == targetName) return t;
        }
        return null;
    }

    private static void SetNpcWalkingParam(Animator anim, bool walking)
    {
        if (anim == null || anim.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter p in anim.parameters)
        {
            if (p.name == "Walking" && p.type == AnimatorControllerParameterType.Bool)
            {
                anim.SetBool("Walking", walking);
                return;
            }
        }
    }

    private Vector3 PickClearExitDirection(Transform npc)
    {
        if (exitWaypoint != null)
        {
            Vector3 toExit = exitWaypoint.position - npc.position;
            toExit.y = 0f;
            if (toExit.sqrMagnitude > 0.01f) return toExit.normalized;
        }

        Vector3 away = player != null ? (npc.position - player.position) : npc.forward;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
        away.Normalize();

        Vector3 clear = FindUnblockedDirection(npc, away);
        return clear != Vector3.zero ? clear : away;
    }

    private Vector3 FindUnblockedDirection(Transform npc, Vector3 preferredDir)
    {
        float[] testAngles = { 0f, 20f, -20f, 45f, -45f, 70f, -70f, 95f, -95f, 125f, -125f, 155f, -155f, 180f };
        for (int i = 0; i < testAngles.Length; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, testAngles[i], 0f) * preferredDir;
            dir.y = 0f;
            dir.Normalize();
            if (!IsWallAhead(npc, dir, 2.4f)) return dir;
        }
        for (int i = 0; i < testAngles.Length; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, testAngles[i], 0f) * preferredDir;
            dir.y = 0f;
            dir.Normalize();
            if (!IsWallAhead(npc, dir, 1.3f)) return dir;
        }
        return Vector3.zero;
    }

    private bool IsWallAhead(Transform npc, Vector3 dir, float checkDist)
    {
        // 同時偵測膝蓋高度（0.45m：矮柵欄／圍籬／樹幹）與胸口高度（1.15m：建築牆面／高欄杆）
        return IsObstacleAtHeight(npc, dir, checkDist, 0.45f, 0.30f)
            || IsObstacleAtHeight(npc, dir, checkDist, 1.15f, 0.34f);
    }

    private bool IsObstacleAtHeight(Transform npc, Vector3 dir, float checkDist, float heightOffset, float radius)
    {
        Vector3 origin = npc.position + Vector3.up * heightOffset;
        RaycastHit[] hits = Physics.SphereCastAll(origin, radius, dir, checkDist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Transform h = hits[i].transform;
            if (h.IsChildOf(npc)) continue;
            if (player != null && h.IsChildOf(player)) continue;
            if (helperNPC != null && h.IsChildOf(helperNPC)) continue;
            if (secondaryNPC != null && h.IsChildOf(secondaryNPC)) continue;
            if (hits[i].normal.y > 0.72f) continue; // 地面不算障礙
            return true;
        }
        return false;
    }
    [Header("事件設定")]
    [Tooltip("1=爸爸  2=朋友A  3=阿公")]
    public int storyIndex = 1;
    public Transform smokerNPC;
    public Transform helperNPC;        // 由 Director 傳送時自動指定
    public ParticleSystem smokerSmoke;

    [Header("故事二專用：朋友 B（結局熄菸並留在原地）")]
    [Tooltip("（選填）故事二的朋友 B 模型：事件開始時出現、結局熄菸並留在原地不淡出")]
    public Transform secondaryNPC;
    [Tooltip("（選填）朋友 B 身上的香菸粒子")]
    public ParticleSystem secondarySmoke;

    [Header("大頭貼（I3）")]
    [Tooltip("吸菸者（爸爸／朋友／阿公）的大頭貼。留空 = 灰色方塊")]
    public Sprite smokerPortrait;
    [Tooltip("求助 NPC 的大頭貼。會優先用求助 NPC 身上 SimpleStoryNPC 的大頭貼；兩個都空 = 灰色方塊")]
    public Sprite helperPortrait;

    [Header("提示位置（I3，畫面高度比例：0 = 最上面、1 = 最下面）")]
    [Tooltip("「★ 區域淨化成功！★」的位置")]
    [Range(0f, 1f)] public float victoryTextY = 0.35f;
    [Tooltip("靠近吸菸者時「按 [ E ] 勸阻○○」的位置")]
    [Range(0f, 1f)] public float interactPromptY = 0.78f;
    [Tooltip("還沒靠近時「目標：請走到○○身邊進行勸阻」的位置")]
    [Range(0f, 1f)] public float goalTextY = 0.10f;
    [Tooltip("「✦ 獲得【道具】x1 ✦」的位置")]
    [Range(0f, 1f)] public float itemBannerY = 0.35f;

    [Header("離場（B21／B22：正常走路離開，不模糊淡出、不穿牆）")]
    [Tooltip("（選填）吸菸者離開時要走去的方向／出口目標點；留空則自動找沒有牆壁擋住的開闊方向走離視野")]
    public Transform exitWaypoint;
    [Tooltip("勸阻成功後吸菸者正常走路離開的秒數")]
    public float walkAwaySeconds = 4.0f;
    [Tooltip("走路速度（公尺／秒）")]
    public float walkAwaySpeed = 2.4f;
    [Tooltip("（已停用淡出，保留欄位供相容）")]
    [HideInInspector] public float fadeOutSeconds = 0f;

    [Header("互動與範圍")]
    [Tooltip("（選填）玩家傳送到本故事時的固定落點；留空則自動放在吸菸者前方 3.2 公尺的安全空位並面向他")]
    public Transform playerLandingPoint;
    public float interactDistance = 3.0f;
    public float maxAllowedRadius = 15.0f;
    [Tooltip("I3：事件範圍（長方形）。用移動／縮放／旋轉工具調整這個物件；留空 = 用上面的圓形半徑")]
    public Transform eventArea;

    private Transform player;
    private Camera mainCamera;
    private Vector3 originalCamPos;
    private Quaternion originalCamRot;
    private Vector3 centerPoint;

    private bool isMonitoring = false;
    private bool canInteract = false;
    private bool isCinematicPlaying = false;
    private bool isConfining = false; // I3：傳送過來到回街道之前，玩家不能離開事件範圍

    private bool showVictory = false;
    private float victoryAlpha = 0f;
    private bool showItemBanner = false;
    private string subtitle = "";

    private string SmokerLabel => storyIndex == 1 ? "爸爸" : (storyIndex == 2 ? "朋友" : "阿公");
    private string HelperLabel => storyIndex == 1 ? "小男孩" : (storyIndex == 2 ? "女孩" : "老奶奶");
    private string ItemName => storyIndex == 1 ? "尼古丁貼片" : (storyIndex == 2 ? "尼古丁口嚼錠" : "家傳藏寶圖");

    // 【A 新增，2026-12-17】故事進行中（玩家在這個地點、範圍鎖住時）路人不能走進來
    private static readonly List<StoryLocationController> AllLocations = new List<StoryLocationController>();
    private void OnEnable() { if (!AllLocations.Contains(this)) AllLocations.Add(this); }
    private void OnDisable() { AllLocations.Remove(this); }

    /// <summary>【A 新增】位置是否在「正在進行中的故事地點」範圍內（多算 margin 公尺）。路人用來避開。</summary>
    public static bool IsInsideActiveStoryArea(Vector3 position, float margin = 1.5f)
    {
        return IsInsideStoryAreaInternal(position, margin, activeOnly: true);
    }

    /// <summary>位置是否在「任一個小故事場景」範圍內（無論是否正在進行，多算 margin 公尺），避免隨機或一般 NPC 走進小故事場景。</summary>
    public static bool IsInsideAnyStoryArea(Vector3 position, float margin = 2.0f)
    {
        return IsInsideStoryAreaInternal(position, margin, activeOnly: false);
    }

    private static bool IsInsideStoryAreaInternal(Vector3 position, float margin, bool activeOnly)
    {
        foreach (StoryLocationController loc in AllLocations)
        {
            if (loc == null) continue;
            if (activeOnly && !loc.isConfining) continue;
            if (loc.eventArea != null)
            {
                Vector3 local = loc.eventArea.InverseTransformPoint(position);
                Vector3 s = loc.eventArea.lossyScale;
                float mx = 0.5f + margin / Mathf.Max(0.01f, Mathf.Abs(s.x));
                float mz = 0.5f + margin / Mathf.Max(0.01f, Mathf.Abs(s.z));
                if (Mathf.Abs(local.x) <= mx && Mathf.Abs(local.z) <= mz) return true;
            }
            else
            {
                Vector3 center = loc.isConfining ? loc.centerPoint : loc.transform.position;
                Vector3 offset = position - center;
                offset.y = 0f;
                if (offset.magnitude <= loc.maxAllowedRadius + margin) return true;
            }
        }
        return false;
    }

    private void Start()
    {
        mainCamera = Camera.main;
        player = GameObject.FindGameObjectWithTag("Player")?.transform;
        if (player == null) player = FindFirstObjectByType<PlayerController>()?.transform;
        centerPoint = transform.position;
        SetSmokerVisible(false); // I3（A 依組長決定）：吸菸者平常藏起來，事件開始才出現
    }

    private void EnableSmokerInteract()
    {
        canInteract = true;
        // 確保 PlayerInteractor 一定掃得到吸菸者（即使 smokerNPC 不是本物件的子物件）
        if (smokerNPC != null && !smokerNPC.IsChildOf(transform))
        {
            StoryActorMarker marker = smokerNPC.GetComponent<StoryActorMarker>();
            if (marker == null) marker = smokerNPC.gameObject.AddComponent<StoryActorMarker>();
            marker.ArmInteract($"按 E 勸阻{SmokerLabel}", () =>
            {
                if (canInteract && !isCinematicPlaying) StartCoroutine(CinematicRoutine());
            });
        }
    }

    public void StartStoryMonitoring()
    {
        centerPoint = transform.position;
        isMonitoring = true;
        canInteract = false;
        isConfining = true;      // I3：一傳送過來就限制範圍
        SetSmokerVisible(true);  // I3：事件開始，吸菸者出現
        // B20（3.0 規格）：故事一、二已移除菸怪，直接前往勸阻吸菸者；只有故事三需要清 3 隻菸怪
        if (storyIndex == 3)
        {
            TaskHint.SetTask("StoryEvent", "消滅附近的煙怪！");
            StartCoroutine(WatchMonstersRoutine());
        }
        else
        {
            TaskHint.SetTask("StoryEvent", $"請走到{SmokerLabel}身邊按 E 互動");
            EnableSmokerInteract();
        }
    }

    private IEnumerator WatchMonstersRoutine()
    {
        yield return new WaitForSeconds(0.5f);

        // 進入事件地點時，由求助 NPC 說一句引導台詞
        Sprite introHelperPic = helperPortrait;
        if (helperNPC != null)
        {
            SimpleStoryNPC helperScript = helperNPC.GetComponent<SimpleStoryNPC>();
            if (helperScript != null && helperScript.portrait != null) introHelperPic = helperScript.portrait;
        }
        string introLine = storyIndex == 1
            ? "這邊好多煙怪，怎麼辦……！請先幫忙消滅附近的煙怪！"
            : (storyIndex == 2
                ? "這裡到處都是煙怪，怎麼辦……！先幫忙消滅附近的煙怪吧！"
                : "咳咳……這邊好多煙怪擋住了，怎麼辦……！請先幫忙消滅它們！");
        SetPlayerControl(false);
        yield return PlayDialogue(new List<DialogueLine> { Speech(HelperLabel, introLine, introHelperPic) });
        SetPlayerControl(true);

        // 只認本地點生成的怪 (名字含 Story{n}_)
        List<SmokeMonster> targets = new List<SmokeMonster>();
        foreach (var m in SmokeMonster.All)
            if (m != null && m.name.Contains($"Story{storyIndex}_")) targets.Add(m);

        while (isMonitoring)
        {
            int remaining = 0;
            foreach (var m in targets)
                if (m != null && !m.IsDefeated) remaining++;
            if (remaining == 0) break;
            yield return new WaitForSeconds(0.3f);
        }

        // 勝利字樣（I3：A 決定不鎖玩家，可以照常走動、轉視角）
        showVictory = true;
        float t = 0;
        while (t < 0.4f) { t += Time.deltaTime; victoryAlpha = Mathf.Clamp01(t / 0.4f); yield return null; }
        yield return new WaitForSeconds(1.8f);
        while (t > 0) { t -= Time.deltaTime; victoryAlpha = Mathf.Clamp01(t / 0.4f); yield return null; }
        showVictory = false;

        TaskHint.SetTask("StoryEvent", $"請走到{SmokerLabel}身邊按 E 勸阻");
        EnableSmokerInteract();
    }

    private void Update()
    {
        // 範圍硬鎖移至 LateUpdate，確保在 PlayerController 移動完之後立刻限制，衝刺也絕對跑不出去
    }

    private void LateUpdate()
    {
        if (player == null || !isConfining || isCinematicPlaying) return;

        Vector3 clampedPos = ClampPositionInsideArea(player.position);
        Vector3 diff = clampedPos - player.position;
        diff.y = 0f;
        if (diff.sqrMagnitude > 0.0001f)
        {
            CharacterController pcc = player.GetComponent<CharacterController>();
            bool wasEnabled = pcc != null && pcc.enabled;
            if (pcc != null) pcc.enabled = false;
            player.position = new Vector3(clampedPos.x, player.position.y, clampedPos.z);
            if (pcc != null) pcc.enabled = wasEnabled;
        }
    }

    private Vector3 ClampPositionInsideArea(Vector3 position)
    {
        if (eventArea != null)
        {
            Vector3 local = eventArea.InverseTransformPoint(position);
            Vector3 clamped = new Vector3(
                Mathf.Clamp(local.x, -0.5f, 0.5f),
                local.y,
                Mathf.Clamp(local.z, -0.5f, 0.5f));
            return eventArea.TransformPoint(clamped);
        }

        Vector3 offset = position - centerPoint;
        offset.y = 0f;
        if (offset.magnitude > maxAllowedRadius)
        {
            Vector3 clampedFlat = centerPoint + offset.normalized * maxAllowedRadius;
            return new Vector3(clampedFlat.x, position.y, clampedFlat.z);
        }
        return position;
    }

    private IEnumerator CinematicRoutine()
    {
        isCinematicPlaying = true;
        canInteract = false;
        SetPlayerControl(false);

        // 運鏡
        if (mainCamera != null && smokerNPC != null)
        {
            originalCamPos = mainCamera.transform.position;
            originalCamRot = mainCamera.transform.rotation;
            Vector3 toPlayer = player.position - smokerNPC.position;
            toPlayer.y = 0f;
            Vector3 camPos = smokerNPC.position + toPlayer.normalized * 3f + Vector3.up * 1.5f;
            Quaternion camRot = Quaternion.LookRotation((smokerNPC.position + Vector3.up * 1.0f) - camPos);

            float b = 0f;
            while (b < 1f)
            {
                b += Time.deltaTime * 2.5f;
                float s = Mathf.SmoothStep(0, 1, b);
                mainCamera.transform.position = Vector3.Lerp(originalCamPos, camPos, s);
                mainCamera.transform.rotation = Quaternion.Slerp(originalCamRot, camRot, s);
                yield return null;
            }
        }

        // 吸菸者劇情（I3，A 修改：改用 C 的 DialogueUI，按滑鼠左鍵翻下一句；
        // 旁白與角色台詞分開，角色台詞顯示大頭貼。台詞文字沿用 B 原本的內容）
        Sprite helperPic = helperPortrait;
        if (helperNPC != null)
        {
            SimpleStoryNPC helperScript = helperNPC.GetComponent<SimpleStoryNPC>();
            if (helperScript != null && helperScript.portrait != null) helperPic = helperScript.portrait;
        }

        List<DialogueLine> first = new List<DialogueLine>();
        List<DialogueLine> second = new List<DialogueLine>();
        List<DialogueLine> helperLine = new List<DialogueLine>();
        if (storyIndex == 1)
        {
            first.Add(Narration("爸爸看著兒子畫的溫馨全家福，眼眶泛紅……"));
            first.Add(Speech("爸爸", "好……為了兒子的健康，我不會再讓你在家吸二手菸了。", smokerPortrait));
            second.Add(Narration("（爸爸親手捏熄了菸蒂，走向吸菸室。）"));
            helperLine.Add(Speech("小男孩", "小男孩：謝謝你拯救我爸爸！這個【尼古丁貼片】送給你！", helperPic));
        }
        else if (storyIndex == 2)
        {
            first.Add(Narration("女孩拿出厚厚一疊氣喘就診紀錄……"));
            first.Add(Speech("女孩", "真正的友誼不會傷害彼此的身體。", helperPic));
            second.Add(Speech("朋友", "朋友們低頭反省：好啦好啦，不然我們去那邊的吸菸區抽……", smokerPortrait));
            helperLine.Add(Speech("女孩", "女孩：謝謝你！這個【尼古丁口嚼錠】送給你！", helperPic));
        }
        else
        {
            first.Add(Narration("你拿出手機，給阿公看 AI 生成的衛教短影音……"));
            first.Add(Speech("阿公", "阿公愣了一下：厚啦厚啦！我換個地方抽就是了。", smokerPortrait));
            second.Add(Narration("（阿公熄掉菸，慢慢走向吸菸區。）"));
            helperLine.Add(Speech("老奶奶", "老奶奶：謝謝你！這是家裡傳下來的【家傳藏寶圖】，送給你！", helperPic));
        }

        yield return PlayDialogue(first);
        if (smokerSmoke != null) smokerSmoke.Stop();
        HeldCigarette.DropAllUnder(smokerNPC);    // D01（A 代改）：手上的香菸掉到地上變菸蒂
        HeldCigarette.DropAllUnder(secondaryNPC);

        // 12/03（A 修改）：吸菸者轉身背對玩家，一邊播「走向吸菸室」的台詞一邊往前走、慢慢淡出
        Coroutine walkAway = null;
        if (smokerNPC != null)
        {
            Quaternion s0 = smokerNPC.rotation;
            Vector3 away = smokerNPC.position - player.position;
            away.y = 0f;
            Quaternion e0 = away.sqrMagnitude > 0.01f ? Quaternion.LookRotation(away) : s0 * Quaternion.Euler(0, 180, 0);
            for (float r = 0; r < 0.8f; r += Time.deltaTime)
            {
                smokerNPC.rotation = Quaternion.Slerp(s0, e0, r / 0.8f);
                yield return null;
            }
            smokerNPC.rotation = e0;
            walkAway = StartCoroutine(WalkAwayAndFadeRoutine(smokerNPC));
        }
        yield return PlayDialogue(second);
        if (walkAway != null) yield return walkAway; // 台詞比走路先翻完時，等走完再繼續

        // 求助 NPC 給道具
        GameObject item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.transform.localScale = Vector3.one * 0.25f;
        Destroy(item.GetComponent<Collider>());
        item.GetComponent<Renderer>().material.color = Color.cyan;

        Transform src = helperNPC != null ? helperNPC : smokerNPC;
        Vector3 from = src.position + Vector3.up * 1.2f;
        Vector3 to = player.position + Vector3.up * 1.2f;
        item.transform.position = from;

        for (float f = 0; f < 1.2f; f += Time.deltaTime)
        {
            float p = f / 1.2f;
            Vector3 cur = Vector3.Lerp(from, to, p);
            cur.y += Mathf.Sin(p * Mathf.PI) * 1.2f;
            item.transform.position = cur;
            item.transform.Rotate(Vector3.up, 720f * Time.deltaTime);
            yield return null;
        }
        Destroy(item);

        // I3（A 接線）：道具真的放進背包（事件三的藏寶圖由 PhaseManager 處理，不放背包）
        if (storyIndex == 1) ItemRewards.Grant(ItemType.NicotinePatch);
        else if (storyIndex == 2) ItemRewards.Grant(ItemType.NicotineGum);

        showItemBanner = true;
        yield return PlayDialogue(helperLine); // 求助 NPC 道謝，玩家按左鍵後才結束
        showItemBanner = false;
        subtitle = "";

        if (mainCamera != null)
        {
            mainCamera.transform.position = originalCamPos;
            mainCamera.transform.rotation = originalCamRot;
        }

        isCinematicPlaying = false;
        isConfining = false;      // I3：回街道，不再限制範圍
        SetSmokerVisible(false);  // I3：吸菸者離開（藏起來）
        TaskHint.ClearTask("StoryEvent");
        if (StoryEventDirector.Instance != null) StoryEventDirector.Instance.ReturnToStreet();
        SetPlayerControl(true); // I3：放開自己的鎖（回街道的傳送由 Director 自己鎖住）
    }

    // 12/03（A 新增）：吸菸者往前走、最後淡出。前方被擋住就停在原地淡出。
    // 材質切成半透明來淡出；材質不支援半透明時改成縮小消失。
    private IEnumerator WalkAwayAndFadeRoutine(Transform npc)
    {
        Vector3 startPos = npc.position;
        Vector3 startScale = npc.localScale;
        CharacterController cc = npc.GetComponent<CharacterController>();
        bool ccWasEnabled = cc != null && cc.enabled;
        if (cc != null) cc.enabled = false; // 直接移動位置，不讓控制器卡住

        List<Material> fadeMats = new List<Material>();
        List<Color> baseColors = new List<Color>();
        bool fadePrepared = false;

        float total = Mathf.Max(0.1f, walkAwaySeconds);
        float fadeStart = Mathf.Max(0f, total - fadeOutSeconds);
        bool blocked = false;
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            if (npc == null) yield break;

            if (!blocked)
            {
                Vector3 dir = npc.forward;
                dir.y = 0f;
                dir.Normalize();
                Vector3 origin = npc.position + Vector3.up * 0.2f;
                foreach (RaycastHit h in Physics.SphereCastAll(origin, 0.3f, dir, 0.6f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.transform.IsChildOf(npc) || (player != null && h.transform.IsChildOf(player))) continue;
                    if (h.normal.y > 0.7f) continue; // 地面不算
                    blocked = true;
                    break;
                }
                if (!blocked) npc.position += dir * walkAwaySpeed * Time.deltaTime;
            }

            if (t >= fadeStart)
            {
                if (!fadePrepared)
                {
                    fadePrepared = true;
                    PrepareFade(npc, fadeMats, baseColors);
                }
                float a = 1f - Mathf.Clamp01((t - fadeStart) / Mathf.Max(0.01f, total - fadeStart));
                if (fadeMats.Count > 0)
                {
                    for (int i = 0; i < fadeMats.Count; i++)
                    {
                        Color c = baseColors[i];
                        c.a *= a;
                        SetMaterialColor(fadeMats[i], c);
                    }
                }
                else
                {
                    npc.localScale = startScale * Mathf.Max(0.01f, a);
                }
            }
            yield return null;
        }

        // 走完：藏起來，再放回原位、原大小（之後不會再出現，只是保持乾淨）
        SetSmokerVisible(false);
        if (npc.gameObject.activeSelf) yield break; // 吸菸者沒辦法藏起來（例如就是本物件）：保持淡出的樣子，不放回去
        npc.position = startPos;
        npc.localScale = startScale;
        for (int i = 0; i < fadeMats.Count; i++) SetMaterialColor(fadeMats[i], baseColors[i]);
        if (cc != null) cc.enabled = ccWasEnabled;
    }

    private static void PrepareFade(Transform npc, List<Material> mats, List<Color> colors)
    {
        foreach (Renderer r in npc.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            foreach (Material m in r.materials) // materials 會複製一份，不會改到原本的材質檔
            {
                if (m == null || !m.HasProperty("_Surface")) continue; // 不是 URP Lit 類的材質
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mats.Add(m);
                colors.Add(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color);
            }
        }
    }

    private static void SetMaterialColor(Material m, Color c)
    {
        if (m == null) return;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        else m.color = c;
    }

    // I3：旁白（沒有說話者、不顯示大頭貼）
    private static DialogueLine Narration(string text)
    {
        return new DialogueLine { Speaker = "", Text = text, Portrait = null };
    }

    // I3：角色台詞（顯示名字與大頭貼）
    private static DialogueLine Speech(string speaker, string text, Sprite portrait)
    {
        return new DialogueLine { Speaker = speaker, Text = text, Portrait = portrait };
    }

    // I3：用 C 的 DialogueUI 播放一組台詞，等玩家用左鍵翻完才繼續。
    // 場景沒有 DialogueUI 時（例如 B 的測試場景）：保留原本的字幕，每句顯示 3 秒。
    private IEnumerator PlayDialogue(List<DialogueLine> lines)
    {
        DialogueUI dialogue = DialogueUI.Instance;
        if (dialogue != null && dialogue.isActiveAndEnabled && !dialogue.IsShowing)
        {
            bool done = false;
            dialogue.Show(lines, () => done = true);
            while (!done) yield return null;
            yield break;
        }

        foreach (DialogueLine line in lines)
        {
            subtitle = line.Text;
            yield return new WaitForSeconds(3f);
        }
        subtitle = "";
    }

    // I3：劇情期間逐項鎖住操作（用自己的 key），游標保持鎖定；
    // 轉視角、切換視角不鎖（A 決定：劇情對話時可以轉視角，吸菸者站在原地）
    private void SetPlayerControl(bool enabled)
    {
        if (player == null) return;
        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc == null) return;
        foreach (PlayerAction action in (PlayerAction[])System.Enum.GetValues(typeof(PlayerAction)))
        {
            if (action == PlayerAction.Look || action == PlayerAction.ViewToggle) continue;
            pc.SetActionLocked(action, "StoryLocation", !enabled);
        }
    }

    private void OnGUI()
    {
        if (showVictory)
        {
            GUIStyle v = new GUIStyle(GUI.skin.label);
            v.fontSize = 42;
            v.fontStyle = FontStyle.Bold;
            v.alignment = TextAnchor.MiddleCenter;
            v.normal.textColor = new Color(1f, 0.85f, 0.2f, victoryAlpha);
            GUI.Label(new Rect(0, Screen.height * victoryTextY, Screen.width, 80), "★ 區域淨化成功！ ★", v);
        }

        if (canInteract && !isCinematicPlaying && player != null && smokerNPC != null)
        {
            bool near = Vector3.Distance(player.position, smokerNPC.position) <= interactDistance;
            if (near)
            {
                GUIStyle s = new GUIStyle(GUI.skin.box);
                s.fontSize = 20;
                s.fontStyle = FontStyle.Bold;
                s.alignment = TextAnchor.MiddleCenter;
                s.normal.textColor = Color.yellow;
                GUI.Box(new Rect((Screen.width - 380) / 2f, Screen.height * interactPromptY, 380, 48), $"按 [ E ] 勸阻{SmokerLabel}", s);
            }
        }

        if (isCinematicPlaying && !string.IsNullOrEmpty(subtitle))
        {
            float bw = Mathf.Min(860, Screen.width - 40);
            float bh = 120;
            float bx = (Screen.width - bw) / 2f;
            float by = Screen.height - bh - 70;
            GUI.Box(new Rect(bx, by, bw, bh), "");
            GUIStyle st = new GUIStyle(GUI.skin.label);
            st.fontSize = 19;
            st.alignment = TextAnchor.MiddleCenter;
            st.wordWrap = true;
            st.normal.textColor = Color.white;
            GUI.Label(new Rect(bx + 20, by + 10, bw - 40, bh - 20), subtitle, st);
        }

        if (showItemBanner)
        {
            GUIStyle it = new GUIStyle(GUI.skin.box);
            it.fontSize = 26;
            it.fontStyle = FontStyle.Bold;
            it.alignment = TextAnchor.MiddleCenter;
            it.normal.textColor = Color.cyan;
            GUI.Box(new Rect((Screen.width - 480) / 2f, Screen.height * itemBannerY, 480, 65), $"✦ 獲得【{ItemName}】x1 ✦", it);
        }
    }

    // I3：玩家在範圍外時，回傳推回去的水平方向；在範圍內回傳 Vector3.zero
    private Vector3 GetPushBackDirection(Vector3 position)
    {
        if (eventArea != null)
        {
            // 換算到範圍物件的本地座標：範圍內是 -0.5 ~ 0.5（大小由物件的縮放決定）
            Vector3 local = eventArea.InverseTransformPoint(position);
            Vector3 clamped = new Vector3(Mathf.Clamp(local.x, -0.5f, 0.5f), local.y, Mathf.Clamp(local.z, -0.5f, 0.5f));
            if (clamped == local) return Vector3.zero;
            Vector3 toInside = eventArea.TransformPoint(clamped) - position;
            toInside.y = 0f;
            return toInside.sqrMagnitude > 0.0001f ? toInside.normalized : Vector3.zero;
        }

        Vector3 flat = position - centerPoint;
        flat.y = 0f;
        return flat.magnitude > maxAllowedRadius ? -flat.normalized : Vector3.zero;
    }

    // I3：吸菸者（和他的煙）藏起來／出現
    private void SetSmokerVisible(bool visible)
    {
        if (smokerNPC != null && smokerNPC != transform && !transform.IsChildOf(smokerNPC))
            smokerNPC.gameObject.SetActive(visible);

        // 煙不在吸菸者底下時另外開關（不能關到本物件自己）
        if (smokerSmoke != null && (smokerNPC == null || !smokerSmoke.transform.IsChildOf(smokerNPC))
            && !transform.IsChildOf(smokerSmoke.transform))
            smokerSmoke.gameObject.SetActive(visible);

        // B22：朋友 B 跟著事件開始出現、回街道時隱藏
        if (secondaryNPC != null && secondaryNPC != transform && !transform.IsChildOf(secondaryNPC))
            secondaryNPC.gameObject.SetActive(visible);

        if (secondarySmoke != null && (secondaryNPC == null || !secondarySmoke.transform.IsChildOf(secondaryNPC))
            && !transform.IsChildOf(secondarySmoke.transform))
            secondarySmoke.gameObject.SetActive(visible);
    }

    // I3：長方形範圍一直畫在 Scene 視窗（綠色框），方便調整
    private void OnDrawGizmos()
    {
        if (eventArea == null) return;
        Gizmos.color = Color.green;
        Gizmos.matrix = Matrix4x4.TRS(eventArea.position, eventArea.rotation, eventArea.lossyScale);
        Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
        Gizmos.matrix = Matrix4x4.identity;
    }

    private void OnDrawGizmosSelected()
    {
        if (eventArea != null) return; // 有長方形範圍時，圓形範圍不再使用
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, maxAllowedRadius);
    }
}
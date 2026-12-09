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

    /// <summary>B20 步驟序列 SceneAction 用：播放吸菸者熄菸並走向吸菸室／巷口淡出。</summary>
    public IEnumerator PlaySceneAction(string actionId)
    {
        if (smokerSmoke != null) smokerSmoke.Stop();
        if (smokerNPC != null)
        {
            if (player != null)
            {
                Vector3 away = smokerNPC.position - player.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.01f)
                {
                    Quaternion s0 = smokerNPC.rotation;
                    Quaternion e0 = Quaternion.LookRotation(away);
                    for (float r = 0; r < 0.6f; r += Time.deltaTime)
                    {
                        smokerNPC.rotation = Quaternion.Slerp(s0, e0, r / 0.6f);
                        yield return null;
                    }
                    smokerNPC.rotation = e0;
                }
            }
            yield return StartCoroutine(WalkAwayAndFadeRoutine(smokerNPC));
        }
    }
    [Header("事件設定")]
    [Tooltip("1=爸爸  2=朋友  3=阿公")]
    public int storyIndex = 1;
    public Transform smokerNPC;
    public Transform helperNPC;        // 由 Director 傳送時自動指定
    public ParticleSystem smokerSmoke;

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

    [Header("離場（12/03）")]
    [Tooltip("勸阻成功後吸菸者往前走幾秒")]
    public float walkAwaySeconds = 3.0f;
    [Tooltip("走路速度（公尺／秒）")]
    public float walkAwaySpeed = 1.4f;
    [Tooltip("最後幾秒開始淡出")]
    public float fadeOutSeconds = 1.5f;

    [Header("互動與範圍")]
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
        if (player == null) return;

        // 範圍限制：不能離開本事件區域（I3：整個事件期間都限制，範圍可以是長方形）
        if (isConfining && !isCinematicPlaying)
        {
            Vector3 pushDir = GetPushBackDirection(player.position);
            if (pushDir != Vector3.zero)
            {
                Vector3 back = pushDir * 4f * Time.deltaTime;
                CharacterController pcc = player.GetComponent<CharacterController>();
                if (pcc != null && pcc.enabled) pcc.Move(back);
                else player.position += back;
            }
        }

        // B20：E 鍵互動已改由 IInteractable／PlayerInteractor 統一處理，不再使用 Input.GetKeyDown(KeyCode.E)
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
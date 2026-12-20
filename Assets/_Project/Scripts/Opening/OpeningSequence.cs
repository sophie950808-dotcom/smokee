using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// 死巷開場雙路線控制器（任務 B3、B7、B19）。
/// 企劃書 3.0 規格：§2.1、§3.3、§3.4、§16.1；INTERFACES 第 24、31 節。
/// - 接受路線（全動畫，玩家不能操作）：車庫門開 → 第一幕三位路人隨機一位衝進來咳嗽、動手、擊倒（車庫內防穿牆鏡頭全程可見）→ 台詞 → 轉黑回到選擇（不重播序章）。
/// - 拒絕路線：玩家與朋友台詞 → 朋友點菸 → 煙在朋友身旁凝聚成真正的小菸怪（TutorialMonster）→ 車庫門打開、小菸怪飄出車庫 → 字幕 → 進入新手教學（畫面不變灰）。
/// - 第三階段重新挑戰（Phase3Checkpoint.IsRetryPending）：車庫門直接開啟、朋友不點菸、不播開場。
/// </summary>
public class OpeningSequence : MonoBehaviour
{
    [System.Serializable]
    public class PasserbyProfile
    {
        public string roleName;       // 角色稱呼
        public string attackMethod;   // 動手方式
        public string line;           // 台詞
        [Tooltip("I3：對話框左上角的大頭貼。留空 = 灰色方塊")]
        public Sprite portrait;
        [Tooltip("（B19 選填）第一幕巷子裡對應的這位路人模型。留空則沿用下方共用 passerby")]
        public Transform passerbyTransform;
        [Tooltip("（B19 選填）這位路人動手用的道具（拐杖／棒棒糖／衣架）。留空則沿用下方 _punchHand")]
        public Transform attackProp;
    }

    [Header("隨機路人名單（企劃書 3.0 §3.3）")]
    [SerializeField]
    private PasserbyProfile[] _passerbyProfiles = new PasserbyProfile[]
    {
        new PasserbyProfile { roleName = "老奶奶", attackMethod = "拿拐杖打", line = "「肖年欸！年紀輕輕就抽菸是想看我提早死翹翹嗎！」" },
        new PasserbyProfile { roleName = "小朋友", attackMethod = "拿棒棒糖丟", line = "「你好臭！你好臭！」" },
        new PasserbyProfile { roleName = "媽媽", attackMethod = "拿衣架打", line = "「你這孩子！我剛曬好的衣服都是菸味！看我不打死你！」" }
    };

    [Header("角色與物件引用")]
    [Tooltip("吸菸的朋友 NPC")]
    public Transform smokingNPC;
    [Tooltip("吸菸 NPC 身上粒子（拒絕／接受時點菸冒煙）")]
    public ParticleSystem npcSmokeParticles;
    [Tooltip("共用路人 NPC（若個別路人沒指定 passerbyTransform 時使用）")]
    public Transform passerby;
    [Tooltip("車庫鐵捲門物件")]
    public Transform garageDoor;
    [Tooltip("玩家物件（留空會自動尋找 PlayerController）")]
    public Transform player;

    [Header("車庫門開門設定")]
    public float doorOpenHeight = 3.5f;
    public float doorOpenSpeed = 2.0f;

    [Header("路人速度設定")]
    public float passerbySpeed = 6.0f;

    [Header("接受吸菸演出設定（B19：全動畫＋車庫內可視鏡頭）")]
    [Tooltip("勾選後接受路線播放教訓、倒地與台詞，再回到開場選擇")]
    [SerializeField] private bool _acceptSmokeShowsResult = true;
    [Tooltip("門口 NPC 的拳頭或教訓工具物件（若個別路人沒指定 attackProp 時使用）")]
    [SerializeField] private Transform _punchHand;
    [Tooltip("NPC 與玩家的水平攻擊距離")]
    [SerializeField] private float _attackDistance = 1.2f;
    [Tooltip("出拳／動手後到命中的秒數")]
    [SerializeField] private float _punchDuration = 0.3f;

    [Header("拒絕路線演出設定（B19：台詞 → 煙化成新小菸怪 → 開門 → 字幕）")]
    [Tooltip("（保留欄位，不影響新手教學原本的 Tutorial_Monster）")]
    [SerializeField] private SmokeMonster _tutorialMonster;
    [Tooltip("朋友點菸後另外生成的小菸怪 Prefab（請放 SmokeMonster_Small，第一階段需要清除）")]
    [SerializeField] private SmokeMonster _smallMonsterPrefab;
    [Tooltip("小菸怪生成在玩家正前方的距離（公尺）")]
    [SerializeField] private float _spawnDistanceInFrontOfPlayer = 1.8f;
    [Tooltip("煙霧凝聚成小菸怪的成形秒數")]
    [SerializeField] private float _monsterFormDuration = 1.0f;
    [Tooltip("小菸怪成形後停留展示秒數（讓玩家看清楚）")]
    [SerializeField] private float _monsterHoldDuration = 1.0f;
    [Tooltip("（舊欄位保留）")]
    [SerializeField] private float _monsterFloatOutDuration = 1.6f;

    [SerializeField] private string _playerSpeakerName = "你";
    [SerializeField] private string _playerRefuseLine = "我不抽。你也……少抽一點吧。";
    [SerializeField] private string _friendSpeakerName = "朋友";
    [SerializeField] private string _friendRefuseReply = "好啦好啦，你最乖。";
    [SerializeField] private Sprite _friendPortrait;

    [SerializeField]
    [TextArea(2, 3)]
    private string[] _refuseSubtitles = new string[]
    {
        "朋友點起菸的瞬間，飄散的煙霧竟在你眼前凝聚成了第一隻小菸怪……",
        "走出車庫看看吧。"
    };

    private bool isDoorOpen = false;
    private bool hasTriggeredExit = false;

    // 教學菸怪原本的位置與縮放（用來在拒絕路線從朋友的煙凝聚成形再飄到教學位置）
    private Vector3 _tutorialMonsterTargetPos;
    private Vector3 _tutorialMonsterTargetScale = Vector3.one;
    private bool _cachedTutorialMonster;

    // 畫面轉黑遮罩與文字（接受路線用）
    private float blackFadeAlpha = 0f;
    private string narrativeSubtitle = "";
    private bool showSubtitle = false;
    private Sprite _warningPortrait;

    private void Start()
    {
        if (player == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }

        // 朋友初始先不冒煙
        if (npcSmokeParticles != null)
        {
            // 【A 修改 B 的檔案，2026-12-20】朋友身上的煙也換成柔邊煙霧
            HitVfxSpawner.ApplySoftSmokeStyle(npcSmokeParticles, 0.8f, 8f);
            npcSmokeParticles.Stop();
        }
        SetFriendSmokeEmitting(false);

        // 防止車庫朋友模型的 Animator Root Motion 把朋友拖跑，並自動把 SmokingNPC 軸心對齊 Visual 腳底（轉身才不會繞大圈飛走！）
        if (smokingNPC != null)
        {
            foreach (Animator anim in smokingNPC.GetComponentsInChildren<Animator>(true))
            {
                anim.applyRootMotion = false;
            }

            Transform vis = smokingNPC.Find("Visual");
            if (vis != null)
            {
                if (Mathf.Abs(vis.localPosition.x) > 0.05f || Mathf.Abs(vis.localPosition.z) > 0.05f)
                {
                    Vector3 worldVisPos = vis.position;
                    Vector3 deltaWorld = new Vector3(worldVisPos.x - smokingNPC.position.x, 0f, worldVisPos.z - smokingNPC.position.z);
                    smokingNPC.position += deltaWorld;
                    foreach (Transform child in smokingNPC)
                    {
                        child.position -= deltaWorld;
                    }
                }
                // 把原本反轉 180 度的 Visual 正面歸零，這樣轉向玩家時才會正面對著你！
                vis.localRotation = Quaternion.identity;
            }
        }

        // 第三階段重新挑戰：車庫門直接開啟、朋友不點菸、不播開場（INTERFACES §22d）
        if (Phase3Checkpoint.IsRetryPending)
        {
            if (garageDoor != null)
            {
                garageDoor.position += Vector3.up * doorOpenHeight;
            }
            isDoorOpen = true;
            return;
        }

        // 新手教學的 Tutorial_Monster 保持原本位置與狀態不動，朋友點菸時會另外生成一隻新的小菸怪

        if (RouteManager.Instance != null)
        {
            RouteManager.Instance.OnRouteChosen += HandleRouteChosen;
        }
        else
        {
            Debug.LogWarning("[開場演出] 場景裡找不到 RouteManager，開場無法運作。", this);
        }
    }

    private void OnDestroy()
    {
        if (RouteManager.Instance != null)
        {
            RouteManager.Instance.OnRouteChosen -= HandleRouteChosen;
        }
    }

    private IEnumerator CacheAndHideTutorialMonsterNextFrame()
    {
        // 等 1 frame 讓 SmokeMonster.Start() 先記住原本的遊走中心點，再隱藏它
        yield return null;

        if (_tutorialMonster == null && TutorialManager.Instance != null)
        {
            _tutorialMonster = TutorialManager.Instance.TutorialMonster;
        }

        if (_tutorialMonster != null && !_cachedTutorialMonster)
        {
            _tutorialMonsterTargetPos = _tutorialMonster.transform.position;
            _tutorialMonsterTargetScale = _tutorialMonster.transform.localScale;
            _cachedTutorialMonster = true;

            // 如果玩家還沒選拒絕路線，先把教學菸怪藏起來
            if (RouteManager.Instance == null || RouteManager.Instance.ChosenRoute == OpeningRoute.None)
            {
                _tutorialMonster.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// RouteManager 通知玩家選好路線時呼叫
    /// </summary>
    private void HandleRouteChosen(OpeningRoute route)
    {
        if (route == OpeningRoute.AcceptSmoke)
        {
            StartCoroutine(RouteA_FullCutsceneRoutine());
        }
        else if (route == OpeningRoute.RefuseSmoke)
        {
            StartCoroutine(RouteB_FullCutsceneRoutine());
        }
    }

    private void SetFriendSmokeEmitting(bool emitting)
    {
        if (smokingNPC == null) return;
        SmokeSource src = smokingNPC.GetComponentInChildren<SmokeSource>();
        if (src != null) src.IsEmitting = emitting;
    }

    private void OnGUI()
    {
        // 路線 A：畫面轉黑 + 字幕提示
        if (blackFadeAlpha > 0f)
        {
            Color oldColor = GUI.color;
            GUI.color = new Color(0, 0, 0, blackFadeAlpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = oldColor;

            if (showSubtitle)
            {
                GUIStyle subStyle = new GUIStyle(GUI.skin.label);
                subStyle.fontSize = Mathf.RoundToInt(34f*Mathf.Min(Screen.width/1920f,Screen.height/1080f));
                if(CubicFontThemeRuntime.Theme)subStyle.font=CubicFontThemeRuntime.Theme.LegacyFont;
                subStyle.alignment = TextAnchor.MiddleCenter;
                subStyle.fontStyle = FontStyle.Bold;
                // 【A 修改 B 的檔案，2026-12-17】黑幕文字改用共用 Cubic 字型、維持白色不變色
                CubicFontTheme fontTheme = CubicFontThemeRuntime.Theme;
                if (fontTheme != null && fontTheme.LegacyFont != null) subStyle.font = fontTheme.LegacyFont;
                subStyle.normal.textColor = Color.white;

                GUI.Label(new Rect(Screen.width*.08f, Screen.height / 2f - 100, Screen.width*.84f, 170), narrativeSubtitle, subStyle);
                if(narrativeSubtitle.Contains("二手菸"))UOpeningWarningArt.Draw(_warningPortrait);
            }
        }
    }

    // ─────────────────────────── 路線 A：接受香菸（維持原本走出車庫後在門外被擊倒的演出） ───────────────────────────

    private IEnumerator RouteA_FullCutsceneRoutine()
    {
        // 1. 朋友點菸冒煙
        if (npcSmokeParticles != null) npcSmokeParticles.Play();
        SetFriendSmokeEmitting(true);

        // 2. 車庫門打開並恢復控制，讓玩家走出車庫觸發門外的路人擊倒動畫
        yield return OpenDoorOnlyRoutine();

        PlayerController controller = player != null
            ? player.GetComponent<PlayerController>()
            : FindFirstObjectByType<PlayerController>();
        if (controller != null) controller.SetControlEnabled(true);

        Debug.Log("[開場演出] 車庫門開啟，請操控角色走出車庫！");
    }

    // ─────────────────────────── 路線 B：拒絕香菸（煙化成真正小菸怪 → 開門飄出 → 字幕） ───────────────────────────

    private IEnumerator RouteB_FullCutsceneRoutine()
    {
        PlayerController controller = player != null
            ? player.GetComponent<PlayerController>()
            : FindFirstObjectByType<PlayerController>();
        if (controller != null) controller.SetControlEnabled(false);

        // 1. 播放拒絕台詞（企劃書 §3.4）
        yield return PlayRefuseDialogueRoutine();

        // 2. 朋友自己點起菸
        if (npcSmokeParticles != null) npcSmokeParticles.Play();
        SetFriendSmokeEmitting(true);
        yield return new WaitForSeconds(0.4f);

        // 3. 在玩家正前方從煙霧凝聚成「真正的小菸怪」（SmokeMonster_Small），生成後停留在原地
        yield return FormMonsterNearFriendRoutine();

        // 4. 打開車庫門
        yield return OpenDoorOnlyRoutine();

        // 5. 顯示字幕（優先 C18 NarrationUI Subtitle；尚未合併則退回 DialogueUI／TaskHint）
        yield return ShowRefuseSubtitlesRoutine();

        // 6. 恢復控制並通知 RouteManager 開場結束 → PhaseManager 開始新手教學
        if (controller != null) controller.SetControlEnabled(true);
        if (passerby != null) passerby.gameObject.SetActive(true);

        Debug.Log("[路線 B] 車庫門已開，開場結束，進入新手教學。");
        if (RouteManager.Instance != null)
        {
            RouteManager.Instance.NotifyOpeningFinished();
        }
    }

    private IEnumerator PlayRefuseDialogueRoutine()
    {
        DialogueUI dialogue = DialogueUI.Instance;
        if (dialogue == null || !dialogue.isActiveAndEnabled)
        {
            yield break;
        }
        while (dialogue.IsShowing) yield return null;

        List<DialogueLine> lines = new List<DialogueLine>
        {
            new DialogueLine { Speaker = _playerSpeakerName, Text = _playerRefuseLine },
            new DialogueLine { Speaker = _friendSpeakerName, Text = _friendRefuseReply, Portrait = _friendPortrait }
        };

        bool done = false;
        dialogue.Show(lines, () => done = true);
        while (!done) yield return null;
    }

    /// <summary>
    /// 步驟 3：在玩家正前方另外生成一隻新的 SmokeMonster_Small（不影響新手教學原本的 Tutorial_Monster），
    /// 設為 MonsterGroup.Phase1，保有完整正式小菸怪機制並停留在原地，第一階段可清除。
    /// </summary>
    private IEnumerator FormMonsterNearFriendRoutine()
    {
        if (_smallMonsterPrefab == null)
        {
            Debug.LogWarning("[開場演出] 尚未在 Inspector 設定 Small Monster Prefab（請拖入 SmokeMonster_Small）。", this);
            yield return new WaitForSeconds(0.5f);
            yield break;
        }

        // 計算「玩家正前方」的位置（以目前鏡頭水平方向為準，確保一定生成在玩家眼前正中央）
        Vector3 formPos = smokingNPC != null ? smokingNPC.position : transform.position;
        if (player != null)
        {
            Vector3 forward = Camera.main != null ? Camera.main.transform.forward : player.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = player.forward;
            forward.Normalize();

            formPos = player.position + forward * _spawnDistanceInFrontOfPlayer;
            formPos.y = player.position.y;
        }

        // 另外生成一隻新的 SmokeMonster_Small，設為第一階段菸怪
        SmokeMonster spawned = Instantiate(_smallMonsterPrefab, formPos, Quaternion.identity);
        spawned.name = "OpeningFriend_SmokeMonster";
        spawned.Group = MonsterGroup.Phase1;
        spawned.phaseType = SmokeMonster.MonsterPhaseType.Stage1Street;

        Transform monsterTf = spawned.transform;
        Vector3 targetScale = monsterTf.localScale;

        // 暫時停用遊走腳本，用 TeleportTo 精準貼地並面向玩家
        spawned.enabled = false;
        spawned.TeleportTo(formPos);

        if (player != null)
        {
            Vector3 facePlayer = player.position - monsterTf.position;
            facePlayer.y = 0f;
            if (facePlayer.sqrMagnitude > 0.001f)
            {
                monsterTf.rotation = Quaternion.LookRotation(facePlayer);
            }
        }
        monsterTf.localScale = targetScale * 0.05f;

        if (spawned.smokeParticles != null)
        {
            spawned.smokeParticles.Play();
        }

        // 在玩家面前從小凝聚放大成正式大小，完成後留在原地並啟動正式小菸怪機制
        float duration = Mathf.Max(0.2f, _monsterFormDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            monsterTf.localScale = Vector3.Lerp(targetScale * 0.05f, targetScale, t);
            yield return null;
        }
        monsterTf.localScale = targetScale;
        spawned.enabled = true;

        // 停留在玩家正前方展示，讓玩家看清楚這隻新生成的 SmokeMonster_Small
        if (_monsterHoldDuration > 0f)
        {
            yield return new WaitForSeconds(_monsterHoldDuration);
        }
    }

    /// <summary>
    /// 步驟 4：車庫門打開後，小菸怪飄出車庫到車庫外的教學位置並啟動正常行為。
    /// </summary>
    private IEnumerator FloatMonsterToTutorialSpotRoutine()
    {
        if (_tutorialMonster == null) yield break;

        Transform monsterTf = _tutorialMonster.transform;
        Vector3 startPos = monsterTf.position;
        float duration = Mathf.Max(0.2f, _monsterFloatOutDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            Vector3 pos = Vector3.Lerp(startPos, _tutorialMonsterTargetPos, t);
            // 帶一點輕微飄浮弧度
            pos.y += Mathf.Sin(t * Mathf.PI) * 0.35f;
            monsterTf.position = pos;

            Vector3 dir = _tutorialMonsterTargetPos - startPos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                monsterTf.rotation = Quaternion.Slerp(monsterTf.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 6f);
            }
            yield return null;
        }

        monsterTf.position = _tutorialMonsterTargetPos;
        monsterTf.localScale = _tutorialMonsterTargetScale;
        _tutorialMonster.enabled = true;
    }

    private IEnumerator ShowRefuseSubtitlesRoutine()
    {
        if (_refuseSubtitles == null || _refuseSubtitles.Length == 0)
        {
            yield break;
        }

        // 1. 優先嘗試呼叫 C18 的 NarrationUI（Subtitle 樣式）
        bool done = false;
        if (TryShowNarrationSubtitle(_refuseSubtitles, () => done = true))
        {
            while (!done) yield return null;
            yield break;
        }

        // 2. 備援：C18 尚未合併前使用 DialogueUI 旁白模式
        DialogueUI dialogue = DialogueUI.Instance;
        if (dialogue != null && dialogue.isActiveAndEnabled)
        {
            while (dialogue.IsShowing) yield return null;
            List<DialogueLine> lines = new List<DialogueLine>(_refuseSubtitles.Length);
            for (int i = 0; i < _refuseSubtitles.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(_refuseSubtitles[i]))
                {
                    lines.Add(new DialogueLine { Speaker = "", Text = _refuseSubtitles[i] });
                }
            }
            if (lines.Count > 0)
            {
                dialogue.Show(lines, () => done = true);
                while (!done) yield return null;
                yield break;
            }
        }

        // 3. 最底層備援：Toast 提示
        TaskHint.ShowToast(_refuseSubtitles[_refuseSubtitles.Length - 1], 3f);
        yield return new WaitForSeconds(2f);
    }

    // ─────────────────────────── 共用：開門動畫 ───────────────────────────

    private IEnumerator OpenDoorOnlyRoutine()
    {
        if (isDoorOpen) yield break;

        Debug.Log("[開場演出] 車庫門正在升起...");
        if (garageDoor != null)
        {
            StoryAudioPlayer.Instance?.PlayGarageDoor();
            Vector3 startPos = garageDoor.position;
            Vector3 targetPos = startPos + Vector3.up * doorOpenHeight;
            float elapsed = 0f;

            while (elapsed < doorOpenSpeed)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / doorOpenSpeed);
                garageDoor.position = Vector3.Lerp(startPos, targetPos, t);
                yield return null;
            }
        }
        isDoorOpen = true;
    }

    /// <summary>
    /// 玩家走到車庫出口 GarageExitTrigger 時被呼叫：接受路線在此觸發原本的路人擊倒演出
    /// </summary>
    public void OnPlayerReachedExit()
    {
        if (!isDoorOpen || hasTriggeredExit) return;
        hasTriggeredExit = true;

        OpeningRoute route = RouteManager.Instance != null ? RouteManager.Instance.ChosenRoute : OpeningRoute.None;
        if (route == OpeningRoute.AcceptSmoke)
        {
            PasserbyProfile selected = _passerbyProfiles[UnityEngine.Random.Range(0, _passerbyProfiles.Length)];
            _warningPortrait = UOpeningWarningArt.ResolvePortrait(selected.roleName,selected.portrait);
            StartCoroutine(_acceptSmokeShowsResult
                ? RouteA_PunchAndRestartRoutine(selected)
                : RouteA_PunishAndDieRoutine(selected));
        }
    }

    // ─────────────────────────── 接受路線：原本的隨機路人擊倒演出 ───────────────────────────

    private IEnumerator RouteA_PunchAndRestartRoutine(PasserbyProfile profile)
    {
        Transform activePasserby = profile.passerbyTransform != null ? profile.passerbyTransform : passerby;
        Transform activeHand = profile.attackProp != null ? profile.attackProp : _punchHand;

        PlayerController controller = player != null ? player.GetComponent<PlayerController>() : null;
        if (player == null || activePasserby == null || controller == null || activeHand == null)
        {
            Debug.LogError("[開場演出] 接受路線缺少玩家、路人或攻擊物件引用。", this);
            if (RouteManager.Instance != null) RouteManager.Instance.NotifyOpeningFinished();
            yield break;
        }

        controller.SetControlEnabled(false);
        controller.enabled = false;
        CharacterController character = player.GetComponent<CharacterController>();
        if (character != null) character.enabled = false;
        foreach (Renderer body in player.GetComponentsInChildren<Renderer>(true)) body.enabled = true;
        activePasserby.gameObject.SetActive(true);

        // 原本的門外側面鏡頭：對準路人與玩家
        Vector3 towardNpc = activePasserby.position - player.position;
        towardNpc.y = 0f;
        if (towardNpc.sqrMagnitude > 0.001f) player.rotation = Quaternion.LookRotation(towardNpc);
        Vector3 side = Vector3.Cross(towardNpc.normalized, Vector3.up);
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.fieldOfView = 65f;
            Vector3 focus = (player.position + activePasserby.position) * 0.5f;
            focus.y = player.position.y + 0.9f;
            cam.transform.position = focus + side * Mathf.Max(4.5f, towardNpc.magnitude * 0.8f) + Vector3.up * 1.8f;
            cam.transform.LookAt(focus);
        }
        yield return new WaitForSeconds(0.35f);

        StoryAudioPlayer.Instance?.PlayCough();
        UStageAudio.OpeningDefeat();
        Debug.Log($"[接受路線] 路人【{profile.roleName}】聞到二手菸狂咳，衝過來！", this);

        // ANI07–09（A 代改）：路人有模型與動手動畫時，依動作決定停在多遠（小朋友丟棒棒糖會停在比較遠的地方）
        float attackDistance = NpcAnimationDriver.GetAttackDistance(activePasserby, _attackDistance);

        // 路人跑向玩家
        Vector3 npcStart = activePasserby.position;
        float elapsed = 0f;
        while (true)
        {
            Vector3 direction = player.position - activePasserby.position;
            direction.y = 0f;
            if (direction.magnitude <= attackDistance) break;
            activePasserby.rotation = Quaternion.LookRotation(direction);
            Vector3 target = new Vector3(player.position.x, npcStart.y, player.position.z);
            Vector3 next = Vector3.MoveTowards(activePasserby.position, target,
                Mathf.Max(0.1f, passerbySpeed) * Time.deltaTime);
            elapsed += Time.deltaTime;
            next.y = npcStart.y + Mathf.Abs(Mathf.Sin(elapsed * 14f)) * 0.08f;
            activePasserby.position = next;
            yield return null;
        }
        activePasserby.position = new Vector3(activePasserby.position.x, npcStart.y, activePasserby.position.z);
        Vector3 toPlayer = player.position - activePasserby.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude > 0.001f) activePasserby.rotation = Quaternion.LookRotation(toPlayer);

        // 動手教訓玩家（拐杖／棒棒糖／衣架／揮拳）
        // ANI07–09（A 代改）：路人有模型與動手動畫時，播揮拐杖／丟棒棒糖／揮衣架，等到命中（棒棒糖打到玩家）再往下；
        // 沒有時照原本的做法，把道具往前推過去。
        Vector3 handRest = Vector3.zero;
        Vector3 handHit = Vector3.zero;
        bool hitByAnimation = false;
        bool usedAttackAnimation = NpcAnimationDriver.TryPlayAttack(activePasserby, player, () => hitByAnimation = true);
        if (usedAttackAnimation)
        {
            float waited = 0f;
            while (!hitByAnimation && waited < 5f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
        }
        else if (activeHand != null)
        {
            activeHand.gameObject.SetActive(true);
            handRest = activeHand.localPosition;
            handHit = new Vector3(0.15f, handRest.y, _attackDistance - 0.15f);
            float punchSeconds = Mathf.Max(0.05f, _punchDuration);
            for (float t = 0f; t < punchSeconds; t += Time.deltaTime)
            {
                activeHand.localPosition = Vector3.Lerp(handRest, handHit, t / punchSeconds);
                yield return null;
            }
            activeHand.localPosition = handHit;
        }
        UStageAudio.OpeningDefeat();
        Debug.Log($"[接受路線] {profile.roleName}【{profile.attackMethod}】命中玩家！", this);

        // 玩家倒地（ANI03，A 代改）：玩家有模型與動畫時播暈倒動畫，不再旋轉整個玩家物件
        bool playedFaintAnimation = PlayerAnimationDriver.TryPlayFaint(player);
        Quaternion startRotation = player.rotation;
        Vector3 startPosition = player.position;
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            float fraction = Mathf.SmoothStep(0f, 1f, t / 0.45f);
            if (!playedFaintAnimation)
            {
                player.rotation = Quaternion.Slerp(startRotation, startRotation * Quaternion.Euler(-85f, 0f, 0f), fraction);
                player.position = startPosition + Vector3.up * (0.4f * fraction);
            }
            if (activeHand != null && !usedAttackAnimation) activeHand.localPosition = Vector3.Lerp(handHit, handRest, fraction);
            yield return null;
        }
        if (!playedFaintAnimation)
        {
            player.rotation = startRotation * Quaternion.Euler(-85f, 0f, 0f);
            player.position = startPosition + Vector3.up * 0.4f;
        }
        yield return new WaitForSeconds(0.6f);

        // 播放路人台詞（左鍵翻頁）
        DialogueUI dialogue = DialogueUI.Instance;
        bool useDialogueUI = dialogue != null && dialogue.isActiveAndEnabled && !dialogue.IsShowing;
        if (useDialogueUI)
        {
            var lines = new List<DialogueLine>
            {
                new DialogueLine { Speaker = "", Text = $"{profile.roleName}咳了幾聲大罵：" },
                new DialogueLine { Speaker = profile.roleName, Text = (profile.line ?? "").Replace("「", "").Replace("」", ""), Portrait = UOpeningWarningArt.ResolvePortrait(profile.roleName,profile.portrait) },
                new DialogueLine { Speaker = "", Text = $"然後{profile.attackMethod}將你擊倒！" },
            };
            bool done = false;
            dialogue.Show(lines, () => done = true);
            while (!done) yield return null;
        }

        // 畫面漸黑
        while (blackFadeAlpha < 1f)
        {
            blackFadeAlpha = Mathf.Clamp01(blackFadeAlpha + Time.deltaTime * 2f);
            yield return null;
        }

        narrativeSubtitle = useDialogueUI
            ? "【二手菸會危害周遭的人！請重新選擇】"
            : $"{profile.roleName}咳了幾聲大罵：\n{profile.line}\n然後{profile.attackMethod}將你擊倒！\n\n【二手菸會危害周遭的人！請重新選擇】";
        showSubtitle = true;
        // 【A 修改 B 的檔案，2026-12-17】黑幕縮短：漸黑 0.5 秒＋字幕 1.2 秒＋重新載入前 0.3 秒，約 2 秒
        yield return new WaitForSeconds(1.2f);

        // 通知 RouteManager 重置回開場選擇（HasSeenPrologue 已為 true，不會重播序章）
        if (RouteManager.Instance != null)
            RouteManager.Instance.NotifyOpeningFinished();
    }

    private IEnumerator RouteA_PunishAndDieRoutine(PasserbyProfile profile)
    {
        Transform activePasserby = profile.passerbyTransform != null ? profile.passerbyTransform : passerby;

        PlayerController controller = player != null
            ? player.GetComponent<PlayerController>()
            : FindFirstObjectByType<PlayerController>();
        if (controller != null) controller.SetControlEnabled(false);

        if (activePasserby != null)
        {
            activePasserby.gameObject.SetActive(true);
            Vector3 lookAtPasserby = (activePasserby.position - player.position);
            lookAtPasserby.y = 0;
            if (lookAtPasserby != Vector3.zero && player != null)
            {
                player.rotation = Quaternion.LookRotation(lookAtPasserby);
            }
            if (Camera.main != null && player != null)
            {
                Camera.main.fieldOfView = 85f;
                Vector3 midPoint = (player.position + activePasserby.position) * 0.5f;
                Vector3 betweenDir = (activePasserby.position - player.position).normalized;
                Vector3 sideDir = Vector3.Cross(betweenDir, Vector3.up).normalized;
                Camera.main.transform.position = midPoint + sideDir * 4.5f + Vector3.up * 1.8f;
                Camera.main.transform.LookAt(midPoint + Vector3.up * 0.9f);
            }

            yield return new WaitForSeconds(0.35f);

            Vector3 targetPos = player != null ? player.position : activePasserby.position;
            while (Vector3.Distance(activePasserby.position, targetPos) > 0.6f)
            {
                activePasserby.position = Vector3.MoveTowards(activePasserby.position, targetPos, 3.0f * Time.deltaTime);
                Vector3 dir = (targetPos - activePasserby.position);
                dir.y = 0;
                if (dir != Vector3.zero) activePasserby.rotation = Quaternion.LookRotation(dir);
                yield return null;
            }
        }

        // ANI03（A 代改）：玩家有模型與動畫時播暈倒動畫，不再旋轉整個玩家物件
        if (player != null && !PlayerAnimationDriver.TryPlayFaint(player))
        {
            float fallElapsed = 0f;
            Quaternion startRot = player.rotation;
            Quaternion targetRot = startRot * Quaternion.Euler(85f, 0f, 0f);
            Vector3 pStart = player.position;

            while (fallElapsed < 0.25f)
            {
                fallElapsed += Time.deltaTime;
                float ft = fallElapsed / 0.25f;
                player.rotation = Quaternion.Slerp(startRot, targetRot, ft);
                player.position = Vector3.Lerp(pStart, pStart + Vector3.down * 0.5f, ft);
                yield return null;
            }
        }

        narrativeSubtitle = $"{profile.roleName}：{profile.line}\n\n門外路人吸到二手菸，{profile.attackMethod}教訓了你！\n【二手菸害人害己，遊戲即將重新開始】";
        showSubtitle = true;

        float fade = 0f;
        while (fade < 1f)
        {
            fade += Time.deltaTime * 4f;
            blackFadeAlpha = Mathf.Clamp01(fade);
            yield return null;
        }

        // 【A 修改 B 的檔案，2026-12-17】黑幕縮短（同上）
        yield return new WaitForSeconds(1.2f);

        if (RouteManager.Instance != null)
        {
            RouteManager.Instance.NotifyOpeningFinished();
        }
    }

    // ─────────────────────────── C18 介面反射橋接（免編譯相依） ───────────────────────────

    private static bool TryShowNarrationSubtitle(IReadOnlyList<string> lines, Action onFinished)
    {
        Type uiType = FindTypeByName("NarrationUI");
        if (uiType == null) return false;

        PropertyInfo instanceProp = uiType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        object instance = instanceProp != null ? instanceProp.GetValue(null) : null;
        if (instance == null || (instance is MonoBehaviour mb && !mb.isActiveAndEnabled)) return false;

        Type styleType = FindTypeByName("NarrationStyle");
        if (styleType == null || !styleType.IsEnum) return false;

        MethodInfo showMethod = uiType.GetMethod(
            "Show",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            new[] { typeof(IReadOnlyList<string>), styleType, typeof(Action) },
            null);

        if (showMethod == null) return false;

        object subtitleStyle = Enum.Parse(styleType, "Subtitle");
        showMethod.Invoke(instance, new object[] { lines, subtitleStyle, onFinished });
        return true;
    }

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
}

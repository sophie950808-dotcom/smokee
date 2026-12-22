using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// B16：BOSS 登場動畫（衝出吸菸室、4 位吸菸者散開、鏡頭切回玩家後顯示關卡介紹與「開始挑戰」按鈕）。
/// - 監聽 PhaseManager.OnBossIntroRequested 與 OnBossIntroSkipped（重新挑戰按左鍵跳過）。
/// - 結束時呼叫 PhaseManager.Instance.NotifyBossIntroFinished()；被跳過時依 A27 規格不呼叫 NotifyBossIntroFinished。
/// </summary>
public class BossIntroDirector : MonoBehaviour
{
    public static BossIntroDirector Instance { get; private set; }
    public bool IsPlaying => _isPlaying;

    [Header("場景參考（留空會自動尋找）")]
    [SerializeField] private Transform _smokingRoom;
    [SerializeField] private TMP_FontAsset _chineseFont;

    [Header("手動微調登場位置（可選，拖空物件即可手動調整；留空＝自動對齊吸菸室）")]
    [Tooltip("大煙怪衝出來的起點（留空＝吸菸室正中間）")]
    [SerializeField] private Transform _bossStartPoint;
    [Tooltip("大煙怪衝天最高點（留空＝吸菸室正上空 6.4 公尺）")]
    [SerializeField] private Transform _bossApexPoint;
    [Tooltip("大煙怪登場結束停留點（留空＝吸菸室正上空 5.2 公尺）")]
    [SerializeField] private Transform _bossEndPoint;
    [Tooltip("登場過場鏡頭位置（留空＝自動放在吸菸室斜前方）")]
    [SerializeField] private Transform _introCameraPoint;

    private const string CutsceneLockKey = "Cutscene";

    private PhaseManager _boundPhaseManager;
    private Coroutine _introRoutine;
    private GameObject _cameraRig;
    private GameObject _introCanvasObj;
    private readonly List<GameObject> _tempVfx = new List<GameObject>();
    private readonly Dictionary<SmokerNPC, Vector3> _smokerTargetPositions = new Dictionary<SmokerNPC, Vector3>();
    private Vector3 _bossEndPos;
    private Vector3 _bossOrigScale = Vector3.one;
    private bool _hasBossEndPos;
    private bool _hasBossOrigScale;
    private bool _isPlaying;
    private bool _startClicked;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            enabled = false;
            return;
        }
        Instance = this;
    }

    private void OnEnable()
    {
        TryBindPhaseManager();
    }

    private void Start()
    {
        TryBindPhaseManager();
    }

    private void Update()
    {
        if (_boundPhaseManager == null)
        {
            TryBindPhaseManager();
        }
    }

    private void OnDisable()
    {
        UnbindPhaseManager();
        CleanupAll();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        UnbindPhaseManager();
        CleanupAll();
    }

    private void TryBindPhaseManager()
    {
        if (_boundPhaseManager != null) return;
        PhaseManager pm = PhaseManager.Instance;
        if (pm == null) return;

        _boundPhaseManager = pm;
        _boundPhaseManager.OnBossIntroRequested += HandleBossIntroRequested;
        _boundPhaseManager.OnBossIntroSkipped += HandleBossIntroSkipped;
    }

    private void UnbindPhaseManager()
    {
        if (_boundPhaseManager == null) return;
        _boundPhaseManager.OnBossIntroRequested -= HandleBossIntroRequested;
        _boundPhaseManager.OnBossIntroSkipped -= HandleBossIntroSkipped;
        _boundPhaseManager = null;
    }

    private void HandleBossIntroRequested()
    {
        if (_isPlaying) return;
        _introRoutine = StartCoroutine(PlayBossIntroRoutine());
    }

    private void HandleBossIntroSkipped()
    {
        if (!_isPlaying) return;

        if (_introRoutine != null)
        {
            StopCoroutine(_introRoutine);
            _introRoutine = null;
        }

        // 立刻把 BOSS 與吸菸者歸位、吸菸室保持撞破狀態、啟動暴風天並解除過場鎖（A27 規定：跳過時不呼叫 NotifyBossIntroFinished）
        Transform sr = ResolveSmokingRoom();
        if (sr != null) SmashSmokingRoomEntirely(sr, sr.position, spawnDebris: false);
        BossStormAtmosphere.ActivateStorm(instantFlash: false);
        SnapActorsToEndPositions();
        ReleaseLocksAndCamera();
        CleanupAll();
        _isPlaying = false;
    }

    private IEnumerator PlayBossIntroRoutine()
    {
        _isPlaying = true;
        _startClicked = false;

        PlayerController player = FindFirstObjectByType<PlayerController>();
        if (player != null) player.SetControlLock(CutsceneLockKey, true);
        if (GameManager.Instance != null) GameManager.Instance.SetInterrupted(CutsceneLockKey, true);

        Transform sr = ResolveSmokingRoom();
        // 用吸菸室實際可見模型（Renderer）的中心點，避免只移了子物件導致原點還留在舊位置！
        Vector3 srPos = GetSmokingRoomVisualBottomCenter(sr);
        if (_bossStartPoint != null)
        {
            srPos = new Vector3(_bossStartPoint.position.x, srPos.y, _bossStartPoint.position.z);
        }

        BossController boss = BossController.Instance != null
            ? BossController.Instance
            : FindFirstObjectByType<BossController>(FindObjectsInactive.Include);

        _hasBossEndPos = false;
        if (boss != null)
        {
            _bossEndPos = boss.transform.position;
            _hasBossEndPos = true;
        }

        // 紀錄 4 位吸菸者的街道目標位置（先貼齊地面，避免雙腳陷進土裡），並先把他們集合在吸菸室門口準備四散
        _smokerTargetPositions.Clear();
        var smokers = new List<SmokerNPC>();
        foreach (SmokerNPC s in SmokerNPC.All)
        {
            if (s == null) continue;
            smokers.Add(s);
            Vector3 groundedPos = s.SnapToGroundSurface(s.transform.position);
            s.transform.position = groundedPos;
            _smokerTargetPositions[s] = groundedPos;
        }

        // 自動找出吸菸室面向街道／玩家的「正面方向」，確保鏡頭絕不被建築擋住且清楚拍到吸菸室被撞破＋BOSS 衝天！
        Vector3 bossStart = _bossStartPoint != null ? _bossStartPoint.position : (srPos + Vector3.up * 0.8f);
        Vector3 bossApex = _bossApexPoint != null ? _bossApexPoint.position : (srPos + Vector3.up * 6.4f);
        _bossEndPos = _bossEndPoint != null ? _bossEndPoint.position : (srPos + Vector3.up * 5.2f);
        _hasBossEndPos = true;

        Vector3 frontDir;
        if (player != null)
        {
            frontDir = player.transform.position - srPos;
            frontDir.y = 0f;
            if (frontDir.sqrMagnitude < 1f) frontDir = new Vector3(0f, 0f, -1f);
            frontDir.Normalize();
        }
        else
        {
            frontDir = new Vector3(-0.35f, 0f, -0.93f).normalized;
        }
        Vector3 sideDir = Vector3.Cross(Vector3.up, frontDir).normalized;

        // 建立過場鏡頭：優先用你手動擺的 IntroCameraPoint；留空時自動做防穿牆射線檢查，保證 100% 沒建築擋住吸菸室！
        _cameraRig = new GameObject("B16_BossIntroCameraRig");
        Vector3 lookRoom = srPos + Vector3.up * 2.0f;

        Vector3 camStart;
        Vector3 camWide;
        if (_introCameraPoint != null)
        {
            camStart = _introCameraPoint.position;
            camWide = _introCameraPoint.position;
        }
        else
        {
            camStart = FindClearCameraPos(lookRoom, frontDir, sideDir, desiredDist: 9.5f, heightOffset: 2.8f, sr);
            camWide = FindClearCameraPos(lookRoom, frontDir, sideDir, desiredDist: 12.5f, heightOffset: 4.0f, sr);
        }

        _cameraRig.transform.position = camStart;
        _cameraRig.transform.rotation = Quaternion.LookRotation((lookRoom - camStart).normalized);

        if (player != null) player.SetCameraOverride(_cameraRig.transform);

        // 第 1 段（0 ~ 1.8s）：正面特寫吸菸室濃煙翻湧＋低沉震動，醞釀壓迫感
        SpawnSmokingRoomBurst(srPos + Vector3.up * 2.0f);
        CameraShake.EnsureOnMainCamera()?.Shake(0.9f, 0.22f);
        UStageAudio.Cue("knockdown", .45f); // 【A 新增，2026-12-17】濃煙爆發前的悶響

        float t = 0f;
        bool secondBuildBurst = false;
        while (t < 1.8f)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / 1.8f);
            if (!secondBuildBurst && t >= 0.95f)
            {
                secondBuildBurst = true;
                SpawnSmokingRoomBurst(srPos + Vector3.up * 2.4f);
                CameraShake.EnsureOnMainCamera()?.Shake(0.75f, 0.28f);
            }
            if (_introCameraPoint == null)
            {
                _cameraRig.transform.position = Vector3.Lerp(camStart, Vector3.Lerp(camStart, camWide, 0.35f), u);
            }
            _cameraRig.transform.rotation = Quaternion.LookRotation((lookRoom - _cameraRig.transform.position).normalized);
            yield return null;
        }

        // 第 2 段（1.8 ~ 4.2s）：吸菸室整間炸開＋風雲變色閃電降臨＋BOSS 從 Start 猛衝至高空 Apex！
        UStageAudio.Mood("Volatile Reaction");UStageAudio.Cue("boss-crash",.55f);
        BossStormAtmosphere.ActivateStorm(instantFlash: true);
        SmashSmokingRoomEntirely(sr, srPos, spawnDebris: true);
        SpawnSmokingRoomBurst(srPos + Vector3.up * 3.0f);
        CameraShake.EnsureOnMainCamera()?.Shake(1.2f, 0.40f);

        _bossOrigScale = boss != null ? boss.transform.localScale : Vector3.one;
        _hasBossOrigScale = boss != null;
        Vector3 bossOrigScale = _bossOrigScale;
        t = 0f;
        while (t < 2.4f)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 2.4f));
            if (boss != null)
            {
                Vector3 pos = Vector3.Lerp(bossStart, bossApex, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * 1.4f;
                boss.transform.position = pos;
                Vector3 toCam = _cameraRig.transform.position - pos;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.01f)
                    boss.transform.rotation = Quaternion.LookRotation(toCam.normalized);
            }

            if (_introCameraPoint == null)
            {
                _cameraRig.transform.position = Vector3.Lerp(_cameraRig.transform.position, camWide, Time.unscaledDeltaTime * 2.5f);
            }

            // 視線放在吸菸室與 BOSS 中間偏上，兩個重點（被撞破的吸菸室＋衝出來的 BOSS）同時入鏡！
            Vector3 bossFocus = boss != null ? boss.transform.position : bossApex;
            Vector3 blendedLook = Vector3.Lerp(lookRoom, bossFocus, 0.72f);
            _cameraRig.transform.rotation = Quaternion.Slerp(
                _cameraRig.transform.rotation,
                Quaternion.LookRotation((blendedLook - _cameraRig.transform.position).normalized),
                Time.unscaledDeltaTime * 5f);
            yield return null;
        }

        // 第 2.5 段（4.2 ~ 6.0s）：仰角威壓特寫！BOSS 懸浮暴風高空膨脹咆哮＋再爆黑煙與閃電，拉滿恐懼感
        Vector3 hoverCamPos = _cameraRig.transform.position;
        Vector3 menaceCamPos = _introCameraPoint == null
            ? Vector3.Lerp(hoverCamPos, bossApex + frontDir * 6.5f + Vector3.down * 1.8f, 0.55f)
            : hoverCamPos;
        menaceCamPos.y = Mathf.Max(srPos.y + 1.4f, menaceCamPos.y);

        SpawnSmokingRoomBurst(boss != null ? boss.transform.position : bossApex);
        BossStormAtmosphere.TriggerLightningNow();
        UStageAudio.Cue("boss-crash", .6f);
        CameraShake.EnsureOnMainCamera()?.Shake(1.1f, 0.34f);

        t = 0f;
        while (t < 1.8f)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / 1.8f);
            if (boss != null)
            {
                // 懸浮晃動＋咆哮膨脹律動
                float swell = 1f + Mathf.Sin(u * Mathf.PI) * 0.14f;
                boss.transform.localScale = bossOrigScale * swell;
                boss.transform.position = bossApex + Vector3.up * (Mathf.Sin(t * 5.5f) * 0.28f);

                Vector3 toCam = _cameraRig.transform.position - boss.transform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.01f)
                    boss.transform.rotation = Quaternion.LookRotation(toCam.normalized);
            }

            if (_introCameraPoint == null)
            {
                _cameraRig.transform.position = Vector3.Lerp(hoverCamPos, menaceCamPos, Mathf.SmoothStep(0f, 1f, u));
            }
            Vector3 bossLook = (boss != null ? boss.transform.position : bossApex) + Vector3.up * 0.4f;
            _cameraRig.transform.rotation = Quaternion.Slerp(
                _cameraRig.transform.rotation,
                Quaternion.LookRotation((bossLook - _cameraRig.transform.position).normalized),
                Time.unscaledDeltaTime * 6f);
            yield return null;
        }
        if (boss != null) boss.transform.localScale = bossOrigScale;

        // 第 3 段（6.0 ~ 8.0s）：BOSS 俯衝壓落到 Boss End Point；4 位吸菸者各就各位
        var smokerStarts = new Dictionary<SmokerNPC, Vector3>();
        var smokerShouldRun = new Dictionary<SmokerNPC, bool>();
        for (int i = 0; i < smokers.Count; i++)
        {
            SmokerNPC s = smokers[i];
            Vector3 target = _smokerTargetPositions[s];
            float distToRoom = Vector3.Distance(new Vector3(target.x, 0f, target.z), new Vector3(srPos.x, 0f, srPos.z));
            bool isInsideRoom = distToRoom <= 5.0f;

            smokerShouldRun[s] = !isInsideRoom;
            if (isInsideRoom)
            {
                // 已經在吸菸室裡面：直接從室內中心稍微退到各自站點，面向街道／玩家
                Vector3 startInside = s.SnapToGroundSurface(Vector3.Lerp(new Vector3(srPos.x, target.y, srPos.z), target, 0.5f));
                smokerStarts[s] = startInside;
                s.transform.position = startInside;
                SetSmokerWalkingAnim(s, false);
            }
            else
            {
                // 站點在街上：從吸菸室往外四散跑開
                float ang = (i * 55f - 80f) * Mathf.Deg2Rad;
                Vector3 startPos = srPos + new Vector3(Mathf.Cos(ang) * 1.8f, 0f, Mathf.Sin(ang) * 1.8f);
                startPos = s.SnapToGroundSurface(startPos);
                smokerStarts[s] = startPos;
                s.transform.position = startPos;
                SetSmokerWalkingAnim(s, true);
            }
        }

        Vector3 phase3CamStart = _cameraRig.transform.position;
        t = 0f;
        while (t < 2.0f)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 2.0f));

            for (int i = 0; i < smokers.Count; i++)
            {
                SmokerNPC s = smokers[i];
                Vector3 from = smokerStarts[s];
                Vector3 to = _smokerTargetPositions[s];
                Vector3 lerped = Vector3.Lerp(from, to, u);
                s.transform.position = s.SnapToGroundSurface(lerped);
                if (smokerShouldRun[s])
                {
                    Vector3 dir = to - from;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                        s.transform.rotation = Quaternion.LookRotation(dir.normalized);
                }
                else
                {
                    s.transform.rotation = Quaternion.Slerp(s.transform.rotation, Quaternion.LookRotation(frontDir), Time.unscaledDeltaTime * 5f);
                }
            }

            if (boss != null && _hasBossEndPos)
            {
                boss.transform.position = Vector3.Lerp(bossApex, _bossEndPos, u);
            }

            if (_introCameraPoint == null)
            {
                _cameraRig.transform.position = Vector3.Lerp(phase3CamStart, camWide, u);
            }

            Vector3 finalLook = Vector3.Lerp(srPos + Vector3.up * 1.6f, _bossEndPos, 0.55f);
            _cameraRig.transform.rotation = Quaternion.Slerp(
                _cameraRig.transform.rotation,
                Quaternion.LookRotation((finalLook - _cameraRig.transform.position).normalized),
                Time.unscaledDeltaTime * 4f);
            yield return null;
        }

        SnapActorsToEndPositions();
        // 【A 新增，2026-12-17】BOSS 落地：重擊聲＋鏡頭震動
        UStageAudio.Cue("knockdown", .8f);
        CameraShake.EnsureOnMainCamera()?.Shake(0.5f, 0.2f);

        // 第 4 段：鏡頭切回玩家視角，跳出關卡介紹頁面，等玩家按下「開始挑戰」
        if (player != null) player.SetCameraOverride(null);
        if (_cameraRig != null)
        {
            Destroy(_cameraRig);
            _cameraRig = null;
        }

        ShowBossBriefingCard();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        while (!_startClicked)
        {
            yield return null;
        }

        ReleaseLocksAndCamera();
        CleanupAll();
        _isPlaying = false;
        _introRoutine = null;

        if (PhaseManager.Instance != null)
        {
            PhaseManager.Instance.NotifyBossIntroFinished();
        }
    }

    private void SnapActorsToEndPositions()
    {
        if (BossController.Instance != null)
        {
            if (_hasBossEndPos) BossController.Instance.transform.position = _bossEndPos;
            if (_hasBossOrigScale) BossController.Instance.transform.localScale = _bossOrigScale;
        }

        foreach (var kv in _smokerTargetPositions)
        {
            if (kv.Key == null) continue;
            kv.Key.transform.position = kv.Value;
            SetSmokerWalkingAnim(kv.Key, false);
        }
    }

    private static void SetSmokerWalkingAnim(SmokerNPC smoker, bool walking)
    {
        if (smoker == null) return;
        Animator anim = smoker.GetComponentInChildren<Animator>();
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

    private void ReleaseLocksAndCamera()
    {
        PlayerController player = FindFirstObjectByType<PlayerController>();
        if (player != null)
        {
            player.SetCameraOverride(null);
            player.SetControlLock(CutsceneLockKey, false);
        }
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetInterrupted(CutsceneLockKey, false);
        }
    }

    private void ShowBossBriefingCard()
    {
        if (_introCanvasObj != null) Destroy(_introCanvasObj);

        _introCanvasObj = new GameObject("B16_BossBriefingCanvas");
        Canvas canvas = _introCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 220;
        CanvasScaler scaler = _introCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        _introCanvasObj.AddComponent<GraphicRaycaster>();

        TMP_FontAsset font = ResolveChineseFont();

        // 半透明深色遮罩
        GameObject dim = new GameObject("Backdrop");
        dim.transform.SetParent(_introCanvasObj.transform, false);
        Image dimImg = dim.AddComponent<Image>();
        dimImg.color = new Color(0.04f, 0.06f, 0.09f, 0.12f);
        RectTransform dimRt = dim.GetComponent<RectTransform>();
        dimRt.anchorMin = Vector2.zero;
        dimRt.anchorMax = Vector2.one;
        dimRt.offsetMin = Vector2.zero;
        dimRt.offsetMax = Vector2.zero;

        // 置中卡片
        GameObject card = new GameObject("BriefingCard");
        card.transform.SetParent(dim.transform, false);
        Image cardImg = card.AddComponent<Image>();
        cardImg.color = new Color(1f, 1f, 1f, .86f);
        cardImg.sprite=UArtTheme.Art("flat-panel");cardImg.type=Image.Type.Sliced;
        RectTransform cardRt = card.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(920f, 620f);
        Outline cardOutline = card.AddComponent<Outline>();
        cardOutline.effectColor = new Color(0.96f, 0.72f, 0.25f, 0.85f);
        cardOutline.effectDistance = new Vector2(3f, -3f);

        // 標題
        CreateText(card.transform, "Title", "最終戰：大煙怪", 34, new Color32(184,47,48,255),
            new Vector2(0f, 255f), new Vector2(840f, 56f), TextAlignmentOptions.Center, font);

        // 說明內文
        // 【A 修改 B 的檔案，2026-12-22】改成分兩步說明：先熄菸，再打 BOSS
        string body = "<b><color=#B82F30>第一步：先熄菸</color></b>\n" +
            "有人抽菸，大煙怪就會一直回血！\n" +
            "看小地圖找到吸菸者，靠近按 <b>E</b>，\n再依序按出畫面上的字母。\n\n" +
            "<b><color=#B82F30>第二步：打倒大煙怪</color></b>\n" +
            "在天上：滾輪選噴霧，對準大煙怪按<b>右鍵</b>\n" +
            "在地上：靠近按<b>左鍵</b>揮拳\n\n" +
            "<b>小心：</b>菸圈要往旁邊閃，血量低就用貼片。";
        CreateText(card.transform,"Body",body,26,UArtTheme.Ink,new Vector2(0,20),new Vector2(800,410),TextAlignmentOptions.Left,font);

        // 「開始挑戰」按鈕
        GameObject btnObj = new GameObject("StartChallengeButton");
        btnObj.transform.SetParent(card.transform, false);
        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = new Color(0.20f, 0.74f, 0.45f, 1f);
        RectTransform btnRt = btnObj.GetComponent<RectTransform>();
        btnRt.anchorMin = new Vector2(0.5f, 0.5f);
        btnRt.anchorMax = new Vector2(0.5f, 0.5f);
        btnRt.anchoredPosition = new Vector2(0f, -245f);
        btnRt.sizeDelta = new Vector2(260f, 62f);

        Button btn = btnObj.AddComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.highlightedColor = new Color(0.28f, 0.85f, 0.54f, 1f);
        cb.pressedColor = new Color(0.15f, 0.58f, 0.35f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(() => _startClicked = true);

        CreateText(btnObj.transform, "Label", "開始挑戰", 32, Color.white,
            Vector2.zero, new Vector2(260f, 60f), TextAlignmentOptions.Center, font);
    }

    private static TextMeshProUGUI CreateText(
        Transform parent, string name, string content, float fontSize, Color color,
        Vector2 anchoredPos, Vector2 size, TextAlignmentOptions align, TMP_FontAsset font)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = CubicFontThemeRuntime.Resolve(font);
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        RectTransform rt = tmp.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        return tmp;
    }

    private TMP_FontAsset ResolveChineseFont()
    {
        if (_chineseFont != null) return _chineseFont;
        if (AmbientDialogueManager.Instance != null && AmbientDialogueManager.Instance.FallbackFont != null)
            return AmbientDialogueManager.Instance.FallbackFont;
        TextMeshProUGUI anyTmp = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        return anyTmp != null ? anyTmp.font : TMP_Settings.defaultFontAsset;
    }

    /// <summary>#16 BOSS 整間撞破吸菸室：除了地板底座外，牆壁、玻璃、屋頂、柱子、招牌全部破掉消失並炸出大量碎片（讓玩家暢通走進去熄菸！）。</summary>
    private void SmashSmokingRoomEntirely(Transform sr, Vector3 srPos, bool spawnDebris)
    {
        if (sr != null)
        {
            // 先關閉根物件自身的碰撞體或 Renderer（若有的話），避免空氣牆擋住玩家走進去
            foreach (Collider rootCol in sr.GetComponents<Collider>()) rootCol.enabled = false;
            foreach (Renderer rootRen in sr.GetComponents<Renderer>()) rootRen.enabled = false;

            // 只保留地板底座（Floor / Base / Ground），其餘牆壁、玻璃、屋頂、柱子、招牌全部破掉消失！
            foreach (Transform child in sr)
            {
                if (child == null) continue;
                string n = child.name;
                bool isFloor = n.Contains("Floor") || n.Contains("Base") || n.Contains("Foundation") || n.Contains("Ground");
                if (!isFloor)
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        if (!spawnDebris) return;
#if UNITY_EDITOR
        Debug.Log($"BOSS_SYNC fracture frame={Time.frameCount} dsp={AudioSettings.dspTime:F6}");
#endif
        UStageAudio.Cue("boss-glass-shatter",1f);
        UStageAudio.Cue("boss-evil-laugh",.95f);

        // 炸出 26 塊飛散的玻璃、牆板與深色鐵框碎片
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Sprites/Default");

        Material glassMat = new Material(lit) { name = "SmashedGlassShardMat" };
        Color glassCol = new Color(0.65f, 0.90f, 1.0f, 0.85f);
        if (glassMat.HasProperty("_BaseColor")) glassMat.SetColor("_BaseColor", glassCol);

        Material frameMat = new Material(lit) { name = "SmashedRoofFrameMat" };
        Color frameCol = new Color(0.22f, 0.24f, 0.28f, 1f);
        if (frameMat.HasProperty("_BaseColor")) frameMat.SetColor("_BaseColor", frameCol);

        Material wallMat = new Material(lit) { name = "SmashedWallShardMat" };
        Color wallCol = new Color(0.76f, 0.78f, 0.80f, 1f);
        if (wallMat.HasProperty("_BaseColor")) wallMat.SetColor("_BaseColor", wallCol);

        for (int i = 0; i < 26; i++)
        {
            GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shard.name = "SmashedRoomShard_" + i;
            Destroy(shard.GetComponent<Collider>());
            shard.transform.position = srPos + new Vector3(Random.Range(-2.4f, 2.4f), Random.Range(0.8f, 3.2f), Random.Range(-2.0f, 2.0f));
            shard.transform.localScale = new Vector3(Random.Range(0.28f, 0.85f), Random.Range(0.06f, 0.22f), Random.Range(0.28f, 0.85f));
            shard.transform.rotation = Random.rotation;
            shard.GetComponent<Renderer>().sharedMaterial = (i % 3 == 0) ? glassMat : (i % 3 == 1 ? frameMat : wallMat);

            Rigidbody rb = shard.AddComponent<Rigidbody>();
            rb.useGravity = true;
            Vector3 burstDir = new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(1.0f, 2.3f), Random.Range(-1.2f, 1.2f)).normalized;
            rb.linearVelocity = burstDir * Random.Range(6.5f, 12.5f);
            rb.angularVelocity = Random.insideUnitSphere * 10f;

            _tempVfx.Add(shard);
            Destroy(shard, 4.0f);
        }
    }

    private void SpawnSmokingRoomBurst(Vector3 pos)
    {
        GameObject go = new GameObject("B16_SmokeBurst");
        go.transform.position = pos;
        _tempVfx.Add(go);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 【A 修改，2026-12-17】新加的粒子會自動開始播放，先停下才能設定 duration（否則 Console 報錯）
        var main = ps.main;
        main.loop = false;
        main.duration = 2.4f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 7.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
        main.startColor = new Color(0.24f, 0.25f, 0.28f, 0.85f);
        main.gravityModifier = -0.15f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 38) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 1.6f;

        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        if (pr != null) pr.sharedMaterial = HitVfxSpawner.GetSharedParticleMaterial();

        ps.Play();
        Destroy(go, 4f);
    }

    /// <summary>從吸菸室往外打球形射線挑選完全沒有房子／牆壁擋住視線的鏡頭位置。</summary>
    private static Vector3 FindClearCameraPos(Vector3 target, Vector3 frontDir, Vector3 sideDir, float desiredDist, float heightOffset, Transform smokingRoom)
    {
        Vector3[] candidateDirs =
        {
            (frontDir + sideDir * 0.2f).normalized,
            frontDir.normalized,
            (frontDir - sideDir * 0.25f).normalized,
            new Vector3(0f, 0f, -1f),
            new Vector3(-1f, 0f, 0f),
            new Vector3(1f, 0f, 0f)
        };

        Vector3 bestPos = target + frontDir * 6.5f + Vector3.up * heightOffset;
        float bestClearDist = 0f;

        for (int i = 0; i < candidateDirs.Length; i++)
        {
            Vector3 desired = target + candidateDirs[i] * desiredDist + Vector3.up * heightOffset;
            Vector3 rayDir = desired - target;
            float rayLen = rayDir.magnitude;
            float clearDist = rayLen;

            foreach (RaycastHit hit in Physics.SphereCastAll(target, 0.45f, rayDir.normalized, rayLen, ~0, QueryTriggerInteraction.Ignore))
            {
                if (smokingRoom != null && hit.transform.IsChildOf(smokingRoom)) continue;
                if (hit.collider.GetComponentInParent<PlayerController>() != null) continue;
                if (hit.collider.GetComponentInParent<SmokerNPC>() != null) continue;
                if (hit.collider.GetComponentInParent<BossController>() != null) continue;
                if (hit.distance < clearDist) clearDist = Mathf.Max(4.5f, hit.distance - 0.8f);
            }

            if (clearDist > bestClearDist)
            {
                bestClearDist = clearDist;
                bestPos = target + rayDir.normalized * clearDist;
                if (clearDist >= rayLen - 0.2f) break; // 找到完全無遮擋的完美視角！
            }
        }
        return bestPos;
    }

    private static Vector3 GetSmokingRoomVisualBottomCenter(Transform sr)
    {
        if (sr == null) return new Vector3(45f, 0.5f, 0f);
        // 優先鎖定吸菸室實際可見地板 SidewalkSlab，跳過 SmokingRoom 根物件已停用的舊 Placeholder MeshRenderer
        foreach (Renderer r in sr.GetComponentsInChildren<Renderer>(false))
        {
            if (r != null && r.enabled && r.name.Contains("SidewalkSlab"))
            {
                return new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z);
            }
        }
        Renderer[] rens = sr.GetComponentsInChildren<Renderer>(false);
        bool hasAny = false;
        Bounds b = default;
        for (int i = 0; i < rens.Length; i++)
        {
            Renderer r = rens[i];
            if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
            if (!hasAny) { b = r.bounds; hasAny = true; }
            else b.Encapsulate(r.bounds);
        }
        return hasAny ? new Vector3(b.center.x, b.min.y, b.center.z) : sr.position;
    }

    private Transform ResolveSmokingRoom()
    {
        if (_smokingRoom != null) return _smokingRoom;
        GameObject sr = GameObject.Find("SmokingRoom");
        if (sr != null) _smokingRoom = sr.transform;
        return _smokingRoom;
    }

    private void CleanupAll()
    {
        if (_introCanvasObj != null)
        {
            Destroy(_introCanvasObj);
            _introCanvasObj = null;
        }
        if (_cameraRig != null)
        {
            Destroy(_cameraRig);
            _cameraRig = null;
        }
        for (int i = 0; i < _tempVfx.Count; i++)
        {
            if (_tempVfx[i] != null) Destroy(_tempVfx[i]);
        }
        _tempVfx.Clear();
    }
}

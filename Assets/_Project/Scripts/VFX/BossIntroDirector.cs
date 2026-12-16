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

    [Header("場景參考（留空會自動尋找）")]
    [SerializeField] private Transform _smokingRoom;
    [SerializeField] private TMP_FontAsset _chineseFont;

    private const string CutsceneLockKey = "Cutscene";

    private PhaseManager _boundPhaseManager;
    private Coroutine _introRoutine;
    private GameObject _cameraRig;
    private GameObject _introCanvasObj;
    private readonly List<GameObject> _tempVfx = new List<GameObject>();
    private readonly Dictionary<SmokerNPC, Vector3> _smokerTargetPositions = new Dictionary<SmokerNPC, Vector3>();
    private Vector3 _bossEndPos;
    private bool _hasBossEndPos;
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

        // 立刻把 BOSS 與吸菸者歸位並解除過場鎖（A27 規定：跳過時不呼叫 NotifyBossIntroFinished）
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
        Vector3 srPos = sr != null ? sr.position : new Vector3(45f, 0.5f, 0f);

        BossController boss = BossController.Instance != null
            ? BossController.Instance
            : FindFirstObjectByType<BossController>(FindObjectsInactive.Include);

        _hasBossEndPos = false;
        if (boss != null)
        {
            _bossEndPos = boss.transform.position;
            _hasBossEndPos = true;
        }

        // 紀錄 4 位吸菸者的街道目標位置，並先把他們集合在吸菸室門口準備四散
        _smokerTargetPositions.Clear();
        var smokers = new List<SmokerNPC>();
        foreach (SmokerNPC s in SmokerNPC.All)
        {
            if (s == null) continue;
            smokers.Add(s);
            _smokerTargetPositions[s] = s.transform.position;
        }

        // 建立過場鏡頭對準吸菸室
        _cameraRig = new GameObject("B16_BossIntroCameraRig");
        Vector3 camStart = srPos + new Vector3(-11.5f, 4.2f, -9.5f);
        Vector3 lookTarget = srPos + Vector3.up * 2.4f;
        _cameraRig.transform.position = camStart;
        _cameraRig.transform.rotation = Quaternion.LookRotation((lookTarget - camStart).normalized);

        if (player != null) player.SetCameraOverride(_cameraRig.transform);

        // 第 1 段（0 ~ 1.3s）：吸菸室濃煙爆發＋震動
        SpawnSmokingRoomBurst(srPos + Vector3.up * 2.2f);
        CameraShake.EnsureOnMainCamera()?.Shake(0.65f, 0.24f);

        float t = 0f;
        while (t < 1.3f)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / 1.3f);
            _cameraRig.transform.position = Vector3.Lerp(camStart, srPos + new Vector3(-10.2f, 4.6f, -8.5f), u);
            _cameraRig.transform.rotation = Quaternion.LookRotation((srPos + Vector3.up * 2.6f - _cameraRig.transform.position).normalized);
            yield return null;
        }

        // 第 2 段（1.3 ~ 3.3s）：BOSS 從吸菸室裡面「撞破屋頂」衝上吸菸室正上空！
        Vector3 bossStart = srPos + Vector3.up * 0.8f;
        Vector3 bossApex = srPos + Vector3.up * 6.4f;
        _bossEndPos = srPos + Vector3.up * 5.2f; // #15 精準定在吸菸室正上空，不再飛歪
        _hasBossEndPos = true;

        SmashSmokingRoomRoof(sr, srPos);
        SpawnSmokingRoomBurst(srPos + Vector3.up * 3.2f);
        CameraShake.EnsureOnMainCamera()?.Shake(0.95f, 0.36f);

        t = 0f;
        while (t < 2.0f)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 2.0f));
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
            Vector3 trackTarget = boss != null ? boss.transform.position + Vector3.up * 1.2f : bossApex;
            _cameraRig.transform.rotation = Quaternion.Slerp(
                _cameraRig.transform.rotation,
                Quaternion.LookRotation((trackTarget - _cameraRig.transform.position).normalized),
                Time.unscaledDeltaTime * 5f);
            yield return null;
        }

        // 第 3 段（3.3 ~ 5.0s）：4 位吸菸者從吸菸室四散跑向各自的街道站點
        var smokerStarts = new Dictionary<SmokerNPC, Vector3>();
        for (int i = 0; i < smokers.Count; i++)
        {
            SmokerNPC s = smokers[i];
            float ang = (i * 55f - 80f) * Mathf.Deg2Rad;
            Vector3 startPos = srPos + new Vector3(Mathf.Cos(ang) * 2.6f, 0f, Mathf.Sin(ang) * 2.6f);
            startPos.y = _smokerTargetPositions[s].y;
            smokerStarts[s] = startPos;
            s.transform.position = startPos;
            SetSmokerWalkingAnim(s, true);
        }

        Vector3 camScatterPos = srPos + new Vector3(-13f, 7.5f, -12f);
        t = 0f;
        while (t < 1.7f)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.7f));
            _cameraRig.transform.position = Vector3.Lerp(_cameraRig.transform.position, camScatterPos, Time.unscaledDeltaTime * 3.5f);
            _cameraRig.transform.rotation = Quaternion.Slerp(
                _cameraRig.transform.rotation,
                Quaternion.LookRotation((srPos + Vector3.up * 1.5f - _cameraRig.transform.position).normalized),
                Time.unscaledDeltaTime * 4f);

            for (int i = 0; i < smokers.Count; i++)
            {
                SmokerNPC s = smokers[i];
                Vector3 from = smokerStarts[s];
                Vector3 to = _smokerTargetPositions[s];
                s.transform.position = Vector3.Lerp(from, to, u);
                Vector3 dir = to - from;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                    s.transform.rotation = Quaternion.LookRotation(dir.normalized);
            }

            if (boss != null && _hasBossEndPos)
            {
                boss.transform.position = Vector3.Lerp(bossApex, _bossEndPos, u);
            }
            yield return null;
        }

        SnapActorsToEndPositions();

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
        if (_hasBossEndPos && BossController.Instance != null)
        {
            BossController.Instance.transform.position = _bossEndPos;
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
        dimImg.color = new Color(0.04f, 0.06f, 0.09f, 0.68f);
        RectTransform dimRt = dim.GetComponent<RectTransform>();
        dimRt.anchorMin = Vector2.zero;
        dimRt.anchorMax = Vector2.one;
        dimRt.offsetMin = Vector2.zero;
        dimRt.offsetMax = Vector2.zero;

        // 置中卡片
        GameObject card = new GameObject("BriefingCard");
        card.transform.SetParent(dim.transform, false);
        Image cardImg = card.AddComponent<Image>();
        cardImg.color = new Color(0.11f, 0.14f, 0.19f, 0.96f);
        RectTransform cardRt = card.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(820f, 470f);
        Outline cardOutline = card.AddComponent<Outline>();
        cardOutline.effectColor = new Color(0.96f, 0.72f, 0.25f, 0.85f);
        cardOutline.effectDistance = new Vector2(3f, -3f);

        // 標題
        CreateText(card.transform, "Title", "【最終決戰：大煙怪 BOSS】", 40, new Color(1f, 0.84f, 0.36f),
            new Vector2(0f, 155f), new Vector2(740f, 64f), TextAlignmentOptions.Center, font);

        // 說明內文
        string body =
            "大煙怪衝出吸菸室了！快用蒐集到的道具淨化這座城市：\n\n" +
            "• <b>阻止回血</b>：先靠近街上 4 位吸菸者按 <b>E</b> 完成熄菸 QTE\n" +
            "• <b>道具操作</b>：用<b>滑鼠滾輪</b>切換道具、<b>滑鼠右鍵</b>使用（貼片／口嚼錠／噴霧）\n" +
            "• <b>擊敗 BOSS</b>：BOSS 飛在空中時用<b>噴霧</b>攻擊，降落地面時用<b>左鍵近戰</b>攻擊！";

        CreateText(card.transform, "Body", body, 25, new Color(0.93f, 0.95f, 0.98f),
            new Vector2(0f, 5f), new Vector2(720f, 220f), TextAlignmentOptions.Left, font);

        // 「開始挑戰」按鈕
        GameObject btnObj = new GameObject("StartChallengeButton");
        btnObj.transform.SetParent(card.transform, false);
        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = new Color(0.20f, 0.74f, 0.45f, 1f);
        RectTransform btnRt = btnObj.GetComponent<RectTransform>();
        btnRt.anchorMin = new Vector2(0.5f, 0.5f);
        btnRt.anchorMax = new Vector2(0.5f, 0.5f);
        btnRt.anchoredPosition = new Vector2(0f, -155f);
        btnRt.sizeDelta = new Vector2(280f, 68f);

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
        if (font != null) tmp.font = font;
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

    /// <summary>#16 BOSS 撞破吸菸室：隱藏原本完好的屋頂與頂部招牌，並炸出飛散的玻璃／屋頂碎片與持續冒出的黑煙。</summary>
    private void SmashSmokingRoomRoof(Transform sr, Vector3 srPos)
    {
        if (sr != null)
        {
            foreach (Transform child in sr.GetComponentsInChildren<Transform>(true))
            {
                if (child == null || child == sr) continue;
                string n = child.name;
                if (n.Contains("Roof") || n.Contains("Ceiling") || n.Contains("Sign") || n.Contains("Led") || n.Contains("Fan"))
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        // 生成 14 塊飛散的破屋頂／玻璃碎片
        Shader unlit = Shader.Find("Universal Render Pipeline/Lit");
        if (unlit == null) unlit = Shader.Find("Sprites/Default");
        Material glassMat = new Material(unlit) { name = "SmashedGlassShardMat" };
        Color glassCol = new Color(0.62f, 0.86f, 0.96f, 0.85f);
        if (glassMat.HasProperty("_BaseColor")) glassMat.SetColor("_BaseColor", glassCol);
        Material frameMat = new Material(unlit) { name = "SmashedRoofFrameMat" };
        Color frameCol = new Color(0.22f, 0.24f, 0.28f, 1f);
        if (frameMat.HasProperty("_BaseColor")) frameMat.SetColor("_BaseColor", frameCol);

        for (int i = 0; i < 14; i++)
        {
            GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shard.name = "SmashedRoofShard_" + i;
            Destroy(shard.GetComponent<Collider>());
            shard.transform.position = srPos + new Vector3(Random.Range(-1.8f, 1.8f), 2.8f + Random.Range(0f, 0.6f), Random.Range(-1.4f, 1.4f));
            shard.transform.localScale = new Vector3(Random.Range(0.28f, 0.72f), Random.Range(0.06f, 0.16f), Random.Range(0.28f, 0.68f));
            shard.transform.rotation = Random.rotation;
            shard.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? glassMat : frameMat;

            Rigidbody rb = shard.AddComponent<Rigidbody>();
            rb.useGravity = true;
            Vector3 burstDir = new Vector3(Random.Range(-1f, 1f), Random.Range(1.2f, 2.2f), Random.Range(-1f, 1f)).normalized;
            rb.linearVelocity = burstDir * Random.Range(5.5f, 10.5f);
            rb.angularVelocity = Random.insideUnitSphere * 8f;

            _tempVfx.Add(shard);
            Destroy(shard, 3.8f);
        }
    }

    private void SpawnSmokingRoomBurst(Vector3 pos)
    {
        GameObject go = new GameObject("B16_SmokeBurst");
        go.transform.position = pos;
        _tempVfx.Add(go);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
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

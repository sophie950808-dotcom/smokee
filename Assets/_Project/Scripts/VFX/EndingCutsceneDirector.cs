using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// B17 ＋ S15：結局動畫（BOSS 遺言 → 淨化消散 → 鏡頭拉高至序章同角度全景 → 霧散天晴的綠色無煙城市對比 → 結局旁白 → 勝利結算）。
/// - 監聽 PhaseManager.OnEndingRequested，播完後一定呼叫 PhaseManager.Instance.NotifyEndingFinished()。
/// - 旁白優先呼叫 C 的 NarrationUI（安全反射），若未找到則使用內建質感字幕卡，絕不報錯。
/// </summary>
public class EndingCutsceneDirector : MonoBehaviour
{
    public static EndingCutsceneDirector Instance { get; private set; }

    [Header("場景參考（留空會自動尋找）")]
    [Tooltip("與序章灰色城市相同的全景鏡頭點（預設抓 PrologueCameraPoint）")]
    [SerializeField] private Transform _aerialOverviewPoint;
    [SerializeField] private TMP_FontAsset _chineseFont;

    [Header("B17 BOSS 遺言與結局旁白")]
    [SerializeField] private string _bossLastWords = "可惡……只要還有人二手菸，我就會再回來的……";
    [SerializeField] private string[] _endingNarrationLines =
    {
        "煙霧散去了。",
        "久違的清風吹過街道，這座城市終於能大口呼吸。"
    };

    private const string CutsceneLockKey = "Cutscene";

    private PhaseManager _boundPhaseManager;
    private GameObject _cameraRig;
    private GameObject _subtitleCanvasObj;
    private TextMeshProUGUI _subtitleText;
    private TextMeshProUGUI _speakerText;
    private CanvasGroup _subtitleGroup;
    private readonly List<GameObject> _tempVfx = new List<GameObject>();
    private bool _isPlaying;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            enabled = false;
            return;
        }
        Instance = this;
    }

    private void OnEnable() => TryBindPhaseManager();
    private void Start() => TryBindPhaseManager();

    private void Update()
    {
        if (_boundPhaseManager == null) TryBindPhaseManager();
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
        _boundPhaseManager.OnEndingRequested += HandleEndingRequested;
    }

    private void UnbindPhaseManager()
    {
        if (_boundPhaseManager == null) return;
        _boundPhaseManager.OnEndingRequested -= HandleEndingRequested;
        _boundPhaseManager = null;
    }

    private void HandleEndingRequested()
    {
        if (_isPlaying) return;
        StartCoroutine(PlayEndingRoutine());
    }

    private IEnumerator PlayEndingRoutine()
    {
        _isPlaying = true;

        PlayerController player = FindFirstObjectByType<PlayerController>();
        if (player != null) player.SetControlLock(CutsceneLockKey, true);
        if (GameManager.Instance != null) GameManager.Instance.SetInterrupted(CutsceneLockKey, true);

        BossController boss = BossController.Instance != null
            ? BossController.Instance
            : FindFirstObjectByType<BossController>(FindObjectsInactive.Include);

        Vector3 bossPos = boss != null ? boss.transform.position : new Vector3(45f, 1.5f, 0f);

        // 1. 鏡頭特寫 BOSS 發表遺言
        _cameraRig = new GameObject("B17_EndingCameraRig");
        Vector3 bossCamPos = bossPos + new Vector3(-7.5f, 2.8f, -6.5f);
        _cameraRig.transform.position = bossCamPos;
        _cameraRig.transform.rotation = Quaternion.LookRotation((bossPos + Vector3.up * 1.6f - bossCamPos).normalized);
        if (player != null) player.SetCameraOverride(_cameraRig.transform);

        UStageAudio.Mood("Comfortable Mystery");UStageAudio.Cue("knockdown",.6f);UStageAudio.Cue("boss-recede",.65f); // 【A 修改，2026-12-17】倒下的重擊聲＋退敗聲
        ShowSubtitle("大煙怪 BOSS", _bossLastWords);

        // BOSS 抖動並說完遺言
        Vector3 origBossScale = boss != null ? boss.transform.localScale : Vector3.one;
        float t = 0f;
        while (t < 3.0f)
        {
            t += Time.unscaledDeltaTime;
            if (boss != null && boss.gameObject.activeInHierarchy)
            {
                float shake = Mathf.Sin(t * 36f) * 0.14f;
                boss.transform.position = bossPos + new Vector3(shake, 0f, -shake * 0.5f);
            }
            yield return null;
        }

        // 2. BOSS 淨化光芒爆發消散
        UStageAudio.Mood("Long Road Ahead");UStageAudio.Cue("boss-purify",.75f);
        HideSubtitle();
        SpawnPurificationBurst(bossPos + Vector3.up * 1.8f);
        CameraShake.EnsureOnMainCamera()?.Shake(0.45f, 0.16f);

        t = 0f;
        while (t < 1.1f)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / 1.1f);
            if (boss != null && boss.gameObject.activeInHierarchy)
            {
                boss.transform.localScale = Vector3.Lerp(origBossScale, Vector3.zero, u);
                boss.transform.Rotate(0f, 360f * Time.unscaledDeltaTime, 0f);
            }
            yield return null;
        }
        if (boss != null) boss.gameObject.SetActive(false);
        // 【A 新增，2026-12-17】BOSS 完全消散：清脆的淨化聲
        UStageAudio.Cue("Sources/glass-cc0", .55f);

        // 3. S15：鏡頭平滑拉高至序章同角度全景，城市從黃昏灰霧轉變為藍天翠綠的無煙城市！
        PhaseLighting phaseLighting = FindFirstObjectByType<PhaseLighting>();
        if (phaseLighting != null) phaseLighting.enabled = false;

        Light sun = FindDirectionalLight();
        Color fromSunColor = sun != null ? sun.color : new Color(1f, 0.55f, 0.3f);
        float fromSunIntensity = sun != null ? sun.intensity : 0.9f;
        Quaternion fromSunRot = sun != null ? sun.transform.rotation : Quaternion.Euler(12f, 120f, 0f);

        Color toSunColor = new Color(1f, 0.98f, 0.90f);
        float toSunIntensity = 1.38f;
        Quaternion toSunRot = Quaternion.Euler(48f, -35f, 0f);

        Color fromFogColor = RenderSettings.fogColor;
        float fromFogDensity = RenderSettings.fogDensity;
        Color toFogColor = new Color(0.68f, 0.88f, 0.98f);
        float toFogDensity = 0.0018f;

        Color fromAmbSky = RenderSettings.ambientSkyColor;
        Color fromAmbEq = RenderSettings.ambientEquatorColor;
        Color fromAmbGnd = RenderSettings.ambientGroundColor;
        Color toAmbSky = new Color(0.48f, 0.78f, 0.98f);
        Color toAmbEq = new Color(0.74f, 0.90f, 0.84f);
        Color toAmbGnd = new Color(0.32f, 0.54f, 0.34f);

        Transform overview = ResolveAerialOverviewPoint();
        Vector3 aerialStartPos = overview != null ? overview.position : new Vector3(12f, 26f, -36f);
        Quaternion aerialStartRot = overview != null
            ? overview.rotation
            : Quaternion.LookRotation((new Vector3(58f, 2f, 0f) - aerialStartPos).normalized);

        SpawnCityGreenSparkles(new Vector3(52f, 1.5f, 0f));

        Vector3 camFromPos = _cameraRig.transform.position;
        Quaternion camFromRot = _cameraRig.transform.rotation;

        t = 0f;
        const float panDuration = 3.2f;
        while (t < panDuration)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / panDuration));

            _cameraRig.transform.position = Vector3.Lerp(camFromPos, aerialStartPos, u);
            _cameraRig.transform.rotation = Quaternion.Slerp(camFromRot, aerialStartRot, u);

            if (sun != null)
            {
                sun.color = Color.Lerp(fromSunColor, toSunColor, u);
                sun.intensity = Mathf.Lerp(fromSunIntensity, toSunIntensity, u);
                sun.transform.rotation = Quaternion.Slerp(fromSunRot, toSunRot, u);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(fromAmbSky, toAmbSky, u);
            RenderSettings.ambientEquatorColor = Color.Lerp(fromAmbEq, toAmbEq, u);
            RenderSettings.ambientGroundColor = Color.Lerp(fromAmbGnd, toAmbGnd, u);
            RenderSettings.fogColor = Color.Lerp(fromFogColor, toFogColor, u);
            RenderSettings.fogDensity = Mathf.Lerp(fromFogDensity, toFogDensity, u);

            yield return null;
        }

        // 4. 播放結局旁白（優先呼叫 C 的 NarrationUI，並同時緩慢橫移全景鏡頭）
        bool usedNarrationUi = false;
        bool narrationDone = false;
        if (_endingNarrationLines != null && _endingNarrationLines.Length > 0)
        {
            usedNarrationUi = TryShowNarrationUI(_endingNarrationLines, () => narrationDone = true);
        }

        if (usedNarrationUi)
        {
            while (!narrationDone)
            {
                _cameraRig.transform.position += _cameraRig.transform.right * (0.9f * Time.unscaledDeltaTime);
                yield return null;
            }
        }
        else if (_endingNarrationLines != null)
        {
            for (int i = 0; i < _endingNarrationLines.Length; i++)
            {
                ShowSubtitle("無煙城市", _endingNarrationLines[i]);
                float lineT = 0f;
                while (lineT < 2.6f)
                {
                    lineT += Time.unscaledDeltaTime;
                    _cameraRig.transform.position += _cameraRig.transform.right * (0.9f * Time.unscaledDeltaTime);
                    yield return null;
                }
            }
            HideSubtitle();
        }

        // 5. 收尾並通知 PhaseManager 進入勝利結算畫面
        if (player != null)
        {
            player.SetCameraOverride(null);
            player.SetControlLock(CutsceneLockKey, false);
        }
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetInterrupted(CutsceneLockKey, false);
        }
        CleanupAll();
        _isPlaying = false;

        if (PhaseManager.Instance != null)
        {
            PhaseManager.Instance.NotifyEndingFinished();
        }
    }

    private void ShowSubtitle(string speaker, string line)
    {
        if (_subtitleCanvasObj == null)
        {
            _subtitleCanvasObj = new GameObject("B17_EndingSubtitleCanvas");
            Canvas canvas = _subtitleCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 210;
            CanvasScaler scaler = _subtitleCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            GameObject bar = new GameObject("SubtitleBar");
            bar.transform.SetParent(_subtitleCanvasObj.transform, false);
            Image barImg = bar.AddComponent<Image>();
            barImg.color = new Color(0.05f, 0.08f, 0.11f, 0.82f);
            RectTransform barRt = bar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.15f, 0.07f);
            barRt.anchorMax = new Vector2(0.85f, 0.22f);
            barRt.offsetMin = Vector2.zero;
            barRt.offsetMax = Vector2.zero;
            _subtitleGroup = bar.AddComponent<CanvasGroup>();

            TMP_FontAsset font = ResolveChineseFont();

            GameObject spkGo = new GameObject("Speaker");
            spkGo.transform.SetParent(bar.transform, false);
            _speakerText = spkGo.AddComponent<TextMeshProUGUI>();
            if (font != null) _speakerText.font = font;
            _speakerText.fontSize = 26;
            _speakerText.color = new Color(0.55f, 0.95f, 0.68f);
            _speakerText.alignment = TextAlignmentOptions.Left;
            RectTransform spkRt = _speakerText.GetComponent<RectTransform>();
            spkRt.anchorMin = new Vector2(0.04f, 0.58f);
            spkRt.anchorMax = new Vector2(0.96f, 0.94f);
            spkRt.offsetMin = Vector2.zero;
            spkRt.offsetMax = Vector2.zero;

            GameObject txtGo = new GameObject("Line");
            txtGo.transform.SetParent(bar.transform, false);
            _subtitleText = txtGo.AddComponent<TextMeshProUGUI>();
            if (font != null) _subtitleText.font = font;
            _subtitleText.fontSize = 32;
            _subtitleText.color = Color.white;
            _subtitleText.alignment = TextAlignmentOptions.Left;
            RectTransform txtRt = _subtitleText.GetComponent<RectTransform>();
            txtRt.anchorMin = new Vector2(0.04f, 0.10f);
            txtRt.anchorMax = new Vector2(0.96f, 0.62f);
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;
        }

        _speakerText.text = speaker;
        _subtitleText.text = line;
        _subtitleGroup.alpha = 1f;
        _subtitleCanvasObj.SetActive(true);
    }

    private void HideSubtitle()
    {
        if (_subtitleCanvasObj != null) _subtitleCanvasObj.SetActive(false);
    }

    private void SpawnPurificationBurst(Vector3 pos)
    {
        GameObject go = new GameObject("B17_BossPurificationBurst");
        go.transform.position = pos;
        _tempVfx.Add(go);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 【A 修改，2026-12-17】新加的粒子會自動開始播放，先停下才能設定 duration（否則 Console 報錯）
        var main = ps.main;
        main.loop = false;
        main.duration = 2.5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 10f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.35f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.65f, 1f, 0.78f, 0.95f),
            new Color(1f, 1f, 0.92f, 0.95f));
        main.gravityModifier = -0.18f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 70) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 1.4f;

        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        if (pr != null) pr.sharedMaterial = HitVfxSpawner.GetSharedParticleMaterial();

        ps.Play();
    }

    private void SpawnCityGreenSparkles(Vector3 center)
    {
        GameObject go = new GameObject("S15_SmokeFreeCitySparkles");
        go.transform.position = center;
        _tempVfx.Add(go);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.0f, 5.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.55f, 0.98f, 0.65f, 0.8f),
            new Color(0.95f, 1f, 0.75f, 0.8f));
        main.gravityModifier = -0.12f;

        var emission = ps.emission;
        emission.rateOverTime = 26f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(85f, 4f, 45f);

        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        if (pr != null) pr.sharedMaterial = HitVfxSpawner.GetSharedParticleMaterial();

        ps.Play();
    }

    private Transform ResolveAerialOverviewPoint()
    {
        if (_aerialOverviewPoint != null) return _aerialOverviewPoint;
        GameObject pt = GameObject.Find("PrologueCameraPoint");
        if (pt != null) _aerialOverviewPoint = pt.transform;
        return _aerialOverviewPoint;
    }

    private static Light FindDirectionalLight()
    {
        if (RenderSettings.sun != null) return RenderSettings.sun;
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type == LightType.Directional) return l;
        }
        return null;
    }

    private TMP_FontAsset ResolveChineseFont()
    {
        if (_chineseFont != null) return _chineseFont;
        if (AmbientDialogueManager.Instance != null && AmbientDialogueManager.Instance.FallbackFont != null)
            return AmbientDialogueManager.Instance.FallbackFont;
        TextMeshProUGUI anyTmp = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        return anyTmp != null ? anyTmp.font : TMP_Settings.defaultFontAsset;
    }

    private static bool TryShowNarrationUI(IReadOnlyList<string> lines, Action onFinished)
    {
        Type uiType = FindTypeByName("NarrationUI");
        if (uiType == null) return false;

        PropertyInfo instProp = uiType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        object inst = instProp?.GetValue(null);
        if (inst == null) return false;

        MethodInfo showMethod = uiType.GetMethod("Show", BindingFlags.Public | BindingFlags.Instance);
        if (showMethod == null) return false;

        ParameterInfo[] ps = showMethod.GetParameters();
        try
        {
            if (ps.Length == 2)
            {
                object arg0 = ps[0].ParameterType == typeof(string[]) ? (object)new List<string>(lines).ToArray() : lines;
                showMethod.Invoke(inst, new[] { arg0, onFinished });
                return true;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[EndingCutsceneDirector] 呼叫 NarrationUI 失敗，改用內建字幕：" + ex.Message);
        }
        return false;
    }

    private static Type FindTypeByName(string typeName)
    {
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = asm.GetType(typeName);
            if (t != null) return t;
        }
        return null;
    }

    private void CleanupAll()
    {
        if (_subtitleCanvasObj != null)
        {
            Destroy(_subtitleCanvasObj);
            _subtitleCanvasObj = null;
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

using System.Collections;
using UnityEngine;

/// <summary>
/// BOSS 戰「風雲變色」暴風天控制器：
/// - 在 BOSS 撞破吸菸室登場那一刻啟動，一路持續到 BOSS 被擊敗前；淨化成功後自動收起、讓結局順利轉為晴朗藍天白天。
/// - 提供 StormWeight (0..1) 與 LightningFlash (0..1) 給 PhaseLighting 與 StylizedSky 即時套用暴風紫黑天色與高速翻湧烏雲。
/// - 在高空不定時生成立體分岔閃電光束（LineRenderer）並伴隨兩段式微閃，同時於戰場周圍吹起斜向煙灰與火星風塵。
/// </summary>
public class BossStormAtmosphere : MonoBehaviour
{
    public static BossStormAtmosphere Instance { get; private set; }

    /// <summary>目前風雲變色暴風強度（0 = 平常、1 = 完全暴風天），供 PhaseLighting 與 StylizedSky 讀取。</summary>
    public static float StormWeight { get; private set; }

    /// <summary>目前閃電瞬間閃光強度（0..1），供 PhaseLighting 與 StylizedSky 讀取。</summary>
    public static float LightningFlash { get; private set; }

    private bool _stormActive;
    private float _nextLightningTimer;
    private Coroutine _lightningRoutine;

    private GameObject _windAshGo;
    private ParticleSystem _windAshPs;
    private ParticleSystem _windEmberPs;
    private LineRenderer _boltLine;
    private Material _boltMat;
    private Transform _player;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        StormWeight = 0f;
        LightningFlash = 0f;
    }

    public static BossStormAtmosphere EnsureInstance()
    {
        if (Instance != null) return Instance;
        GameObject go = new GameObject("BossStormAtmosphere");
        return go.AddComponent<BossStormAtmosphere>();
    }

    /// <summary>啟動 BOSS 戰風雲變色（instantFlash = true 時在撞破吸菸室瞬間立刻打出一道震撼閃電）。</summary>
    public static void ActivateStorm(bool instantFlash = true)
    {
        BossStormAtmosphere inst = EnsureInstance();
        inst.BeginStorm(instantFlash);
    }

    /// <summary>在過場高潮時立刻補打一道閃電加強威壓。</summary>
    public static void TriggerLightningNow()
    {
        if (Instance != null && Instance._stormActive)
        {
            Instance._nextLightningTimer = 0.02f;
        }
    }

    /// <summary>結束暴風天（BOSS 淨化成功、進入無煙城市白天結局時呼叫）。</summary>
    public static void DeactivateStorm(bool immediate = false)
    {
        if (Instance == null)
        {
            StormWeight = 0f;
            LightningFlash = 0f;
            return;
        }
        Instance.StopStorm(immediate);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        BuildStormWindParticles();
        BuildSkyBoltRenderer();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            StormWeight = 0f;
            LightningFlash = 0f;
        }
        if (_boltMat != null) Destroy(_boltMat);
    }

    private void BeginStorm(bool instantFlash)
    {
        bool wasActive = _stormActive;
        _stormActive = true;

        if (_windAshGo != null) _windAshGo.SetActive(true);
        if (_windAshPs != null && !_windAshPs.isPlaying) _windAshPs.Play();
        if (_windEmberPs != null && !_windEmberPs.isPlaying) _windEmberPs.Play();

        if (!wasActive)
        {
            _nextLightningTimer = instantFlash ? 0.12f : Random.Range(2.5f, 4.5f);
        }
        else if (instantFlash)
        {
            TriggerLightningStrike();
        }
    }

    private void StopStorm(bool immediate)
    {
        _stormActive = false;
        if (_lightningRoutine != null)
        {
            StopCoroutine(_lightningRoutine);
            _lightningRoutine = null;
        }
        LightningFlash = 0f;
        if (_boltLine != null) _boltLine.enabled = false;

        if (_windAshPs != null) _windAshPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (_windEmberPs != null) _windEmberPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);

        if (immediate)
        {
            StormWeight = 0f;
            if (_windAshGo != null) _windAshGo.SetActive(false);
        }
    }

    private void Update()
    {
        // 若已進入結局或 BOSS 已擊敗，自動淡出暴風，絕不干擾淨化後的晴朗白天
        PhaseManager pm = PhaseManager.Instance;
        BossController boss = BossController.Instance;
        if (_stormActive && ((pm != null && pm.CurrentPhase == GamePhase.Ending)
            || (boss != null && boss.State == BossState.Defeated)))
        {
            StopStorm(immediate: false);
        }

        // 快速變天（約 0.85 秒衝到完全暴風），結束時平滑退去（約 1.4 秒散開）
        float targetWeight = _stormActive ? 1f : 0f;
        float rate = _stormActive ? 1.25f : 0.75f;
        StormWeight = Mathf.MoveTowards(StormWeight, targetWeight, Time.unscaledDeltaTime * rate);

        if (!_stormActive && StormWeight <= 0.001f && _windAshGo != null && _windAshGo.activeSelf)
        {
            _windAshGo.SetActive(false);
        }

        // 讓風吹煙灰與火星跟著玩家／鏡頭移動，整個戰場都有漫天風砂感
        if (_windAshGo != null && _windAshGo.activeSelf)
        {
            Vector3 anchor = ResolveAnchorPosition();
            _windAshGo.transform.position = anchor + new Vector3(0f, 7.5f, 0f);
        }

        // 暴風進行期間定時在遠空打下閃電（暫停或結束時不閃）
        if (_stormActive && StormWeight > 0.35f)
        {
            GameManager gm = GameManager.Instance;
            bool paused = gm != null && (gm.State == GameState.Paused || gm.State == GameState.Ended);
            if (!paused)
            {
                _nextLightningTimer -= Time.unscaledDeltaTime;
                if (_nextLightningTimer <= 0f)
                {
                    TriggerLightningStrike();
                    _nextLightningTimer = Random.Range(4.8f, 9.2f);
                }
            }
        }
    }

    private void TriggerLightningStrike()
    {
        if (_lightningRoutine != null) StopCoroutine(_lightningRoutine);
        _lightningRoutine = StartCoroutine(LightningStrikeRoutine());
    }

    private IEnumerator LightningStrikeRoutine()
    {
        // 在玩家前方偏高空的雲層隨機畫出一道鋸齒閃電
        PositionSkyBolt();

        // 兩段式柔和雷電閃光（不會刺眼，但很有暴風壓迫感）
        if (_boltLine != null) _boltLine.enabled = true;
        yield return PulseFlash(0.85f, 0.09f);
        if (_boltLine != null) _boltLine.enabled = false;
        yield return new WaitForSecondsRealtime(0.07f);

        if (_boltLine != null) _boltLine.enabled = true;
        yield return PulseFlash(1.0f, 0.16f);
        if (_boltLine != null) _boltLine.enabled = false;

        LightningFlash = 0f;
        _lightningRoutine = null;
    }

    private IEnumerator PulseFlash(float peak, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / Mathf.Max(0.01f, duration));
            LightningFlash = peak * (1f - u * u);
            yield return null;
        }
        LightningFlash = 0f;
    }

    private void PositionSkyBolt()
    {
        if (_boltLine == null) return;

        Camera cam = Camera.main;
        Vector3 baseOrigin = cam != null ? cam.transform.position : ResolveAnchorPosition();
        Vector3 forward = cam != null ? cam.transform.forward : Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

        // 放在視野前方 55~85 公尺高空，自然落於遠景雲層之間
        float dist = Random.Range(55f, 82f);
        float side = Random.Range(-36f, 36f);
        Vector3 top = baseOrigin + forward * dist + right * side + Vector3.up * Random.Range(34f, 44f);
        Vector3 bottom = top + new Vector3(Random.Range(-8f, 8f), -Random.Range(20f, 28f), Random.Range(-8f, 8f));

        const int segments = 10;
        _boltLine.positionCount = segments;
        for (int i = 0; i < segments; i++)
        {
            float f = i / (float)(segments - 1);
            Vector3 p = Vector3.Lerp(top, bottom, f);
            if (i > 0 && i < segments - 1)
            {
                float jitter = Mathf.Sin(f * Mathf.PI) * 3.8f;
                p += right * Random.Range(-jitter, jitter) + forward * Random.Range(-jitter * 0.4f, jitter * 0.4f);
            }
            _boltLine.SetPosition(i, p);
        }
    }

    private void BuildSkyBoltRenderer()
    {
        GameObject go = new GameObject("BossStorm_SkyLightningBolt");
        go.transform.SetParent(transform, false);
        _boltLine = go.AddComponent<LineRenderer>();
        _boltLine.useWorldSpace = true;
        _boltLine.startWidth = 0.55f;
        _boltLine.endWidth = 0.14f;
        _boltLine.numCapVertices = 2;
        _boltLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _boltLine.receiveShadows = false;

        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        _boltMat = new Material(sh) { name = "BossStormBoltMat" };
        if (_boltMat.HasProperty("_BaseColor")) _boltMat.SetColor("_BaseColor", new Color(0.92f, 0.88f, 1.0f, 0.95f));
        if (_boltMat.HasProperty("_Color")) _boltMat.SetColor("_Color", new Color(0.92f, 0.88f, 1.0f, 0.95f));
        _boltLine.sharedMaterial = _boltMat;
        _boltLine.startColor = new Color(1.0f, 0.96f, 1.0f, 0.95f);
        _boltLine.endColor = new Color(0.75f, 0.55f, 1.0f, 0.55f);
        _boltLine.enabled = false;
    }

    private void BuildStormWindParticles()
    {
        _windAshGo = new GameObject("BossStorm_WindAshAndEmbers");
        _windAshGo.transform.SetParent(transform, false);

        // 1. 斜吹暗灰風塵煙絮
        GameObject ashObj = new GameObject("WindAsh");
        ashObj.transform.SetParent(_windAshGo.transform, false);
        _windAshPs = ashObj.AddComponent<ParticleSystem>();
        _windAshPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var ashMain = _windAshPs.main;
        ashMain.loop = true;
        ashMain.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 4.2f);
        ashMain.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
        ashMain.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.52f);
        ashMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.22f, 0.18f, 0.26f, 0.48f),
            new Color(0.45f, 0.36f, 0.42f, 0.36f));
        ashMain.simulationSpace = ParticleSystemSimulationSpace.World;
        ashMain.maxParticles = 180;

        var ashEm = _windAshPs.emission;
        ashEm.rateOverTime = 42f;

        var ashShape = _windAshPs.shape;
        ashShape.shapeType = ParticleSystemShapeType.Box;
        ashShape.scale = new Vector3(44f, 10f, 44f);

        var ashVel = _windAshPs.velocityOverLifetime;
        ashVel.enabled = true;
        ashVel.space = ParticleSystemSimulationSpace.World;
        ashVel.x = new ParticleSystem.MinMaxCurve(6.5f, 10.5f);
        ashVel.y = new ParticleSystem.MinMaxCurve(-2.2f, -0.6f);
        ashVel.z = new ParticleSystem.MinMaxCurve(-3.0f, 2.5f);

        var ashCol = _windAshPs.colorOverLifetime;
        ashCol.enabled = true;
        Gradient ashGrad = new Gradient();
        ashGrad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.2f), new GradientAlphaKey(0f, 1f) });
        ashCol.color = ashGrad;

        ParticleSystemRenderer ashPr = _windAshPs.GetComponent<ParticleSystemRenderer>();
        if (ashPr != null)
        {
            ashPr.sharedMaterial = HitVfxSpawner.GetSharedParticleMaterial();
            ashPr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // 2. 隨風飄散的暗紅／橘色餘燼火星
        GameObject emberObj = new GameObject("WindEmbers");
        emberObj.transform.SetParent(_windAshGo.transform, false);
        _windEmberPs = emberObj.AddComponent<ParticleSystem>();
        _windEmberPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var emMain = _windEmberPs.main;
        emMain.loop = true;
        emMain.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.0f);
        emMain.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
        emMain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        emMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.42f, 0.12f, 0.92f),
            new Color(1.0f, 0.72f, 0.22f, 0.85f));
        emMain.simulationSpace = ParticleSystemSimulationSpace.World;
        emMain.maxParticles = 90;

        var emEm = _windEmberPs.emission;
        emEm.rateOverTime = 24f;

        var emShape = _windEmberPs.shape;
        emShape.shapeType = ParticleSystemShapeType.Box;
        emShape.scale = new Vector3(38f, 8f, 38f);

        var emVel = _windEmberPs.velocityOverLifetime;
        emVel.enabled = true;
        emVel.space = ParticleSystemSimulationSpace.World;
        emVel.x = new ParticleSystem.MinMaxCurve(7.5f, 12.0f);
        emVel.y = new ParticleSystem.MinMaxCurve(-0.8f, 1.4f);
        emVel.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);

        ParticleSystemRenderer emPr = _windEmberPs.GetComponent<ParticleSystemRenderer>();
        if (emPr != null)
        {
            emPr.sharedMaterial = HitVfxSpawner.GetSharedParticleMaterial();
            emPr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        _windAshGo.SetActive(false);
    }

    private Vector3 ResolveAnchorPosition()
    {
        if (_player == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) _player = pc.transform;
        }
        if (_player != null) return _player.position;
        return Camera.main != null ? Camera.main.transform.position : Vector3.zero;
    }
}

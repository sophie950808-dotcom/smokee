using UnityEngine;

/// <summary>
/// 依遊戲階段切換時段光線（12/03 新增）：教學、第一階段 = 早上；第二階段 = 下午；第三階段之後 = 黃昏。
/// 換階段時太陽角度、顏色、亮度、環境光、霧的顏色會在 _transitionSeconds 秒內慢慢變過去。
/// 也負責開啟霧，讓遠方的外圍造景看起來霧霧的。
/// 掛在 _Managers 底下任一物件即可；只聽 PhaseManager.OnPhaseChanged，不保存任何遊戲狀態。
/// </summary>
public class PhaseLighting : MonoBehaviour
{
    [System.Serializable]
    private class TimeOfDay
    {
        [Tooltip("太陽高度角（度）。越小越接近地平線")]
        public float SunPitch = 40f;
        [Tooltip("太陽水平方向（度）")]
        public float SunYaw = 0f;
        [Tooltip("太陽光顏色")]
        public Color SunColor = Color.white;
        [Tooltip("太陽光亮度")]
        public float SunIntensity = 1f;
        [Tooltip("環境光：天空顏色")]
        public Color AmbientSky = Color.gray;
        [Tooltip("環境光：地平線顏色")]
        public Color AmbientEquator = Color.gray;
        [Tooltip("環境光：地面顏色")]
        public Color AmbientGround = Color.gray;
        [Tooltip("霧的顏色")]
        public Color FogColor = Color.gray;
        [Tooltip("霧的濃度（Exponential Squared）")]
        public float FogDensity = 0.01f;
    }

    [Header("引用")]
    [Tooltip("太陽（Directional Light）。留空 = 自動找場景裡第一盞 Directional Light")]
    [SerializeField] private Light _sun;

    [Header("切換")]
    [Tooltip("換階段時幾秒內慢慢變過去")]
    [SerializeField] private float _transitionSeconds = 10f;
    [Tooltip("勾選 = 也控制環境光（改成三色環境光）。效果怪怪的可以取消勾選")]
    [SerializeField] private bool _controlAmbient = true;
    [Tooltip("勾選 = 開啟霧")]
    [SerializeField] private bool _enableFog = true;
    [Tooltip("勾選 = 整個遊戲（開場～BOSS 戰）皆維持與 BOSS 戰相同的黃昏燈光；淨化成功後由 EndingCutsceneDirector 轉為白天")]
    [SerializeField] private bool _useDuskForAllPhases = true;

    [Tooltip("（2026-12-20）遊戲中的霧濃度，所有時段共用，取代下面各時段的 Fog Density。越大越近就看不清楚：0.03 = 約 40 公尺外剩兩三成。設 0 = 改用各時段自己的")]
    [SerializeField] private float _playFogDensity = 0.03f;
    [Tooltip("（2026-12-20）BOSS 戰期間的霧濃度：比平常淡，BOSS 飛遠才看得清楚")]
    [SerializeField] private float _bossFightFogDensity = 0.015f;
    [Tooltip("（2026-12-20）勾選 = 使用卡通風天空（StylizedSky）；取消 = Unity 預設天空")]
    [SerializeField] private bool _useStylizedSky = true;

    [Header("時段設定")]
    [SerializeField] private TimeOfDay _morning = new TimeOfDay
    {
        SunPitch = 28f, SunYaw = -40f,
        SunColor = new Color(1f, 0.95f, 0.85f), SunIntensity = 1.1f,
        AmbientSky = new Color(0.62f, 0.72f, 0.85f), AmbientEquator = new Color(0.6f, 0.62f, 0.62f), AmbientGround = new Color(0.32f, 0.32f, 0.3f),
        FogColor = new Color(0.78f, 0.84f, 0.9f), FogDensity = 0.010f,
    };

    [SerializeField] private TimeOfDay _afternoon = new TimeOfDay
    {
        SunPitch = 55f, SunYaw = 40f,
        SunColor = new Color(1f, 0.97f, 0.92f), SunIntensity = 1.25f,
        AmbientSky = new Color(0.66f, 0.74f, 0.86f), AmbientEquator = new Color(0.66f, 0.66f, 0.64f), AmbientGround = new Color(0.36f, 0.34f, 0.3f),
        FogColor = new Color(0.82f, 0.83f, 0.84f), FogDensity = 0.008f,
    };

    [SerializeField] private TimeOfDay _dusk = new TimeOfDay
    {
        SunPitch = 9f, SunYaw = 120f,
        SunColor = new Color(1f, 0.55f, 0.3f), SunIntensity = 0.9f,
        AmbientSky = new Color(0.45f, 0.42f, 0.55f), AmbientEquator = new Color(0.62f, 0.45f, 0.38f), AmbientGround = new Color(0.22f, 0.18f, 0.18f),
        FogColor = new Color(0.8f, 0.58f, 0.45f), FogDensity = 0.013f,
    };

    private PhaseManager _phaseManager;
    private TimeOfDay _from;
    private TimeOfDay _to;
    private float _t = 1f;
    private float _bossFogBlend; // 0 = 平常的霧、1 = BOSS 戰的霧

    private void Start()
    {
        if (_sun == null)
        {
            _sun = RenderSettings.sun;
        }
        if (_sun == null)
        {
            foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional)
                {
                    _sun = light;
                    break;
                }
            }
        }
        if (_sun == null)
        {
            Debug.LogWarning("[PhaseLighting] 場景裡找不到 Directional Light，只會改環境光與霧。", this);
        }

        if (_controlAmbient)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        }
        if (_enableFog)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
        }

        ApplyPlayFogDensity();
        if (_useStylizedSky)
        {
            StylizedSky sky = GetComponent<StylizedSky>();
            if (sky == null) sky = gameObject.AddComponent<StylizedSky>();
            sky.SetSun(_sun);
        }

        _phaseManager = PhaseManager.Instance;
        GamePhase phase = GamePhase.Phase1;
        if (_phaseManager != null)
        {
            _phaseManager.OnPhaseChanged += HandlePhaseChanged;
            phase = _phaseManager.CurrentPhase;
        }

        // 一開始直接套用目前階段（不慢慢變）
        TimeOfDay start = ForPhase(phase);
        _from = start;
        _to = start;
        _t = 1f;
        Apply(start, start, 1f);
    }

    private void OnDestroy()
    {
        if (_phaseManager != null)
        {
            _phaseManager.OnPhaseChanged -= HandlePhaseChanged;
        }
    }

    private void HandlePhaseChanged(GamePhase phase)
    {
        TimeOfDay target = ForPhase(phase);
        if (target == _to)
        {
            return;
        }
        // 從「目前畫面上的樣子」開始變，中途又換階段也不會跳
        _from = Snapshot();
        _to = target;
        _t = 0f;
        Debug.Log("[PhaseLighting] 階段 " + phase + "：光線開始轉換", this);
    }

    private void LateUpdate()
    {
        if (!_enableFog || _playFogDensity <= 0f || _from == null || _to == null)
        {
            return;
        }

        // BOSS 戰（天上、地面、最終局面）霧慢慢變淡，並確保風雲變色暴風天維持開啟（例如 Shift+2 或重試時）
        BossController boss = BossController.Instance;
        bool fighting = boss != null
                        && (boss.State == BossState.Sky || boss.State == BossState.Ground || boss.State == BossState.Final);
        if (fighting && BossStormAtmosphere.StormWeight < 0.01f)
        {
            BossStormAtmosphere.ActivateStorm(instantFlash: false);
        }
        float target = fighting ? 1f : 0f;
        if (_bossFogBlend <= 0f && !fighting)
        {
            return;
        }
        _bossFogBlend = Mathf.MoveTowards(_bossFogBlend, target, Time.deltaTime / 3f);
        RenderSettings.fogDensity = Mathf.Lerp(_playFogDensity, _bossFightFogDensity, _bossFogBlend);
    }

    private void Update()
    {
        if (_from == null || _to == null)
        {
            return;
        }
        if (_t >= 1f)
        {
            // BOSS 戰風雲變色或閃電進行中時，正式版與編輯器都需要即時套用暴風光線與閃電脈衝
            if (BossStormAtmosphere.StormWeight > 0.001f || BossStormAtmosphere.LightningFlash > 0.001f)
            {
                Apply(_to, _to, 1f);
                return;
            }
#if UNITY_EDITOR
            // 只在編輯器：Play 中改 Inspector 的數值可以馬上看到（正式版不會每幀套用）
            ApplyPlayFogDensity();
            Apply(_to, _to, 1f);
#endif
            return;
        }
        // 暫停時也繼續變（用 unscaledDeltaTime），避免停在一半
        _t = Mathf.Min(1f, _t + Time.unscaledDeltaTime / Mathf.Max(0.01f, _transitionSeconds));
        Apply(_from, _to, Mathf.SmoothStep(0f, 1f, _t));
    }

    /// <summary>所有時段改用同一個霧濃度（顏色照舊）。</summary>
    private void ApplyPlayFogDensity()
    {
        if (_playFogDensity <= 0f)
        {
            return;
        }
        _morning.FogDensity = _playFogDensity;
        _afternoon.FogDensity = _playFogDensity;
        _dusk.FogDensity = _playFogDensity;
    }

    private TimeOfDay ForPhase(GamePhase phase)
    {
        if (_useDuskForAllPhases)
        {
            return _dusk;
        }
        switch (phase)
        {
            case GamePhase.Phase2:
                return _afternoon;
            case GamePhase.Phase3:
            case GamePhase.Ending:
                return _dusk;
            default:
                return _morning;
        }
    }

    private TimeOfDay Snapshot()
    {
        TimeOfDay now = new TimeOfDay();
        if (_sun != null)
        {
            Vector3 euler = _sun.transform.eulerAngles;
            now.SunPitch = euler.x;
            now.SunYaw = euler.y;
            now.SunColor = _sun.color;
            now.SunIntensity = _sun.intensity;
        }
        else
        {
            now.SunPitch = _to.SunPitch;
            now.SunYaw = _to.SunYaw;
            now.SunColor = _to.SunColor;
            now.SunIntensity = _to.SunIntensity;
        }
        now.AmbientSky = RenderSettings.ambientSkyColor;
        now.AmbientEquator = RenderSettings.ambientEquatorColor;
        now.AmbientGround = RenderSettings.ambientGroundColor;
        now.FogColor = RenderSettings.fogColor;
        now.FogDensity = RenderSettings.fogDensity;
        return now;
    }

    private void Apply(TimeOfDay a, TimeOfDay b, float t)
    {
        float storm = BossStormAtmosphere.StormWeight;
        float flash = BossStormAtmosphere.LightningFlash;

        if (_sun != null)
        {
            float pitch = Mathf.LerpAngle(a.SunPitch, b.SunPitch, t);
            float yaw = Mathf.LerpAngle(a.SunYaw, b.SunYaw, t);
            _sun.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            Color sunColor = Color.Lerp(a.SunColor, b.SunColor, t);
            float sunIntensity = Mathf.Lerp(a.SunIntensity, b.SunIntensity, t);
            if (storm > 0.001f)
            {
                sunColor = Color.Lerp(sunColor, new Color(0.82f, 0.28f, 0.22f), storm);
                sunIntensity = Mathf.Lerp(sunIntensity, 0.58f, storm);
            }
            if (flash > 0.001f)
            {
                sunColor = Color.Lerp(sunColor, new Color(0.90f, 0.88f, 1.0f), flash * 0.75f);
                sunIntensity += flash * 1.15f;
            }
            _sun.color = sunColor;
            _sun.intensity = sunIntensity;
        }
        if (_controlAmbient)
        {
            Color ambSky = Color.Lerp(a.AmbientSky, b.AmbientSky, t);
            Color ambEq = Color.Lerp(a.AmbientEquator, b.AmbientEquator, t);
            Color ambGnd = Color.Lerp(a.AmbientGround, b.AmbientGround, t);
            if (storm > 0.001f)
            {
                ambSky = Color.Lerp(ambSky, new Color(0.24f, 0.16f, 0.34f), storm);
                ambEq = Color.Lerp(ambEq, new Color(0.36f, 0.18f, 0.24f), storm);
                ambGnd = Color.Lerp(ambGnd, new Color(0.14f, 0.10f, 0.16f), storm);
            }
            if (flash > 0.001f)
            {
                Color flashAmb = new Color(0.68f, 0.66f, 0.85f);
                ambSky = Color.Lerp(ambSky, flashAmb, flash * 0.55f);
                ambEq = Color.Lerp(ambEq, flashAmb, flash * 0.35f);
            }
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = ambEq;
            RenderSettings.ambientGroundColor = ambGnd;
        }
        if (_enableFog)
        {
            Color fogCol = Color.Lerp(a.FogColor, b.FogColor, t);
            if (storm > 0.001f)
            {
                fogCol = Color.Lerp(fogCol, new Color(0.38f, 0.18f, 0.22f), storm);
            }
            if (flash > 0.001f)
            {
                fogCol = Color.Lerp(fogCol, new Color(0.75f, 0.72f, 0.88f), flash * 0.35f);
            }
            RenderSettings.fogColor = fogCol;
            if (_bossFogBlend <= 0.001f)
            {
                RenderSettings.fogDensity = Mathf.Lerp(a.FogDensity, b.FogDensity, t);
            }
        }
    }

    private void OnValidate()
    {
        _transitionSeconds = Mathf.Max(0f, _transitionSeconds);
    }
}

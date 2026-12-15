using System;
using UnityEngine;

/// <summary>
/// 淨化特效（V05 命中、V07 教學發光、V11 噴霧、V12 貼片回血、V13 口嚼錠清除、V14 捏熄菸蒂）的播放與可調參數。
/// 掛在特效 Prefab 的根物件上（根物件本身也有一個 ParticleSystem，其他粒子層是子物件）。
/// Prefab 由選單「Tools/Smokee/A - V 淨化特效：建立全部」產生，放在 Assets/_Project/VFX/Purify/。
///
/// 使用方式：
/// - 一次性特效（V05、V11、V12）：啟用時自動播放一次，播完自動刪除（有人監聽 OnFinished 時改成通知對方，給物件池用）。
/// - 循環特效（V07）：呼叫 StopLoop() 後停止產生新粒子，剩下的粒子淡出後才刪除。
/// - 使用一般遊戲時間：Esc 暫停（timeScale 0）時停住；A28 頓幀時跟著變慢。
///
/// 調整方式：改這個元件上的「大小、數量、持續時間、亮度、顏色」，不要直接改子物件的粒子設定（會被這裡蓋掉）。
/// 共用顏色在 PurifyFxPalette（改一次，所有淨化特效一起變）。
/// </summary>
[DisallowMultipleComponent]
public class PurifyFx : MonoBehaviour
{
    [Header("共用顏色")]
    [Tooltip("淨化特效共用顏色設定（VFX/Purify/PurifyFxPalette）。留空用預設的白、淡綠、淡青")]
    [SerializeField] private PurifyFxPalette _palette;

    [Header("可調參數")]
    [Tooltip("整體大小倍率：粒子大小、噴出速度、範圍一起放大。改大 = 特效更大、散得更開；改小 = 更小更集中")]
    [Range(0.1f, 5f)]
    [SerializeField] private float _sizeMultiplier = 1f;

    [Tooltip("粒子數量倍率。改大 = 更密、更華麗但比較亂；改小 = 更稀、更乾淨。0 = 完全不產生粒子")]
    [Range(0f, 5f)]
    [SerializeField] private float _countMultiplier = 1f;

    [Tooltip("持續時間倍率：每顆粒子活多久。改大 = 特效停留更久（可能擋視線）；改小 = 一閃即逝")]
    [Range(0.2f, 5f)]
    [SerializeField] private float _durationMultiplier = 1f;

    [Tooltip("亮度／不透明度倍率。改大 = 更亮更明顯；改小 = 更淡")]
    [Range(0f, 2f)]
    [SerializeField] private float _alphaMultiplier = 1f;

    [Tooltip("整體染色（和共用顏色相乘）。白色 = 不染色")]
    [SerializeField] private Color _tint = Color.white;

    [Header("播放")]
    [Tooltip("物件啟用時自動播放（一般不用改）")]
    [SerializeField] private bool _playOnEnable = true;

    [Tooltip("播完後自動刪除物件（沒有物件池監聽 OnFinished 時）")]
    [SerializeField] private bool _destroyWhenFinished = true;

    [Header("粒子層（產生器自動填寫，一般不用改）")]
    [SerializeField] private PurifyFxLayer[] _layers = new PurifyFxLayer[0];

    private ParticleSystem _root;
    private float _runtimeScale = 1f;
    private float _runtimeTimeScale = 1f; // （V13）這次播放的時間倍率：粒子存活時間、發射時間一起乘上
    private bool _isPlaying;

    /// <summary>
    /// 特效播完（一次性播完，或循環特效 StopLoop 後粒子消失）時觸發。
    /// 有人監聽時不會自動刪除物件，交給監聽者處理（物件池回收用）。
    /// </summary>
    public event Action<PurifyFx> OnFinished;

    /// <summary>是否正在播放（包含 StopLoop 後粒子還在淡出的期間）。</summary>
    public bool IsPlaying => _isPlaying;

    /// <summary>這個特效是不是循環特效（V07）。</summary>
    public bool IsLooping => Root != null && Root.main.loop;

    /// <summary>目前的播放大小（Play 傳進來的倍率，再乘上 Inspector 的大小倍率之前）。</summary>
    public float RuntimeScale => _runtimeScale;

    private ParticleSystem Root
    {
        get
        {
            if (_root == null)
            {
                _root = GetComponent<ParticleSystem>();
            }
            return _root;
        }
    }

    private void OnEnable()
    {
        if (_playOnEnable && Application.isPlaying)
        {
            Play(_runtimeScale);
        }
    }

    private void OnDisable()
    {
        _isPlaying = false;
    }

    private void Update()
    {
        if (!_isPlaying || Root == null)
        {
            return;
        }

        if (Root.IsAlive(true))
        {
            return;
        }

        Finish();
    }

    /// <summary>
    /// 從頭播放一次。scale = 這次的大小倍率（例如打中 BOSS 傳 1.5）；會再乘上 Inspector 的整體大小倍率。
    /// </summary>
    public void Play(float scale = 1f)
    {
        Play(scale, 1f);
    }

    /// <summary>
    /// （V13）從頭播放一次，並指定這次的時間倍率 timeScale：粒子存活時間與發射時間都乘上它
    /// （例如口嚼錠光環 Prefab 是「0.5 秒擴散完」，想 1 秒擴散完就傳 2）。會再乘上 Inspector 的持續時間倍率。
    /// </summary>
    public void Play(float scale, float timeScale)
    {
        _runtimeScale = Mathf.Max(0.01f, scale);
        _runtimeTimeScale = Mathf.Max(0.05f, timeScale);
        if (Root == null)
        {
            Debug.LogWarning("[PurifyFx] 根物件沒有 ParticleSystem，請用選單重新產生特效 Prefab。", this);
            return;
        }

        Root.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ApplySettings(_runtimeScale);
        Root.Play(true);
        _isPlaying = true;
    }

    /// <summary>
    /// 循環特效（V07）停止產生新粒子；已經出現的粒子淡出後才算播完（觸發 OnFinished 或刪除）。
    /// 一次性特效呼叫也可以（會提早停止產生）。
    /// </summary>
    public void StopLoop()
    {
        if (Root == null)
        {
            return;
        }
        Root.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    /// <summary>立刻清掉所有粒子並停止（不淡出）。</summary>
    public void StopImmediately()
    {
        if (Root == null)
        {
            return;
        }
        Root.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    /// <summary>
    /// 把 Inspector 的參數套用到每一個粒子層。Play 時會自動呼叫；
    /// 截圖工具與產生器也會呼叫。scale 同 Play。
    /// </summary>
    public void ApplySettings(float scale = 1f)
    {
        if (_layers == null)
        {
            return;
        }

        float size = _sizeMultiplier * Mathf.Max(0.01f, scale);
        for (int i = 0; i < _layers.Length; i++)
        {
            ApplyLayer(_layers[i], size);
        }
    }

    /// <summary>【只給產生器 PurifyFxBuilder 用】設定共用顏色與粒子層。</summary>
    public void EditorSetup(PurifyFxPalette palette, PurifyFxLayer[] layers)
    {
        _palette = palette;
        _layers = layers ?? new PurifyFxLayer[0];
    }

    private void ApplyLayer(PurifyFxLayer layer, float size)
    {
        if (layer == null || layer.System == null)
        {
            return;
        }

        ParticleSystem ps = layer.System;
        ParticleSystem.MainModule main = ps.main;
        float time = _durationMultiplier * _runtimeTimeScale;

        main.startSize = new ParticleSystem.MinMaxCurve(layer.Size.x * size, layer.Size.y * size);
        main.startLifetime = new ParticleSystem.MinMaxCurve(layer.Lifetime.x * time, layer.Lifetime.y * time);
        main.startSpeed = new ParticleSystem.MinMaxCurve(layer.Speed.x * size, layer.Speed.y * size);

        // 播放中不能改 duration（Unity 會報錯），所以只在停止時改
        if (layer.Duration > 0f && !ps.isPlaying)
        {
            main.duration = Mathf.Max(0.05f, layer.Duration * time);
        }

        float alpha = Mathf.Clamp01(layer.Alpha * _alphaMultiplier);
        Color a = GetColor(layer.Color) * _tint;
        a.a = alpha;
        if (layer.Color == PurifyColorRole.MintCyan)
        {
            Color b = GetColor(PurifyColorRole.Cyan) * _tint;
            b.a = alpha;
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
        }
        else
        {
            main.startColor = new ParticleSystem.MinMaxGradient(a);
        }

        ParticleSystem.EmissionModule emission = ps.emission;
        if (layer.Burst > 0)
        {
            int count = Mathf.Clamp(Mathf.RoundToInt(layer.Burst * _countMultiplier), 0, short.MaxValue);
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        }
        else
        {
            emission.SetBursts(new ParticleSystem.Burst[0]);
            emission.rateOverTime = layer.Rate * _countMultiplier;
        }

        if (layer.ShapeRadius > 0f)
        {
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.radius = layer.ShapeRadius * size;
        }

        if (layer.RiseSpeed.sqrMagnitude > 0f)
        {
            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(layer.RiseSpeed.x * size, layer.RiseSpeed.y * size);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        }
    }

    private Color GetColor(PurifyColorRole role)
    {
        if (_palette != null)
        {
            return role == PurifyColorRole.Cyan ? _palette.Cyan : _palette.Get(role);
        }

        switch (role)
        {
            case PurifyColorRole.Mint:
            case PurifyColorRole.MintCyan: return new Color(0.78f, 1f, 0.90f, 1f);
            case PurifyColorRole.Cyan: return new Color(0.75f, 0.96f, 1f, 1f);
            case PurifyColorRole.Mist: return new Color(0.93f, 0.99f, 1f, 1f);
            case PurifyColorRole.Ember: return new Color(1f, 0.62f, 0.30f, 1f);
            default: return Color.white;
        }
    }

    private void Finish()
    {
        _isPlaying = false;
        if (OnFinished != null)
        {
            OnFinished.Invoke(this);
            return;
        }

        if (_destroyWhenFinished)
        {
            Destroy(gameObject);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // 在 Inspector 調整時立刻套用，方便在 Scene 視窗預覽（延後一幀，避免在 OnValidate 裡直接改粒子）
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null)
            {
                ApplySettings(_runtimeScale);
            }
        };
    }
#endif
}

/// <summary>
/// 淨化特效的一個粒子層的基準數值（產生器填寫；實際數值 = 基準 × PurifyFx 的倍率）。
/// </summary>
[Serializable]
public class PurifyFxLayer
{
    [Tooltip("這一層的名稱（只是方便辨認）")]
    public string Name;

    [Tooltip("這一層的粒子系統")]
    public ParticleSystem System;

    [Tooltip("使用共用設定裡的哪個顏色")]
    public PurifyColorRole Color = PurifyColorRole.Core;

    [Tooltip("基準不透明度 0–1")]
    [Range(0f, 1f)] public float Alpha = 1f;

    [Tooltip("粒子大小（最小、最大，公尺）")]
    public Vector2 Size = new Vector2(0.1f, 0.1f);

    [Tooltip("粒子存活秒數（最小、最大）")]
    public Vector2 Lifetime = new Vector2(0.3f, 0.3f);

    [Tooltip("噴出速度（最小、最大，公尺／秒）")]
    public Vector2 Speed = Vector2.zero;

    [Tooltip("往上飄的速度（最小、最大，公尺／秒）；0 = 不往上飄")]
    public Vector2 RiseSpeed = Vector2.zero;

    [Tooltip("產生範圍半徑（公尺）；0 = 不改")]
    public float ShapeRadius;

    [Tooltip("一開始一次噴出幾顆；0 = 改用每秒產生（Rate）")]
    public int Burst;

    [Tooltip("每秒產生幾顆（Burst 為 0 時使用）")]
    public float Rate;

    [Tooltip("發射持續秒數（循環特效 = 一個循環的長度）")]
    public float Duration = 0.3f;
}

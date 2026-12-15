using UnityEngine;

/// <summary>
/// V01（香菸燃燒／熄滅特效）＋ V02（NPC 吐煙特效）。
/// 掛在任何會抽菸的 NPC 身上（開場朋友、故事吸菸者、第三階段 4 位吸菸 NPC）。
/// - 燃燒中：香菸前端顯示橘紅火星微光＋細長上升白灰煙，每 3.2～5.5 秒從嘴部往前呼出一團二手菸霧。
/// - 自動偵測 SmokerNPC.IsSnuffed 或 SmokeSource.IsEmitting == false：立刻熄滅火星、冒出一縷熄滅白煙並停止吐煙。
/// </summary>
public class CigaretteAndExhaleVfx : MonoBehaviour
{
    [Header("特效位置（NPC 局部座標）")]
    [Tooltip("香菸火星與細煙的位置（約右手／嘴邊）")]
    [SerializeField] private Vector3 _cigaretteOffset = new Vector3(0.28f, 1.35f, 0.35f);

    [Tooltip("吐煙起始位置（約嘴部）")]
    [SerializeField] private Vector3 _mouthOffset = new Vector3(0f, 1.55f, 0.35f);

    [Header("V02 吐煙間隔（秒）")]
    [SerializeField] private float _exhaleIntervalMin = 3.2f;
    [SerializeField] private float _exhaleIntervalMax = 5.5f;

    [Header("狀態控制")]
    [Tooltip("是否一開始就處於燃燒抽菸狀態（SmokerNPC 會自動依 IsSmoking 決定）")]
    [SerializeField] private bool _startLit = true;

    private SmokerNPC _smokerNpc;
    private SmokeSource _smokeSource;
    private GameObject _emberObj;
    private ParticleSystem _tipSmokePs;
    private ParticleSystem _exhalePs;
    private bool _isLit;
    private float _exhaleTimer;

    private void Awake()
    {
        _smokerNpc = GetComponent<SmokerNPC>();
        _smokeSource = GetComponent<SmokeSource>();
        BuildVfxChildren();
        _exhaleTimer = Random.Range(1.0f, _exhaleIntervalMax);
        SetLit(_smokerNpc != null ? false : _startLit, playExtinguishPuff: false);
    }

    private void Update()
    {
        bool shouldBeLit = DetermineShouldBeLit();
        if (shouldBeLit != _isLit)
        {
            SetLit(shouldBeLit, playExtinguishPuff: !shouldBeLit);
        }

        if (!_isLit) return;

        // V01：火星微閃呼吸
        if (_emberObj != null)
        {
            float pulse = 0.85f + 0.30f * Mathf.Sin(Time.time * 9f);
            _emberObj.transform.localScale = Vector3.one * (0.055f * pulse);
        }

        // V02：定時往前吐煙
        _exhaleTimer -= Time.deltaTime;
        if (_exhaleTimer <= 0f)
        {
            _exhaleTimer = Random.Range(_exhaleIntervalMin, Mathf.Max(_exhaleIntervalMin, _exhaleIntervalMax));
            TriggerExhale();
        }
    }

    /// <summary>外部腳本也可主動呼叫熄滅香菸（觸發熄滅白煙）。</summary>
    public void Extinguish()
    {
        SetLit(false, playExtinguishPuff: true);
    }

    /// <summary>外部腳本也可主動點燃香菸。</summary>
    public void LightUp()
    {
        SetLit(true, playExtinguishPuff: false);
    }

    private bool DetermineShouldBeLit()
    {
        if (_smokerNpc != null)
        {
            return _smokerNpc.IsSmoking && !_smokerNpc.IsSnuffed;
        }
        if (_smokeSource != null)
        {
            return _smokeSource.enabled && _smokeSource.IsEmitting;
        }
        return _isLit;
    }

    private void SetLit(bool lit, bool playExtinguishPuff)
    {
        _isLit = lit;
        if (_emberObj != null) _emberObj.SetActive(lit);

        if (_tipSmokePs != null)
        {
            if (lit)
            {
                if (!_tipSmokePs.isPlaying) _tipSmokePs.Play();
            }
            else
            {
                _tipSmokePs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (playExtinguishPuff)
                {
                    // V01 熄滅瞬間冒出一小縷白煙
                    _tipSmokePs.Emit(8);
                }
            }
        }
    }

    private void TriggerExhale()
    {
        if (_exhalePs == null) return;
        _exhalePs.transform.localPosition = _mouthOffset;
        _exhalePs.transform.localRotation = Quaternion.identity;
        _exhalePs.Emit(Random.Range(6, 10));
    }

    private void BuildVfxChildren()
    {
        // 1. 橘紅燃燒火星小球（V01）
        _emberObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        _emberObj.name = "CigaretteEmber_V01";
        Destroy(_emberObj.GetComponent<Collider>());
        _emberObj.transform.SetParent(transform, false);
        _emberObj.transform.localPosition = _cigaretteOffset;
        _emberObj.transform.localScale = Vector3.one * 0.055f;

        Renderer emberRen = _emberObj.GetComponent<Renderer>();
        Shader litShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (litShader == null) litShader = Shader.Find("Sprites/Default");
        Material emberMat = new Material(litShader) { name = "CigaretteEmberMat" };
        Color emberColor = new Color(1f, 0.36f, 0.08f, 1f);
        if (emberMat.HasProperty("_BaseColor")) emberMat.SetColor("_BaseColor", emberColor);
        if (emberMat.HasProperty("_Color")) emberMat.SetColor("_Color", emberColor);
        emberRen.sharedMaterial = emberMat;

        // 2. 香菸燃燒細煙（V01）
        GameObject tipGo = new GameObject("CigaretteSmoke_V01");
        tipGo.transform.SetParent(transform, false);
        tipGo.transform.localPosition = _cigaretteOffset;
        _tipSmokePs = tipGo.AddComponent<ParticleSystem>();
        var tipMain = _tipSmokePs.main;
        tipMain.loop = true;
        tipMain.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
        tipMain.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        tipMain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        tipMain.startColor = new Color(0.82f, 0.84f, 0.86f, 0.55f);
        tipMain.simulationSpace = ParticleSystemSimulationSpace.World;
        tipMain.gravityModifier = -0.08f;
        tipMain.playOnAwake = false;

        var tipEmission = _tipSmokePs.emission;
        tipEmission.rateOverTime = 7f;

        var tipShape = _tipSmokePs.shape;
        tipShape.shapeType = ParticleSystemShapeType.Cone;
        tipShape.angle = 12f;
        tipShape.radius = 0.02f;
        tipGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        SetupParticleVisual(_tipSmokePs, growEnd: 2.2f);

        // 3. NPC 週期性吐煙（V02）
        GameObject exhaleGo = new GameObject("ExhaleSmoke_V02");
        exhaleGo.transform.SetParent(transform, false);
        exhaleGo.transform.localPosition = _mouthOffset;
        _exhalePs = exhaleGo.AddComponent<ParticleSystem>();
        var exMain = _exhalePs.main;
        exMain.loop = false;
        exMain.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
        exMain.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
        exMain.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.42f);
        exMain.startColor = new Color(0.76f, 0.78f, 0.82f, 0.62f);
        exMain.simulationSpace = ParticleSystemSimulationSpace.World;
        exMain.gravityModifier = -0.10f;
        exMain.playOnAwake = false;

        var exEmission = _exhalePs.emission;
        exEmission.rateOverTime = 0f;

        var exShape = _exhalePs.shape;
        exShape.shapeType = ParticleSystemShapeType.Cone;
        exShape.angle = 22f;
        exShape.radius = 0.06f;

        SetupParticleVisual(_exhalePs, growEnd: 2.0f);
    }

    private static void SetupParticleVisual(ParticleSystem ps, float growEnd)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.15f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = g;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.5f),
            new Keyframe(1f, growEnd)
        ));

        ParticleSystemRenderer pr = ps.GetComponent<ParticleSystemRenderer>();
        if (pr != null)
        {
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.sharedMaterial = HitVfxSpawner.GetSharedParticleMaterial();
        }
    }
}

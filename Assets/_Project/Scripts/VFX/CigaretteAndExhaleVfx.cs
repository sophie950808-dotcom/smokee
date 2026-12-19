using UnityEngine;

/// <summary>
/// V01（香菸燃燒／熄滅特效）＋ V02（NPC 吐煙特效）。
/// 掛在任何會抽菸的 NPC 身上（開場朋友、故事吸菸者、第三階段 4 位吸菸 NPC）。
/// - 燃燒中：香菸前端顯示橘紅火星微光＋細長上升白灰煙，每 3.2～5.5 秒從嘴部往前呼出一團二手菸霧。
/// - 自動偵測 SmokerNPC.IsSnuffed 或 SmokeSource.IsEmitting == false：立刻熄滅火星、冒出一縷熄滅白煙並停止吐煙。
/// （2026-12-16 A 經 A 同意代改，V14）
/// - 火星與細煙改成跟著 NPC 手上香菸（A 的 HeldCigarette）的菸頭；吐煙從模型頭部前方（Humanoid）。找不到時照舊用下面的固定位置。
/// - 手上的香菸掉落（捏熄、走開）那一刻就熄滅，而且不冒熄滅白煙（捏熄的火星與細煙由 A 的 V14 負責），之後不再點燃。
/// </summary>
public class CigaretteAndExhaleVfx : MonoBehaviour
{
    [Header("特效位置（NPC 局部座標）")]
    [Tooltip("香菸火星與細煙的位置（約嘴邊前方）")]
    [SerializeField] private Vector3 _cigaretteOffset = new Vector3(0.05f, 1.46f, 0.34f);

    [Tooltip("吐煙起始位置（約嘴部）")]
    [SerializeField] private Vector3 _mouthOffset = new Vector3(0.02f, 1.48f, 0.28f);

    [Header("V02 吐煙間隔（秒）")]
    [SerializeField] private float _exhaleIntervalMin = 2.6f;
    [SerializeField] private float _exhaleIntervalMax = 4.6f;

    [Header("吐煙位置（有 Humanoid 模型時）")]
    [Tooltip("吐煙位置 = 頭部骨架往 NPC 前方幾公尺")]
    [SerializeField] private float _mouthForwardFromHead = 0.12f;

    [Tooltip("吐煙位置 = 頭部骨架往下幾公尺（頭部骨架大約在脖子上方）")]
    [SerializeField] private float _mouthDownFromHead = -0.05f;

    [Header("狀態控制")]
    [Tooltip("是否一開始就處於燃燒抽菸狀態（SmokerNPC 會自動依 IsSmoking 決定）")]
    [SerializeField] private bool _startLit = true;

    private SmokerNPC _smokerNpc;
    private SmokeSource _smokeSource;
    private GameObject _cigaretteStickObj;
    private GameObject _emberObj;
    private ParticleSystem _tipSmokePs;
    private ParticleSystem _exhalePs;
    private bool _isLit;
    private float _exhaleTimer;
    private HeldCigarette _heldCigarette;   // A 代改：手上的香菸（找菸頭位置用）
    private Transform _headBone;            // A 代改：吐煙位置
    private bool _cigaretteGone;            // A 代改：香菸已經掉落，永遠熄滅
    private bool _permanentlyExtinguished;  // B 修正：綁定的菸怪被打倒後永久熄菸不再重燃

    /// <summary>（2026-12-20 A 新增）香菸現在是不是點著的（A 的 NpcPunchReaction 判斷台詞用）。</summary>
    public bool IsLit => _isLit;

    private void Awake()
    {
        _smokerNpc = GetComponent<SmokerNPC>();
        _smokeSource = GetComponent<SmokeSource>();
        BuildVfxChildren();
        _exhaleTimer = Random.Range(1.0f, _exhaleIntervalMax);
        SetLit(_smokerNpc != null ? false : _startLit, playExtinguishPuff: false);

        // A 代改（V14）：找手上的香菸與頭部骨架
        _heldCigarette = GetComponentInChildren<HeldCigarette>(true);
        if (_heldCigarette != null && _cigaretteStickObj != null)
        {
            // A 代改（12/16）：手上已經有真的香菸時，藏起備用的白色小香菸（不然嘴邊會多一支浮著的菸）；火星照舊跟著菸頭
            foreach (Transform part in _cigaretteStickObj.transform)
            {
                if (part.gameObject != _emberObj && part.TryGetComponent(out Renderer partRenderer))
                {
                    partRenderer.enabled = false;
                }
            }
        }
        Animator animator = GetComponentInChildren<Animator>(true);
        if (animator != null && animator.isHuman)
        {
            _headBone = animator.GetBoneTransform(HumanBodyBones.Head);
        }
    }

    private void OnEnable()
    {
        HeldCigarette.OnAnyDropped += HandleCigaretteDropped;
    }

    private void OnDisable()
    {
        HeldCigarette.OnAnyDropped -= HandleCigaretteDropped;
    }

    /// <summary>A 代改（V14）：這位 NPC 手上的香菸掉落 → 立刻熄滅、不冒熄滅白煙（V14 負責），之後不再點燃。</summary>
    private void HandleCigaretteDropped(HeldCigarette cigarette, Transform holder, Vector3 tip)
    {
        if (holder == null || !holder.IsChildOf(transform))
        {
            return;
        }
        _cigaretteGone = true;
        _heldCigarette = null;
        SetLit(false, playExtinguishPuff: false);
    }

    /// <summary>A 代改（V14）：火星、細煙跟著菸頭；若無手上香菸但有頭部骨架，則精準貼齊嘴前且濾嘴朝內、火星朝外絕不燙臉。</summary>
    private void LateUpdate()
    {
        if (!_isLit) return;

        if (_heldCigarette != null)
        {
            Vector3 tip = _heldCigarette.TipPosition;
            if (_emberObj != null) _emberObj.transform.position = tip;
            if (_tipSmokePs != null) _tipSmokePs.transform.position = tip;
            return;
        }

        if (_headBone != null && _cigaretteStickObj != null)
        {
            // 濾嘴（localY = -0.025）緊貼嘴前，白紙與火星（localY = +0.105）筆直朝角色正前方伸出，不會反插燙到臉
            Vector3 fwd = transform.forward;
            Vector3 mouthFront = _headBone.position + fwd * 0.25f - Vector3.up * 0.04f;
            _cigaretteStickObj.transform.position = mouthFront;
            _cigaretteStickObj.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            if (_emberObj != null && _tipSmokePs != null)
            {
                _tipSmokePs.transform.position = _emberObj.transform.position;
            }
        }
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

    /// <summary>外部腳本也可主動呼叫熄滅香菸（觸發熄滅白煙並永久停抽）。</summary>
    public void Extinguish()
    {
        _permanentlyExtinguished = true;
        SetLit(false, playExtinguishPuff: true);
    }

    /// <summary>外部腳本也可主動點燃香菸。</summary>
    public void LightUp()
    {
        _permanentlyExtinguished = false;
        SetLit(true, playExtinguishPuff: false);
    }

    private bool DetermineShouldBeLit()
    {
        if (_cigaretteGone || _permanentlyExtinguished) return false; // 香菸已掉落或綁定菸怪已被消滅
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
        if (_cigaretteStickObj != null) _cigaretteStickObj.SetActive(lit);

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
        if (_headBone != null) // A 代改：有 Humanoid 模型時從頭部前方吐煙
        {
            _exhalePs.transform.position = _headBone.position + transform.forward * _mouthForwardFromHead
                                           - Vector3.up * _mouthDownFromHead;
        }
        _exhalePs.transform.localRotation = Quaternion.identity;
        _exhalePs.Emit(Random.Range(6, 10));
    }

    private void BuildVfxChildren()
    {
        Shader litShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (litShader == null) litShader = Shader.Find("Sprites/Default");

        // 0. 實體 3D 小香菸（白菸身＋橘濾嘴，讓遠處一眼看出 NPC 正在抽菸）
        _cigaretteStickObj = new GameObject("CigaretteStick_V01");
        _cigaretteStickObj.transform.SetParent(transform, false);
        _cigaretteStickObj.transform.localPosition = _mouthOffset + new Vector3(0.03f, -0.01f, 0.04f);
        _cigaretteStickObj.transform.localRotation = Quaternion.Euler(95f, 10f, 0f);

        GameObject filter = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        filter.name = "Filter";
        Destroy(filter.GetComponent<Collider>());
        filter.transform.SetParent(_cigaretteStickObj.transform, false);
        filter.transform.localPosition = new Vector3(0f, -0.025f, 0f);
        filter.transform.localScale = new Vector3(0.026f, 0.028f, 0.026f);
        Material filterMat = new Material(litShader) { name = "CigaretteFilterMat" };
        Color filterCol = new Color(0.88f, 0.56f, 0.24f, 1f);
        if (filterMat.HasProperty("_BaseColor")) filterMat.SetColor("_BaseColor", filterCol);
        if (filterMat.HasProperty("_Color")) filterMat.SetColor("_Color", filterCol);
        filter.GetComponent<Renderer>().sharedMaterial = filterMat;

        GameObject paper = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        paper.name = "Paper";
        Destroy(paper.GetComponent<Collider>());
        paper.transform.SetParent(_cigaretteStickObj.transform, false);
        paper.transform.localPosition = new Vector3(0f, 0.045f, 0f);
        paper.transform.localScale = new Vector3(0.025f, 0.055f, 0.025f);
        Material paperMat = new Material(litShader) { name = "CigarettePaperMat" };
        Color paperCol = new Color(0.96f, 0.95f, 0.92f, 1f);
        if (paperMat.HasProperty("_BaseColor")) paperMat.SetColor("_BaseColor", paperCol);
        if (paperMat.HasProperty("_Color")) paperMat.SetColor("_Color", paperCol);
        paper.GetComponent<Renderer>().sharedMaterial = paperMat;

        // 1. 橘紅燃燒火星小球（V01，接在香菸最前端）
        _emberObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        _emberObj.name = "CigaretteEmber_V01";
        Destroy(_emberObj.GetComponent<Collider>());
        _emberObj.transform.SetParent(_cigaretteStickObj.transform, false);
        _emberObj.transform.localPosition = new Vector3(0f, 0.105f, 0f);
        _emberObj.transform.localScale = Vector3.one * 0.045f;

        Renderer emberRen = _emberObj.GetComponent<Renderer>();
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

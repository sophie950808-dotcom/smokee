using UnityEngine;

/// <summary>
/// B14 大煙怪 BOSS 動作與表情控制器（掛在 BossVisual.prefab 上）：
/// - 地面（Ground）：沉穩呼吸浮動＋雙臂肌肉威嚇擺動＋底部濃煙漩渦尾旋轉
/// - 天上（Sky）：較高頻盤旋浮動＋微前傾俯視玩家＋雙臂張開＋頭頂濃煙高速飄升
/// - 降落瞬間（Sky → Ground）：重擊壓縮回彈（Squash & Stretch）
/// - 最終虛弱（Final）：急促喘息發抖＋眉毛下垂＋眼色閃爍不穩定
/// - 披風隨風輕飄、頭頂 6 顆低多邊形煙球螺旋飄升、燃燒環微光呼吸、隨血量略微縮小
/// </summary>
public class BossVisualAnimator : MonoBehaviour
{
    [Header("動作振幅")]
    [SerializeField] private float _groundBobHeight = 0.22f;
    [SerializeField] private float _groundBobSpeed = 2.0f;
    [SerializeField] private float _skyBobHeight = 0.45f;
    [SerializeField] private float _skyBobSpeed = 3.6f;
    [SerializeField] private float _skyForwardTilt = 14f;

    [Header("隨血量變化")]
    [SerializeField] private bool _scaleWithHp = true;
    [Range(0.5f, 1f)]
    [SerializeField] private float _minHpScaleRatio = 0.78f;

    [Header("內建簡易雙眼（使用正式 LowPoly BOSS 模型時請保持取消勾選）")]
    [SerializeField] private bool _useBuiltInEyes = false;
    [SerializeField] private Vector3 _eyesLocalOffset = new Vector3(0f, 0.55f, 0.52f);
    [SerializeField] private float _eyeSpacing = 0.28f;

    private BossController _controller;
    private BossHealth _health;
    private Vector3 _baseLocalPos;
    private Vector3 _baseLocalScale;
    private BossState _lastState = BossState.Inactive;
    private float _landSquashTimer = 0f;

    // 正式 LowPoly BOSS 關節自動連結
    private Transform _armPivotL;
    private Transform _armPivotR;
    private Transform _capePivot;
    private Transform _vortexTailRoot;
    private Transform _smokePuffsRoot;
    private Transform _browL;
    private Transform _browR;
    private Quaternion _armLBaseRot;
    private Quaternion _armRBaseRot;
    private Quaternion _capeBaseRot;
    private Quaternion _browLBaseRot;
    private Quaternion _browRBaseRot;
    private Transform[] _vortexRings;
    private Transform[] _crownPuffs;

    private Material _eyeMatInstance;
    private Material _emberMatInstance;
    private Transform _builtInLeftEye;
    private Transform _builtInRightEye;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        _baseLocalPos = transform.localPosition;
        _baseLocalScale = transform.localScale;
        _controller = GetComponentInParent<BossController>();
        _health = GetComponentInParent<BossHealth>();

        BindModelJoints();

        if (_useBuiltInEyes && _eyeMatInstance == null)
        {
            BuildBuiltInEyes();
        }
    }

    private void OnDestroy()
    {
        if (_eyeMatInstance != null) Destroy(_eyeMatInstance);
        if (_emberMatInstance != null) Destroy(_emberMatInstance);
    }

    private void Update()
    {
        if (_controller == null) _controller = GetComponentInParent<BossController>();
        if (_health == null) _health = GetComponentInParent<BossHealth>();

        BossState state = _controller != null ? _controller.State : BossState.Ground;

        // 偵測 Sky → Ground / Final 降落瞬間，播放重擊壓縮回彈
        if (_lastState == BossState.Sky && (state == BossState.Ground || state == BossState.Final))
        {
            _landSquashTimer = 0.38f;
        }
        _lastState = state;

        float t = Time.time;
        float hpRatio = (_health != null && _health.MaxHp > 0f)
            ? Mathf.Clamp01(_health.CurrentHp / _health.MaxHp)
            : 1f;

        float hpScale = _scaleWithHp ? Mathf.Lerp(_minHpScaleRatio, 1f, hpRatio) : 1f;

        // 1. 主體浮動、傾斜與呼吸
        Vector3 posOffset = Vector3.zero;
        Vector3 eulerOffset = Vector3.zero;
        Vector3 animScale = Vector3.one;

        switch (state)
        {
            case BossState.Sky:
                posOffset.y = Mathf.Sin(t * _skyBobSpeed) * _skyBobHeight;
                posOffset.x = Mathf.Cos(t * (_skyBobSpeed * 0.5f)) * 0.22f;
                eulerOffset.x = _skyForwardTilt + Mathf.Sin(t * 2.5f) * 3f;
                eulerOffset.z = Mathf.Sin(t * 2.2f) * 5.5f;
                break;

            case BossState.Final:
                posOffset.y = Mathf.Sin(t * 6.5f) * 0.14f;
                posOffset.x = Mathf.Sin(t * 28f) * 0.05f;
                float pant = 1f + Mathf.Sin(t * 6.5f) * 0.05f;
                animScale = new Vector3(pant, 2f - pant, pant);
                break;

            case BossState.Defeated:
                animScale = Vector3.Lerp(transform.localScale, Vector3.one * 0.05f, Time.deltaTime * 4f);
                break;

            default: // Ground / Intro / Inactive
                posOffset.y = Mathf.Sin(t * _groundBobSpeed) * _groundBobHeight;
                float breath = 1f + Mathf.Sin(t * _groundBobSpeed) * 0.035f;
                animScale = new Vector3(breath, 2f - breath, breath);
                eulerOffset.z = Mathf.Sin(t * 1.3f) * 2.5f;
                break;
        }

        // 2. 落地重擊壓縮回彈
        if (_landSquashTimer > 0f)
        {
            _landSquashTimer = Mathf.Max(0f, _landSquashTimer - Time.deltaTime);
            float k = _landSquashTimer / 0.38f;
            float squash = Mathf.Sin(k * Mathf.PI) * 0.24f;
            animScale.x *= 1f + squash;
            animScale.z *= 1f + squash;
            animScale.y *= 1f - squash * 0.82f;
        }

        transform.localPosition = _baseLocalPos + posOffset;
        transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.Euler(eulerOffset), Time.deltaTime * 8f);
        transform.localScale = Vector3.Scale(_baseLocalScale * hpScale, animScale);

        // 3. 肌肉雙臂、披風、濃煙漩渦尾、頭頂煙球與表情動畫
        AnimateLimbsAndCape(state, t);
        AnimateVortexTail(state, t);
        AnimateCrownSmokePuffs(state, t);
        UpdateExpressionAndGlow(state, t);
    }

    private void AnimateLimbsAndCape(BossState state, float t)
    {
        float armSpeed = state == BossState.Sky ? 4.2f : (state == BossState.Final ? 6.0f : 2.4f);
        float armAmp = state == BossState.Sky ? 12f : 7f;
        float skyOpen = state == BossState.Sky ? 16f : 0f;
        float wave = Mathf.Sin(t * armSpeed) * armAmp;

        if (_armPivotL != null)
        {
            _armPivotL.localRotation = _armLBaseRot * Quaternion.Euler(wave * 0.6f, 0f, -skyOpen - wave);
        }
        if (_armPivotR != null)
        {
            _armPivotR.localRotation = _armRBaseRot * Quaternion.Euler(-wave * 0.6f, 0f, skyOpen + wave);
        }

        if (_capePivot != null)
        {
            float billow = (state == BossState.Sky ? 14f : 6f) + Mathf.Sin(t * 3.8f) * 6f;
            _capePivot.localRotation = _capeBaseRot * Quaternion.Euler(billow, 0f, Mathf.Sin(t * 2.1f) * 3f);
        }
    }

    private void AnimateVortexTail(BossState state, float t)
    {
        if (_vortexRings == null || _vortexRings.Length == 0) return;
        float spinMul = state == BossState.Sky ? 2.0f : 1.0f;
        for (int i = 0; i < _vortexRings.Length; i++)
        {
            Transform ring = _vortexRings[i];
            if (ring == null) continue;
            float speed = (95f + i * 45f) * spinMul;
            ring.Rotate(0f, speed * Time.deltaTime, 0f, Space.Self);
        }
    }

    private void AnimateCrownSmokePuffs(BossState state, float t)
    {
        if (_crownPuffs == null || _crownPuffs.Length == 0) return;
        float riseSpeed = state == BossState.Sky ? 0.42f : 0.28f;
        const float maxHeight = 1.45f;

        for (int i = 0; i < _crownPuffs.Length; i++)
        {
            Transform p = _crownPuffs[i];
            if (p == null) continue;

            float frac = Mathf.Repeat(t * riseSpeed + (float)i / _crownPuffs.Length, 1f);
            float angle = frac * Mathf.PI * 2.2f + i * 1.1f;
            float radius = Mathf.Lerp(0.18f, 0.58f, frac);
            float y = frac * maxHeight;

            float scale = frac < 0.72f
                ? Mathf.Lerp(0.16f, 0.44f, frac / 0.72f)
                : Mathf.Lerp(0.44f, 0.02f, (frac - 0.72f) / 0.28f);

            p.localPosition = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
            p.localScale = Vector3.one * scale;
            p.localRotation = Quaternion.Euler(t * 30f + i * 35f, t * 48f, i * 22f);
        }
    }

    private void UpdateExpressionAndGlow(BossState state, float t)
    {
        Color eyeColor;
        float browDelta = 0f;
        switch (state)
        {
            case BossState.Sky:
                eyeColor = new Color(1f, 0.55f, 0.08f, 1f) * 1.65f;
                browDelta = 8f;
                break;
            case BossState.Final:
                float flicker = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * 14f));
                eyeColor = new Color(1f, 0.14f, 0.10f, 1f) * (1.2f * flicker);
                browDelta = -22f; // 虛弱時眉頭下垂
                break;
            default:
                eyeColor = new Color(1f, 0.38f, 0.08f, 1f) * 1.35f;
                browDelta = Mathf.Sin(t * 2.3f) * 4f;
                break;
        }

        if (_eyeMatInstance != null)
        {
            if (_eyeMatInstance.HasProperty(BaseColorId)) _eyeMatInstance.SetColor(BaseColorId, eyeColor);
            if (_eyeMatInstance.HasProperty(ColorId)) _eyeMatInstance.SetColor(ColorId, eyeColor);
            if (_eyeMatInstance.HasProperty(EmissionColorId)) _eyeMatInstance.SetColor(EmissionColorId, eyeColor);
        }

        if (_emberMatInstance != null && _emberMatInstance.HasProperty(EmissionColorId))
        {
            float glow = 1.25f + 0.45f * Mathf.Sin(t * 5.2f);
            _emberMatInstance.SetColor(EmissionColorId, new Color(1f, 0.42f, 0.06f) * glow);
        }

        if (_browL != null) _browL.localRotation = _browLBaseRot * Quaternion.Euler(0f, 0f, -browDelta);
        if (_browR != null) _browR.localRotation = _browRBaseRot * Quaternion.Euler(0f, 0f, browDelta);

        if (_builtInLeftEye != null && _builtInRightEye != null)
        {
            float tilt = state == BossState.Final ? -12f : 18f;
            _builtInLeftEye.localRotation = Quaternion.Euler(0f, 0f, -tilt);
            _builtInRightEye.localRotation = Quaternion.Euler(0f, 0f, tilt);
        }
    }

    private void BindModelJoints()
    {
        _armPivotL = FindChild("ArmPivot_L");
        _armPivotR = FindChild("ArmPivot_R");
        _capePivot = FindChild("CapePivot");
        _vortexTailRoot = FindChild("VortexTailRoot");
        _smokePuffsRoot = FindChild("SmokePuffsRoot");
        _browL = FindChild("Brow_L");
        _browR = FindChild("Brow_R");

        if (_armPivotL != null) _armLBaseRot = _armPivotL.localRotation;
        if (_armPivotR != null) _armRBaseRot = _armPivotR.localRotation;
        if (_capePivot != null) _capeBaseRot = _capePivot.localRotation;
        if (_browL != null) _browLBaseRot = _browL.localRotation;
        if (_browR != null) _browRBaseRot = _browR.localRotation;

        if (_vortexTailRoot != null)
        {
            int c = _vortexTailRoot.childCount;
            _vortexRings = new Transform[c];
            for (int i = 0; i < c; i++) _vortexRings[i] = _vortexTailRoot.GetChild(i);
        }

        if (_smokePuffsRoot != null)
        {
            int c = _smokePuffsRoot.childCount;
            _crownPuffs = new Transform[c];
            for (int i = 0; i < c; i++) _crownPuffs[i] = _smokePuffsRoot.GetChild(i);
        }

        // 抓取發光眼與燃燒環的獨立材質實例
        Transform eyeL = FindChild("BossEyeGlow_L");
        Transform eyeR = FindChild("BossEyeGlow_R");
        if (eyeL != null && eyeL.TryGetComponent<Renderer>(out Renderer rL))
        {
            _eyeMatInstance = rL.material;
            if (eyeR != null && eyeR.TryGetComponent<Renderer>(out Renderer rR))
            {
                rR.sharedMaterial = _eyeMatInstance;
            }
        }

        Transform ember = FindChild("BossEmberRing");
        if (ember != null && ember.TryGetComponent<Renderer>(out Renderer rEmber))
        {
            _emberMatInstance = rEmber.material;
        }
    }

    private void BuildBuiltInEyes()
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        _eyeMatInstance = new Material(unlit) { name = "BossEyeGlowMat" };
        _builtInLeftEye = CreateFallbackEye("BossEye_L", new Vector3(-_eyeSpacing * 0.5f, 0f, 0f));
        _builtInRightEye = CreateFallbackEye("BossEye_R", new Vector3(_eyeSpacing * 0.5f, 0f, 0f));
    }

    private Transform CreateFallbackEye(string eyeName, Vector3 sideOffset)
    {
        GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        eye.name = eyeName;
        Destroy(eye.GetComponent<Collider>());
        eye.transform.SetParent(transform, false);
        eye.transform.localPosition = _eyesLocalOffset + sideOffset;
        eye.transform.localScale = new Vector3(0.18f, 0.10f, 0.10f);
        eye.GetComponent<Renderer>().sharedMaterial = _eyeMatInstance;
        return eye.transform;
    }

    private Transform FindChild(string targetName)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == targetName) return t;
        }
        return null;
    }
}

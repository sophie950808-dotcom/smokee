using UnityEngine;

/// <summary>
/// B14 BOSS 動作與表情控制器（掛在 BossVisual.prefab 上，無論使用暫代外觀或 Asset Store 正式模型皆適用）：
/// - 地面（Ground）：沉穩呼吸浮動＋怒氣紅橘發光雙眼
/// - 天上（Sky）：較高頻盤旋浮動＋微前傾俯視玩家＋周圍濃煙
/// - 降落瞬間（Sky → Ground）：重擊壓縮回彈（Squash & Stretch）
/// - 最終虛弱（Final）：急促喘息抖動＋不穩定閃爍紅眼
/// - 隨血量略微縮小（預設 1.0 → 0.78，保留威壓感又呈現虛弱變化）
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

    [Header("內建表情雙眼（換上有臉的正式模型時可取消勾選）")]
    [SerializeField] private bool _useBuiltInEyes = true;
    [SerializeField] private Vector3 _eyesLocalOffset = new Vector3(0f, 0.55f, 0.52f);
    [SerializeField] private float _eyeSpacing = 0.28f;

    private BossController _controller;
    private BossHealth _health;
    private Vector3 _baseLocalPos;
    private Vector3 _baseLocalScale;
    private BossState _lastState = BossState.Inactive;
    private float _landSquashTimer = 0f;

    private Material _eyeMat;
    private Transform _leftEye;
    private Transform _rightEye;

    private void Awake()
    {
        _baseLocalPos = transform.localPosition;
        _baseLocalScale = transform.localScale;
        _controller = GetComponentInParent<BossController>();
        _health = GetComponentInParent<BossHealth>();

        if (_useBuiltInEyes)
        {
            BuildBuiltInEyes();
        }
    }

    private void Update()
    {
        if (_controller == null) _controller = GetComponentInParent<BossController>();
        if (_health == null) _health = GetComponentInParent<BossHealth>();

        BossState state = _controller != null ? _controller.State : BossState.Ground;

        // 偵測 Sky → Ground / Final 降落瞬間，播放重擊壓縮回彈
        if (_lastState == BossState.Sky && (state == BossState.Ground || state == BossState.Final))
        {
            _landSquashTimer = 0.35f;
        }
        _lastState = state;

        float t = Time.time;
        float hpRatio = (_health != null && _health.MaxHp > 0f)
            ? Mathf.Clamp01(_health.CurrentHp / _health.MaxHp)
            : 1f;

        float hpScale = _scaleWithHp ? Mathf.Lerp(_minHpScaleRatio, 1f, hpRatio) : 1f;

        // 1. 依狀態計算浮動、傾斜與呼吸縮放
        Vector3 posOffset = Vector3.zero;
        Vector3 eulerOffset = Vector3.zero;
        Vector3 animScale = Vector3.one;

        switch (state)
        {
            case BossState.Sky:
                posOffset.y = Mathf.Sin(t * _skyBobSpeed) * _skyBobHeight;
                posOffset.x = Mathf.Cos(t * (_skyBobSpeed * 0.5f)) * 0.18f;
                eulerOffset.x = _skyForwardTilt + Mathf.Sin(t * 2.5f) * 3f;
                eulerOffset.z = Mathf.Sin(t * 2.2f) * 6f;
                break;

            case BossState.Final:
                // 最終虛弱：急促喘息與微微發抖
                posOffset.y = Mathf.Sin(t * 6.5f) * 0.12f;
                posOffset.x = Mathf.Sin(t * 28f) * 0.04f;
                float pant = 1f + Mathf.Sin(t * 6.5f) * 0.05f;
                animScale = new Vector3(pant, 2f - pant, pant);
                break;

            case BossState.Defeated:
                // 敗北消散前快速縮扁
                animScale = Vector3.Lerp(transform.localScale, Vector3.one * 0.05f, Time.deltaTime * 4f);
                break;

            default: // Ground / Intro / Inactive
                posOffset.y = Mathf.Sin(t * _groundBobSpeed) * _groundBobHeight;
                float breath = 1f + Mathf.Sin(t * _groundBobSpeed) * 0.04f;
                animScale = new Vector3(breath, 2f - breath, breath);
                eulerOffset.z = Mathf.Sin(t * 1.3f) * 3f;
                break;
        }

        // 2. 落地重擊壓縮回彈（Squash & Stretch）
        if (_landSquashTimer > 0f)
        {
            _landSquashTimer = Mathf.Max(0f, _landSquashTimer - Time.deltaTime);
            float k = _landSquashTimer / 0.35f;
            float squash = Mathf.Sin(k * Mathf.PI) * 0.25f;
            animScale.x *= 1f + squash;
            animScale.z *= 1f + squash;
            animScale.y *= 1f - squash * 0.85f;
        }

        transform.localPosition = _baseLocalPos + posOffset;
        transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.Euler(eulerOffset), Time.deltaTime * 8f);
        transform.localScale = Vector3.Scale(_baseLocalScale * hpScale, animScale);

        UpdateEyesExpression(state, t);
    }

    private void BuildBuiltInEyes()
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        _eyeMat = new Material(unlit) { name = "BossEyeGlowMat" };

        _leftEye = CreateEye("BossEye_L", new Vector3(-_eyeSpacing * 0.5f, 0f, 0f));
        _rightEye = CreateEye("BossEye_R", new Vector3(_eyeSpacing * 0.5f, 0f, 0f));
    }

    private Transform CreateEye(string eyeName, Vector3 sideOffset)
    {
        GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        eye.name = eyeName;
        Destroy(eye.GetComponent<Collider>());
        eye.transform.SetParent(transform, false);
        eye.transform.localPosition = _eyesLocalOffset + sideOffset;
        eye.transform.localScale = new Vector3(0.18f, 0.10f, 0.10f);
        eye.GetComponent<Renderer>().sharedMaterial = _eyeMat;
        return eye.transform;
    }

    private void UpdateEyesExpression(BossState state, float t)
    {
        if (_eyeMat == null || _leftEye == null || _rightEye == null) return;

        Color eyeColor;
        float angerTilt;
        switch (state)
        {
            case BossState.Sky:
                // 空中俯視：熾烈橘紅怒眼
                eyeColor = new Color(1f, 0.42f, 0.10f, 1f);
                angerTilt = 20f;
                break;
            case BossState.Final:
                // 虛弱不穩定：閃爍暗紅眼
                float flicker = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * 14f));
                eyeColor = new Color(1f * flicker, 0.12f * flicker, 0.12f * flicker, 1f);
                angerTilt = -12f; // 眉眼下垂顯虛弱
                break;
            default:
                // 地面：深紅怒氣眼
                eyeColor = new Color(0.95f, 0.20f, 0.15f, 1f);
                angerTilt = 14f;
                break;
        }

        if (_eyeMat.HasProperty("_BaseColor")) _eyeMat.SetColor("_BaseColor", eyeColor);
        if (_eyeMat.HasProperty("_Color")) _eyeMat.SetColor("_Color", eyeColor);

        _leftEye.localRotation = Quaternion.Euler(0f, 0f, -angerTilt);
        _rightEye.localRotation = Quaternion.Euler(0f, 0f, angerTilt);
    }
}

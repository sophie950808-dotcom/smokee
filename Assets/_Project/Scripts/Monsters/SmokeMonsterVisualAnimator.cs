using UnityEngine;

/// <summary>
/// M01／M02 壞壞 LowPoly 小菸怪關節動畫控制器（不需 Mixamo，零穿模）：
/// - 移動時：左右腳交替踏步、雙手反向擺動、身體左右可愛搖晃＋小彈跳
/// - 待機時：呼吸微彈、眉毛偶爾壞笑挑動
/// - 頭頂：4 顆低多邊形小煙球持續向上螺旋浮動循環、燃燒邊緣微閃發光
/// - 受擊時：自動偵測命中，眉毛更兇皺起並向後仰一下
/// </summary>
public class SmokeMonsterVisualAnimator : MonoBehaviour
{
    [Header("關節引用（由 M01 建置工具自動連接）")]
    [SerializeField] private Transform _bodyRoot;
    [SerializeField] private Transform _armPivotL;
    [SerializeField] private Transform _armPivotR;
    [SerializeField] private Transform _legPivotL;
    [SerializeField] private Transform _legPivotR;
    [SerializeField] private Transform _browL;
    [SerializeField] private Transform _browR;
    [SerializeField] private Transform _smokePuffsRoot;
    [SerializeField] private Renderer _emberRenderer;

    [Header("動作參數")]
    [SerializeField] private float _walkSwingAngle = 32f;
    [SerializeField] private float _walkSpeedFreq = 9.5f;
    [SerializeField] private float _idleBobHeight = 0.035f;
    [SerializeField] private float _idleBobSpeed = 2.8f;

    private Vector3 _lastWorldPos;
    private Vector3 _bodyBaseLocalPos;
    private Quaternion _browLBaseRot;
    private Quaternion _browRBaseRot;
    private float _walkPhase;
    private float _walkBlend;
    private float _hitRecoilTimer;
    private float _phaseSeed;
    private Transform[] _puffs;
    private Material _emberMatInstance;
    private PlayerAttack _subscribedAttack;
    private SmokeMonster _parentMonster;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        AutoFindJointsIfMissing();
        _lastWorldPos = transform.position;
        _phaseSeed = Random.Range(0f, 100f);

        if (_bodyRoot != null) _bodyBaseLocalPos = _bodyRoot.localPosition;
        if (_browL != null) _browLBaseRot = _browL.localRotation;
        if (_browR != null) _browRBaseRot = _browR.localRotation;

        if (_smokePuffsRoot != null)
        {
            int c = _smokePuffsRoot.childCount;
            _puffs = new Transform[c];
            for (int i = 0; i < c; i++) _puffs[i] = _smokePuffsRoot.GetChild(i);
        }

        if (_emberRenderer != null)
        {
            _emberMatInstance = _emberRenderer.material;
        }

        _parentMonster = GetComponentInParent<SmokeMonster>();
    }

    private void OnDestroy()
    {
        if (_subscribedAttack != null)
        {
            _subscribedAttack.OnHitResolved -= HandleHitResolved;
            _subscribedAttack = null;
        }
        if (_emberMatInstance != null)
        {
            Destroy(_emberMatInstance);
        }
    }

    private void Update()
    {
        BindPlayerAttack();

        float dt = Time.deltaTime;
        if (dt <= 0.00001f) return;

        // 1. 計算水平移動速度，決定走路動畫權重
        Vector3 delta = transform.position - _lastWorldPos;
        delta.y = 0f;
        float speed = delta.magnitude / dt;
        _lastWorldPos = transform.position;

        float targetWalk = Mathf.Clamp01(speed / 0.8f);
        _walkBlend = Mathf.MoveTowards(_walkBlend, targetWalk, dt * 6f);
        if (_walkBlend > 0.01f)
        {
            _walkPhase += dt * _walkSpeedFreq * Mathf.Lerp(0.6f, 1.25f, _walkBlend);
        }

        float t = Time.time + _phaseSeed;
        float swing = Mathf.Sin(_walkPhase) * _walkSwingAngle * _walkBlend;

        // 2. 四肢擺動（雙腳交替踏步、雙手反向擺動）
        if (_legPivotL != null) _legPivotL.localRotation = Quaternion.Euler(swing, 0f, 0f);
        if (_legPivotR != null) _legPivotR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
        if (_armPivotL != null) _armPivotL.localRotation = Quaternion.Euler(-swing * 0.85f, 0f, 8f + Mathf.Sin(t * 2.2f) * 3f);
        if (_armPivotR != null) _armPivotR.localRotation = Quaternion.Euler(swing * 0.85f, 0f, -8f - Mathf.Sin(t * 2.2f) * 3f);

        // 3. 身體搖晃＋待機呼吸＋受擊後仰
        float recoilAngle = 0f;
        if (_hitRecoilTimer > 0f)
        {
            _hitRecoilTimer = Mathf.Max(0f, _hitRecoilTimer - dt);
            float k = _hitRecoilTimer / 0.22f;
            recoilAngle = -Mathf.Sin(k * Mathf.PI) * 24f;
        }

        if (_bodyRoot != null)
        {
            float idleBob = Mathf.Sin(t * _idleBobSpeed) * _idleBobHeight * (1f - _walkBlend * 0.6f);
            float walkBounce = Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.055f * _walkBlend;
            float waddleZ = Mathf.Sin(_walkPhase) * 6.5f * _walkBlend;

            _bodyRoot.localPosition = _bodyBaseLocalPos + new Vector3(0f, idleBob + walkBounce, 0f);
            _bodyRoot.localRotation = Quaternion.Euler(recoilAngle, 0f, waddleZ);
        }

        // 4. 壞壞眉毛微動（受擊時更兇往下壓）
        float browExtra = _hitRecoilTimer > 0f ? 12f : Mathf.Sin(t * 1.9f) * 3.5f;
        if (_browL != null) _browL.localRotation = _browLBaseRot * Quaternion.Euler(0f, 0f, -browExtra);
        if (_browR != null) _browR.localRotation = _browRBaseRot * Quaternion.Euler(0f, 0f, browExtra);

        // 5. 頭頂 4 顆低多邊形小煙球持續螺旋往上飄動循環
        UpdateSmokePuffs(t);

        // 6. 燃燒邊緣橘紅微光呼吸
        if (_emberMatInstance != null && _emberMatInstance.HasProperty(EmissionColorId))
        {
            float glow = 1.15f + 0.45f * Mathf.Sin(t * 5.5f);
            _emberMatInstance.SetColor(EmissionColorId, new Color(1f, 0.36f, 0.05f) * glow);
        }
    }

    private void UpdateSmokePuffs(float t)
    {
        if (_puffs == null || _puffs.Length == 0) return;
        const float cycleHeight = 0.62f;
        const float riseSpeed = 0.28f;

        for (int i = 0; i < _puffs.Length; i++)
        {
            Transform p = _puffs[i];
            if (p == null) continue;

            float frac = Mathf.Repeat(t * riseSpeed + (float)i / _puffs.Length, 1f);
            float y = frac * cycleHeight;
            float swirlX = Mathf.Sin(frac * Mathf.PI * 2f + i) * 0.06f * frac + frac * 0.08f;
            float swirlZ = Mathf.Cos(frac * Mathf.PI * 2f + i) * 0.04f * frac;

            // 剛冒出來小小顆 → 中段膨脹 → 頂端慢慢縮小消失
            float scale = frac < 0.72f
                ? Mathf.Lerp(0.055f, 0.145f, frac / 0.72f)
                : Mathf.Lerp(0.145f, 0.01f, (frac - 0.72f) / 0.28f);

            p.localPosition = new Vector3(swirlX, y, swirlZ);
            p.localScale = Vector3.one * scale;
            p.localRotation = Quaternion.Euler(t * 35f + i * 40f, t * 50f, i * 25f);
        }
    }

    private void BindPlayerAttack()
    {
        if (_subscribedAttack != null) return;
        PlayerAttack atk = FindFirstObjectByType<PlayerAttack>();
        if (atk != null)
        {
            _subscribedAttack = atk;
            _subscribedAttack.OnHitResolved += HandleHitResolved;
        }
    }

    private void HandleHitResolved(HitInfo info)
    {
        if (_parentMonster == null || info.TargetComponent == null) return;
        if (info.TargetComponent.gameObject == _parentMonster.gameObject)
        {
            _hitRecoilTimer = 0.22f;
        }
    }

    private void AutoFindJointsIfMissing()
    {
        if (_bodyRoot == null) _bodyRoot = FindChildRecursive("BodyRoot");
        if (_armPivotL == null) _armPivotL = FindChildRecursive("ArmPivot_L");
        if (_armPivotR == null) _armPivotR = FindChildRecursive("ArmPivot_R");
        if (_legPivotL == null) _legPivotL = FindChildRecursive("LegPivot_L");
        if (_legPivotR == null) _legPivotR = FindChildRecursive("LegPivot_R");
        if (_browL == null) _browL = FindChildRecursive("Brow_L");
        if (_browR == null) _browR = FindChildRecursive("Brow_R");
        if (_smokePuffsRoot == null) _smokePuffsRoot = FindChildRecursive("SmokePuffsRoot");
        if (_emberRenderer == null)
        {
            Transform ember = FindChildRecursive("EmberRing");
            if (ember != null) _emberRenderer = ember.GetComponent<Renderer>();
        }
    }

    private Transform FindChildRecursive(string targetName)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == targetName) return t;
        }
        return null;
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// BOSS 視覺回饋（B）：
/// 1. 地面／天上切換時，在 BOSS 正下方地面顯示投影光圈（落地明顯、在天上縮小變色）。（A21：切換 Toast 已移除，改由 BossHintDirector 動態提示）
/// 2. BOSS 受擊（近戰／噴霧）時全身短暫閃紅。【A28 起停用：改由 A 的 HitReaction 閃白】
/// 3. 依 BossController.SizeScale 縮放 BossVisual 子物件。
/// </summary>
public class BossVisualFeedback : MonoBehaviour
{
    [Header("受擊閃紅")]
    [SerializeField] private Color _hitFlashColor = new Color(1f, 0.2f, 0.2f, 1f);
    [SerializeField] private float _hitFlashDuration = 0.18f;

    [Header("地面投影光圈")]
    [Tooltip("勾選 = 在 BOSS 正下方顯示投影光圈。2026-12-17 起預設不顯示")]
    [SerializeField] private bool _showGroundRing = false;
    [SerializeField] private Color _groundRingColor = new Color(1f, 0.35f, 0.15f, 0.85f);
    [SerializeField] private Color _skyRingColor = new Color(0.35f, 0.65f, 1f, 0.55f);
    [SerializeField] private float _groundRingScale = 3.2f;
    [SerializeField] private float _skyRingScale = 2.0f;

    private BossController _controller;
    private BossHealth _health;
    private Transform _visualRoot;
    private GameObject _groundRing;
    private Renderer _groundRingRenderer;
    private Material _groundRingMaterial;

    private readonly List<Renderer> _bossRenderers = new List<Renderer>();
    private readonly List<Color> _originalColors = new List<Color>();
    private readonly List<bool> _hasBaseColor = new List<bool>();
    private Coroutine _flashRoutine;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        _controller = GetComponent<BossController>();
        _health = GetComponent<BossHealth>();
        _visualRoot = transform.Find("BossVisual");

        CacheBossRenderers();
        CreateGroundRing();
    }

    private void OnEnable()
    {
        if (_controller != null)
        {
            _controller.OnStateChanged += HandleStateChanged;
            _controller.OnSizeLevelChanged += HandleSizeLevelChanged;
        }
        if (_health != null)
        {
            _health.OnBossDamaged += HandleBossDamaged;
        }
        UpdateVisualScale();
        UpdateGroundRing();
    }

    private void OnDisable()
    {
        if (_controller != null)
        {
            _controller.OnStateChanged -= HandleStateChanged;
            _controller.OnSizeLevelChanged -= HandleSizeLevelChanged;
        }
        if (_health != null)
        {
            _health.OnBossDamaged -= HandleBossDamaged;
        }
    }

    private void OnDestroy()
    {
        if (_groundRing != null)
        {
            Destroy(_groundRing);
        }
        if (_groundRingMaterial != null)
        {
            Destroy(_groundRingMaterial);
        }
    }

    private void LateUpdate()
    {
        UpdateGroundRing();
    }

    private void CacheBossRenderers()
    {
        _bossRenderers.Clear();
        _originalColors.Clear();
        _hasBaseColor.Clear();

        Renderer[] all = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || r == _groundRingRenderer) continue;
            Material mat = r.material;
            if (mat == null) continue;

            _bossRenderers.Add(r);
            if (mat.HasProperty(BaseColorId))
            {
                _hasBaseColor.Add(true);
                _originalColors.Add(mat.GetColor(BaseColorId));
            }
            else if (mat.HasProperty(ColorId))
            {
                _hasBaseColor.Add(false);
                _originalColors.Add(mat.GetColor(ColorId));
            }
            else
            {
                _hasBaseColor.Add(false);
                _originalColors.Add(Color.white);
            }
        }
    }

    private void CreateGroundRing()
    {
        _groundRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        _groundRing.name = "BossGroundIndicator";
        Collider col = _groundRing.GetComponent<Collider>();
        if (col != null) Destroy(col);

        _groundRingRenderer = _groundRing.GetComponent<Renderer>();
        if (_groundRingRenderer != null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Standard");
            _groundRingMaterial = new Material(shader);
            _groundRingRenderer.sharedMaterial = _groundRingMaterial;
            _groundRingRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _groundRingRenderer.receiveShadows = false;
        }

        _groundRing.SetActive(false);
    }

    private void HandleStateChanged(BossState state)
    {
        // A21（A 代改）：原本的起飛／降落／最終局面 Toast 已移除，照企劃書 3.0 第 8.3 節
        // 改由 A 的 BossHintDirector 送動態提示（「大煙怪落地了！」「煙霧來源已切斷！」）到 C 的 DynamicHintUI。
        UpdateGroundRing();
    }

    private void HandleSizeLevelChanged(int level)
    {
        UpdateVisualScale();
    }

    private void UpdateVisualScale()
    {
        if (_visualRoot != null && _controller != null)
        {
            _visualRoot.localScale = Vector3.one * _controller.SizeScale;
        }
    }

    private void HandleBossDamaged(float amount, DamageSource source)
    {
        // [A28 代改，A 同意，2026-12-11] BOSS 受擊改由 A 的 HitReaction 閃白（DECISIONS 3.0-D27），這裡不再閃紅。
        // 閃紅的程式先保留不刪，由 B 決定之後要不要移除。
        return;
#pragma warning disable 0162 // 上面直接 return，下面暫時不會執行
        if (!isActiveAndEnabled) return;
        if (_bossRenderers.Count == 0) CacheBossRenderers();
        if (_flashRoutine != null) StopCoroutine(_flashRoutine);
        _flashRoutine = StartCoroutine(HitFlashRoutine());
#pragma warning restore 0162
    }

    private IEnumerator HitFlashRoutine()
    {
        SetBossColor(_hitFlashColor);
        yield return new WaitForSeconds(_hitFlashDuration);
        RestoreBossColor();
        _flashRoutine = null;
    }

    private void SetBossColor(Color c)
    {
        for (int i = 0; i < _bossRenderers.Count; i++)
        {
            Renderer r = _bossRenderers[i];
            if (r == null) continue;
            Material mat = r.material;
            if (mat == null) continue;
            if (_hasBaseColor[i]) mat.SetColor(BaseColorId, c);
            else if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, c);
        }
    }

    private void RestoreBossColor()
    {
        for (int i = 0; i < _bossRenderers.Count; i++)
        {
            Renderer r = _bossRenderers[i];
            if (r == null) continue;
            Material mat = r.material;
            if (mat == null) continue;
            if (_hasBaseColor[i]) mat.SetColor(BaseColorId, _originalColors[i]);
            else if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, _originalColors[i]);
        }
    }

    private void UpdateGroundRing()
    {
        if (_groundRing == null || _controller == null) return;

        BossState state = _controller.State;
        // 【A 修改 B 的檔案，2026-12-17】依組長決定不顯示 BOSS 腳下的投影光圈（藍色、橘色都不顯示）
        bool visible = _showGroundRing && (state == BossState.Ground || state == BossState.Sky || state == BossState.Final);
        if (_groundRing.activeSelf != visible)
        {
            _groundRing.SetActive(visible);
        }
        if (!visible) return;

        Vector3 pos = transform.position;
        pos.y = transform.position.y - _controller.CurrentHeight + 0.06f;
        _groundRing.transform.position = pos;

        bool isSky = _controller.CurrentHeight > 0.5f;
        float pulse = isSky ? (1f + Mathf.Sin(Time.time * 5f) * 0.12f) : 1f;
        float diameter = (isSky ? _skyRingScale : _groundRingScale) * _controller.SizeScale * pulse;
        _groundRing.transform.localScale = new Vector3(diameter, 0.04f, diameter);

        if (_groundRingMaterial != null)
        {
            Color col = isSky ? _skyRingColor : _groundRingColor;
            if (_groundRingMaterial.HasProperty(BaseColorId)) _groundRingMaterial.SetColor(BaseColorId, col);
            if (_groundRingMaterial.HasProperty(ColorId)) _groundRingMaterial.SetColor(ColorId, col);
        }
    }
}

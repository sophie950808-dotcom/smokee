using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// （A28）被打中的目標的反應：閃白＋後退一點點。掛在 Player 上（沒掛時 PlayerAttack 會在執行時自動加上，數值用預設值）。
/// 監聽 PlayerAttack.OnHitResolved：
/// - 菸怪（近戰）、BOSS（近戰或噴霧）被打中 → 全身閃白（打開材質的自發光）。
/// - 菸怪 → 用 CharacterController 往打擊方向推開一點點（不穿牆），之後菸怪會自己走回遊走範圍。
/// - BOSS → 本體真的後退一點點（BossController.ApplyKnockback，不穿過建築、不超出移動範圍），不彈回。
/// - 被擋下（Blocked：拒絕期間打不動的菸怪、在天上被近戰打到的 BOSS）→ 不閃白、不後退。
/// 之後加上受擊動畫時，可以把後退距離設成 0 關掉。規格見 docs/INTERFACES.md 第 27 節、DECISIONS 3.0-D27～D30。
/// </summary>
[DisallowMultipleComponent]
public class HitReaction : MonoBehaviour
{
    [Header("閃白（菸怪、BOSS）")]
    [Tooltip("閃白秒數（真實時間）")]
    [SerializeField] private float _flashSeconds = 0.1f;

    [Tooltip("閃白的顏色")]
    [SerializeField] private Color _flashColor = Color.white;

    [Tooltip("自發光強度（越大越亮）")]
    [SerializeField] private float _flashEmissionIntensity = 2f;

    [Header("菸怪後退")]
    [Tooltip("菸怪被打中後退幾公尺（0 = 不後退）")]
    [SerializeField] private float _monsterKnockbackDistance = 0.3f;

    [Tooltip("後退在幾秒內完成（遊戲時間，暫停、頓幀時會停）")]
    [SerializeField] private float _monsterKnockbackSeconds = 0.1f;

    [Header("BOSS 後退（本體真的移動，不彈回）")]
    [Tooltip("BOSS 被打中後退幾公尺（0 = 不後退）")]
    [SerializeField] private float _bossKnockbackDistance = 0.3f;

    [Tooltip("後退在幾秒內完成（遊戲時間，暫停、頓幀時會停）")]
    [SerializeField] private float _bossKnockbackSeconds = 0.1f;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private const string EmissionKeyword = "_EMISSION";

    /// <summary>一個材質被閃白前的樣子（結束時恢復）。</summary>
    private struct MaterialBackup
    {
        public Material Material;
        public bool UsesEmission;
        public bool EmissionKeywordWasOn;
        public Color OriginalColor;
        public int ColorId;
    }

    private class FlashState
    {
        public readonly List<MaterialBackup> Materials = new List<MaterialBackup>();
        public float EndTime;
    }

    private class KnockbackState
    {
        public Transform Target;
        public CharacterController Controller;
        public BossController Boss; // 有值 = BOSS，改呼叫 ApplyKnockback
        public Vector3 Velocity;
        public float Remaining;
    }

    private PlayerAttack _playerAttack;
    private readonly Dictionary<GameObject, FlashState> _flashes = new Dictionary<GameObject, FlashState>();
    private readonly List<KnockbackState> _knockbacks = new List<KnockbackState>();
    private readonly List<GameObject> _finishedFlashes = new List<GameObject>();

    private void Awake()
    {
        _playerAttack = GetComponent<PlayerAttack>();
        if (_playerAttack == null)
        {
            Debug.LogWarning("[HitReaction] 同一個物件上找不到 PlayerAttack，打中目標不會閃白、後退。", this);
        }
    }

    private void OnEnable()
    {
        if (_playerAttack != null)
        {
            _playerAttack.OnHitResolved += HandleHitResolved;
        }
    }

    private void OnDisable()
    {
        if (_playerAttack != null)
        {
            _playerAttack.OnHitResolved -= HandleHitResolved;
        }

        // 關掉時把所有效果恢復原狀
        foreach (FlashState state in _flashes.Values)
        {
            RestoreFlash(state);
        }
        _flashes.Clear();
        _knockbacks.Clear();
    }

    private void HandleHitResolved(HitInfo info)
    {
        // 被擋下（打不動、天上被近戰打到）：不閃白、不後退
        if (info.Blocked || info.TargetComponent == null)
        {
            return;
        }

        StartFlash(info.TargetComponent.gameObject);

        if (info.IsBoss)
        {
            BossController boss = info.TargetComponent.GetComponent<BossController>();
            if (boss != null)
            {
                StartKnockback(info.TargetComponent.transform, null, boss, info.Direction,
                               _bossKnockbackDistance, _bossKnockbackSeconds);
            }
        }
        else
        {
            StartKnockback(info.TargetComponent.transform, info.TargetComponent.GetComponent<CharacterController>(), null,
                           info.Direction, _monsterKnockbackDistance, _monsterKnockbackSeconds);
        }
    }

    private void Update()
    {
        UpdateFlashes();
        UpdateKnockbacks();
    }

    // ───────── 閃白 ─────────

    private void StartFlash(GameObject target)
    {
        if (_flashSeconds <= 0f)
        {
            return;
        }

        // 已經在閃：只延長時間，不重新記錄原本的顏色（避免把白色當成原色）
        if (_flashes.TryGetValue(target, out FlashState existing))
        {
            existing.EndTime = Time.unscaledTime + _flashSeconds;
            return;
        }

        FlashState state = new FlashState { EndTime = Time.unscaledTime + _flashSeconds };
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            // 粒子、線、拖尾不閃（例如菸怪的煙霧粒子）
            if (renderer is ParticleSystemRenderer || renderer is LineRenderer || renderer is TrailRenderer)
            {
                continue;
            }

            Material[] materials = renderer.materials;
            for (int m = 0; m < materials.Length; m++)
            {
                MaterialBackup backup;
                if (TryFlashMaterial(materials[m], out backup))
                {
                    state.Materials.Add(backup);
                }
            }
        }

        if (state.Materials.Count > 0)
        {
            _flashes[target] = state;
        }
    }

    /// <summary>有自發光就用自發光閃白；沒有的話直接把顏色換成白色。</summary>
    private bool TryFlashMaterial(Material material, out MaterialBackup backup)
    {
        backup = new MaterialBackup { Material = material };
        if (material == null)
        {
            return false;
        }

        if (material.HasProperty(EmissionColorId))
        {
            backup.UsesEmission = true;
            backup.EmissionKeywordWasOn = material.IsKeywordEnabled(EmissionKeyword);
            backup.OriginalColor = material.GetColor(EmissionColorId);
            material.EnableKeyword(EmissionKeyword);
            material.SetColor(EmissionColorId, _flashColor * _flashEmissionIntensity);
            return true;
        }

        int colorId = material.HasProperty(BaseColorId) ? BaseColorId : material.HasProperty(ColorId) ? ColorId : -1;
        if (colorId == -1)
        {
            return false;
        }

        backup.ColorId = colorId;
        backup.OriginalColor = material.GetColor(colorId);
        material.SetColor(colorId, _flashColor);
        return true;
    }

    private void UpdateFlashes()
    {
        if (_flashes.Count == 0)
        {
            return;
        }

        _finishedFlashes.Clear();
        foreach (KeyValuePair<GameObject, FlashState> pair in _flashes)
        {
            // 目標被刪除（菸怪消散）或時間到
            if (pair.Key == null || Time.unscaledTime >= pair.Value.EndTime)
            {
                _finishedFlashes.Add(pair.Key);
            }
        }

        for (int i = 0; i < _finishedFlashes.Count; i++)
        {
            GameObject key = _finishedFlashes[i];
            RestoreFlash(_flashes[key]);
            _flashes.Remove(key);
        }
    }

    private static void RestoreFlash(FlashState state)
    {
        for (int i = 0; i < state.Materials.Count; i++)
        {
            MaterialBackup backup = state.Materials[i];
            if (backup.Material == null)
            {
                continue;
            }

            if (backup.UsesEmission)
            {
                backup.Material.SetColor(EmissionColorId, backup.OriginalColor);
                if (!backup.EmissionKeywordWasOn)
                {
                    backup.Material.DisableKeyword(EmissionKeyword);
                }
            }
            else
            {
                backup.Material.SetColor(backup.ColorId, backup.OriginalColor);
            }
        }
    }

    // ───────── 後退（菸怪、BOSS） ─────────

    private void StartKnockback(Transform target, CharacterController controller, BossController boss,
                                Vector3 direction, float distance, float seconds)
    {
        direction.y = 0f;
        if (distance <= 0f || direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        seconds = Mathf.Max(0.01f, seconds);

        // 同一個目標還在後退中：重新開始，不疊加
        _knockbacks.RemoveAll(k => k.Target == target);
        _knockbacks.Add(new KnockbackState
        {
            Target = target,
            Controller = controller,
            Boss = boss,
            Velocity = direction.normalized * (distance / seconds),
            Remaining = seconds,
        });
    }

    private void UpdateKnockbacks()
    {
        float deltaTime = Time.deltaTime; // 遊戲時間：暫停、頓幀時停住
        for (int i = _knockbacks.Count - 1; i >= 0; i--)
        {
            KnockbackState state = _knockbacks[i];
            if (state.Target == null || state.Remaining <= 0f)
            {
                _knockbacks.RemoveAt(i);
                continue;
            }

            float step = Mathf.Min(deltaTime, state.Remaining);
            state.Remaining -= step;
            Vector3 move = state.Velocity * step;

            if (state.Boss != null)
            {
                state.Boss.ApplyKnockback(move); // 不穿牆、不超出範圍，之後停在新位置
            }
            else if (state.Controller != null && state.Controller.enabled)
            {
                state.Controller.Move(move); // 不穿牆
            }
            else
            {
                state.Target.position += move; // 已經被打倒（碰撞關掉）或沒有 CharacterController
            }
        }
    }
}

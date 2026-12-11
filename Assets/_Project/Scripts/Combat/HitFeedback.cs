using System;
using UnityEngine;

/// <summary>
/// （3.0）打擊回饋：打到菸怪時頓幀＋鏡頭小震動；玩家被 BOSS 的菸圈、物理攻擊打中時較大的鏡頭震動（A28 修正：不閃紅）。
/// 掛在 Player 物件上（沒掛的話 PlayerAttack 會在執行時自動加上，數值用預設值）。
/// 打到 BOSS（近戰或噴霧）不震、不頓（DECISIONS 3.0-D9）：BOSS 的回饋是 HitReaction 的閃白、後退與 C 的傷害數字。
/// 目標的閃白與後退在 HitReaction.cs。
/// 規格見 docs/INTERFACES.md 第 27 節。【A28 完成】
///
/// 頓幀的安全規則：
/// - 只在 GameManager 是 Playing、沒有中斷、Time.timeScale 正好是 1（沒有別人在改）時開始。
/// - 頓幀中遊戲被暫停（Esc）或結束 → 立刻放棄頓幀；暫停時不碰 timeScale（交給 GameManager）。
/// - 結束時只有 timeScale 還是頓幀的值才改回 1，所以不會把暫停中的遊戲恢復。
/// - 連續命中只會把結束時間往後設，不會疊加。
/// </summary>
[DisallowMultipleComponent]
public class HitFeedback : MonoBehaviour
{
    [Header("頓幀（打到菸怪）")]
    [Tooltip("頓幀持續幾秒（真實時間）")]
    [SerializeField] private float _hitStopSeconds = 0.05f;

    [Tooltip("頓幀期間的時間倍率（Time.timeScale）。0.05 = 幾乎停住")]
    [Range(0.01f, 1f)]
    [SerializeField] private float _hitStopTimeScale = 0.05f;

    [Header("命中菸怪的鏡頭震動")]
    [Tooltip("震動秒數（真實時間）")]
    [SerializeField] private float _hitShakeSeconds = 0.1f;

    [Tooltip("震動幅度（公尺），還會乘上玩家設定的震動強度")]
    [SerializeField] private float _hitShakeAmplitude = 0.05f;

    [Header("玩家受擊（BOSS 的菸圈、物理攻擊）")]
    [Tooltip("受擊震動秒數（真實時間）")]
    [SerializeField] private float _hurtShakeSeconds = 0.2f;

    [Tooltip("受擊震動幅度（公尺），要比命中震動大；還會乘上玩家設定的震動強度")]
    [SerializeField] private float _hurtShakeAmplitude = 0.15f;

    /// <summary>場景中唯一的打擊回饋。</summary>
    public static HitFeedback Instance { get; private set; }

    /// <summary>
    /// 玩家被 BOSS 的菸圈或物理攻擊打中時觸發（暴露值扣血不觸發）。參數：傷害、來源。
    /// C 的 HP 條震動監聽。
    /// </summary>
    public event Action<float, DamageSource> OnPlayerHitFeedback;

    /// <summary>【開發者工具用】目前是否正在頓幀。</summary>
    public bool IsHitStopping { get; private set; }

    /// <summary>【開發者工具用】最近一次命中（OnHitResolved）的目標、位置與結果文字。</summary>
    public string LastHitText => _lastHitText;

    private PlayerAttack _playerAttack;
    private PlayerHealth _playerHealth;
    private bool _isDuplicate;
    private float _hitStopEndTime;
    private string _lastHitText = "（還沒命中）";

    /// <summary>每次進入 Play 時先清掉 static 的 Instance。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[HitFeedback] 場景中有超過一個 HitFeedback，請只保留一個。", this);
            _isDuplicate = true;
            return;
        }
        Instance = this;

        _playerAttack = GetComponent<PlayerAttack>();
        _playerHealth = GetComponent<PlayerHealth>();
        if (_playerAttack == null)
        {
            Debug.LogWarning("[HitFeedback] 同一個物件上找不到 PlayerAttack，打到菸怪不會有頓幀與震動。", this);
        }
        if (_playerHealth == null)
        {
            Debug.LogWarning("[HitFeedback] 同一個物件上找不到 PlayerHealth，玩家受擊不會震動。", this);
        }
    }

    private void OnEnable()
    {
        if (_isDuplicate)
        {
            return;
        }
        if (_playerAttack != null)
        {
            _playerAttack.OnHitResolved += HandleHitResolved;
        }
        if (_playerHealth != null)
        {
            _playerHealth.OnDamaged += HandlePlayerDamaged;
        }
    }

    private void Start()
    {
        if (!_isDuplicate && CameraShake.EnsureOnMainCamera() == null)
        {
            Debug.LogWarning("[HitFeedback] 找不到 Main Camera（Tag 為 MainCamera 的攝影機），鏡頭不會震動。", this);
        }
    }

    private void OnDisable()
    {
        if (_playerAttack != null)
        {
            _playerAttack.OnHitResolved -= HandleHitResolved;
        }
        if (_playerHealth != null)
        {
            _playerHealth.OnDamaged -= HandlePlayerDamaged;
        }

        // 被關掉時如果還在頓幀，把時間恢復（暫停中則不碰）
        StopHitStop(true);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        UpdateHitStop();
    }

    // ───────── 命中 ─────────

    private void HandleHitResolved(HitInfo info)
    {
        string targetName = info.TargetComponent != null ? info.TargetComponent.name : "（目標已刪除）";
        _lastHitText = targetName
                       + "（" + (info.IsBoss ? "BOSS" : "菸怪") + "，" + (info.Source == DamageSource.Spray ? "噴霧" : "近戰")
                       + "，傷害 " + info.Damage.ToString("0.#") + (info.Blocked ? "，被擋下" : "") + "）"
                       + " @ " + info.Point.ToString("F1");

        // DECISIONS 3.0-D9：只有打到菸怪（而且有效）才頓幀＋震動；BOSS、被擋下都沒有
        if (info.IsBoss || info.Blocked || !CanPlayFeedback())
        {
            return;
        }

        StartHitStop();
        ShakeCamera(_hitShakeSeconds, _hitShakeAmplitude);
    }

    /// <summary>遊戲正在進行（不是暫停、結算、開場前），也沒有中斷時才播打擊回饋。</summary>
    private static bool CanPlayFeedback()
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null)
        {
            return Time.timeScale > 0f; // 沒有 GameManager 的測試場景
        }
        return gameManager.State == GameState.Playing && !gameManager.IsInterrupted;
    }

    // ───────── 頓幀 ─────────

    private void StartHitStop()
    {
        if (_hitStopSeconds <= 0f)
        {
            return;
        }

        // 已經在頓幀：只把結束時間往後設，不疊加
        if (!IsHitStopping)
        {
            // timeScale 不是 1 代表有別人在控制時間（例如暫停），不要碰
            if (!Mathf.Approximately(Time.timeScale, 1f))
            {
                return;
            }
            Time.timeScale = _hitStopTimeScale;
            IsHitStopping = true;
        }
        _hitStopEndTime = Time.unscaledTime + _hitStopSeconds;
    }

    private void UpdateHitStop()
    {
        if (!IsHitStopping)
        {
            return;
        }

        GameManager gameManager = GameManager.Instance;
        if (gameManager != null && gameManager.State != GameState.Playing)
        {
            // 頓幀中被暫停（Esc）→ 不碰 timeScale；結束等其他狀態 → 恢復正常速度
            StopHitStop(gameManager.State != GameState.Paused);
            return;
        }

        if (Time.unscaledTime >= _hitStopEndTime)
        {
            StopHitStop(true);
        }
    }

    /// <summary>結束頓幀。restoreTime = true 時，只有 timeScale 還是頓幀的值才改回 1。</summary>
    private void StopHitStop(bool restoreTime)
    {
        if (!IsHitStopping)
        {
            return;
        }
        IsHitStopping = false;

        if (restoreTime && Mathf.Approximately(Time.timeScale, _hitStopTimeScale))
        {
            Time.timeScale = 1f;
        }
    }

    // ───────── 玩家受擊 ─────────

    private void HandlePlayerDamaged(float amount, DamageSource source)
    {
        // DECISIONS 3.0-D10：只算 BOSS 的菸圈與物理攻擊，暴露值扣血不算
        if (amount <= 0f || (source != DamageSource.SmokeRing && source != DamageSource.BossMelee))
        {
            return;
        }

        // A28 修正：不閃紅，只有比命中菸怪更大的震動
        ShakeCamera(_hurtShakeSeconds, _hurtShakeAmplitude);
        OnPlayerHitFeedback?.Invoke(amount, source);
    }

    private static void ShakeCamera(float duration, float amplitude)
    {
        CameraShake shake = CameraShake.EnsureOnMainCamera();
        if (shake != null)
        {
            shake.Shake(duration, amplitude);
        }
    }
}

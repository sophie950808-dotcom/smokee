using System;
using UnityEngine;

/// <summary>
/// 玩家的二手菸暴露值（0–100）。掛在 Player 身上。
/// 規格見 docs/INTERFACES.md 第 7 節、docs/DECISIONS.md 數值表。
/// - 在「正在冒煙」的 SmokeSource 半徑內：每秒上升 10 ×（1 − 距離 ÷ 半徑）；
///   同時在多個範圍內時，取上升速度最大的那一個（不加總）。
/// - 不在任何範圍內：每秒下降 3。
/// - 【A15／A25】拒絕幫忙期間：不管在不在煙霧裡，全城每秒至少上升 _refusalRiseRate（預設 2）、不會下降；
///   在煙霧裡時取煙霧上升速度與它比較大的那個（不加總）。中斷、暫停時停止。
/// - 距離只算水平距離（忽略高度），玩家跳躍時數值不會亂跳。
/// - 只在 GameManager 為 Opening 或 Playing 時計算；場景裡沒有 GameManager 時照樣計算（方便單獨測試）。
/// - SmokeSeconds（吸入二手菸量）只在 Playing（倒數中）累加，開場死巷裡的時間不算；
///   沒有 GameManager 時照樣累加。
/// </summary>
public class ExposureSystem : MonoBehaviour
{
    private const string MaxExposureSpeedKey = "MaxExposure";
    private const float MaxExposure = 100f;

    [Header("暴露值變化")]
    [Tooltip("在煙霧範圍內的上升速度係數。實際每秒上升 = 這個值 ×（1 − 距離 ÷ 半徑）")]
    [SerializeField] private float _riseRate = 18f;

    [Tooltip("不在任何煙霧範圍內時，每秒下降多少")]
    [SerializeField] private float _decayRate = 12f;

    [Header("拒絕幫忙（A15／A25）")]
    [Tooltip("拒絕幫忙期間，全城每秒至少上升多少（不會下降）。在煙霧裡時取煙霧上升速度和這個值比較大的。2 = 約 40 秒警示、50 秒到 100")]
    [SerializeField] private float _refusalRiseRate = 2f;

    [Header("門檻")]
    [Tooltip("暴露值大於或等於這個數字時顯示警示文字")]
    [SerializeField] private float _warningThreshold = 80f;

    [Header("暴露值 100 時")]
    [Tooltip("暴露值 100 時的移動速度倍率，0.7 = 移速 −30%")]
    [SerializeField] private float _maxedSpeedMultiplier = 0.7f;

    private float _exposure;
    private float _smokeSeconds;
    private bool _isWarning;
    private bool _isMaxed;
    private float _currentRate;
    private bool _isInSmoke;
    private PlayerController _playerController;

    /// <summary>實際暴露值 0–100。</summary>
    public float Exposure => _exposure;

    /// <summary>畫面效果用的暴露值（B 讀這個）。v3.1 起永遠等於 Exposure。</summary>
    public float VisualExposure => _exposure;

    /// <summary>暴露值 ≥ 警示門檻（預設 80）時為 true。</summary>
    public bool IsWarning => _isWarning;

    /// <summary>暴露值 ≥ 100 時為 true。</summary>
    public bool IsMaxed => _isMaxed;

    /// <summary>累計待在（正在冒煙的）煙霧範圍內的秒數。只算倒數中（Playing），開場時間不算。</summary>
    public float SmokeSeconds => _smokeSeconds;

    /// <summary>A15：拒絕幫忙期間整個場景統一的每秒上升量（Inspector 設定）。</summary>
    public float RefusalRiseRate => _refusalRiseRate;

    /// <summary>A15：現在是否正在用「拒絕幫忙」的統一上升速度。</summary>
    public bool IsRefusalRising => IsRefusalActive();

    /// <summary>【開發者工具用】A25：上一次計算時暴露值的每秒變化量（正 = 上升、負 = 下降；停止計算時 0）。</summary>
    public float CurrentRate => _currentRate;

    /// <summary>【開發者工具用】A25：上一次計算時玩家是否在任何正在冒煙的煙霧範圍內。</summary>
    public bool IsInSmoke => _isInSmoke;

    /// <summary>暴露值改變時觸發。參數：目前暴露值。</summary>
    public event Action<float> OnExposureChanged;

    /// <summary>進入／離開警示（≥ 80）時觸發。true 顯示警示、false 隱藏。</summary>
    public event Action<bool> OnWarningChanged;

    /// <summary>進入／離開 100 時觸發（咳嗽音效、減速）。</summary>
    public event Action<bool> OnMaxedChanged;

    private void Awake()
    {
        _playerController = GetComponent<PlayerController>();
        if (_playerController == null)
        {
            Debug.LogWarning("[ExposureSystem] 同一個物件上找不到 PlayerController，暴露值 100 時無法減速。", this);
        }
    }

    private void Update()
    {
        if (!ShouldCalculate())
        {
            _currentRate = 0f;
            return;
        }

        float deltaTime = Time.deltaTime;
        bool inSmoke;
        float riseSpeed = GetHighestRiseSpeed(out inSmoke);

        // 吸入二手菸量只算倒數中，開場在死巷裡的時間不算
        if (inSmoke && IsRoundPlaying())
        {
            _smokeSeconds += deltaTime;
        }

        // A25：拒絕幫忙期間，全城至少每秒 +_refusalRiseRate、不會下降；
        //      在煙霧裡時取「煙霧上升速度」和「全城上升速度」比較大的那個（不加總，和多個來源取最大一致）
        float change;
        if (IsRefusalActive())
        {
            change = inSmoke ? Mathf.Max(riseSpeed, _refusalRiseRate) : _refusalRiseRate;
        }
        else
        {
            change = inSmoke ? riseSpeed : -_decayRate;
        }
        _currentRate = change;
        _isInSmoke = inSmoke;
        SetExposure(_exposure + change * deltaTime);
    }

    private void OnEnable()
    {
        // 重新啟用時，若暴露值仍是 100，把減速加回去
        if (_isMaxed)
        {
            ApplyMaxedSpeed();
        }
    }

    private void OnDisable()
    {
        // 元件被停用時，不要讓減速一直留在玩家身上
        if (_playerController != null)
        {
            _playerController.RemoveSpeedModifier(MaxExposureSpeedKey);
        }
    }

    /// <summary>
    /// 【只給 GameManager、TutorialManager、StoryEventDirector 使用】把暴露值歸零（教學結束、教學中 HP 歸零、重新挑戰、傳送到故事地點）。
    /// </summary>
    public void ResetExposure()
    {
        SetExposure(0f);
    }

    /// <summary>只在 Opening 或 Playing、而且沒有「暫停計時」時計算；沒有 GameManager 時照樣計算。</summary>
    private bool ShouldCalculate()
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null)
        {
            return true;
        }

        if (gameManager.IsTimerPaused)
        {
            return false;
        }

        return gameManager.State == GameState.Opening || gameManager.State == GameState.Playing;
    }

    /// <summary>A15：玩家是否拒絕幫忙中（PhaseManager.IsHelpRefused）；沒有 PhaseManager 時 false。</summary>
    private static bool IsRefusalActive()
    {
        PhaseManager phaseManager = PhaseManager.Instance;
        return phaseManager != null && phaseManager.IsHelpRefused;
    }

    /// <summary>是否在倒數中（Playing）；沒有 GameManager 時視為是（方便單獨測試）。</summary>
    private bool IsRoundPlaying()
    {
        GameManager gameManager = GameManager.Instance;
        return gameManager == null || gameManager.State == GameState.Playing;
    }

    /// <summary>
    /// 找出所有「正在冒煙、且玩家在半徑內」的來源中，上升速度最大的那一個。
    /// inSmoke：玩家是否在任何一個正在冒煙的來源範圍內。
    /// </summary>
    private float GetHighestRiseSpeed(out bool inSmoke)
    {
        inSmoke = false;
        float highest = 0f;
        Vector3 playerPosition = transform.position;

        var sources = SmokeSource.All;
        for (int i = 0; i < sources.Count; i++)
        {
            SmokeSource source = sources[i];
            if (source == null || !source.IsEmitting || source.Radius <= 0f)
            {
                continue;
            }

            // 只算水平距離
            Vector3 offset = source.transform.position - playerPosition;
            offset.y = 0f;
            float distance = offset.magnitude;

            if (distance >= source.Radius)
            {
                continue;
            }

            inSmoke = true;
            float speed = _riseRate * (1f - distance / source.Radius);
            if (speed > highest)
            {
                highest = speed;
            }
        }

        return highest;
    }

    private void SetExposure(float value)
    {
        float newValue = Mathf.Clamp(value, 0f, MaxExposure);
        if (newValue == _exposure)
        {
            // 停在 0 或 100 時不重複觸發事件
            return;
        }

        _exposure = newValue;
        OnExposureChanged?.Invoke(_exposure);

        bool isWarning = _exposure >= _warningThreshold;
        if (isWarning != _isWarning)
        {
            _isWarning = isWarning;
            OnWarningChanged?.Invoke(_isWarning);
        }

        bool isMaxed = _exposure >= MaxExposure;
        if (isMaxed != _isMaxed)
        {
            _isMaxed = isMaxed;
            ApplyMaxedSpeed();
            OnMaxedChanged?.Invoke(_isMaxed);
        }
    }

    private void ApplyMaxedSpeed()
    {
        if (_playerController == null)
        {
            return;
        }

        if (_isMaxed)
        {
            _playerController.SetSpeedModifier(MaxExposureSpeedKey, _maxedSpeedMultiplier);
        }
        else
        {
            _playerController.RemoveSpeedModifier(MaxExposureSpeedKey);
        }
    }
}

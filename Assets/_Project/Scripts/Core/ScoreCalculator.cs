using System;
using UnityEngine;

/// <summary>
/// 結算評分，規則依企劃書 3.0 第 11.4、11.5 節與 docs/DECISIONS.md（A11 用時分、A18 頭銜）：
/// 總分 = 血量分 × 0.6 + 用時分 × 0.4，四捨五入到整數（.5 進位），等第用整數判定；
/// 血量分 = HP ÷ 最大 HP × 100；
/// 用時分：用時 ≤ 8 分鐘（480 秒）得 100；超過的部分依秒數比例扣分（每 30 秒 −10），
///         結果四捨五入到整數（剛好 .5 一律進位），最低 0。
///         例：8:15 → 95、8:16.5 → 95（94.5 進位）、8:29 → 90、12:59 → 0；
/// 評級 S ≥ 90、A ≥ 80、B ≥ 70、C ≥ 60、D &lt; 60。
/// 失敗：用時分 0、總分記 0（畫面由 C 顯示「—」）、評級 D、頭銜「被菸霧吞沒」。
/// 數值都在 ScoreSettings（A20 調整）；沒有傳入時用 ScoreSettings 的預設值。
/// 本類別不讀計時器或 PlayerHealth：用時與計分用的 HP 一律由呼叫的人傳入（A19 傳累計用時、最後一次打倒 BOSS 的 HP）。
/// </summary>
public static class ScoreCalculator
{
    private static ScoreSettings _defaultSettings;

    /// <summary>
    /// 用預設數值（企劃書 3.0）計算結算結果。等同於 Calculate(..., null)。
    /// </summary>
    public static ScoreResult Calculate(bool isWin, float hp, float maxHp,
                                        float elapsedSeconds, float smokeSeconds)
    {
        return Calculate(isWin, hp, maxHp, elapsedSeconds, smokeSeconds, null);
    }

    /// <summary>
    /// 計算結算結果：血量分、用時分、總分、等第、頭銜。
    /// hp：計分用的 HP（勝利 = 打倒 BOSS 那一刻的 HP）；elapsedSeconds：計分用的用時（秒，A19 起為跨重新挑戰的累計值）；
    /// settings：數值設定，null 時用預設值。
    /// CanRetryFromPhase3、EndPhase 由 GameManager 填，這裡固定 false／Opening。
    /// </summary>
    public static ScoreResult Calculate(bool isWin, float hp, float maxHp,
                                        float elapsedSeconds, float smokeSeconds, ScoreSettings settings)
    {
        ScoreSettings s = settings != null ? settings : GetDefaultSettings();

        float clampedHp = Mathf.Max(hp, 0f);
        float clampedElapsed = Mathf.Max(elapsedSeconds, 0f);

        float hpScore = maxHp > 0f ? Mathf.Clamp(clampedHp / maxHp * 100f, 0f, 100f) : 0f;
        float timeScore = isWin ? GetTimeScore(clampedElapsed, s) : 0f;
        // 失敗：總分記 0（A18 決定，畫面顯示「—」）
        float totalScore = isWin ? RoundHalfUp(hpScore * s.HpWeight + timeScore * s.TimeWeight) : 0f;
        totalScore = Mathf.Clamp(totalScore, 0f, 100f);

        string grade = GetGrade(isWin, totalScore, s);

        return new ScoreResult
        {
            IsWin = isWin,
            RemainingHp = clampedHp,
            ClearTimeSeconds = clampedElapsed,
            SmokeSeconds = smokeSeconds,
            HpScore = hpScore,
            TimeScore = timeScore,
            TotalScore = totalScore,
            Grade = grade,
            Title = s.GetTitle(isWin, grade),
            CanRetryFromPhase3 = false,
            EndPhase = GamePhase.Opening,
        };
    }

    /// <summary>
    /// 用時分：≤ 滿分時間得 100；之後依秒數比例扣，四捨五入到整數（.5 進位），最低 0。
    /// </summary>
    private static float GetTimeScore(float elapsedSeconds, ScoreSettings s)
    {
        if (elapsedSeconds <= s.FullScoreSeconds)
        {
            return 100f;
        }

        double overSeconds = elapsedSeconds - (double)s.FullScoreSeconds;
        double rawScore = 100.0 - overSeconds * s.PenaltyPerStep / s.PenaltyStepSeconds;
        double rounded = RoundHalfUp(rawScore);
        return (float)Math.Max(0.0, Math.Min(100.0, rounded));
    }

    /// <summary>
    /// 四捨五入到整數，剛好 .5 一律進位。用「加 0.5 後無條件捨去」，避免 Mathf.RoundToInt 把 .5 捨到偶數；
    /// 加一點點誤差容忍，避免 89.4999999（浮點誤差）被當成 89。
    /// </summary>
    private static float RoundHalfUp(double value)
    {
        return (float)Math.Floor(value + 0.5 + 1e-4);
    }

    private static string GetGrade(bool isWin, float totalScore, ScoreSettings s)
    {
        if (!isWin) return "D";
        if (totalScore >= s.GradeSMin) return "S";
        if (totalScore >= s.GradeAMin) return "A";
        if (totalScore >= s.GradeBMin) return "B";
        if (totalScore >= s.GradeCMin) return "C";
        return "D";
    }

    private static ScoreSettings GetDefaultSettings()
    {
        if (_defaultSettings == null)
        {
            _defaultSettings = ScriptableObject.CreateInstance<ScoreSettings>();
            _defaultSettings.hideFlags = HideFlags.HideAndDontSave;
        }
        return _defaultSettings;
    }
}

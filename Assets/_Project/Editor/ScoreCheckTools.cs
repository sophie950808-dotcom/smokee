using UnityEditor;
using UnityEngine;

/// <summary>
/// 檢查 ScoreCalculator 的計算結果（Unity 上方選單 Tools/Dev/Run Score Checks）。
/// 不需要按 Play，也不會修改任何場景或資產；結果印在 Console。
/// A11：改用「用時」。用時分 = 100 − 超過 480 秒的秒數 ÷ 30 × 10，四捨五入到整數（.5 進位），最低 0；失敗局 0。
/// A18：總分四捨五入到整數（.5 進位）再評等第；失敗總分記 0；加上頭銜。使用預設數值（ScoreSettings 的預設值）。
/// 每個案例固定使用：最大 HP 100、SmokeSeconds 0。
/// </summary>
public static class ScoreCheckTools
{
    private const float MaxHp = 100f;
    private const float Tolerance = 0.01f;

    /// <summary>一個測試案例：輸入與預期結果。</summary>
    private struct ScoreCase
    {
        public string Name;
        public bool IsWin;
        public float Hp;
        public float ElapsedSeconds;
        public float ExpectedTimeScore;
        public float ExpectedTotal;
        public string ExpectedGrade;
        public string ExpectedTitle;

        public ScoreCase(string name, bool isWin, float hp, float elapsedSeconds,
                         float expectedTimeScore, float expectedTotal, string expectedGrade, string expectedTitle)
        {
            Name = name;
            IsWin = isWin;
            Hp = hp;
            ElapsedSeconds = elapsedSeconds;
            ExpectedTimeScore = expectedTimeScore;
            ExpectedTotal = expectedTotal;
            ExpectedGrade = expectedGrade;
            ExpectedTitle = expectedTitle;
        }
    }

    private const string TitleS = "無菸守護者";
    private const string TitleA = "清淨行動派";
    private const string TitleB = "街頭淨化員";
    private const string TitleC = "菸霧見習生";
    private const string TitleD = "還在咳嗽中";
    private const string TitleFail = "被菸霧吞沒";

    private static readonly ScoreCase[] Cases =
    {
        // ── 用時分（A11）──
        new ScoreCase("勝利、HP 100、用時 7:59", true, 100f, 479f, 100f, 100f, "S", TitleS),
        new ScoreCase("【邊界】勝利、HP 100、用時 8:00", true, 100f, 480f, 100f, 100f, "S", TitleS),
        new ScoreCase("勝利、HP 100、用時 8:01（99.67 → 100）", true, 100f, 481f, 100f, 100f, "S", TitleS),
        new ScoreCase("勝利、HP 100、用時 8:05（98.33 → 98；總分 99.2 → 99）", true, 100f, 485f, 98f, 99f, "S", TitleS),
        new ScoreCase("勝利、HP 80、用時 8:15（95）", true, 80f, 495f, 95f, 86f, "A", TitleA),
        new ScoreCase("【邊界 .5】勝利、HP 100、用時 8:16.5（94.5 → 95）", true, 100f, 496.5f, 95f, 98f, "S", TitleS),
        new ScoreCase("勝利、HP 100、用時 8:29（90.33 → 90）", true, 100f, 509f, 90f, 96f, "S", TitleS),
        new ScoreCase("勝利、HP 75、用時 10:00（60）", true, 75f, 600f, 60f, 69f, "C", TitleC),
        new ScoreCase("勝利、HP 50、用時 12:58（0.67 → 1；總分 30.4 → 30）", true, 50f, 778f, 1f, 30f, "D", TitleD),
        new ScoreCase("勝利、HP 100、用時 12:59（0.33 → 0）", true, 100f, 779f, 0f, 60f, "C", TitleC),
        new ScoreCase("勝利、HP 100、用時 15:00（最低 0）", true, 100f, 900f, 0f, 60f, "C", TitleC),
        // ── A18 範例（第一步手算）──
        new ScoreCase("【範例】勝利、HP 65、用時 12:00（用時分 20，39 + 8 = 47）", true, 65f, 720f, 20f, 47f, "D", TitleD),
        new ScoreCase("【範例】勝利、HP 85、用時 9:00（用時分 80，51 + 32 = 83）", true, 85f, 540f, 80f, 83f, "A", TitleA),
        // ── A18 等第門檻（剛好在門檻上 = 拿到該等第）──
        new ScoreCase("【門檻 S】勝利、HP 100、用時 9:15（60 + 30 = 90）", true, 100f, 555f, 75f, 90f, "S", TitleS),
        new ScoreCase("【門檻 A】勝利、HP 80、用時 9:00（48 + 32 = 80）", true, 80f, 540f, 80f, 80f, "A", TitleA),
        new ScoreCase("【門檻 B】勝利、HP 50、用時 8:00（30 + 40 = 70）", true, 50f, 480f, 100f, 70f, "B", TitleB),
        new ScoreCase("【等第 B】勝利、HP 70、用時 9:00（42 + 32 = 74）", true, 70f, 540f, 80f, 74f, "B", TitleB),
        new ScoreCase("【門檻下 D】勝利、HP 65、用時 10:30（39 + 20 = 59）", true, 65f, 630f, 50f, 59f, "D", TitleD),
        // ── A18 總分小數四捨五入 ──
        new ScoreCase("【小數】勝利、HP 83、用時 8:00（89.8 → 90 → S）", true, 83f, 480f, 100f, 90f, "S", TitleS),
        new ScoreCase("【小數 .5】勝利、HP 82.5、用時 8:00（89.5 → 90 → S）", true, 82.5f, 480f, 100f, 90f, "S", TitleS),
        new ScoreCase("【小數】勝利、HP 82.4、用時 8:00（89.44 → 89 → A）", true, 82.4f, 480f, 100f, 89f, "A", TitleA),
        // ── 失敗：用時分 0、總分記 0、D、被菸霧吞沒 ──
        new ScoreCase("失敗、HP 80、用時 5:00（開發者強制結束才會有 HP）", false, 80f, 300f, 0f, 0f, "D", TitleFail),
        new ScoreCase("失敗（HP 歸零）、HP 0、用時 10:00", false, 0f, 600f, 0f, 0f, "D", TitleFail),
    };

    /// <summary>選單：依序跑所有案例，在 Console 印出 PASS／FAIL 與實際計算結果。</summary>
    [MenuItem("Tools/Dev/Run Score Checks")]
    public static void RunScoreChecks()
    {
        int passed = 0;

        for (int i = 0; i < Cases.Length; i++)
        {
            ScoreCase c = Cases[i];
            ScoreResult result = ScoreCalculator.Calculate(c.IsWin, c.Hp, MaxHp, c.ElapsedSeconds, 0f);

            bool timeScoreOk = Mathf.Abs(result.TimeScore - c.ExpectedTimeScore) <= Tolerance;
            bool totalOk = Mathf.Abs(result.TotalScore - c.ExpectedTotal) <= Tolerance;
            bool gradeOk = result.Grade == c.ExpectedGrade;
            bool titleOk = result.Title == c.ExpectedTitle;
            bool clearTimeOk = Mathf.Abs(result.ClearTimeSeconds - c.ElapsedSeconds) <= Tolerance;
            bool ok = timeScoreOk && totalOk && gradeOk && titleOk && clearTimeOk;

            string detail = "血量分 " + result.HpScore.ToString("F2")
                            + "、用時分 " + result.TimeScore.ToString("F2") + "（預期 " + c.ExpectedTimeScore + "）"
                            + "、總分 " + result.TotalScore.ToString("F4") + "（預期 " + c.ExpectedTotal + "）"
                            + "、評級 " + result.Grade + "（預期 " + c.ExpectedGrade + "）"
                            + "、頭銜 " + result.Title + "（預期 " + c.ExpectedTitle + "）"
                            + "、用時 " + result.ClearTimeSeconds.ToString("F1") + "（預期 " + c.ElapsedSeconds + "）";

            if (ok)
            {
                passed++;
                Debug.Log("[ScoreCheck] PASS｜" + c.Name + "｜" + detail);
            }
            else
            {
                Debug.LogError("[ScoreCheck] FAIL｜" + c.Name + "｜" + detail);
            }
        }

        string summary = "[ScoreCheck] 結果：" + passed + " / " + Cases.Length + " 通過";
        if (passed == Cases.Length)
        {
            Debug.Log(summary);
        }
        else
        {
            Debug.LogError(summary);
        }
    }
}

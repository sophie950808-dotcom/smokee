using UnityEngine;

/// <summary>
/// （A18）結算評分的可調數值：權重、用時分規則、等第門檻、頭銜文字。
/// 在 Project 視窗按右鍵 Create → Smokee → Score Settings 建立，拖到 GameManager 的「結算評分」欄位。
/// GameManager 沒有指定時，ScoreCalculator 會用這裡的預設值（= 企劃書 3.0 第 11.4、11.5 節與 DECISIONS）。
/// A20 平衡數值時改這個檔案就好，不用改程式或場景。
/// </summary>
[CreateAssetMenu(fileName = "ScoreSettings", menuName = "Smokee/Score Settings")]
public class ScoreSettings : ScriptableObject
{
    [Header("權重（總分 = 血量分 × 血量權重 + 用時分 × 用時權重）")]
    [Tooltip("血量分的權重（企劃書 60% = 0.6）")]
    [SerializeField] private float _hpWeight = 0.6f;

    [Tooltip("用時分的權重（企劃書 40% = 0.4）。兩個權重加起來應該是 1")]
    [SerializeField] private float _timeWeight = 0.4f;

    [Header("用時分")]
    [Tooltip("用時在這個秒數以內（含）得 100 分（8 分鐘 = 480 秒）")]
    [SerializeField] private float _fullScoreSeconds = 480f;

    [Tooltip("超過滿分時間後，每多幾秒扣一次分（30 秒）。依秒數比例扣，不是整段才扣")]
    [SerializeField] private float _penaltyStepSeconds = 30f;

    [Tooltip("每多「上面的秒數」扣幾分（10 分）")]
    [SerializeField] private float _penaltyPerStep = 10f;

    [Header("等第門檻（總分四捨五入到整數後，大於等於門檻就拿到該等第）")]
    [Tooltip("S 的最低分（90：剛好 90 分是 S）")]
    [SerializeField] private int _gradeSMin = 90;

    [Tooltip("A 的最低分（80）")]
    [SerializeField] private int _gradeAMin = 80;

    [Tooltip("B 的最低分（70）")]
    [SerializeField] private int _gradeBMin = 70;

    [Tooltip("C 的最低分（60）。低於這個分數是 D")]
    [SerializeField] private int _gradeCMin = 60;

    [Header("頭銜（企劃書 11.5 提案，團隊可再修改）")]
    [Tooltip("S 的頭銜")]
    [SerializeField] private string _titleS = "無菸守護者";

    [Tooltip("A 的頭銜")]
    [SerializeField] private string _titleA = "清淨行動派";

    [Tooltip("B 的頭銜")]
    [SerializeField] private string _titleB = "街頭淨化員";

    [Tooltip("C 的頭銜")]
    [SerializeField] private string _titleC = "菸霧見習生";

    [Tooltip("D 的頭銜")]
    [SerializeField] private string _titleD = "還在咳嗽中";

    [Tooltip("失敗時的頭銜（失敗等第固定 D）")]
    [SerializeField] private string _titleFail = "被菸霧吞沒";

    /// <summary>血量分的權重。</summary>
    public float HpWeight => _hpWeight;

    /// <summary>用時分的權重。</summary>
    public float TimeWeight => _timeWeight;

    /// <summary>用時在這個秒數以內（含）得 100 分。</summary>
    public float FullScoreSeconds => _fullScoreSeconds;

    /// <summary>超過滿分時間後，每多幾秒扣一次分。</summary>
    public float PenaltyStepSeconds => _penaltyStepSeconds;

    /// <summary>每多 PenaltyStepSeconds 秒扣幾分。</summary>
    public float PenaltyPerStep => _penaltyPerStep;

    /// <summary>S 的最低分。</summary>
    public int GradeSMin => _gradeSMin;

    /// <summary>A 的最低分。</summary>
    public int GradeAMin => _gradeAMin;

    /// <summary>B 的最低分。</summary>
    public int GradeBMin => _gradeBMin;

    /// <summary>C 的最低分（低於這個是 D）。</summary>
    public int GradeCMin => _gradeCMin;

    /// <summary>
    /// 依等第回傳頭銜。isWin 為 false 時一律回傳失敗頭銜。
    /// grade 是 "S" "A" "B" "C" "D"，其他字串回傳 D 的頭銜。
    /// </summary>
    public string GetTitle(bool isWin, string grade)
    {
        if (!isWin) return _titleFail;
        switch (grade)
        {
            case "S": return _titleS;
            case "A": return _titleA;
            case "B": return _titleB;
            case "C": return _titleC;
            default: return _titleD;
        }
    }

    private void OnValidate()
    {
        _hpWeight = Mathf.Max(0f, _hpWeight);
        _timeWeight = Mathf.Max(0f, _timeWeight);
        _fullScoreSeconds = Mathf.Max(0f, _fullScoreSeconds);
        _penaltyStepSeconds = Mathf.Max(1f, _penaltyStepSeconds);
        _penaltyPerStep = Mathf.Max(0f, _penaltyPerStep);
        _gradeCMin = Mathf.Clamp(_gradeCMin, 0, 100);
        _gradeBMin = Mathf.Clamp(_gradeBMin, _gradeCMin, 100);
        _gradeAMin = Mathf.Clamp(_gradeAMin, _gradeBMin, 100);
        _gradeSMin = Mathf.Clamp(_gradeSMin, _gradeAMin, 100);
        if (Mathf.Abs(_hpWeight + _timeWeight - 1f) > 0.001f)
        {
            Debug.LogWarning("[ScoreSettings] 血量權重 + 用時權重 = " + (_hpWeight + _timeWeight)
                             + "，不是 1，總分可能超過 100 或達不到 100。", this);
        }
    }
}

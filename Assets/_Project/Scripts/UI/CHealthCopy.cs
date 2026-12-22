/// <summary>C15／C17 共用衛教與遊戲提示文案；不改動藥品或遊戲數值。</summary>
public static class CHealthCopy
{
    public const string MedicineSource = "https://health99.hpa.gov.tw/storage/pdf/materials/22630.pdf";
    public const string MedicineSourceTitle = "國民健康署《2024 臺灣臨床戒菸服務指引》";
    public const string GameDisclaimer = "遊戲中的回血、清除煙霧與攻擊效果是遊戲設計，不是真實藥效。";
    public const string Directions = "真實用藥請依醫師、藥師指導及產品說明使用。";
    /// <summary>三種道具的真實用途，順序為貼片、口嚼錠、噴霧。</summary>
    public static readonly string[] ItemEducation = {
        "尼古丁貼片是尼古丁替代療法的一種，透過皮膚吸收尼古丁，協助減輕戒菸時的戒斷不適與吸菸慾望。",
        "尼古丁口嚼錠是尼古丁替代療法的一種，透過口腔黏膜吸收尼古丁，協助減輕戒菸時的戒斷不適與吸菸慾望。",
        "尼古丁戒菸噴霧是尼古丁替代療法的一種，用於緩解戒菸時的吸菸慾望與戒斷不適，並非用來向他人或環境噴灑。"
    };
    /// <summary>對應既有七種 BossHintId，只描述遊戲操作。</summary>
    public static readonly string[] Hints = {
        "先找吸菸者熄菸，大煙怪才不會一直回血！",
        "還有人在抽菸！靠近吸菸者按 E，再依序按出字母！",
        "大煙怪落地了！靠近後按滑鼠左鍵揮拳！",
        "小心菸圈！移動閃避，避免受到傷害！",
        "煙霧區太多！滑鼠滾輪切到口嚼錠，按右鍵清除附近煙霧區！",
        "生命值偏低！滑鼠滾輪切到貼片，按右鍵回復生命值！",
        "吸菸者的菸已熄滅！集中攻擊大煙怪！"
    };
    /// <summary>取得畫面的完整真實用途與階段提醒。</summary>
    public static string AcquiredBody(string education,bool phase3)
        => education + "\n\n" + GameDisclaimer + "\n" + Directions + (phase3 ? "\n此道具將於最終戰使用。" : "");
}

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>C28 製作名單與素材來源；由團隊提供正式姓名、老師與回饋網址。</summary>
[CreateAssetMenu(fileName = "Credits_C28", menuName = "Smokee/Credit Data")]
public sealed class CreditData : ScriptableObject
{
    [Serializable] public sealed class Member
    {
        [Tooltip("團隊提供的正式姓名。")] public string Name;
        [Tooltip("在遊戲中的製作分工。")] public string Role;
    }
    [Header("製作團隊")]
    [Tooltip("遊戲標題。")] public string GameTitle = "菸菸一熄";
    [Tooltip("正式製作名單，不用代號推測姓名。")] public List<Member> Members = new List<Member>();
    [Tooltip("指導老師姓名。")] public string Instructor;
    [Tooltip("助教姓名，與指導老師分開標示；未提供時不顯示。")] public string TeachingAssistant;
    [Header("來源與致謝")]
    [TextArea(6, 18), Tooltip("依團隊素材清單整理的來源及授權說明。")] public string Assets;
    [TextArea(4, 12), Tooltip("衛教資料來源與致謝。")] public string Education;
    [Tooltip("團隊提供的 HTTPS 回饋問卷網址；留空時不顯示按鈕。")] public string SurveyUrl;

    /// <summary>回饋連結必須是完整的 HTTP／HTTPS 網址。</summary>
    public bool HasSurvey => Uri.TryCreate(SurveyUrl, UriKind.Absolute, out Uri uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    /// <summary>取得分頁內容，缺少名單時明確標示待補，不編造人物資料。</summary>
    public string GetPage(int page)
    {
        if (page == 1) {var music=Resources.Load<TextAsset>("UAudio/CREDITS");return (Assets??"")+(music?"\n\n音樂與音效素材\n"+music.text:"");}
        if (page == 2) return Education ?? "";
        var lines = new List<string>();
        foreach (Member member in Members)
            if (member != null && !string.IsNullOrWhiteSpace(member.Name))
                lines.Add("<b><color=#F2C77E>" + member.Name + "</color></b>\n" + member.Role);
        if (lines.Count == 0) lines.Add("製作團隊名單待提供");
        lines.Add("<color=#F2C77E>指導老師</color>\n<b>" + (string.IsNullOrWhiteSpace(Instructor) ? "待提供" : Instructor) + "</b>");
        if (!string.IsNullOrWhiteSpace(TeachingAssistant))
            lines.Add("<color=#F2C77E>助教</color>\n<b>" + TeachingAssistant + "</b>");
        return string.Join("\n\n", lines);
    }
}

/// <summary>故事顯示姓名；只替換角色稱呼，不修改故事狀態或事件編號。</summary>
public static class UStoryNames
{
    /// <summary>依團隊指定的正式名字顯示角色。</summary>
    public static string Display(string speaker)
    {if(speaker=="老奶奶"&&PhaseManager.Instance&&PhaseManager.Instance.CurrentPhase!=GamePhase.Phase2)return speaker;switch(speaker??""){case "小男孩":case "男孩":case "兒子":return "小明";case "女孩":case "小女孩":return "小梅";case "奶奶":case "阿嬤":case "老奶奶":return "胡奶奶";case "爺爺":case "阿公":return "堂爺爺";default:return speaker??"";}}
}

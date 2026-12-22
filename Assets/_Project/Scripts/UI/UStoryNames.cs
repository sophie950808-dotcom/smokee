/// <summary>故事顯示姓名；只替換角色稱呼，不修改故事狀態或事件編號。</summary>
public static class UStoryNames
{
    /// <summary>依團隊指定的正式名字顯示角色。</summary>
    public static string Display(string speaker)
    {if(speaker=="老奶奶"&&PhaseManager.Instance&&PhaseManager.Instance.CurrentPhase!=GamePhase.Phase2)return speaker;switch(FriendNames(speaker)){case "小男孩":case "男孩":case "兒子":return "小明";case "女孩":case "小女孩":return "小梅";case "奶奶":case "阿嬤":case "老奶奶":return "胡奶奶";case "爺爺":case "阿公":return "堂爺爺";default:return FriendNames(speaker);}}
    /// <summary>故事二朋友改名；保留舊稱呼作為資料與動態台詞的相容別名。</summary>
    public static string FriendNames(string text)
    {
        string value=text??"";
        foreach(string alias in new[]{"朋友 A","朋友　A","朋友Ａ","朋友A","朋友a","朋友甲"})value=value.Replace(alias,"阿柔");
        foreach(string alias in new[]{"朋友 B","朋友　B","朋友Ｂ","朋友B","朋友b","朋友乙"})value=value.Replace(alias,"小薇");
        return value;
    }
}

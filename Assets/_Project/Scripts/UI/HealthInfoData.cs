using System;
using UnityEngine;
/// <summary>C17 衛教內文與逐頁來源；和遊戲道具效果分開管理。</summary>
[CreateAssetMenu(menuName="Smokee/Health Information",fileName="HealthInfo_C17")]
public sealed class HealthInfoData : ScriptableObject
{
    [Serializable] public sealed class Page
    {
        [Tooltip("頁面標題。")] public string Title;
        [TextArea(5,14),Tooltip("衛教內文。")] public string Body;
        [Tooltip("國民健康署原始資料網址。")] public string SourceUrl;
        [Tooltip("來源顯示名稱。")] public string SourceTitle;
    }
    [Tooltip("衛教分頁。")] public Page[] Pages = Array.Empty<Page>();
}

using UnityEngine;
/// <summary>動態提示的版型。</summary>
public enum HintStyle { TopBanner, Short, CenterBubble, CenterAlert }
/// <summary>一種 BOSS 提示的顯示資料；觸發與冷卻仍由 A 管理。</summary>
[CreateAssetMenu(menuName="菸菸一熄/3.0/動態提示")]
public sealed class DynamicHintData : ScriptableObject
{
    [Tooltip("對應 A 的提示種類。") ] public BossHintId Id;
    [TextArea,Tooltip("顯示文字。") ] public string Text;
    [Tooltip("提示版型。") ] public HintStyle Style;
    [Min(.1f),Tooltip("顯示秒數。") ] public float Seconds=2;
    [Range(0,3),Tooltip("閃光格子；0 不閃。") ] public int FlashSlot;
}

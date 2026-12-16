using TMPro;
using UnityEngine;
/// <summary>全遊戲共用 Cubic 字型來源；不改變字級、版面或遊戲資料。</summary>
[CreateAssetMenu(menuName="Smokee/Cubic Font Theme",fileName="CubicFontTheme")]
public sealed class CubicFontTheme : ScriptableObject
{
    [Tooltip("所有 TMP 文字使用的主字型；缺字沿用該資產的備援。")] public TMP_FontAsset PrimaryFont;
    [Tooltip("舊版 Unity UI Text 使用的 Cubic 原始字型。")] public Font LegacyFont;
}

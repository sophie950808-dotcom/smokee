using System.Collections.Generic;
using UnityEngine;
/// <summary>系統旁白的呈現位置。</summary>
public enum NarrationStyle { FullScreen, Subtitle }
/// <summary>可編輯旁白與字幕資料。</summary>
[CreateAssetMenu(menuName="菸菸一熄/3.0/旁白")]
public sealed class NarrationData : ScriptableObject
{
    [TextArea, Tooltip("依序播放的文字。")]
    public List<string> Lines = new List<string>();
    [Tooltip("序章字卡或字幕。")]
    public NarrationStyle Style;
    [Min(0), Tooltip("每行秒數；0 表示點擊推進。")]
    public float SecondsPerLine;
}

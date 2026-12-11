using System;
using System.Collections.Generic;
using UnityEngine;
/// <summary>虛構故事的就診紀錄；不包含真實個資。</summary>
[CreateAssetMenu(menuName="菸菸一熄/3.0/虛構就診紀錄")]
public sealed class MedicalRecordData : ScriptableObject
{
    [Serializable] public sealed class Entry
    {
        [Tooltip("虛構日期。") ] public string Date;
        [TextArea, Tooltip("劇情中的症狀。") ] public string Symptoms;
        [TextArea, Tooltip("劇情中的醫生建議。") ] public string Advice;
    }
    [Tooltip("虛構劇情資料。")]
    public List<Entry> Entries=new List<Entry>();
}

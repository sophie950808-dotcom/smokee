using System;
using System.Collections.Generic;
using UnityEngine;
/// <summary>依企劃書分段的正式台詞與選項，供 B 整合時引用。</summary>
[CreateAssetMenu(menuName="菸菸一熄/3.0/劇情台詞索引")]
public sealed class C25DialogueCatalog : ScriptableObject
{
    [Serializable] public sealed class Segment
    {
        [Tooltip("企劃書章節與段落識別。") ] public string Id;
        [Tooltip("依出現順序的台詞，含選項回應。") ] public DialogueData Dialogue;
        [Tooltip("原文中的選項文字，依出現順序。") ] public List<string> Options=new List<string>();
    }
    [Tooltip("章節台詞索引。") ] public List<Segment> Segments=new List<Segment>();
    [TextArea,Tooltip("來源與尚待整合的差異。") ] public string SourceNotes;
}

using System;
using System.Collections.Generic;
using UnityEngine;
/// <summary>各配樂與音效的實測音量補償，沒有遊戲狀態。</summary>
public sealed class UAudioMixProfile:ScriptableObject
{
    [Serializable]public sealed class Entry{public string Name;public float Gain=1,Rms,Peak;}
    public List<Entry> Tracks=new List<Entry>();
    /// <summary>讀取曲目補償倍率。</summary>
    public float Gain(string name){var track=Tracks.Find(t=>t.Name==name);return track!=null?track.Gain:1;}
}

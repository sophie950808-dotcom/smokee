using System;
using System.Collections.Generic;
using UnityEngine;
/// <summary>由專案角色正面擷取的頭像；說話者不明時不顯示灰色佔位圖。</summary>
public sealed class UArtPortraitCatalog:ScriptableObject
{
    [Serializable] public sealed class Entry {public string Key;public Sprite Face;}
    public List<Entry> Faces=new List<Entry>();
    private static UArtPortraitCatalog _catalog;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset(){_catalog=null;}
    /// <summary>依說話者與階段找出角色；原台詞自帶的頭像由對話播放器優先使用。</summary>
    public static Sprite Resolve(string speaker)
    {
        if(!_catalog)_catalog=Resources.Load<UArtPortraitCatalog>("UArtPortraitCatalog");if(!_catalog||string.IsNullOrWhiteSpace(speaker))return null;
        string name=speaker.Trim().Replace(" ","");bool story=PhaseManager.Instance&&PhaseManager.Instance.CurrentPhase==GamePhase.Phase2;
        string key=name=="玩家"||name=="你"?"player":name=="朋友"?(story?"friend-a":"opening-friend"):name=="阿柔"||name=="朋友A"||name=="朋友Ａ"||name=="朋友a"?"friend-a":name=="小薇"||name=="朋友B"||name=="朋友Ｂ"||name=="朋友b"?"friend-b":name=="爸爸"||name=="父親"?"father":name=="小明"||name=="小男孩"||name=="男孩"||name=="兒子"?"boy":name=="小梅"||name=="女孩"||name=="小女孩"?"girl":name=="堂爺爺"||name=="阿公"||name=="爺爺"?"grandpa":name=="胡奶奶"||name=="奶奶"||name=="阿嬤"||name=="老奶奶"&&story?"grandma":"passerby-"+name;
        var entry=_catalog.Faces.Find(e=>e.Key==key&&e.Face);return entry!=null?entry.Face:null;
    }
}

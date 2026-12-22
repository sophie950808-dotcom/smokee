using UnityEngine;
using System.Collections.Generic;
/// <summary>短音效以有效音段均方根與峰值補償，保留呼叫端的情境音量。</summary>
public static class USoundBalance
{
    private static readonly Dictionary<AudioClip,float> Gains=new Dictionary<AudioClip,float>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()=>Gains.Clear();
    /// <summary>取得一次計算後快取的音量補償；無法讀取的串流素材保持原音量。</summary>
    public static float Gain(AudioClip clip)
    {
        if(!clip)return 1;
        if(Gains.TryGetValue(clip,out float gain))return gain;
        if(clip.loadState!=AudioDataLoadState.Loaded||clip.loadType==AudioClipLoadType.Streaming)return 1;
        var data=new float[1024*clip.channels];double energy=0;long count=0;float peak=0;
        for(int offset=0;offset<clip.samples;offset+=1024)
        {
            if(!clip.GetData(data,offset)){Gains[clip]=1;return 1;}
            int valid=Mathf.Min(1024,clip.samples-offset)*clip.channels;
            double block=0;for(int i=0;i<valid;i++){float a=Mathf.Abs(data[i]);peak=Mathf.Max(peak,a);block+=a*a;}
            // 排除長靜音尾巴，避免將安靜的音檔錯誤大幅放大。
            if(block/valid>.000025){energy+=block;count+=valid;}
        }
        float rms=count>0?Mathf.Sqrt((float)(energy/count)):0;
        gain=rms>.0001f?Mathf.Min(Mathf.Clamp(.12f/rms,.3f,3f),.72f/Mathf.Max(.001f,peak)):1;
        Gains[clip]=gain;return gain;
    }
}

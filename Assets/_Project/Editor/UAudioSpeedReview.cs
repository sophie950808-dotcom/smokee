#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.Reflection;
using System.Diagnostics;
using System.Text;
/// <summary>唯讀量測實際音樂播放速度，不改音量、音高或裝置。</summary>
public static class UAudioSpeedReview
{
    private static AudioSource _source;
    private static Stopwatch _watch;
    private static int _sample;
    private static double _dsp;
    private static string _clip;
    [MenuItem("Smokee/U 美術/25 量測背景音樂速度")]
    public static void Start()
    {
        if(!Application.isPlaying){UnityEngine.Debug.LogWarning("請先在主選單 Play 再量測音樂速度。");return;}
        var stage=Object.FindFirstObjectByType<UStageAudio>();
        if(!stage){UnityEngine.Debug.LogWarning("找不到配樂播放器");return;}
        var sources=(AudioSource[])typeof(UStageAudio).GetField("_music",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(stage);
        _source=null;foreach(var src in sources)if(src&&src.isPlaying&&src.clip&&(!_source||src.volume>_source.volume))_source=src;
        if(!_source){UnityEngine.Debug.LogWarning("目前沒有正在播放的音樂");return;}
        _sample=_source.timeSamples;_dsp=AudioSettings.dspTime;_clip=_source.clip.name;_watch=Stopwatch.StartNew();
        EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        var cfg=AudioSettings.GetConfiguration();
        UnityEngine.Debug.Log($"AUDIO_SPEED_START clip={_clip} pitch={_source.pitch:F3} spatial={_source.spatialBlend} doppler={_source.dopplerLevel} clipHz={_source.clip.frequency} outputHz={cfg.sampleRate} buffer={cfg.dspBufferSize} timeScale={Time.timeScale}");
    }
    private static void Tick()
    {
        if(!Application.isPlaying||!_source||!_source.clip||_source.clip.name!=_clip){EditorApplication.update-=Tick;UnityEngine.Debug.LogWarning("AUDIO_SPEED_CANCEL: 播放或曲目已變更。");return;}
        if(_watch.Elapsed.TotalSeconds<8)return;
        EditorApplication.update-=Tick;
        int delta=_source.timeSamples-_sample;if(delta<0)delta+=_source.clip.samples;
        double wall=_watch.Elapsed.TotalSeconds,audio=(double)delta/_source.clip.frequency,dsp=AudioSettings.dspTime-_dsp;
        UnityEngine.Debug.Log($"AUDIO_SPEED_RESULT clip={_clip} wall={wall:F3}s clipAdvanced={audio:F3}s ratio={audio/wall:F3} dspAdvanced={dsp:F3}s pitch={_source.pitch:F3}");
    }
}
#endif

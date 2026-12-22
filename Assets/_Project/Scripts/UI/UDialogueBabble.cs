using System.Collections;
using System.Collections.Generic;
using Babble;
using UnityEngine;

/// <summary>正式對話的柔和角色聲；不改文字或翻頁操作，不用於環境氣泡。</summary>
[DisallowMultipleComponent]
public sealed class UDialogueBabble : MonoBehaviour
{
    private readonly Dictionary<string, BabbleVoice> _voices = new Dictionary<string, BabbleVoice>();
    private AudioSource[] _sources;
    private Coroutine _routine;
    private int _next;
    private bool _paused;

    /// <summary>在正式對話的擁有者上取得唯一播放器。</summary>
    public static UDialogueBabble Attach(GameObject owner)
    {
        var voice = owner.GetComponent<UDialogueBabble>();
        return voice ? voice : owner.AddComponent<UDialogueBabble>();
    }

    /// <summary>開始一句人物台詞；空姓名與旁白不發聲。</summary>
    public void Play(string speaker, string text)
    {
        Stop();
        if (!Application.isPlaying || !isActiveAndEnabled || string.IsNullOrWhiteSpace(speaker) || string.IsNullOrWhiteSpace(text)) return;
        string key = CanonicalSpeaker(speaker);
        if (key == "旁白" || key == "系統" || key == "無煙城市") return;
        EnsureSources();
        _routine = StartCoroutine(Speak(VoiceFor(key), BabbleText.StripTags(text)));
    }

    /// <summary>立刻停止本句以及尚未消失的尾音。</summary>
    public void Stop()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        if (_sources != null) foreach (var source in _sources) if (source) source.Stop();
        _paused = false;
    }

    private static string CanonicalSpeaker(string speaker)
    {
        switch (speaker.Trim())
        {
            case "你": case "玩家": case "主角": return "主角";
            case "男孩": case "小男孩": case "兒子": return "小明";
            case "女孩": case "小女孩": return "小梅";
            case "奶奶": case "阿嬤": case "老奶奶": return "胡奶奶";
            case "爺爺": case "阿公": return "堂爺爺";
            case "父親": return "爸爸";
            case "阿柔": case "朋友A": case "朋友Ａ": case "朋友甲": return "朋友 A";
            case "小薇": case "朋友B": case "朋友Ｂ": case "朋友乙": return "朋友 B";
            default: return speaker.Trim();
        }
    }

    private BabbleVoice VoiceFor(string key)
    {
        if (_voices.TryGetValue(key, out var voice)) return voice;
        voice = ScriptableObject.CreateInstance<BabbleVoice>();
        voice.name = "Dialogue_" + key;
        voice.hideFlags = HideFlags.DontSave;
        voice.wave = BabbleWave.Triangle;
        voice.muffle = .58f;
        voice.length = .065f;
        voice.glide = -2f;
        voice.volume = .28f;
        voice.lettersPerBlip = 2;
        voice.pitchMode = BabblePitchMode.PerLetter;
        voice.pitchVariation = 1.5f;
        switch (key)
        {
            case "小明": voice.pitch = 690; break;
            case "小梅": voice.pitch = 790; break;
            case "小朋友": voice.pitch = 740; break;
            case "胡奶奶": voice.pitch = 310; voice.vibrato = .35f; break;
            case "堂爺爺": voice.pitch = 205; voice.vibrato = .4f; break;
            case "爸爸": voice.pitch = 270; break;
            case "媽媽": voice.pitch = 430; break;
            case "主角": voice.pitch = 380; break;
            case "朋友": case "朋友 A": voice.pitch = 470; break;
            case "朋友 B": voice.pitch = 340; break;
            case "大煙怪 BOSS": voice.pitch = 130; voice.length = .085f; voice.lettersPerBlip = 3; break;
            default:
                uint hash = 2166136261;
                foreach (char c in key) hash = unchecked((hash ^ c) * 16777619);
                voice.pitch = 320 + hash % 170;
                break;
        }
        _voices.Add(key, voice);
        return voice;
    }

    private bool IsPaused => Time.timeScale <= 0 || (GameManager.Instance && GameManager.Instance.State == GameState.Paused);

    private IEnumerator Speak(BabbleVoice voice, string text)
    {
        int letters = 0;
        // 先讓對話框顯示；也避免同步完成的 coroutine 留下失效參考。
        yield return null;
        foreach (char c in text)
        {
            while (IsPaused) yield return null;
            if (BabbleText.Speaks(c) && letters++ % voice.lettersPerBlip == 0)
            {
                var source = _sources[_next++ % _sources.Length];
                source.volume = GameSettings.SoundEffectsVolume;
                source.pitch = voice.PitchFor(c);
                source.PlayOneShot(voice.GetClip(), voice.volume);
            }
            float wait = BabbleText.Weight(c) / 27f;
            while (wait > 0)
            {
                yield return null;
                if (!IsPaused) wait -= Time.deltaTime;
            }
        }
        _routine = null;
    }

    private void EnsureSources()
    {
        if (_sources != null) return;
        _sources = new AudioSource[3];
        for (int i = 0; i < _sources.Length; i++)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.volume = GameSettings.SoundEffectsVolume;
            _sources[i] = source;
        }
    }

    private void Update()
    {
        if (_sources == null) return;
        bool paused = IsPaused;
        foreach (var source in _sources)
        {
            source.volume = GameSettings.SoundEffectsVolume;
            if (paused && !_paused) source.Pause();
            else if (!paused && _paused) source.UnPause();
        }
        _paused = paused;
    }

    private void OnDisable() => Stop();
    private void OnDestroy()
    {
        foreach (var voice in _voices.Values)
        {
            Destroy(voice.GetClip());
            Destroy(voice);
        }
    }
}

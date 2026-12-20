using System;
using UnityEngine;

/// <summary>
/// （3.0）玩家設定（static class），用 PlayerPrefs 存檔，關掉遊戲再開也會保留。
/// C 的設定介面（C29）讀寫這裡；A 的 CameraShake 讀 CameraShakeIntensity。
/// 規格見 docs/INTERFACES.md 第 27 節。
/// </summary>
public static class GameSettings
{
    private const string CameraShakeKey = "Settings.CameraShakeIntensity";
    private const string MasterVolumeKey = "Settings.MasterVolume";

    /// <summary>任何設定改變時觸發。</summary>
    public static event Action OnSettingsChanged;

    /// <summary>鏡頭震動強度 0–1（0 = 關閉），預設 1。</summary>
    public static float CameraShakeIntensity
    {
        get => PlayerPrefs.GetFloat(CameraShakeKey, 1f);
        set
        {
            PlayerPrefs.SetFloat(CameraShakeKey, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }
    }

    /// <summary>主音量 0–1，預設 1。設定時會同時套用到 AudioListener.volume。</summary>
    public static float MasterVolume
    {
        get => PlayerPrefs.GetFloat(MasterVolumeKey, 1f);
        set
        {
            float volume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MasterVolumeKey, volume);
            PlayerPrefs.Save();
            AudioListener.volume = volume;
            OnSettingsChanged?.Invoke();
        }
    }

    /// <summary>背景音樂音量 0–1，與主音量相乘，預設 1。</summary>
    public static float MusicVolume
    {
        get=>PlayerPrefs.GetFloat("Settings.MusicVolume",1f);
        set{PlayerPrefs.SetFloat("Settings.MusicVolume",Mathf.Clamp01(value));PlayerPrefs.Save();OnSettingsChanged?.Invoke();}
    }
    /// <summary>音效與劇情聲音音量 0–1，與主音量相乘，預設 1。</summary>
    public static float SoundEffectsVolume
    {
        get=>PlayerPrefs.GetFloat("Settings.SoundEffectsVolume",1f);
        set{PlayerPrefs.SetFloat("Settings.SoundEffectsVolume",Mathf.Clamp01(value));PlayerPrefs.Save();OnSettingsChanged?.Invoke();}
    }
    /// <summary>每次進入 Play 時清掉監聽者，並把存檔的主音量套用到 AudioListener。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        OnSettingsChanged = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplySavedVolume()
    {
        AudioListener.volume = MasterVolume;
    }
}

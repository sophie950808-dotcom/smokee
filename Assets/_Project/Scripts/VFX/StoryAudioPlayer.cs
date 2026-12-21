using UnityEngine;

/// <summary>
/// SND02 劇情音效播放器（咳嗽、AI 短劇、老奶奶自製旋律哼歌、車庫門、傳送）。
/// 使用 Unity AudioSource，主音量由 AudioListener 控制，劇情音效另乘 GameSettings.SoundEffectsVolume。
/// 支援在 Inspector 直接替換任何 .wav / .ogg / .mp3 音效檔。
/// </summary>
public class StoryAudioPlayer : MonoBehaviour
{
    public static StoryAudioPlayer Instance { get; private set; }

    [Header("SND02 劇情音效檔（Assets/_Project/Audio/Story/）")]
    [SerializeField] private AudioClip _coughClip;
    [SerializeField] private AudioClip _aiDramaClip;
    [SerializeField] private AudioClip _grandmaHumClip;
    [SerializeField] private AudioClip _garageDoorClip;
    [SerializeField] private AudioClip _teleportClip;

    [Header("各音效音量微調")]
    [Range(0f, 1f)] [SerializeField] private float _sfxVolume = 0.85f;
    [Range(0f, 1f)] [SerializeField] private float _aiDramaMaxVolume = 0.75f;
    [Range(0f, 1f)] [SerializeField] private float _grandmaHumVolume = 0.75f;

    private AudioSource _oneShotSource;
    private AudioSource _aiDramaSource;
    private AudioSource _humSource;
    private UAudioMixProfile _mix;
    private float _phoneLevel,_phoneMixVolume,_lastCough=-10;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            enabled = false;
            return;
        }
        Instance = this;

        _mix=Resources.Load<UAudioMixProfile>("UAudioMixProfile");
        _coughClip=Resources.Load<AudioClip>("UAudio/grandma-cough")??_coughClip;_aiDramaClip=Resources.Load<AudioClip>("UAudio/phone-drama")??_aiDramaClip;_aiDramaMaxVolume=.55f;_grandmaHumVolume=.42f;
        _oneShotSource = CreateSource("StorySFX_OneShot", loop: false);
        _aiDramaSource = CreateSource("StorySFX_AiDrama", loop: true);
        _humSource = CreateSource("StorySFX_GrandmaHum", loop: false);
        ApplySoundVolume();
    }

    private void OnEnable(){GameSettings.OnSettingsChanged+=ApplySoundVolume;}

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>播放咳嗽音效，沿用短暫防重複間隔。</summary>
    public void PlayCough()
    {
        if (_coughClip != null && _oneShotSource != null && Time.unscaledTime-_lastCough>.85f)
        {
            _lastCough=Time.unscaledTime;_oneShotSource.PlayOneShot(_coughClip,_sfxVolume*USoundBalance.Gain(_coughClip));
        }
    }

    /// <summary>播放車庫門音效。</summary>
    public void PlayGarageDoor()
    {
        if (_garageDoorClip != null && _oneShotSource != null)
        {
            _oneShotSource.PlayOneShot(_garageDoorClip, _sfxVolume*USoundBalance.Gain(_garageDoorClip));
        }
    }

    /// <summary>播放傳送音效。</summary>
    public void PlayTeleport()
    {
        if (_teleportClip != null && _oneShotSource != null)
        {
            _oneShotSource.PlayOneShot(_teleportClip, _sfxVolume * 0.85f * USoundBalance.Gain(_teleportClip));
        }
    }

    /// <summary>開始手機音訊；normalizedVolume 仍代表劇情中的手機音量。</summary>
    public void StartAiDrama(float normalizedVolume = 1f)
    {
        if (_aiDramaClip == null || _aiDramaSource == null) return;
        _aiDramaSource.clip = _aiDramaClip;
        _phoneLevel=Mathf.Clamp01(normalizedVolume);_phoneMixVolume = _phoneLevel * _aiDramaMaxVolume * USoundBalance.Gain(_aiDramaClip);
        ApplySoundVolume();
        if (!_aiDramaSource.isPlaying) _aiDramaSource.Play();
    }

    /// <summary>設定手機自身音量，與玩家的音效設定各自相乘一次。</summary>
    public void SetAiDramaVolume(float normalizedVolume)
    {
        if (_aiDramaSource == null) return;
        float v = Mathf.Clamp01(normalizedVolume);_phoneLevel=v;
        _phoneMixVolume = v * _aiDramaMaxVolume * USoundBalance.Gain(_aiDramaClip);
        ApplySoundVolume();
        if (v <= 0.001f && _aiDramaSource.isPlaying)
        {
            _aiDramaSource.Stop();
        }
    }

    /// <summary>結束手機音訊。</summary>
    public void StopAiDrama()
    {
        _phoneLevel=0;
        if (_aiDramaSource != null && _aiDramaSource.isPlaying)
        {
            _aiDramaSource.Stop();
        }
    }

    /// <summary>播放奶奶原本的自製哼唱旋律。</summary>
    public void PlayGrandmaHum()
    {
        if (_grandmaHumClip == null || _humSource == null) return;
        _humSource.clip = _grandmaHumClip;
        ApplySoundVolume();
        _humSource.Play();
    }

    /// <summary>結束奶奶哼唱。</summary>
    public void StopGrandmaHum()
    {
        if (_humSource != null && _humSource.isPlaying)
        {
            _humSource.Stop();
        }
    }

    private void Update()
    {
        if(_aiDramaSource&&_aiDramaSource.isPlaying)
        {
            float dialogue=DialogueUI.Instance&&DialogueUI.Instance.IsShowing?.5f:1f;
            float gain=_mix&&_aiDramaClip?_mix.Gain(_aiDramaClip.name):1;
            _phoneMixVolume=Mathf.MoveTowards(_phoneMixVolume,_phoneLevel*_aiDramaMaxVolume*gain*dialogue,Time.unscaledDeltaTime*.8f);
            _aiDramaSource.volume=Mathf.Clamp01(_phoneMixVolume*GameSettings.SoundEffectsVolume);
        }
    }
    // 音效設定只影響輸出，保留手機小遊戲的 normalizedVolume 與對話壓低的基準值。
    private void ApplySoundVolume()
    {
        float level=GameSettings.SoundEffectsVolume;
        if(_oneShotSource)_oneShotSource.volume=level;
        if(_aiDramaSource)_aiDramaSource.volume=Mathf.Clamp01(_phoneMixVolume*level);
        if(_humSource)_humSource.volume=Mathf.Clamp01(_grandmaHumVolume*level*USoundBalance.Gain(_grandmaHumClip));
    }
    private void OnDisable(){GameSettings.OnSettingsChanged-=ApplySoundVolume;StopAiDrama();StopGrandmaHum();}
    private AudioSource CreateSource(string childName, bool loop)
    {
        GameObject go = new GameObject(childName);
        go.transform.SetParent(transform, false);
        AudioSource src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        src.spatialBlend = 0f; // 2D 劇情音效，清晰不受距離衰減
        return src;
    }
}

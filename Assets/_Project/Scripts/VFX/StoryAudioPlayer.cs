using UnityEngine;

/// <summary>
/// SND02 劇情音效播放器（咳嗽、AI 短劇、老奶奶自製旋律哼歌、車庫門、傳送）。
/// 使用 Unity AudioSource，自動跟隨 A 的 GameSettings.MasterVolume（AudioListener.volume）。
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
    private float _phoneLevel,_lastCough=-10;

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
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void PlayCough()
    {
        if (_coughClip != null && _oneShotSource != null && Time.unscaledTime-_lastCough>.85f)
        {
            _lastCough=Time.unscaledTime;_oneShotSource.PlayOneShot(_coughClip,_sfxVolume*(_mix?_mix.Gain(_coughClip.name):1));
        }
    }

    public void PlayGarageDoor()
    {
        if (_garageDoorClip != null && _oneShotSource != null)
        {
            _oneShotSource.PlayOneShot(_garageDoorClip, _sfxVolume);
        }
    }

    public void PlayTeleport()
    {
        if (_teleportClip != null && _oneShotSource != null)
        {
            _oneShotSource.PlayOneShot(_teleportClip, _sfxVolume * 0.85f);
        }
    }

    public void StartAiDrama(float normalizedVolume = 1f)
    {
        if (_aiDramaClip == null || _aiDramaSource == null) return;
        _aiDramaSource.clip = _aiDramaClip;
        _phoneLevel=Mathf.Clamp01(normalizedVolume);_aiDramaSource.volume = _phoneLevel * _aiDramaMaxVolume * (_mix?_mix.Gain(_aiDramaClip.name):1);
        if (!_aiDramaSource.isPlaying) _aiDramaSource.Play();
    }

    public void SetAiDramaVolume(float normalizedVolume)
    {
        if (_aiDramaSource == null) return;
        float v = Mathf.Clamp01(normalizedVolume);_phoneLevel=v;
        _aiDramaSource.volume = v * _aiDramaMaxVolume * (_mix&&_aiDramaClip?_mix.Gain(_aiDramaClip.name):1);
        if (v <= 0.001f && _aiDramaSource.isPlaying)
        {
            _aiDramaSource.Stop();
        }
    }

    public void StopAiDrama()
    {
        _phoneLevel=0;
        if (_aiDramaSource != null && _aiDramaSource.isPlaying)
        {
            _aiDramaSource.Stop();
        }
    }

    public void PlayGrandmaHum()
    {
        if (_grandmaHumClip == null || _humSource == null) return;
        _humSource.clip = _grandmaHumClip;
        _humSource.volume = _grandmaHumVolume;
        _humSource.Play();
    }

    public void StopGrandmaHum()
    {
        if (_humSource != null && _humSource.isPlaying)
        {
            _humSource.Stop();
        }
    }

    private void Update(){if(_aiDramaSource&&_aiDramaSource.isPlaying){float dialogue=DialogueUI.Instance&&DialogueUI.Instance.IsShowing?.5f:1f;float gain=_mix&&_aiDramaClip?_mix.Gain(_aiDramaClip.name):1;_aiDramaSource.volume=Mathf.MoveTowards(_aiDramaSource.volume,_phoneLevel*_aiDramaMaxVolume*gain*dialogue,Time.unscaledDeltaTime*.8f);}}
    private void OnDisable(){StopAiDrama();StopGrandmaHum();}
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

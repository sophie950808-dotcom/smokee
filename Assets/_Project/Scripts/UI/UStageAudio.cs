using UnityEngine;
using UnityEngine.SceneManagement;
/// <summary>階段配樂、過場與提示音效；遊戲狀態仍讀原有核心。</summary>
public sealed class UStageAudio:MonoBehaviour
{
    private static UStageAudio _instance;
    private AudioSource[] _music;
    private AudioSource _effects;
    private UAudioMixProfile _mix;
    private int _active,_punchIndex,_scene=-1;
    private string _key,_mood;
    private float _check,_duck,_pendingLose;
    private PlayerAttack _attack;
    private GameManager _manager;
    private bool _ended;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]private static void Reset(){_instance=null;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]private static void Install(){if(_instance)return;_instance=new GameObject("UStageAudio").AddComponent<UStageAudio>();DontDestroyOnLoad(_instance.gameObject);}
    private void Awake(){_mix=Resources.Load<UAudioMixProfile>("UAudioMixProfile");_music=new AudioSource[2];for(int i=0;i<2;i++){_music[i]=gameObject.AddComponent<AudioSource>();_music[i].playOnAwake=false;_music[i].loop=true;_music[i].volume=0;}_effects=gameObject.AddComponent<AudioSource>();_effects.playOnAwake=false;}
    private string Select()
    {
        if(!string.IsNullOrEmpty(_mood))return _mood;
        if(SceneManager.GetActiveScene().name=="MainMenu")return "Carefree";
        if(GameManager.Instance&&GameManager.Instance.State==GameState.Ended)return GameManager.Instance.LastResult.IsWin?"Long Road Ahead":"Comfortable Mystery";
        var p=PhaseManager.Instance;if(!p)return "Carefree";
        switch(p.CurrentPhase){case GamePhase.Phase3:return "Volatile Reaction";case GamePhase.Ending:return "Long Road Ahead";case GamePhase.Phase2:if(!p.IsEventInProgress)return "Local Forecast";return p.CurrentEventIndex==0?"Life of Riley":p.CurrentEventIndex==1?"Comfortable Mystery":"Last Kiss Goodnight";case GamePhase.Phase1:case GamePhase.Tutorial:return "Local Forecast";default:return "Carefree";}
    }
    private void OnEnable(){GameSettings.OnSettingsChanged+=ApplyChannelVolumes;}
    private void OnDisable(){GameSettings.OnSettingsChanged-=ApplyChannelVolumes;}
    private void ApplyChannelVolumes(){if(_effects)_effects.volume=GameSettings.SoundEffectsVolume;if(_music!=null)foreach(var music in _music)if(music&&!music.isPlaying)music.volume=0;}
    private void Update()
    {
        ApplyChannelVolumes();
        int scene=SceneManager.GetActiveScene().handle;if(_scene!=scene){_scene=scene;_mood=null;_pendingLose=0;_duck=0;}
        _duck=Mathf.Max(0,_duck-Time.unscaledDeltaTime);
        if(_pendingLose>0){_pendingLose-=Time.unscaledDeltaTime;if(_pendingLose<=0)Cue("failure",.7f);}
        _check-=Time.unscaledDeltaTime;if(_check<=0){_check=.2f;Bind();string key=Select();if(key!=_key){var clip=Resources.Load<AudioClip>("UAudio/"+key);if(clip){_key=key;_active=1-_active;_music[_active].clip=clip;_music[_active].volume=0;_music[_active].Play();}}}
        bool quiet=(DialogueUI.Instance&&DialogueUI.Instance.IsShowing)||(GameManager.Instance&&GameManager.Instance.State==GameState.Paused);float level=.23f*(_duck>0?.65f:quiet?.85f:1f);
        for(int i=0;i<2;i++){float gain=_mix&&_music[i].clip?_mix.Gain(_music[i].clip.name):1;float target=i==_active?Mathf.Clamp01(level*gain*GameSettings.MusicVolume):0;_music[i].volume=GameSettings.MusicVolume<=0?0:Mathf.MoveTowards(_music[i].volume,target,Time.unscaledDeltaTime*.28f);if(i!=_active&&_music[i].volume<=0&&_music[i].isPlaying)_music[i].Stop();}
    }
    private void Bind()
    {
        var attack=FindFirstObjectByType<PlayerAttack>();if(attack!=_attack){if(_attack)_attack.OnHitResolved-=Hit;_attack=attack;if(_attack)_attack.OnHitResolved+=Hit;}
        var manager=GameManager.Instance;if(manager!=_manager){if(_manager)_manager.OnGameEnded-=Ended;_manager=manager;_ended=false;if(_manager)_manager.OnGameEnded+=Ended;}
        if(_manager&&_manager.State==GameState.Ended&&!_ended)Ended(_manager.LastResult);
    }
    private void Ended(ScoreResult result){if(_ended)return;_ended=true;_mood=null;Cue(result.IsWin?"victory":"failure",.75f);}
    private void Hit(HitInfo hit){if(!hit.Blocked&&hit.Source==DamageSource.PlayerMelee&&hit.Target is SmokeMonster)Cue("punch-"+(_punchIndex++%2),.6f);BossHit(hit);}
    // 【A 新增，2026-12-17】BOSS 打擊音效：拳頭打中播 punch（比菸怪大聲），噴霧打中播輕一點的 punch；被擋下不播
    private float _bossSprayCooldown;
    private void BossHit(HitInfo hit){if(hit.Blocked||hit.TargetComponent==null||hit.TargetComponent.GetComponentInParent<BossHealth>()==null)return;if(hit.Source==DamageSource.PlayerMelee)Cue("punch-"+(_punchIndex++%2),.85f);else if(hit.Source==DamageSource.Spray&&Time.unscaledTime>=_bossSprayCooldown){_bossSprayCooldown=Time.unscaledTime+.25f;Cue("punch-"+(_punchIndex++%2),.4f);}}
    private void OnDestroy(){if(_attack)_attack.OnHitResolved-=Hit;if(_manager)_manager.OnGameEnded-=Ended;if(_instance==this)_instance=null;}
    /// <summary>配樂暫時換成指定情緒；傳空字串恢復階段音樂。</summary>
    public static void Mood(string track){if(!Application.isPlaying)return;if(!_instance)Install();_instance._scene=SceneManager.GetActiveScene().handle;_instance._mood=track;_instance._check=0;}
    /// <summary>播放有實測音量補償的音效，短暫降低配樂。</summary>
    public static void Cue(string name,float volume=1,bool duckMusic=true){if(!Application.isPlaying)return;if(!_instance)Install();var clip=Resources.Load<AudioClip>("UAudio/"+name);if(!clip)return;float gain=USoundBalance.Gain(clip);if(name=="boss-glass-shatter"||name=="boss-evil-laugh"){gain*=1.5f;_instance._duck=Mathf.Max(_instance._duck,clip.length+.4f);}_instance._effects.volume=GameSettings.SoundEffectsVolume;_instance._effects.PlayOneShot(clip,Mathf.Clamp01(volume*gain));
#if UNITY_EDITOR
if(name=="boss-glass-shatter"||name=="boss-evil-laugh")Debug.Log($"BOSS_SYNC audio={name} frame={Time.frameCount} dsp={AudioSettings.dspTime:F6} clip={clip.length:F3}");
#endif
if(duckMusic&&(name=="victory"||name=="failure"))_instance._duck=Mathf.Max(_instance._duck,clip.length+.4f);}
    /// <summary>接受香菸路線共用的命中與倒下提示。</summary>
    public static void OpeningDefeat(){Cue("knockdown",.85f);if(_instance)_instance._pendingLose=.35f;}
    /// <summary>按鈕點擊聲。</summary>
    public static void Click(){Cue("ui-click-cc0",.4f);}
}

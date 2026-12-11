using System;
using UnityEngine;
/// <summary>小互動的唯一開關入口，持有自己的中斷及控制鎖。</summary>
public sealed class MiniGameHost : MonoBehaviour
{
    [Serializable] public sealed class Entry
    {
        [Tooltip("固定種類。") ] public MiniGameType Type;
        [Tooltip("對應小互動 Prefab。") ] public MiniGameView Prefab;
    }
    [Tooltip("四種互動 Prefab，包括相簿翻頁。") ] public Entry[] Entries;
    private MiniGameView _view;
    private GameManager _manager;
    private PlayerController _player;
    private Action _finished;
    /// <summary>場景唯一小互動入口。</summary>
    public static MiniGameHost Instance{get;private set;}
    /// <summary>是否正在小互動中。</summary>
    public bool IsPlaying{get;private set;}
    /// <summary>當前種類。</summary>
    public MiniGameType? Current{get;private set;}
    /// <summary>目前小互動實例，供顯示及驗收。</summary>
    public MiniGameView ActiveView=>_view;
    /// <summary>已開始互動。</summary>
    public event Action<MiniGameType> OnMiniGameStarted;
    /// <summary>已正常完成互動。</summary>
    public event Action<MiniGameType> OnMiniGameFinished;
    private void Awake(){if(Instance&&Instance!=this){enabled=false;return;}Instance=this;}
    /// <summary>打開指定互動；缺少 Prefab 時警告並立即讓故事繼續。</summary>
    public void Play(MiniGameType type,Action onFinished)
    {
        if(IsPlaying)throw new InvalidOperationException("請先完成目前小互動。");
        Entry entry=Array.Find(Entries??Array.Empty<Entry>(),x=>x!=null&&x.Type==type);
        if(entry==null||!entry.Prefab){Debug.LogWarning("MiniGameHost：缺少 "+type+" Prefab，已跳過。",this);onFinished?.Invoke();return;}
        _finished=onFinished;Current=type;IsPlaying=true;
        _manager=GameManager.Instance;_player=FindFirstObjectByType<PlayerController>();
        if(_manager)_manager.SetInterrupted("MiniGame",true);if(_player)_player.SetControlLock("MiniGame",true);
        _view=Instantiate(entry.Prefab,transform);OnMiniGameStarted?.Invoke(type);_view.Begin(Finish);
    }
    private void Finish()
    {
        if(!IsPlaying)return;MiniGameType type=Current.Value;Action cb=_finished;_finished=null;
        Cleanup();OnMiniGameFinished?.Invoke(type);cb?.Invoke();
    }
    private void Cleanup()
    {
        IsPlaying=false;Current=null;
        if(_view){_view.gameObject.SetActive(false);Destroy(_view.gameObject);}_view=null;
        if(_player)_player.SetControlLock("MiniGame",false);if(_manager)_manager.SetInterrupted("MiniGame",false);
        _player=null;_manager=null;
    }
    private void OnDisable(){_finished=null;Cleanup();}
    private void OnDestroy(){if(Instance==this)Instance=null;}
}

using System;
using TMPro;
using UnityEngine;
/// <summary>小互動的共用入口；中斷狀態只由 Host 管理。</summary>
public abstract class MiniGameView : MonoBehaviour
{
    [Tooltip("互動資料。") ] public MiniGameSettings Settings;
    [Tooltip("沿用專案字型。") ] public TMP_FontAsset Font;
    protected RectTransform Panel;
    private Action _complete;
    /// <summary>操作尚未完成。</summary>
    public bool IsRunning {get;private set;}
    protected bool CanOperate => IsRunning && Time.timeScale>0 && (!GameManager.Instance || GameManager.Instance.State!=GameState.Paused);
    /// <summary>由 MiniGameHost 呼叫，完成後回報一次。</summary>
    public void Begin(Action complete)
    {
        _complete=complete;IsRunning=true;Panel=CUIBuilder.Canvas(transform,GetType().Name,190);StartGame();
    }
    protected abstract void StartGame();
    protected void Complete()
    {
        if(!IsRunning)return;IsRunning=false;Action cb=_complete;_complete=null;cb?.Invoke();
    }
    protected virtual void OnDisable(){IsRunning=false;_complete=null;}
}

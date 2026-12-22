#if UNITY_EDITOR
using UnityEngine;

/// <summary>只在 Editor 測試使用，從真正的遊戲幀讀取渲染尺寸。</summary>
public sealed class UUiRuntimeProbe : MonoBehaviour
{
    public static Vector2Int ScreenSize { get; private set; }
    public static event System.Action GameFrame;
    private bool _background;
    private void Awake(){_background=Application.runInBackground;Application.runInBackground=true;}
    private void LateUpdate(){ScreenSize=new Vector2Int(Screen.width,Screen.height);GameFrame?.Invoke();}
    private void OnDestroy(){Application.runInBackground=_background;}
}
#endif

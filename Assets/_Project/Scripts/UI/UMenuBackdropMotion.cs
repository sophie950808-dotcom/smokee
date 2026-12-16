using UnityEngine;
/// <summary>街景背景緩慢平移與推近；不移動選單按鈕。</summary>
public sealed class UMenuBackdropMotion:MonoBehaviour
{
    private RectTransform _rect;
    private float _elapsed;
    private void Awake(){_rect=transform as RectTransform;}
    private void Update(){if(!_rect)return;_elapsed+=Time.unscaledDeltaTime;float phase=_elapsed*2*Mathf.PI/48;_rect.localScale=Vector3.one*(1.055f+.012f*Mathf.Sin(phase*.7f));_rect.anchoredPosition=new Vector2(Mathf.Sin(phase)*28,Mathf.Sin(phase*.6f)*12);}
}

using UnityEngine;
/// <summary>封面 Logo 輕微呼吸縮放；不改變背景、按鈕或滑鼠點擊範圍。</summary>
[DisallowMultipleComponent]
public sealed class UArtLogoBreath:MonoBehaviour
{
    [SerializeField,Range(0,.04f),Tooltip("呼吸幅度；預設正負 1.8%。")] private float _amplitude=.018f;
    [SerializeField,Min(1),Tooltip("一次呼吸秒數。")] private float _period=3.8f;
    private Vector3 _baseScale;
    private float _elapsed;
    private void OnEnable(){_baseScale=transform.localScale;_elapsed=0;}
    private void Update(){_elapsed+=Time.unscaledDeltaTime;ApplyBreath(_elapsed);}
    private void ApplyBreath(float elapsed){transform.localScale=_baseScale*(1+_amplitude*Mathf.Sin(elapsed*Mathf.PI*2/Mathf.Max(1,_period)));}
    private void OnDisable(){transform.localScale=_baseScale;}
}

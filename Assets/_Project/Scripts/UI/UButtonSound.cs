using UnityEngine;
using UnityEngine.UI;
/// <summary>沿用既有按鈕事件，另外播放點擊聲。</summary>
[RequireComponent(typeof(Button))]
public sealed class UButtonSound:MonoBehaviour
{
    private Button _button;
    private void OnEnable(){_button=GetComponent<Button>();_button.onClick.AddListener(UStageAudio.Click);}
    private void OnDisable(){if(_button)_button.onClick.RemoveListener(UStageAudio.Click);}
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>可捲動的設定頁；所有音量與震動只透過 GameSettings 保存。</summary>
public sealed class SettingsUI : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset _font;
    [SerializeField] private GameObject _root;
    [SerializeField] private Slider _volume,_shake,_music,_effects;
    [SerializeField] private TMP_Text _volumeValue,_shakeValue,_musicValue,_effectsValue;
    [SerializeField] private Button _close;
    [SerializeField] private ScrollRect _scroll;
    private float _nextFeedback;
    /// <summary>目前是否顯示。</summary>
    public bool IsShowing=>_root&&_root.activeSelf;
    private void Awake(){EnsureView();Close();}
    private void OnEnable(){GameSettings.OnSettingsChanged+=Refresh;}
    private void OnDisable(){GameSettings.OnSettingsChanged-=Refresh;Close();}
    /// <summary>重新載入設定，從頂部開啟。</summary>
    public void Show(){EnsureView();Refresh();_root.SetActive(true);_scroll.verticalNormalizedPosition=1;if(_scroll.verticalScrollbar)_scroll.verticalScrollbar.value=1;UWorldBlurBackdrop.Ensure(_root).RefreshBackground();}
    /// <summary>返回原本畫面。</summary>
    public void Close(){if(_root)_root.SetActive(false);}
    /// <summary>同步百分比而不重複觸發寫入。</summary>
    public void Refresh()
    {
        if(!_volume||!_music||!_effects||!_shake)return;
        _volume.SetValueWithoutNotify(GameSettings.MasterVolume);_music.SetValueWithoutNotify(GameSettings.MusicVolume);_effects.SetValueWithoutNotify(GameSettings.SoundEffectsVolume);_shake.SetValueWithoutNotify(GameSettings.CameraShakeIntensity);
        _volumeValue.text=Percent(GameSettings.MasterVolume);_musicValue.text=Percent(GameSettings.MusicVolume);_effectsValue.text=Percent(GameSettings.SoundEffectsVolume);_shakeValue.text=Percent(GameSettings.CameraShakeIntensity);
    }
    private string Percent(float value)=>Mathf.RoundToInt(value*100)+"%";
    private void Feedback(){if(Application.isPlaying&&Time.unscaledTime>=_nextFeedback){_nextFeedback=Time.unscaledTime+.18f;UStageAudio.Click();}}
    private void VolumeChanged(float v){if(Application.isPlaying)GameSettings.MasterVolume=v;Refresh();Feedback();}
    private void MusicChanged(float v){if(Application.isPlaying)GameSettings.MusicVolume=v;Refresh();}
    private void EffectsChanged(float v){if(Application.isPlaying)GameSettings.SoundEffectsVolume=v;Refresh();Feedback();}
    private void ShakeChanged(float v){if(Application.isPlaying)GameSettings.CameraShakeIntensity=v;Refresh();}
    /// <summary>將舊版兩滑桿升級為可捲動內容，保留外部 SettingsUI 入口。</summary>
    public void EnsureView()
    {
        if(!_root||!_scroll||!_music||!_effects)
        {
            if(_root){_root.SetActive(false);_root.name="SettingsCanvasLegacy";}
            var canvas=CUIBuilder.Canvas(transform,"SettingsCanvas",800);_root=canvas.gameObject;
            var panel=CUIBuilder.Image(canvas,"SettingsPanel",new Vector2(1920,1080),Vector2.zero,Color.clear);panel.raycastTarget=false;
            var title=CUIBuilder.Text(panel.transform,"Title",new Vector2(1400,90),new Vector2(0,390),"遊戲設定",52,_font);
            var viewport=CUIBuilder.Rect(panel.transform,"UArtSettingsViewport",new Vector2(1200,610),new Vector2(0,-10));viewport.gameObject.AddComponent<RectMask2D>();var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;
            var content=CUIBuilder.Rect(viewport,"UArtSettingsContent",new Vector2(1120,820),Vector2.zero);content.anchorMin=content.anchorMax=content.pivot=new Vector2(.5f,1);
            _volume=Row(content,"Volume","主音量",55,out _volumeValue);_music=Row(content,"Music","背景音樂",195,out _musicValue);_effects=Row(content,"Effects","音效",335,out _effectsValue);_shake=Row(content,"Shake","鏡頭震動強度",475,out _shakeValue);
            var explanation=CUIBuilder.Text(content,"Explanation",new Vector2(1000,130),new Vector2(0,-690),"調整會立即套用並自動儲存。\n主音量控制全部聲音；音樂與音效可分別調整。\n震動設為 0% 可關閉鏡頭震動。",28,_font);explanation.alignment=TextAlignmentOptions.Left;explanation.rectTransform.anchorMin=explanation.rectTransform.anchorMax=new Vector2(.5f,1);
            _scroll=viewport.gameObject.AddComponent<ScrollRect>();_scroll.viewport=viewport;_scroll.content=content;_scroll.horizontal=false;_scroll.movementType=ScrollRect.MovementType.Clamped;_scroll.scrollSensitivity=48;
            var track=CUIBuilder.Image(panel.transform,"UArtSettingsScrollbar",new Vector2(22,610),new Vector2(640,-10),new Color(0,0,0,.4f));var handle=CUIBuilder.Image(track.transform,"UArtSettingsScrollHandle",new Vector2(22,120),Vector2.zero,UArtTheme.Orange);
            var scrollbar=track.gameObject.AddComponent<Scrollbar>();handle.rectTransform.sizeDelta=Vector2.zero;scrollbar.handleRect=handle.rectTransform;scrollbar.targetGraphic=handle;scrollbar.direction=Scrollbar.Direction.BottomToTop;_scroll.verticalScrollbar=scrollbar;_scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.Permanent;
            _close=CUIBuilder.Button(panel.transform,"Close",new Vector2(460,82),new Vector2(0,-420),"返回原畫面",_font);
            UWorldBlurBackdrop.Ensure(_root);
        }
        _volume.onValueChanged.RemoveListener(VolumeChanged);_volume.onValueChanged.AddListener(VolumeChanged);_music.onValueChanged.RemoveListener(MusicChanged);_music.onValueChanged.AddListener(MusicChanged);_effects.onValueChanged.RemoveListener(EffectsChanged);_effects.onValueChanged.AddListener(EffectsChanged);_shake.onValueChanged.RemoveListener(ShakeChanged);_shake.onValueChanged.AddListener(ShakeChanged);_close.onClick.RemoveListener(Close);_close.onClick.AddListener(Close);
    }
    private Slider Row(RectTransform parent,string name,string label,float top,out TMP_Text value)
    {
        var text=CUIBuilder.Text(parent,name+"Label",new Vector2(1000,50),new Vector2(0,-top),label,34,_font);text.alignment=TextAlignmentOptions.Left;text.rectTransform.anchorMin=text.rectTransform.anchorMax=new Vector2(.5f,1);
        var row=CUIBuilder.Rect(parent,name,new Vector2(780,60),new Vector2(-80,-top-60));row.anchorMin=row.anchorMax=new Vector2(.5f,1);var track=CUIBuilder.Image(row,"UArtSliderTrack",new Vector2(780,14),Vector2.zero,new Color(.9f,.88f,.82f,.55f));track.raycastTarget=false;
        var area=CUIBuilder.Rect(row,"HandleArea",new Vector2(744,60),Vector2.zero);var handle=CUIBuilder.Image(area,"UArtSliderHandle",new Vector2(36,44),Vector2.zero,UArtTheme.Orange);
        var hit=row.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
        var slider=row.gameObject.AddComponent<Slider>();slider.targetGraphic=handle;slider.handleRect=handle.rectTransform;slider.minValue=0;slider.maxValue=1;slider.navigation=new Navigation{mode=Navigation.Mode.None};
        value=CUIBuilder.Text(parent,name+"Value",new Vector2(140,50),new Vector2(455,-top-60),"",30,_font);value.rectTransform.anchorMin=value.rectTransform.anchorMax=new Vector2(.5f,1);return slider;
    }
}

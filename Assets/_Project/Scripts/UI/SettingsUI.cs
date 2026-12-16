using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>C29 設定面板；只透過 GameSettings 讀寫持久設定。</summary>
public sealed class SettingsUI : MonoBehaviour
{
    [SerializeField, Tooltip("Cubic 字型。")] private TMP_FontAsset _font;
    [SerializeField, Tooltip("面板根物件。")] private GameObject _root;
    [SerializeField, Tooltip("主音量滑桿。")] private Slider _volume;
    [SerializeField, Tooltip("鏡頭震動滑桿。")] private Slider _shake;
    [SerializeField, Tooltip("主音量百分比。")] private TMP_Text _volumeValue;
    [SerializeField, Tooltip("震動百分比。")] private TMP_Text _shakeValue;
    [SerializeField, Tooltip("關閉按鈕。")] private Button _close;
    /// <summary>目前是否顯示。</summary>
    public bool IsShowing => _root && _root.activeSelf;
    private void Awake() { EnsureView(); Close(); }
    private void OnEnable() { GameSettings.OnSettingsChanged += Refresh; }
    private void OnDisable() { GameSettings.OnSettingsChanged -= Refresh; Close(); }
    /// <summary>顯示時重新讀取設定，保留其他介面或開發者鍵的變動。</summary>
    public void Show() { EnsureView(); Refresh(); _root.SetActive(true); }
    /// <summary>返回主選單或原本的暫停面板。</summary>
    public void Close() { if (_root) _root.SetActive(false); }
    /// <summary>同步滑桿，不觸發寫入事件。</summary>
    public void Refresh()
    {
        if (!_volume || !_shake) return;
        _volume.SetValueWithoutNotify(GameSettings.MasterVolume);
        _shake.SetValueWithoutNotify(GameSettings.CameraShakeIntensity);
        _volumeValue.text = Mathf.RoundToInt(GameSettings.MasterVolume * 100) + "%";
        _shakeValue.text = GameSettings.CameraShakeIntensity == 0 ? "關閉" : Mathf.RoundToInt(GameSettings.CameraShakeIntensity * 100) + "%";
    }
    private void VolumeChanged(float value) { if (Application.isPlaying) GameSettings.MasterVolume = value; Refresh(); }
    private void ShakeChanged(float value) { if (Application.isPlaying) GameSettings.CameraShakeIntensity = value; Refresh(); }
    /// <summary>建立可儲存的視圖並接線；重複呼叫不會新增面板。</summary>
    public void EnsureView()
    {
        if (!_root)
        {
            var canvas = CUIBuilder.Canvas(transform, "SettingsCanvas", 800);
            _root = canvas.gameObject;
            var panel = CUIBuilder.Image(canvas, "SettingsPanel", new Vector2(1920,1080), Vector2.zero, new Color(.035f,.065f,.075f,1));
            Text(panel.transform,"Title", "遊戲設定", 64, new Vector2(0,400), new Vector2(1500,100));
            Text(panel.transform,"VolumeLabel", "主音量", 44, new Vector2(-490,190), new Vector2(400,90));
            Text(panel.transform,"ShakeLabel", "鏡頭震動強度", 44, new Vector2(-490,-20), new Vector2(540,90));
            _volume = MakeSlider(panel.transform,"Volume",new Vector2(130,190));
            _shake = MakeSlider(panel.transform,"Shake",new Vector2(130,-20));
            _volumeValue = Text(panel.transform,"VolumeValue","",40,new Vector2(660,190),new Vector2(240,90));
            _shakeValue = Text(panel.transform,"ShakeValue","",40,new Vector2(660,-20),new Vector2(240,90));
            Text(panel.transform,"Explanation","0% 音量為靜音。震動關閉後，命中頓幀仍會保留。\n調整會立即套用並自動儲存。",32,new Vector2(0,-225),new Vector2(1580,140));
            _close = CUIBuilder.Button(panel.transform,"Close",new Vector2(480,90),new Vector2(0,-410),"返回原畫面",_font);
            _close.GetComponentInChildren<TMP_Text>().fontSize=36;
        }
        _volume.onValueChanged.RemoveListener(VolumeChanged); _volume.onValueChanged.AddListener(VolumeChanged);
        _shake.onValueChanged.RemoveListener(ShakeChanged); _shake.onValueChanged.AddListener(ShakeChanged);
        _close.onClick.RemoveListener(Close); _close.onClick.AddListener(Close);
    }
    private TMP_Text Text(Transform parent,string name,string text,float size,Vector2 pos,Vector2 box)
        => CUIBuilder.Text(parent,name,box,pos,text,size,_font);
    private Slider MakeSlider(Transform parent,string name,Vector2 pos)
    {
        RectTransform root=CUIBuilder.Rect(parent,name,new Vector2(720,90),pos);
        Image track=CUIBuilder.Image(root,"Track",new Vector2(720,22),Vector2.zero,new Color(.18f,.27f,.30f));
        var area=CUIBuilder.Rect(root,"HandleArea",new Vector2(672,90),Vector2.zero);
        Image handle=CUIBuilder.Image(area,"Handle",new Vector2(48,76),Vector2.zero,new Color(.45f,.87f,.70f));
        Slider slider=root.gameObject.AddComponent<Slider>(); slider.targetGraphic=handle; slider.handleRect=handle.rectTransform;
        slider.minValue=0;slider.maxValue=1;slider.wholeNumbers=false; slider.direction=Slider.Direction.LeftToRight;
        slider.navigation=new Navigation{mode=Navigation.Mode.None};
        return slider;
    }
}

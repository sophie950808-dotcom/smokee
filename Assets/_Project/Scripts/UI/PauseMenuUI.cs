using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>C29 遊戲內設定入口；只監聽核心暫停事件，不讀取 Esc。</summary>
public sealed class PauseMenuUI : MonoBehaviour
{
    [SerializeField,Tooltip("設定視圖。")] private SettingsUI _settings;
    [SerializeField,Tooltip("衛教視圖。")] private HealthInfoUI _information;
    [SerializeField,Tooltip("Cubic 字型。")] private TMP_FontAsset _font;
    [SerializeField,Tooltip("暫停面板。")] private GameObject _root;
    [SerializeField] private Button _resume, _restart, _menu, _settingsButton, _infoButton;
    private GameManager _manager;
    private void Awake(){EnsureView();_root.SetActive(false);}
    private void OnEnable(){Bind();}
    private void Update(){if(_manager!=GameManager.Instance)Bind();}
    private void OnDisable(){if(_manager)_manager.OnPauseChanged-=Changed;_manager=null;Changed(false);}
    private void Bind()
    {
        if(_manager)_manager.OnPauseChanged-=Changed;
        _manager=GameManager.Instance;
        if(_manager)_manager.OnPauseChanged+=Changed;
        Changed(_manager && _manager.State==GameState.Paused);
    }
    private void Changed(bool paused)
    {
        if(_root)_root.SetActive(paused);
        if(!paused){if(_settings)_settings.Close();if(_information)_information.Close();}
    }
    private void Resume(){if(_manager)_manager.SetPaused(false);}
    private void Restart(){if(_manager)_manager.RestartToOpening();}
    private void Menu(){if(_manager)_manager.ReturnToMainMenu();}
    private void Settings(){if(_settings)_settings.Show();}
    private void Information(){if(_information)_information.Show();}
    /// <summary>建立可重複使用的暫停入口與核心流程按鈕。</summary>
    public void EnsureView()
    {
        if(!_root)
        {
            var canvas=CUIBuilder.Canvas(transform,"PauseCanvas",600);_root=canvas.gameObject;
            var panel=CUIBuilder.Image(canvas,"PausePanel",new Vector2(1920,1080),Vector2.zero,new Color(.035f,.065f,.075f,1));
            CUIBuilder.Text(panel.transform,"Title",new Vector2(1500,110),new Vector2(0,390),"遊戲暫停",64,_font);
            _resume=Button(panel.transform,"Resume","繼續遊戲",230);
            _settingsButton=Button(panel.transform,"Settings","遊戲設定",100);
            _infoButton=Button(panel.transform,"Information","衛教資訊",-30);
            _restart=Button(panel.transform,"Restart","重新開始",-160);
            _menu=Button(panel.transform,"Menu","返回主選單",-290);
        }
        Wire(_resume,Resume);Wire(_settingsButton,Settings);Wire(_infoButton,Information);Wire(_restart,Restart);Wire(_menu,Menu);
    }
    private void Wire(Button button,UnityEngine.Events.UnityAction action){button.onClick.RemoveListener(action);button.onClick.AddListener(action);}
    private Button Button(Transform parent,string name,string text,float y)
    {
        var button=CUIBuilder.Button(parent,name,new Vector2(640,95),new Vector2(0,y),text,_font);
        button.GetComponentInChildren<TMP_Text>().fontSize=38;return button;
    }
}

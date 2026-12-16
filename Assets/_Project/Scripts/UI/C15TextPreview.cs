using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>C15 特殊字元目視檢查，不讀取遊戲按鍵或改變遊戲資料。</summary>
public sealed class C15TextPreview : MonoBehaviour
{
    [SerializeField,Tooltip("Cubic 與備援字型。")] private TMP_FontAsset _font;
    [SerializeField,Tooltip("預覽根物件。")] private GameObject _root;
    [SerializeField] private Button _close;
    private void Awake(){EnsureView();Close();}
    /// <summary>顯示注音、台語字、音符測試頁。</summary>
    public void Show(){EnsureView();_root.SetActive(true);}
    /// <summary>關閉測試頁。</summary>
    public void Close(){if(_root)_root.SetActive(false);}
    /// <summary>建立可重複顯示的測試畫面。</summary>
    public void EnsureView()
    {
        if(!_root)
        {
            var canvas=CUIBuilder.Canvas(transform,"C15PreviewCanvas",900);_root=canvas.gameObject;
            var panel=CUIBuilder.Image(canvas,"Panel",new Vector2(1920,1080),Vector2.zero,new Color(.035f,.065f,.075f,1));
            CUIBuilder.Text(panel.transform,"Title",new Vector2(1600,100),new Vector2(0,420),"特殊字元顯示檢查",56,_font);
            CUIBuilder.Text(panel.transform,"Bopomofo",new Vector2(1560,200),new Vector2(0,215),"ㄅㄆㄇㄈㄉㄊㄋㄌㄍㄎㄏㄐㄑㄒㄓㄔㄕㄖ\nㄗㄘㄙㄧㄨㄩㄚㄛㄜㄝㄞㄟㄠㄡㄢㄣㄤㄥㄦ\nˊ ˇ ˋ ˙",44,_font);
            CUIBuilder.Text(panel.transform,"Taiwanese",new Vector2(1500,100),new Vector2(0,-15),"台語字：毋　袂　佇　咧　阮　囡仔　媠",44,_font);
            CUIBuilder.Text(panel.transform,"Music",new Vector2(1500,100),new Vector2(0,-155),"音符：♪　歌聲 ♪　｜　姓名：連祤亘",44,_font);
            CUIBuilder.Text(panel.transform,"Note",new Vector2(1540,100),new Vector2(0,-290),"主要使用 Cubic；少數缺字由 Noto 備援顯示。",30,_font);
            _close=CUIBuilder.Button(panel.transform,"Close",new Vector2(480,90),new Vector2(0,-430),"關閉預覽",_font);
            _close.GetComponentInChildren<TMP_Text>().fontSize=36;
        }
        _close.onClick.RemoveListener(Close);_close.onClick.AddListener(Close);
    }
}

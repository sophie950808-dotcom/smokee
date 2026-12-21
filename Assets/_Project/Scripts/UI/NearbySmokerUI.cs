using TMPro;
using UnityEngine;
/// <summary>只顯示 A 通知的附近吸菸 NPC 按鍵提示，不讀 E 鍵。</summary>
public sealed class NearbySmokerUI : MonoBehaviour
{
    [Tooltip("沿用專案字型。") ] public TMP_FontAsset Font;
    private BossHintDirector _director;
    private SmokerNPC _target;
    private RectTransform _canvas;
    private TMP_Text _text;
    private void Awake(){_canvas=CUIBuilder.Canvas(transform,"NearbySmokerCanvas",145);_text=CUIBuilder.Text(_canvas,"Prompt",new Vector2(360,70),Vector2.zero,"按「E」熄菸",29,Font);_text.gameObject.SetActive(false);}
    private void SetTarget(SmokerNPC target){_target=target;}
    private void LateUpdate()
    {
        if(_director!=BossHintDirector.Instance){if(_director)_director.OnNearbySmokerChanged-=SetTarget;_director=BossHintDirector.Instance;if(_director)_director.OnNearbySmokerChanged+=SetTarget;}
        // 畫面下方道具欄上方已統一顯示「按「E」熄菸」，隱藏這顆重複浮在畫面中上的提示讓畫面更乾淨
        _text.gameObject.SetActive(false);
    }
    private void OnDisable(){if(_director)_director.OnNearbySmokerChanged-=SetTarget;_director=null;_target=null;if(_text)_text.gameObject.SetActive(false);}
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>提示用紙張底板；和原文字同步顯示，不擋住滑鼠或另存提示狀態。</summary>
[DisallowMultipleComponent]
public sealed class UArtTextPlate:MonoBehaviour
{
    [SerializeField] private Image _plate;
    private TMP_Text _text;
    [SerializeField] private bool _visible=true;
    /// <summary>切換此底板；純文字提示使用 false。</summary>
    public void SetVisible(bool visible){_visible=visible;enabled=visible;if(_plate)_plate.enabled=visible;if(!visible)enabled=false;}
    /// <summary>同步底板位置、顯示與透明度。</summary>
    public void Refresh()
    {
        if(!_visible){if(_plate)_plate.enabled=false;return;}
        if(!_text)_text=GetComponent<TMP_Text>();if(!_text||!transform.parent)return;
        if(!_plate){var r=CUIBuilder.Rect(transform.parent,"UArtTextPlate",Vector2.zero,Vector2.zero);_plate=r.gameObject.AddComponent<Image>();_plate.raycastTarget=false;_plate.sprite=UArtTheme.Art("panel");_plate.type=Image.Type.Sliced;}
        _plate.sprite=UArtTheme.Art(_text.GetComponentInParent<ExposureWarning>(true)?"panel-orange":"panel");
        if(_text.GetComponentInParent<NarrationUI>(true)){float w=Mathf.Clamp(_text.GetPreferredValues(_text.text,Mathf.Infinity,Mathf.Infinity).x+64,240,1240);float h=_text.GetPreferredValues(_text.text,w-64,Mathf.Infinity).y+16;_text.rectTransform.sizeDelta=new Vector2(w-64,Mathf.Max(44,h));_plate.sprite=UArtTheme.Art("flat-panel");}
        var source=_text.rectTransform;var dest=_plate.rectTransform;dest.anchorMin=source.anchorMin;dest.anchorMax=source.anchorMax;dest.pivot=source.pivot;dest.anchoredPosition=source.anchoredPosition;dest.sizeDelta=source.sizeDelta+new Vector2(32,12);dest.localScale=source.localScale;dest.localRotation=source.localRotation;
        dest.SetSiblingIndex(Mathf.Max(0,source.GetSiblingIndex()-1));_plate.color=new Color(1,1,1,_text.color.a*.78f);_plate.enabled=_text.enabled&&_text.gameObject.activeInHierarchy&&!string.IsNullOrWhiteSpace(_text.text);
        var group=_text.GetComponent<CanvasGroup>();if(group)_plate.color=new Color(1,1,1,_text.color.a*group.alpha*.78f);
    }
    private void LateUpdate(){Refresh();}
    private void OnDisable(){if(_plate)_plate.enabled=false;}
    private void OnDestroy(){if(_plate){if(Application.isPlaying)Destroy(_plate.gameObject);else DestroyImmediate(_plate.gameObject);}}
}

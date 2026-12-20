using TMPro;
using UnityEngine;
/// <summary>純文字提示的細陰影，保留淡入淡出，不增加背景面板。</summary>
[DisallowMultipleComponent]
public sealed class UArtPlainText:MonoBehaviour
{
    [SerializeField] private TMP_Text _shadow;
    private TMP_Text _text;
    /// <summary>同步提示陰影與原有顯示狀態。</summary>
    public void Refresh()
    {
        if(!_text)_text=GetComponent<TMP_Text>();if(!_text||!transform.parent)return;
        if(!_shadow){var r=CUIBuilder.Rect(transform.parent,"UArtTextShadow",Vector2.zero,Vector2.zero);_shadow=r.gameObject.AddComponent<TextMeshProUGUI>();_shadow.raycastTarget=false;}
        var a=_text.rectTransform;var b=_shadow.rectTransform;if(b.parent!=a.parent)b.SetParent(a.parent,false);b.anchorMin=a.anchorMin;b.anchorMax=a.anchorMax;b.pivot=a.pivot;b.sizeDelta=a.sizeDelta;b.anchoredPosition=a.anchoredPosition+new Vector2(2,-2);b.localScale=a.localScale;b.localRotation=a.localRotation;b.SetSiblingIndex(Mathf.Max(0,a.GetSiblingIndex()-1));
        _shadow.font=_text.font;_shadow.fontSize=_text.fontSize;_shadow.alignment=_text.alignment;_shadow.fontStyle=_text.fontStyle;_shadow.margin=_text.margin;_shadow.textWrappingMode=_text.textWrappingMode;_shadow.overflowMode=_text.overflowMode;_shadow.lineSpacing=_text.lineSpacing;_shadow.paragraphSpacing=_text.paragraphSpacing;_shadow.characterSpacing=_text.characterSpacing;_shadow.wordSpacing=_text.wordSpacing;_shadow.richText=_text.richText;_shadow.text=System.Text.RegularExpressions.Regex.Replace(_text.text??"",@"</?color(?:=[^>]*)?>","",System.Text.RegularExpressions.RegexOptions.IgnoreCase);_shadow.enableAutoSizing=_text.enableAutoSizing;_shadow.fontSizeMin=_text.fontSizeMin;_shadow.fontSizeMax=_text.fontSizeMax;
        float alpha=_text.color.a;var group=_text.GetComponent<CanvasGroup>();if(group)alpha*=group.alpha;_shadow.color=new Color(.12f,.10f,.08f,alpha*.95f);_shadow.enabled=_text.enabled&&_text.gameObject.activeInHierarchy&&!string.IsNullOrWhiteSpace(_text.text);
    }
    private void LateUpdate(){Refresh();}
    private void OnDisable(){if(_shadow)_shadow.enabled=false;}
    private void OnDestroy(){if(_shadow){if(Application.isPlaying)Destroy(_shadow.gameObject);else DestroyImmediate(_shadow.gameObject);}}
}

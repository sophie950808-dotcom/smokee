using UnityEngine;
using UnityEngine.UI;
/// <summary>道具旁的小星光；不使用大面板或遮蓋道具圖。</summary>
public sealed class UItemGlow:MonoBehaviour
{
    private Image[] _stars;
    /// <summary>建立可重複套用的道具閃光。</summary>
    public void Build()
    {
        if(_stars!=null)return;_stars=new Image[5];
        for(int i=0;i<_stars.Length;i++){float angle=i*2*Mathf.PI/_stars.Length;var star=CUIBuilder.Image(transform,"UArtItemSparkle"+i,new Vector2(24,24),new Vector2(Mathf.Cos(angle)*116,Mathf.Sin(angle)*92),UArtTheme.Orange);star.sprite=UArtTheme.Art("sparkle");star.raycastTarget=false;_stars[i]=star;}
    }
    private void Update(){Build();for(int i=0;i<_stars.Length;i++){float pulse=Mathf.Pow(.5f+.5f*Mathf.Sin(Time.unscaledTime*2.5f+i*1.9f),2);_stars[i].color=new Color(1,.8f,.34f,pulse);_stars[i].rectTransform.localScale=Vector3.one*Mathf.Lerp(.5f,1.2f,pulse);}}
}

using System;
using UnityEngine;
using UnityEngine.EventSystems;
/// <summary>滑鼠拖曳詞組或照片；接收端決定配對及返回位置。</summary>
public sealed class CDragToken : MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler
{
    /// <summary>資料中的索引。</summary>
    public int Index;
    /// <summary>是否允許拖曳。</summary>
    public Func<bool> CanDrag;
    /// <summary>放手時回報螢幕位置。</summary>
    public Action<CDragToken,Vector2> Dropped;
    /// <summary>拖曳前通知接收端。</summary>
    public Action<CDragToken> Picked;
    /// <summary>目前應該停留的位置。</summary>
    public Vector2 RestPosition;
    private bool _dragging;
    /// <summary>按住開始拖曳。</summary>
    public void OnBeginDrag(PointerEventData e){if(CanDrag==null||!CanDrag())return;_dragging=true;Picked?.Invoke(this);transform.SetAsLastSibling();}
    /// <summary>隨滑鼠移動。</summary>
    public void OnDrag(PointerEventData e){if(!_dragging||!CanDrag())return;var canvas=GetComponentInParent<Canvas>();((RectTransform)transform).anchoredPosition+=e.delta/(canvas?canvas.scaleFactor:1);}
    /// <summary>放下後由接收端驗證。</summary>
    public void OnEndDrag(PointerEventData e){if(!_dragging)return;_dragging=false;Dropped?.Invoke(this,e.position);}
    private void Update(){if(!_dragging)((RectTransform)transform).anchoredPosition=Vector2.Lerp(((RectTransform)transform).anchoredPosition,RestPosition,Mathf.Min(1,Time.unscaledDeltaTime*14));}
}

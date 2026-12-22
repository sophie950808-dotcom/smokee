using UnityEngine;
using UnityEngine.UI;

/// <summary>五顆像素愛心，只繪製 PlayerHealth 的比例；不另存或計算遊戲血量。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class UHealthHearts : MaskableGraphic
{
    private static readonly string[] Shape = {
        "  XXX  XXX  ", " XXXXX XXXXX", "XXXXXXXXXXXX", "XXXXXXXXXXXX",
        " XXXXXXXXXX ", "  XXXXXXXX  ", "   XXXXXX   ", "    XXXX    ", "     XX     "
    };
    private float _ratio=1;
    /// <summary>目前呈現的血量比例，供介面驗收。</summary>
    public float DisplayedRatio => _ratio;
    /// <summary>由 HUD 的既有血量事件同步；不足一顆的部分依比例填色。</summary>
    public void SetHealth(float current,float maximum)
    {
        float value=maximum>0?Mathf.Clamp01(current/maximum):0;
        if(Mathf.Approximately(value,_ratio))return;
        _ratio=value;SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();Rect r=GetPixelAdjustedRect();float gap=8;
        float unit=Mathf.Min((r.width-gap*4)/60f,r.height/9f);
        float total=unit*60+gap*4,start=r.center.x-total*.5f;
        for(int heart=0;heart<5;heart++)
        {
            float fill=Mathf.Clamp01(_ratio*5-heart);
            for(int row=0;row<Shape.Length;row++)for(int col=0;col<12;col++)
            {
                if(!Pixel(col,row))continue;
                float x=start+heart*(unit*12+gap)+col*unit,y=r.center.y+(4.5f-row-1)*unit;
                bool edge=!Pixel(col-1,row)||!Pixel(col+1,row)||!Pixel(col,row-1)||!Pixel(col,row+1);
                Add(vh,new Rect(x,y,unit,unit),edge?new Color32(60,29,31,240):new Color32(84,66,67,190));
                if(edge||fill<=0)continue;
                float amount=Mathf.Clamp(fill*9-(8-row),0,1);
                if(amount>0)Add(vh,new Rect(x,y,unit,unit*amount),row<3?new Color32(247,116,119,255):new Color32(214,57,67,255));
            }
        }
    }
    private static bool Pixel(int x,int y)=>x>=0&&x<12&&y>=0&&y<Shape.Length&&Shape[y][x]=='X';
    private static void Add(VertexHelper vh,Rect r,Color32 color)
    {
        int n=vh.currentVertCount;
        vh.AddVert(new Vector3(r.xMin,r.yMin),color,Vector2.zero);vh.AddVert(new Vector3(r.xMin,r.yMax),color,Vector2.zero);
        vh.AddVert(new Vector3(r.xMax,r.yMax),color,Vector2.zero);vh.AddVert(new Vector3(r.xMax,r.yMin),color,Vector2.zero);
        vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
    }
}

#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
/// <summary>延伸 U01 的向量形狀，產生有透明背景的 UI 圖示；不處理既有點陣插畫。</summary>
public static class UArtAssetMaker
{
    private const int N=256;
    private static Color[] _pixels;
    private static Color Ink=>UArtTheme.Ink;private static Color Paper=>UArtTheme.Paper;private static Color Orange=>UArtTheme.Orange;private static Color Green=>UArtTheme.Olive;private static Color Gray=>UArtTheme.Smoke;
    private static void Paint(Func<Vector2,bool> inside,Color color){for(int y=0;y<N;y++)for(int x=0;x<N;x++)if(inside(new Vector2(x+.5f,y+.5f)))_pixels[y*N+x]=color;}
    private static void Round(float x,float y,float w,float h,float r,Color fill,bool border=true)
    {Paint(p=>{var q=new Vector2(Mathf.Abs(p.x-(x+w/2))-w/2+r,Mathf.Abs(p.y-(y+h/2))-h/2+r);return new Vector2(Mathf.Max(q.x,0),Mathf.Max(q.y,0)).magnitude+Mathf.Min(Mathf.Max(q.x,q.y),0)<=r;},border?Ink:fill);if(border)Round(x+5,y+5,w-10,h-10,Mathf.Max(0,r-5),fill,false);}
    private static void Circle(float x,float y,float radius,Color fill,bool border=true){Paint(p=>(p-new Vector2(x,y)).sqrMagnitude<=radius*radius,border?Ink:fill);if(border)Circle(x,y,radius-5,fill,false);}
    private static void Line(float x,float y,float xx,float yy,float width=7,Color? color=null){Vector2 a=new Vector2(x,y),b=new Vector2(xx,yy);Paint(p=>Vector2.Distance(p,a+(b-a)*Mathf.Clamp01(Vector2.Dot(p-a,b-a)/(b-a).sqrMagnitude))<=width/2,color??Ink);}
    private static void Polygon(Color fill,params Vector2[] v)
    {Paint(p=>{bool inside=false;for(int i=0,j=v.Length-1;i<v.Length;j=i++)if((v[i].y>p.y)!=(v[j].y>p.y)&&p.x<(v[j].x-v[i].x)*(p.y-v[i].y)/(v[j].y-v[i].y)+v[i].x)inside=!inside;return inside;},fill);for(int i=0;i<v.Length;i++)Line(v[i].x,v[i].y,v[(i+1)%v.Length].x,v[(i+1)%v.Length].y);}
    private static void Save(string name,Action draw){_pixels=new Color[N*N];draw();var t=new Texture2D(N,N,TextureFormat.RGBA32,false);t.SetPixels(_pixels);t.Apply();File.WriteAllBytes(UArtSetup.ArtPath+"/"+name+".png",t.EncodeToPNG());UnityEngine.Object.DestroyImmediate(t);}
    /// <summary>產出可替換的紙框、標記、道具與徽章美術。</summary>
    public static void Build()
    {
        Directory.CreateDirectory(UArtSetup.ArtPath);
        foreach(var k in new[]{"panel","panel-orange","panel-green","panel-gray"})Save(k,()=>{Round(12,6,238,236,26,Ink,false);Round(5,15,236,235,26,k=="panel"?Paper:k=="panel-orange"?Orange:k=="panel-green"?Green:Gray);Line(35,232,216,232,3,Orange);});
        Save("flat-panel",()=>Round(4,4,248,248,14,Paper));
        Save("word-card",()=>Round(4,4,248,248,12,Paper));
        Save("map-circle",()=>{Circle(128,128,127,Ink,false);Circle(128,128,123,Paper,false);});
        Save("circle-mask",()=>Circle(128,128,128,Color.white,false));
        Save("bottle-mask",()=>{Round(28,16,200,194,26,Color.white,false);Round(70,190,116,46,10,Color.white,false);});
        Save("bottle-outline",()=>{Round(28,16,200,194,26,Ink,false);Round(34,22,188,182,20,Color.clear,false);Round(70,190,116,46,10,Ink,false);Round(76,190,104,40,5,Color.clear,false);Round(76,180,104,26,0,Color.clear,false);Round(66,232,124,20,5,Green);Line(47,49,47,152,3,Paper);});
        Save("phone",()=>{Round(5,5,246,246,26,Ink,false);Round(17,17,222,222,18,Paper,false);Round(92,225,72,14,6,Ink,false);});
        Save("tail",()=>Polygon(Paper,new Vector2(20,245),new Vector2(128,12),new Vector2(230,245)));
        Save("ring",()=>{Circle(128,128,119,Paper,false);Circle(128,128,95,Color.clear,false);});
        Save("selected",()=>{Round(2,2,252,252,24,Orange,false);Round(14,14,228,228,15,Color.clear,false);});
        Save("patch",()=>{Round(32,24,192,208,28,Paper);Round(60,56,136,136,24,Orange);Line(92,125,119,99,12);Line(119,99,167,154,12);});
        Save("gum",()=>{Round(25,40,206,170,20,Paper);Round(40,165,176,30,8,Green);foreach(int x in new[]{85,171})foreach(int y in new[]{91,137})Circle(x,y,22,Orange);});
        Save("spray",()=>{Round(69,22,119,149,18,Paper);Round(78,65,101,58,9,Green);Round(88,173,82,27,6,Orange);Round(94,204,111,25,6,Paper);Line(208,216,235,216);Line(215,238,237,250,5);Line(214,193,237,180,5);});
        Save("player",()=>Polygon(Green,new Vector2(128,236),new Vector2(225,28),new Vector2(128,76),new Vector2(31,28)));
        Save("monster",()=>{Round(35,53,186,118,38,Gray);Circle(65,139,46,Gray);Circle(124,174,48,Gray);Circle(187,139,45,Gray);Circle(95,125,9,Ink,false);Circle(159,125,9,Ink,false);Line(100,88,128,101);Line(128,101,155,88);});
        Save("room",()=>{Round(37,22,182,184,13,Paper);Polygon(Green,new Vector2(22,202),new Vector2(128,244),new Vector2(234,202));Round(91,27,75,111,6,Orange);Line(61,166,90,166);Line(174,166,198,166);});
        Save("chest",()=>{Round(30,37,196,170,22,Orange);Round(32,113,192,35,3,Paper);Round(110,95,37,64,7,Green);});
        foreach(bool done in new[]{false,true})Save(done?"snuffed":"smoker",()=>{Circle(128,183,52,Paper);Round(52,20,152,113,30,done?Green:Orange);if(done){Line(87,79,115,50,12);Line(115,50,171,102,12);}else{Round(151,95,78,16,3,Paper);Line(225,139,235,156,5);Line(235,161,220,181,5);}});
        Save("help",()=>{Circle(128,128,111,Orange);Round(116,100,24,92,9,Paper);Circle(128,70,13,Paper);});
        Save("reward",()=>{Round(35,34,186,149,12,Green);Round(24,156,208,44,8,Paper);Round(110,35,36,162,3,Orange);Circle(100,214,24,Orange);Circle(155,214,24,Orange);});
        Save("success",()=>{Circle(128,128,112,Green);Line(63,127,107,81,16);Line(107,81,193,174,16);});
        Save("failure",()=>{Circle(128,128,112,Orange);Line(82,82,175,175,16);Line(82,175,175,82,16);});
        Save("warning",()=>{Polygon(Orange,new Vector2(128,240),new Vector2(239,27),new Vector2(17,27));Round(116,98,24,78,7,Ink,false);Circle(128,65,12,Ink,false);});
        for(int g=0;g<5;g++){int index=g;Save("grade-"+"SABCD"[g],()=>{Color color=index<2?Orange:index<4?Green:Gray;Polygon(color,new Vector2(48,115),new Vector2(27,8),new Vector2(83,36),new Vector2(116,11),new Vector2(132,120));Polygon(color,new Vector2(124,120),new Vector2(141,11),new Vector2(174,36),new Vector2(230,8),new Vector2(208,115));Circle(128,144,104,color);Circle(128,144,82,Paper);for(int mark=0;mark<5-index;mark++)Circle(88+mark*20,219,4,Ink,false);});}
        Save("smoke-word",()=>{Round(5,15,242,226,32,Gray);Circle(41,212,29,Gray);Circle(126,224,29,Gray);Circle(215,214,28,Gray);Round(22,34,212,180,20,Paper);});
    }
}
#endif

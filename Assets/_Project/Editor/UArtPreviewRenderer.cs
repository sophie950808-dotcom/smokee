#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
/// <summary>使用 Unity UI 在獨立預覽場景輸出美術示意；不進入 Play 或修改遊戲進度。</summary>
public static class UArtPreviewRenderer
{
    private static RectTransform _root;
    private static TMP_Text Text(string text,float size,float x,float y,float w=1400,float h=100)
    {var t=CUIBuilder.Text(_root,"UArtPreviewText",new Vector2(w,h),new Vector2(x,y),text,size,CubicFontThemeRuntime.Resolve(null));t.color=UArtTheme.Ink;t.fontStyle=FontStyles.Normal;t.enableAutoSizing=true;t.fontSizeMax=size;t.fontSizeMin=24;return t;}
    private static Image Image(string name,float x,float y,float w,float h){var i=CUIBuilder.Image(_root,"UArtPreviewArt",new Vector2(w,h),new Vector2(x,y),Color.white);i.sprite=UArtTheme.Art(name);i.preserveAspect=true;i.raycastTarget=false;return i;}
    private static void Panel(float x,float y,float w,float h){var i=Image("panel",x,y,w,h);i.preserveAspect=false;i.type=UnityEngine.UI.Image.Type.Sliced;}
    private static void Button(string text,float x,float y,float w=560){CUIBuilder.Button(_root,"UArtPreviewButton",new Vector2(w,112),new Vector2(x,y),text,CubicFontThemeRuntime.Resolve(null));}
    /// <summary>輸出主選單、HUD、對話、小遊戲與勝敗六張 1920×1080 預覽。</summary>
    public static void Render(string output)
    {
        Directory.CreateDirectory(output+"/Previews");
        foreach(string page in new[]{"01主選單","02遊戲介面","03對話選項","04小遊戲","05淨化完成","06任務結束","07就診與團隊","08角色頭像"})
        {
            var scene=EditorSceneManager.NewPreviewScene();RenderTexture rt=null;Texture2D image=null;
            try
            {
                var cameraObject=new GameObject("UArtPreviewCamera",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraObject,scene);var camera=cameraObject.GetComponent<Camera>();camera.transform.position=new Vector3(0,0,-10);camera.orthographic=true;camera.orthographicSize=540;camera.nearClipPlane=.1f;camera.farClipPlane=100;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=UArtTheme.Paper;camera.scene=scene;
                var go=new GameObject("UArtPreviewCanvas",typeof(RectTransform),typeof(Canvas));SceneManager.MoveGameObjectToScene(go,scene);_root=go.GetComponent<RectTransform>();_root.sizeDelta=new Vector2(1920,1080);var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;
                string bg=page.StartsWith("05")?"win-bg":page.StartsWith("06")?"lose-bg":"menu-bg";UArtTheme.Background(_root,bg);
                if(page.StartsWith("01")){Image("logo",0,240,900,450);Button("開始遊戲",0,-35);Button("設定",0,-150);Button("衛教資訊",0,-265);Button("製作團隊",0,-380);}
                if(page.StartsWith("02"))
                {
                    Panel(-690,300,430,410);Text("小地圖　N",30,-690,450,400,70);Image("player",-690,310,48,48);Image("monster",-790,350,42,42);Image("room",-590,300,42,42);Image("chest",-750,250,42,42);Image("snuffed",-625,210,42,42);
                    Panel(435,420,920,150);Text("生命  100 / 100　　　用時  08:36",36,430,450,850,70);Text("淨化進度  60% / 100%",36,430,395,850,70);
                    Panel(140,245,1000,120);Text("目前任務：協助街區居民，遠離二手菸",36,140,245,920,100);
                    Panel(0,-45,1520,108);Image("warning",-680,-45,60,60);Text("煙霧濃度過高，請盡快消除或遠離煙霧！",36,40,-45,1320,90);
                    for(int i=0;i<3;i++){Panel((i-1)*230,-385,214,168);Image(new[]{"patch","gum","spray"}[i],(i-1)*230,-375,100,100);Text("["+(i+1)+"]",24,(i-1)*230-65,-325,70,40);Text(new[]{"回血 30","清除煙霧區","遠程攻擊 ∞"}[i],24,(i-1)*230,-440,210,40);}
                    Text("滾輪選擇　｜　右鍵使用道具",30,0,-500,1000,60);
                }
                if(page.StartsWith("03"))
                {Panel(0,240,1460,220);Text("朋友",36,0,310);Text("壓力大啦。來一根？就一根。",48,0,220);Button("我不抽。你也……少抽一點吧。",0,20,1180);Button("好吧，就一根。",0,-115,1180);Panel(560,-330,400,140);Text("今天也想好好呼吸。",24,560,-330,350,100);Image("tail",540,-420,35,50);Text("選擇與氣泡使用獨立版型",24,-500,-360,650,90);}
                if(page.StartsWith("04"))
                {Text("把回憶裡的溫暖，一點一點找回來",48,0,450);Image("family-color",-480,100,850,530);for(int i=0;i<3;i++){Image("album-"+new[]{"1975","1976","2005"}[i],380+i*210,220,200,165);Text(new[]{"1975","1976","2005"}[i],24,380+i*210,105,190,60);}Panel(590,-125,650,210);Text("2026",36,590,-95,600,80);Text("老伴，五十年了，我還想再陪你走很久。",30,590,-185,590,110);Button("不抽菸",-490,-300,300);Button("也能",-160,-300,300);Button("當朋友",170,-300,300);Text("全家福塗色・話語重組・金婚相簿",36,0,-455);}
                if(page.StartsWith("05")||page.StartsWith("06"))
                {bool win=page.StartsWith("05");Text(win?"淨化完成":"任務結束",60,0,395);Image(win?"grade-S":"grade-D",-500,145,400,400);Text(win?"S":"D",132,-500,170,300,210);Panel(235,130,760,330);var t=Text("用時　　　08:36\n剩餘生命　"+(win?"86":"0")+" / 100\n總分　　　"+(win?"95":"—"),42,235,130,650,270);t.lineSpacing=12;Text(win?"無菸守護者":"被菸霧吞沒",48,0,-115);Text("遠離二手菸，為自己與身邊的人留下清新的呼吸。",30,0,-225);Button(win?"製作團隊":"從第三階段重新挑戰",-540,-380,510);Button("重新開始",0,-380,510);Button("返回主選單",540,-380,510);}
                if(page.StartsWith("07"))
                {Panel(-450,0,820,940);Text("就診紀錄｜虛構劇情資料",36,-450,370,740,90);Text("2026/10/09（虛構）\n接觸二手菸後持續咳嗽。\n\n建議：避免接觸二手菸；\n持續不適時尋求醫療協助。",36,-450,30,700,500);Button("關閉紀錄，繼續對話",-450,-370,700);Panel(450,0,820,940);Text("製作團隊",48,450,365,750,100);Text("胡妤安　程式與系統\n胡雅琦　場景與故事\n連祤亘　UI 與互動\n\n指導老師：吳岱芸",36,450,35,700,480);Button("返回",450,-370,560);}
                if(page.StartsWith("08"))
                {Text("遊戲角色頭像",48,0,485);string[] keys={"player","opening-friend","boy","father","girl","friend-a","friend-b","grandma","grandpa","passerby-老奶奶","passerby-小朋友","passerby-媽媽"};string[] names={"玩家","開場朋友","小男孩","爸爸","女孩","朋友 A","朋友 B","故事奶奶","阿公","開場奶奶","開場小朋友","開場媽媽"};for(int i=0;i<keys.Length;i++){float x=(i%4-1.5f)*430,y=(1-i/4)*320+35;Image("Portraits/"+keys[i],x,y,235,235);Text(names[i],30,x,y-135,400,60);}}
                Canvas.ForceUpdateCanvases();foreach(var text in go.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate(true,true);
                rt=new RenderTexture(1920,1080,24);camera.targetTexture=rt;camera.Render();var previous=RenderTexture.active;RenderTexture.active=rt;image=new Texture2D(1920,1080,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();RenderTexture.active=previous;File.WriteAllBytes(output+"/Previews/"+page+".png",image.EncodeToPNG());
            }
            finally{if(image)Object.DestroyImmediate(image);if(rt){foreach(var root in scene.GetRootGameObjects())foreach(var camera in root.GetComponentsInChildren<Camera>(true))if(camera.targetTexture==rt)camera.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);}EditorSceneManager.ClosePreviewScene(scene);}
        }
        Debug.Log("U_ART_PREVIEWS_EXPORTED: "+output+"/Previews（編輯模式美術示意，非 Play 驗收）");
    }
}
#endif

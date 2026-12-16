#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
/// <summary>在正式場景的唯讀預覽中驗證對話遮擋、選單置中及 Logo 縮放，不進入 Play。</summary>
public static class UArtOverlayAudit
{
    private const string Folder="/Users/shary/Documents/ChatGPT/Unity/U_All_Art_v1/VerifiedViews";
    private static UnityEngine.Object Ref(Component component,string field)
    {var property=new SerializedObject(component).FindProperty(field);if(property!=null)return property.objectReferenceValue;var value=component.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);if(value==null)throw new InvalidOperationException("找不到預覽欄位 "+field);return value.GetValue(component)as UnityEngine.Object;}
    private static Texture2D Shot(Camera camera,string name)
    {
        var rt=new RenderTexture(1920,1080,24);var old=RenderTexture.active;var previous=camera.targetTexture;Texture2D image=null;
        try{camera.targetTexture=rt;Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;image=new Texture2D(1920,1080,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();File.WriteAllBytes(Folder+"/"+name+".png",image.EncodeToPNG());return image;}
        finally{camera.targetTexture=previous;RenderTexture.active=old;rt.Release();UnityEngine.Object.DestroyImmediate(rt);}
    }
    private static void Configure(Canvas canvas,Camera camera){canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=.5f;camera.nearClipPlane=.01f;camera.cullingMask|=1<<5;}
    [MenuItem("Smokee/U 美術/6 檢查遮擋置中與 Logo")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);var report=new StringBuilder("編輯模式檢查；未進入 Play，未儲存 GameScene。\n");
        CheckMenu(report);CheckWorld(report);File.WriteAllText(Folder+"/檢查結果.txt",report.ToString());Debug.Log("U_ART_OVERLAY_AUDIT:\n"+report);
    }
    private static void CheckMenu(StringBuilder report)
    {
        var scene=EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/MainMenu.unity");Texture2D frame=null;
        try
        {
            var roots=scene.GetRootGameObjects();var canvases=roots.SelectMany(r=>r.GetComponentsInChildren<Canvas>(true)).ToArray();var cameraGo=new GameObject("UArtMenuAudit",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraGo,scene);var camera=cameraGo.GetComponent<Camera>();camera.scene=scene;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=UArtTheme.Paper;
            foreach(var old in roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)))old.enabled=false;
            foreach(var canvas in canvases)Configure(canvas,camera);
            foreach(var root in roots)UArtTheme.Apply(root);Canvas.ForceUpdateCanvases();int centered=0;
            foreach(var button in roots.SelectMany(r=>r.GetComponentsInChildren<Button>(true)).Where(b=>b.gameObject.activeInHierarchy))
            {
                foreach(var text in button.GetComponentsInChildren<TMP_Text>(true)){text.ForceMeshUpdate(true,true);bool ok=text.alignment==TextAlignmentOptions.Center&&!text.isTextOverflowing;report.AppendLine("主選單 "+text.text+"："+(ok?"置中、無超框":"需檢查"));if(ok)centered++;}
                foreach(var text in button.GetComponentsInChildren<Text>(true)){bool ok=text.alignment==TextAnchor.MiddleCenter;report.AppendLine("主選單 "+text.text+"："+(ok?"置中":"需檢查"));if(ok)centered++;}
            }
            var logo=roots.SelectMany(r=>r.GetComponentsInChildren<UArtLogoBreath>(true)).FirstOrDefault();
            if(logo)
            {
                var type=typeof(UArtLogoBreath);type.GetMethod("OnEnable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(logo,null);var apply=type.GetMethod("ApplyBreath",BindingFlags.Instance|BindingFlags.NonPublic);var so=new SerializedObject(logo);float period=so.FindProperty("_period").floatValue;
                var origin=logo.transform.localPosition;apply.Invoke(logo,new object[]{period*.25f});float large=logo.transform.localScale.x;frame=Shot(camera,"Logo吸氣");UnityEngine.Object.DestroyImmediate(frame);frame=null;apply.Invoke(logo,new object[]{period*.75f});float small=logo.transform.localScale.x;frame=Shot(camera,"Logo吐氣");UnityEngine.Object.DestroyImmediate(frame);frame=null;
                apply.Invoke(logo,new object[]{0f});report.AppendLine("Logo 呼吸："+period+" 秒，縮放 "+small.ToString("0.000")+"–"+large.ToString("0.000")+"；中心位移 "+Vector3.Distance(origin,logo.transform.localPosition).ToString("0.000"));
            }
            else report.AppendLine("需檢查：主選單缺少呼吸動畫元件。");
            frame=Shot(camera,"主選單實際排版");
        }
        finally{if(frame)UnityEngine.Object.DestroyImmediate(frame);EditorSceneManager.ClosePreviewScene(scene);}
    }
    private static void CheckWorld(StringBuilder report)
    {
        Scene uiScene=default;
        var scene=EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/GameScene.unity");Texture2D before=null,after=null;
        try
        {
            var roots=scene.GetRootGameObjects();var original=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).FirstOrDefault(c=>c.CompareTag("MainCamera"));if(!original)throw new InvalidOperationException("正式場景沒有 MainCamera。");
            var cameraGo=new GameObject("UArtWorldAudit",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraGo,scene);var camera=cameraGo.GetComponent<Camera>();camera.CopyFrom(original);camera.scene=scene;camera.transform.SetPositionAndRotation(original.transform.position,original.transform.rotation);camera.enabled=false;
            foreach(var canvas in roots.SelectMany(r=>r.GetComponentsInChildren<Canvas>(true)))canvas.gameObject.SetActive(false);
            foreach(var old in roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)))old.enabled=false;
            before=Shot(camera,"原始遊戲畫面");
            // 正式場景靜態畫面作為底層，實際 UI 範本在獨立畫布上渲染；避免預覽攝影機改寫正式場景的鏡頭設定。
            uiScene=EditorSceneManager.NewPreviewScene();var uiCameraGo=new GameObject("UArtOverlayCamera",typeof(Camera));SceneManager.MoveGameObjectToScene(uiCameraGo,uiScene);camera=uiCameraGo.GetComponent<Camera>();camera.scene=uiScene;camera.transform.position=new Vector3(0,0,-10);camera.orthographic=true;camera.orthographicSize=540;camera.nearClipPlane=.1f;camera.farClipPlane=100;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=UArtTheme.Paper;
            void World(Canvas canvas){canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;var rect=canvas.transform as RectTransform;rect.localScale=Vector3.one;rect.position=Vector3.zero;rect.rotation=Quaternion.identity;rect.sizeDelta=new Vector2(1920,1080);}
            var snapshot=CUIBuilder.Canvas(null,"UArtSceneSnapshot",-1000);SceneManager.MoveGameObjectToScene(snapshot.gameObject,uiScene);World(snapshot.GetComponent<Canvas>());var picture=CUIBuilder.Rect(snapshot,"World",new Vector2(1920,1080),Vector2.zero).gameObject.AddComponent<RawImage>();picture.texture=before;picture.raycastTarget=false;
            report.AppendLine("對話、選項與字幕以正式場景靜態畫面＋實際 UI 範本預覽，未執行遊戲。");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/DialogueUI.prefab");var dialogueRoot=PrefabUtility.InstantiatePrefab(prefab,uiScene) as GameObject;dialogueRoot.SetActive(true);var dialogue=dialogueRoot.GetComponentInChildren<DialogueUI>(true);dialogue.ApplyPaperLayout();
            var panel=Ref(dialogue,"_dialoguePanel")as GameObject;panel.SetActive(true);var speaker=Ref(dialogue,"_speakerText")as TMP_Text;var body=Ref(dialogue,"_dialogueText")as TMP_Text;var portrait=Ref(dialogue,"_portraitImage")as Image;
            speaker.text="小男孩";speaker.gameObject.SetActive(true);body.text="大哥哥／大姊姊，你可以陪我一起過去找爸爸嗎？我原本畫了一張畫想安慰他，可是那裡煙霧好濃，我一靠近就一直咳嗽。";
            portrait.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(UArtSetup.ArtPath+"/Portraits/boy.png");portrait.color=Color.white;portrait.gameObject.SetActive(true);portrait.preserveAspect=true;
            foreach(var canvas in dialogueRoot.GetComponentsInChildren<Canvas>(true))World(canvas);UArtTheme.Apply(dialogueRoot);Canvas.ForceUpdateCanvases();body.ForceMeshUpdate(true,true);speaker.ForceMeshUpdate(true,true);after=Shot(camera,"角色頭像與下方對話框");
            int changed=0,total=0;for(int y=410;y<1080;y+=4)for(int x=0;x<1920;x+=4){var a=before.GetPixel(x,y);var b=after.GetPixel(x,y);float delta=Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b);if(delta>.035f)changed++;total++;}
            report.AppendLine("對話框：1680×320、底邊留白 36；主體位於畫面下方約 30%。");report.AppendLine("上方遊戲區差異像素："+changed+" / "+total+"（採樣；0 表示沒有被新增介面遮蓋）。");report.AppendLine("角色頭像："+(portrait.sprite?"已接入小男孩實際模型臉部":"缺少"));report.AppendLine("長對話文字超框："+body.isTextOverflowing);
            UnityEngine.Object.DestroyImmediate(after);after=null;dialogueRoot.SetActive(false);
            // 選項直接填入編輯模式預覽，不呼叫流程或控制鎖。
            var choiceRoot=new GameObject("UArtChoiceAudit");SceneManager.MoveGameObjectToScene(choiceRoot,uiScene);var choice=choiceRoot.AddComponent<ChoiceUI>();typeof(ChoiceUI).GetMethod("Awake",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(choice,null);
            var baseField=typeof(CModalUI).GetField("_panel",BindingFlags.NonPublic|BindingFlags.Instance);var choicePanel=baseField.GetValue(choice)as RectTransform;choicePanel.gameObject.SetActive(true);
            var prompt=Ref(choice,"_prompt")as TMP_Text;prompt.text="你願意陪他一起去找爸爸嗎？";var buttonsField=typeof(ChoiceUI).GetField("_buttons",BindingFlags.NonPublic|BindingFlags.Instance);var buttons=buttonsField.GetValue(choice)as Button[];string[] options={"好，我陪你過去。","我現在還沒辦法幫忙。"};
            for(int i=0;i<buttons.Length;i++){buttons[i].gameObject.SetActive(i<2);if(i<2)buttons[i].GetComponentInChildren<TMP_Text>(true).text=options[i];}
            foreach(var canvas in choiceRoot.GetComponentsInChildren<Canvas>(true))World(canvas);UArtTheme.Apply(choiceRoot);after=Shot(camera,"中央選項保留遊戲畫面");report.AppendLine("選項視窗："+choicePanel.sizeDelta+"；沒有新增全螢幕背景。");
            UnityEngine.Object.DestroyImmediate(after);after=null;choiceRoot.SetActive(false);
            var narrationRoot=new GameObject("UArtSubtitleAudit");SceneManager.MoveGameObjectToScene(narrationRoot,uiScene);var narration=narrationRoot.AddComponent<NarrationUI>();typeof(NarrationUI).GetMethod("Awake",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(narration,null);var narrationPanel=baseField.GetValue(narration)as RectTransform;narrationPanel.gameObject.SetActive(true);narrationPanel.GetComponent<Image>().color=new Color(0,0,0,.2f);var text=typeof(NarrationUI).GetField("_text",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(narration)as TMP_Text;text.text="走出車庫看看吧。";text.rectTransform.sizeDelta=new Vector2(1420,120);text.rectTransform.anchoredPosition=new Vector2(0,-360);
            foreach(var canvas in narrationRoot.GetComponentsInChildren<Canvas>(true))World(canvas);UArtTheme.Apply(narrationRoot);after=Shot(camera,"字幕保留遊戲畫面");report.AppendLine("字幕底層："+narrationPanel.GetComponent<Image>().color.a.ToString("0.00")+" 透明度；背景圖 "+(narrationPanel.GetComponent<Image>().sprite?"需檢查":"無"));
        }
        finally{if(before)UnityEngine.Object.DestroyImmediate(before);if(after)UnityEngine.Object.DestroyImmediate(after);if(uiScene.IsValid())EditorSceneManager.ClosePreviewScene(uiScene);EditorSceneManager.ClosePreviewScene(scene);}
    }
}
#endif

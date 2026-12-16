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
/// <summary>檢查實際 C UI 範本的編輯模式呈現；不進入遊戲。</summary>
public static class UArtActualViewAudit
{
    private const string Output="/Users/shary/Documents/ChatGPT/Unity/U_All_Art_v1/ActualViews";
    private static void Invoke(Component c,string name,params object[] args){c.GetType().GetMethod(name,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance)?.Invoke(c,args);}
    [MenuItem("Smokee/U 美術/4 檢查實際介面排版")]
    public static void Run()
    {
        Directory.CreateDirectory(Output);var report=new StringBuilder("實際 Prefab 編輯模式排版檢查；不是 Play 流程驗收。\n");
        foreach(string view in new[]{"Settings","HealthInfo","Pause","Credit","ResultWin","ResultLose","Coloring","WordRebuild","PhotoAlbum"})
        {
            var scene=EditorSceneManager.NewPreviewScene();RenderTexture rt=null;Texture2D texture=null;
            try
            {
                string path=view=="Credit"?"C141628/CreditUI_C28":view.StartsWith("Result")?"ResultScreen":view=="Coloring"||view=="WordRebuild"||view=="PhotoAlbum"?"C1826/"+view:"C152917/SettingsAndInformation_C152917";
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/"+path+".prefab");var root=PrefabUtility.InstantiatePrefab(prefab,scene) as GameObject;
                foreach(Canvas canvas in root.GetComponentsInChildren<Canvas>(true))canvas.gameObject.SetActive(false);root.SetActive(true);
                if(view=="Settings")root.GetComponentInChildren<SettingsUI>(true).Show();
                if(view=="HealthInfo")root.GetComponentInChildren<HealthInfoUI>(true).Show();
                if(view=="Pause"){var pause=root.GetComponentInChildren<PauseMenuUI>(true);pause.EnsureView();Invoke(pause,"Changed",true);}
                if(view=="Credit")root.GetComponentInChildren<CreditUI>(true).Show();
                if(view.StartsWith("Result")){bool win=view=="ResultWin";root.GetComponentInChildren<ResultUI>(true).ShowResult(new ScoreResult{IsWin=win,Grade=win?"S":"D",Title=win?"無菸守護者":"被菸霧吞沒",ClearTimeSeconds=516,RemainingHp=win?86:0,TotalScore=win?95:0,CanRetryFromPhase3=!win,EndPhase=GamePhase.Phase3});}
                if(view=="Coloring"||view=="WordRebuild"||view=="PhotoAlbum"){var mini=root.GetComponentInChildren<MiniGameView>(true);mini.Begin(()=>{});if(view=="WordRebuild")((WordRebuildMiniGame)mini).BreakWords();}
                UArtTheme.Apply(root);
                var cameraObject=new GameObject("UArtAuditCamera",typeof(Camera));SceneManager.MoveGameObjectToScene(cameraObject,scene);var camera=cameraObject.GetComponent<Camera>();camera.transform.position=new Vector3(0,0,-10);camera.orthographic=true;camera.orthographicSize=540;camera.nearClipPlane=.1f;camera.farClipPlane=100;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=UArtTheme.Paper;camera.scene=scene;
                foreach(Canvas canvas in root.GetComponentsInChildren<Canvas>(true)){canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=camera;var rect=canvas.transform as RectTransform;rect.localScale=Vector3.one;rect.position=Vector3.zero;rect.rotation=Quaternion.identity;rect.sizeDelta=new Vector2(1920,1080);}
                Canvas.ForceUpdateCanvases();int count=0,overflow=0;
                foreach(TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))if(text.gameObject.activeInHierarchy&&text.enabled&&!string.IsNullOrEmpty(text.text))
                {text.ForceMeshUpdate(true,true);count++;if(text.isTextOverflowing&&!text.GetComponentInParent<ScrollRect>()){overflow++;report.AppendLine(view+" 超出文字框："+text.name+" | "+text.text.Replace("\n"," / "));}}
                rt=new RenderTexture(1920,1080,24);camera.targetTexture=rt;camera.Render();var old=RenderTexture.active;RenderTexture.active=rt;texture=new Texture2D(1920,1080,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1920,1080),0,0);texture.Apply();RenderTexture.active=old;File.WriteAllBytes(Output+"/"+view+".png",texture.EncodeToPNG());report.AppendLine(view+"："+count+" 個可見文字，超框 "+overflow);
            }
            catch(Exception error){report.AppendLine(view+"："+error);Debug.LogException(error);}
            finally{if(texture)UnityEngine.Object.DestroyImmediate(texture);if(rt){foreach(var root in scene.GetRootGameObjects())foreach(var camera in root.GetComponentsInChildren<Camera>(true))if(camera.targetTexture==rt)camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);}EditorSceneManager.ClosePreviewScene(scene);}
        }
        File.WriteAllText(Output+"/排版檢查.txt",report.ToString());Debug.Log("U_ART_ACTUAL_VIEWS_EXPORTED: "+Output);
    }
}
#endif

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
/// <summary>從 GameScene 既有角色擷取頭像；只讀場景引用，不修改 B 的場景或角色腳本。</summary>
public static class UArtPortraitCapture
{
    private const string Folder="Assets/_Project/Resources/UArt/Portraits";
    private const string CatalogPath="Assets/_Project/Resources/UArtPortraitCatalog.asset";
    [MenuItem("Smokee/U 美術/5 擷取角色頭像")]
    public static void Capture()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("請先停止遊戲。");
        Directory.CreateDirectory(Folder);var report=new StringBuilder("頭像來源：正式 GameScene 的既有角色；不修改場景。\n");
        var source=EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/GameScene.unity");
        var models=new Dictionary<string,Transform>();var excludedProps=new Dictionary<string,string>();
        try
        {
            var roots=source.GetRootGameObjects();
            T[] All<T>()where T:Component=>roots.SelectMany(r=>r.GetComponentsInChildren<T>(true)).ToArray();
            void Add(string key,Transform model){if(model&&!models.ContainsKey(key))models.Add(key,model);}
            foreach(var opening in All<OpeningSequence>())
            {
                Add("opening-friend",opening.smokingNPC);Add("player",opening.player);
                var so=new SerializedObject(opening);var profiles=so.FindProperty("_passerbyProfiles");
                if(profiles!=null)for(int i=0;i<profiles.arraySize;i++){var entry=profiles.GetArrayElementAtIndex(i);var model=entry.FindPropertyRelative("passerbyTransform").objectReferenceValue as Transform;var role=entry.FindPropertyRelative("roleName").stringValue;Add("passerby-"+role,model);var prop=entry.FindPropertyRelative("attackProp").objectReferenceValue as Transform;if(model&&prop&&prop.IsChildOf(model))excludedProps["passerby-"+role]=AnimationUtility.CalculateTransformPath(prop,model);}
            }
            foreach(var npc in All<SimpleStoryNPC>())Add(npc.storyIndex==1?"boy":npc.storyIndex==2?"girl":"grandma",npc.transform);
            foreach(var story in All<StoryLocationController>())
            {Add(story.storyIndex==1?"father":story.storyIndex==2?"friend-a":"grandpa",story.smokerNPC);if(story.storyIndex==2)Add("friend-b",story.secondaryNPC);}
            foreach(var director in All<StoryEventDirector>()){Add("boy",director.boyStreetNPC?director.boyStreetNPC.transform:null);Add("girl",director.girlStreetNPC?director.girlStreetNPC.transform:null);Add("grandma",director.grandmaStreetNPC?director.grandmaStreetNPC.transform:null);}
            foreach(var player in All<PlayerController>())Add("player",player.transform);
            foreach(var pair in models)
            {
                string path=Folder+"/"+pair.Key+".png";
                if(RenderFace(pair.Value,path,excludedProps.TryGetValue(pair.Key,out string excluded)?excluded:null,out string note))report.AppendLine(pair.Key+" ← "+pair.Value.name+"："+note);
                else report.AppendLine("需確認："+pair.Key+" ← "+pair.Value.name+"："+note);
            }
        }
        finally{EditorSceneManager.ClosePreviewScene(source);}
        AssetDatabase.Refresh();var catalog=AssetDatabase.LoadAssetAtPath<UArtPortraitCatalog>(CatalogPath);if(!catalog){catalog=ScriptableObject.CreateInstance<UArtPortraitCatalog>();AssetDatabase.CreateAsset(catalog,CatalogPath);}
        foreach(string file in Directory.GetFiles(Folder,"*.png"))
        {
            var importer=AssetImporter.GetAtPath(file)as TextureImporter;importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.spritePixelsPerUnit=100;importer.spriteBorder=Vector4.zero;importer.SaveAndReimport();
            string key=Path.GetFileNameWithoutExtension(file);var face=AssetDatabase.LoadAssetAtPath<Sprite>(file);catalog.Faces.RemoveAll(e=>e.Key==key);catalog.Faces.Add(new UArtPortraitCatalog.Entry{Key=key,Face=face});
        }
        EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssetIfDirty(catalog);
        foreach(string key in new[]{"player","opening-friend","boy","girl","grandma","father","friend-a","friend-b","grandpa"})if(!catalog.Faces.Any(e=>e.Key==key&&e.Face))report.AppendLine("需確認：缺少 "+key+" 頭像，不會使用灰色方塊代替。");
        Directory.CreateDirectory("/Users/shary/Documents/ChatGPT/Unity/U_All_Art_v1");File.WriteAllText("/Users/shary/Documents/ChatGPT/Unity/U_All_Art_v1/頭像對應檢查.txt",report.ToString());Debug.Log(report);
    }
    private static bool RenderFace(Transform model,string output,string excludedProp,out string note)
    {
        note="";var preview=EditorSceneManager.NewPreviewScene();RenderTexture rt=null;Texture2D image=null;
        try
        {
            var clone=UnityEngine.Object.Instantiate(model.gameObject);SceneManager.MoveGameObjectToScene(clone,preview);clone.transform.position=Vector3.zero;clone.transform.rotation=Quaternion.identity;
            if(!string.IsNullOrEmpty(excludedProp)){var prop=clone.transform.Find(excludedProp);if(prop)prop.gameObject.SetActive(false);}
            foreach(var behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))if(behaviour)behaviour.enabled=false;
            foreach(var canvas in clone.GetComponentsInChildren<Canvas>(true))canvas.enabled=false;
            foreach(var renderer in clone.GetComponentsInChildren<Renderer>(true))if(!(renderer is MeshRenderer)&&!(renderer is SkinnedMeshRenderer))renderer.enabled=false;
            clone.SetActive(true);Transform head=null;Vector3 facing=clone.transform.forward;
            foreach(var animator in clone.GetComponentsInChildren<Animator>(true)){animator.enabled=false;if(animator.isHuman&&animator.avatar){head=animator.GetBoneTransform(HumanBodyBones.Head);if(head){facing=animator.transform.forward;break;}}}
            if(!head)head=clone.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Head"||t.name.EndsWith(":Head")||t.name.EndsWith("_Head"));
            if(!head){note="找不到明確頭部骨架，未猜測臉部位置。";return false;}
            var renderers=clone.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled&&(r is SkinnedMeshRenderer||r is MeshRenderer)&&r.gameObject.activeSelf&&(string.IsNullOrEmpty(excludedProp)||!r.transform.IsChildOf(clone.transform.Find(excludedProp)))).ToArray();
            if(renderers.Length==0){note="角色沒有可用的網格，需確認模型。";return false;}
            foreach(var renderer in renderers){for(Transform t=renderer.transform;t&&t!=clone.transform;t=t.parent)t.gameObject.SetActive(true);if(renderer is SkinnedMeshRenderer skin)skin.updateWhenOffscreen=true;}
            var camGo=new GameObject("PortraitCamera",typeof(Camera));SceneManager.MoveGameObjectToScene(camGo,preview);var camera=camGo.GetComponent<Camera>();camera.scene=preview;camera.orthographic=true;Bounds bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);float framing=Mathf.Clamp(bounds.size.y*.2f,.27f,.42f);camera.orthographicSize=framing*.7f;camera.nearClipPlane=.01f;camera.farClipPlane=20;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=UArtTheme.Paper;
            Vector3 target=head.position+Vector3.up*(framing*.33f);camera.transform.position=target+facing*1.3f+Vector3.up*.025f;camera.transform.LookAt(target);
            var keyGo=new GameObject("PortraitLight",typeof(Light));SceneManager.MoveGameObjectToScene(keyGo,preview);var key=keyGo.GetComponent<Light>();key.type=LightType.Directional;key.intensity=1.5f;key.color=new Color(1,.94f,.84f);key.transform.rotation=Quaternion.Euler(25,180,0);
            var fillGo=new GameObject("PortraitFill",typeof(Light));SceneManager.MoveGameObjectToScene(fillGo,preview);var fill=fillGo.GetComponent<Light>();fill.type=LightType.Directional;fill.intensity=.6f;fill.transform.rotation=Quaternion.Euler(335,0,0);
            rt=new RenderTexture(512,512,24);camera.targetTexture=rt;camera.Render();var old=RenderTexture.active;RenderTexture.active=rt;image=new Texture2D(512,512,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,512,512),0,0);image.Apply();RenderTexture.active=old;
            Color corner=image.GetPixel(0,0);int different=0;for(int y=96;y<416;y+=8)for(int x=96;x<416;x+=8){Color p=image.GetPixel(x,y);if(Mathf.Abs(p.r-corner.r)+Mathf.Abs(p.g-corner.g)+Mathf.Abs(p.b-corner.b)>.1f)different++;}
            if(different<20){note="擷取畫面近乎空白，未匯入。";return false;}
            File.WriteAllBytes(output,image.EncodeToPNG());note="已擷取 512×512；仍需目視確認正面與取景。";return true;
        }
        finally{if(image)UnityEngine.Object.DestroyImmediate(image);if(rt){foreach(var root in preview.GetRootGameObjects())foreach(var camera in root.GetComponentsInChildren<Camera>(true))if(camera.targetTexture==rt)camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);}EditorSceneManager.ClosePreviewScene(preview);}
    }
}
#endif

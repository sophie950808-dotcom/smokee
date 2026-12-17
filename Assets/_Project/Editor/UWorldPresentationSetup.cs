#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
/// <summary>唯讀正式場景，擷取大遠景並繪製與實際位置一致的街道路網。</summary>
public static class UWorldPresentationSetup
{
    [MenuItem("Smokee/U 美術/9 套用階段配樂與實景介面")]
    public static void Setup()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("請先停止 Play。");
        try{CaptureWorld();ImportAudio();UArtSetup.Setup();UStoryPresentationSetup.Treasure();UStoryPresentationSetup.Apply();File.WriteAllText("/Users/shary/Documents/ChatGPT/Unity/UI_Refinement_v3/套用紀錄.txt",DateTime.Now+"\n全部套用完成。");}catch(Exception e){File.WriteAllText("/Users/shary/Documents/ChatGPT/Unity/UI_Refinement_v3/套用紀錄.txt",e.ToString());throw;}Debug.Log("UI_V3_SETUP_COMPLETE：實景背景、地圖與第一批介面已套用；未修改 GameScene。");
    }
    private static bool Named(Transform t,string word){for(;t;t=t.parent)if(!(word=="Road"&&t.name.Contains("Network"))&&t.name.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0)return true;return false;}
    private static void CaptureWorld()
    {
        string folder="Assets/_Project/Resources/UArt";Directory.CreateDirectory(folder);var scene=EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/GameScene.unity");RenderTexture rt=null;Texture2D shot=null;
        try
        {
            var renderers=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MeshRenderer>(true)).Where(r=>r.gameObject.activeInHierarchy).ToArray();
            var roads=renderers.Where(r=>Named(r.transform,"Road")&&!Named(r.transform,"Kerb")&&!Named(r.transform,"Sign")).ToArray();
            if(roads.Length==0)throw new InvalidOperationException("正式場景沒有可辨識的道路，未猜測地圖。");
            Bounds bounds=roads[0].bounds;foreach(var r in roads)bounds.Encapsulate(r.bounds);bounds.Expand(new Vector3(24,0,24));
            var texture=new Texture2D(1536,1536,TextureFormat.RGB24,false);var pixels=Enumerable.Repeat(new Color32(208,222,197,255),1536*1536).ToArray();
            void Box(Bounds b,Color32 color,int inset=0){int x0=Mathf.Clamp(Mathf.FloorToInt((b.min.x-bounds.min.x)/bounds.size.x*1536)+inset,0,1535),x1=Mathf.Clamp(Mathf.CeilToInt((b.max.x-bounds.min.x)/bounds.size.x*1536)-inset,0,1535);int y0=Mathf.Clamp(Mathf.FloorToInt((b.min.z-bounds.min.z)/bounds.size.z*1536)+inset,0,1535),y1=Mathf.Clamp(Mathf.CeilToInt((b.max.z-bounds.min.z)/bounds.size.z*1536)-inset,0,1535);for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)pixels[y*1536+x]=color;}
            foreach(var r in renderers.Where(r=>Named(r.transform,"House")||Named(r.transform,"Building")))if(r.bounds.size.x>2&&r.bounds.size.z>2&&bounds.Intersects(r.bounds))Box(r.bounds,new Color32(226,216,197,255));
            foreach(var r in roads)Box(r.bounds,new Color32(184,182,173,255));foreach(var r in roads)Box(r.bounds,new Color32(249,247,232,255),2);
            texture.SetPixels32(pixels);texture.Apply();File.WriteAllBytes(folder+"/street-map.png",texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);
            foreach(var canvas in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Canvas>(true)))canvas.gameObject.SetActive(false);
            foreach(var camera in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Camera>(true)))camera.enabled=false;
            var go=new GameObject("UWorldCapture",typeof(Camera));SceneManager.MoveGameObjectToScene(go,scene);var cam=go.GetComponent<Camera>();cam.scene=scene;cam.orthographic=false;cam.fieldOfView=53;cam.nearClipPlane=.1f;cam.farClipPlane=1500;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.64f,.74f,.70f);Vector3 center=bounds.center;center.y=0;cam.transform.position=center+new Vector3(38,22,-48);cam.transform.LookAt(center);
            var lightGo=new GameObject("UWorldCaptureLight",typeof(Light));SceneManager.MoveGameObjectToScene(lightGo,scene);var light=lightGo.GetComponent<Light>();light.type=LightType.Directional;light.intensity=1.3f;light.transform.rotation=Quaternion.Euler(50,25,0);
            rt=new RenderTexture(1920,1080,24);cam.targetTexture=rt;cam.Render();var previous=RenderTexture.active;RenderTexture.active=rt;shot=new Texture2D(1920,1080,TextureFormat.RGB24,false);shot.ReadPixels(new Rect(0,0,1920,1080),0,0);shot.Apply();RenderTexture.active=previous;cam.targetTexture=null;File.WriteAllBytes(folder+"/menu-world.png",shot.EncodeToPNG());
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);foreach(string path in new[]{folder+"/street-map.png",folder+"/menu-world.png"}){var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.wrapMode=TextureWrapMode.Clamp;importer.SaveAndReimport();}
            const string dataPath="Assets/_Project/Resources/UWorldMapData.asset";var data=AssetDatabase.LoadAssetAtPath<UWorldMapData>(dataPath);if(!data){data=ScriptableObject.CreateInstance<UWorldMapData>();AssetDatabase.CreateAsset(data,dataPath);}data.Streets=AssetDatabase.LoadAssetAtPath<Sprite>(folder+"/street-map.png");data.Center=new Vector2(bounds.center.x,bounds.center.z);data.Size=new Vector2(bounds.size.x,bounds.size.z);EditorUtility.SetDirty(data);AssetDatabase.SaveAssetIfDirty(data);
        }
        finally{if(shot)UnityEngine.Object.DestroyImmediate(shot);if(rt){rt.Release();UnityEngine.Object.DestroyImmediate(rt);}EditorSceneManager.ClosePreviewScene(scene);}
    }
    private static void ImportAudio()
    {
        string folder="Assets/_Project/Resources/UAudio";Directory.CreateDirectory(folder);
        const string source="/tmp/u-v3/Music";foreach(string file in Directory.Exists(source)?Directory.GetFiles(source,"*.mp3"):new string[0]){string destination=folder+"/"+Path.GetFileName(file);if(!File.Exists(destination)||!File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(destination)))File.Copy(file,destination,true);}
        foreach(string file in Directory.Exists(source)?Directory.GetFiles(source,"*.txt"):new string[0])File.Copy(file,folder+"/"+Path.GetFileName(file),true);
        if(File.Exists("/tmp/u-v3/SFX/interface/Audio/click_003.ogg"))File.Copy("/tmp/u-v3/SFX/interface/Audio/click_003.ogg",folder+"/ui-click-cc0.ogg",true);
        for(int i=0;i<2;i++)if(File.Exists("/tmp/u-v3/SFX/impact/Audio/impactPunch_medium_00"+i+".ogg"))File.Copy("/tmp/u-v3/SFX/impact/Audio/impactPunch_medium_00"+i+".ogg",folder+"/punch-"+i+".ogg",true);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);foreach(string file in Directory.GetFiles(folder,"*.mp3")){var importer=AssetImporter.GetAtPath(file)as AudioImporter;var settings=importer.defaultSampleSettings;settings.loadType=AudioClipLoadType.Streaming;settings.compressionFormat=AudioCompressionFormat.Vorbis;settings.quality=.65f;importer.defaultSampleSettings=settings;importer.forceToMono=true;importer.SaveAndReimport();}
    }
}
#endif

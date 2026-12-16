#if UNITY_EDITOR
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
/// <summary>更新授權的故事文案與真正寶箱位置的地圖；透過 Unity 資料 API 儲存。</summary>
public static class UStoryPresentationSetup
{
    /// <summary>縮短故事二後半段，保留醫療紀錄、朋友和解、場景動作與獎勵步驟。</summary>
    public static void Apply()
    {
        var treasure=AssetDatabase.LoadAssetAtPath<Texture2D>(UArtSetup.ArtPath+"/treasure-map.png");
        foreach(string guid in AssetDatabase.FindAssets("t:StoryEventData",new[]{"Assets/_Project"}))
        {
            var data=AssetDatabase.LoadAssetAtPath<StoryEventData>(AssetDatabase.GUIDToAssetPath(guid));string backup="/Users/shary/Documents/ChatGPT/Unity/UI_Refinement_v3/Originals/"+data.name+".json";if(!File.Exists(backup))File.WriteAllText(backup,EditorJsonUtility.ToJson(data,true));
            if(data.EventIndex==1&&data.Steps.Count>=17)
            {
                void Lines(int index,params string[] words){var step=data.Steps[index];if(step.Type!=StoryStepType.Dialogue)return;step.Dialogue=null;step.InlineDialogue=new List<DialogueLine>();for(int i=0;i<words.Length;i+=2)step.InlineDialogue.Add(new DialogueLine{Speaker=words[i],Text=words[i+1]});}
                Lines(10,"小梅","醫生提醒我要避免二手菸。我想和你們一起玩，但不想再讓自己不舒服。","朋友 A","對不起，我們之前沒有認真聽妳說。","小梅","我們是朋友，也能尊重彼此的選擇，對嗎？");
                Lines(11,"朋友 B","其實我也是怕不合群，才一直跟著抽。今天我不抽了。","朋友 A","原來大家都在勉強自己……當朋友不需要靠抽菸證明。","你","願意聽見彼此的感受，才是朋友。","朋友 A","對不起，我也不該讓路過的人吸到二手菸。");
                Lines(12,"朋友 A","我先把菸熄掉。以後會避開大家，也想試著戒菸。","朋友 B","我留下來陪妳，我們一起等他回來吃飯。","小梅","好！謝謝你們願意聽我說。");
                if(data.Steps[14].Type==StoryStepType.RewardTalk){data.Steps[14].Dialogue=null;data.Steps[14].InlineDialogue=new List<DialogueLine>{new DialogueLine{Speaker="小梅",Text="謝謝你陪我開口。原來說出自己的感受，不會讓真正的朋友離開。"},new DialogueLine{Speaker="小梅",Text="這是我看醫生時了解的戒菸輔助方法，希望你也能幫助其他需要的人。"}};}
            }
            foreach(var step in data.Steps){if(step.InlineDialogue!=null)for(int i=0;i<step.InlineDialogue.Count;i++){var line=step.InlineDialogue[i];line.Speaker=UStoryNames.Display(line.Speaker);step.InlineDialogue[i]=line;}if(step.Type==StoryStepType.Notice&&step.Prompt!=null&&step.Prompt.Contains("藏寶圖"))step.Image=treasure;}
            EditorUtility.SetDirty(data);AssetDatabase.SaveAssetIfDirty(data);
        }
    }
    /// <summary>從同一張街道路網標記真正寶箱座標，不猜測寶藏位置。</summary>
    public static void Treasure()
    {
        var data=Resources.Load<UWorldMapData>("UWorldMapData");if(!data)return;var scene=EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/GameScene.unity");
        try{var chest=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<TreasureChest>(true)).FirstOrDefault();if(!chest)throw new System.InvalidOperationException("找不到寶箱，未猜測寶藏位置。");var texture=new Texture2D(2,2);texture.LoadImage(File.ReadAllBytes(UArtSetup.ArtPath+"/street-map.png"));int w=texture.width,h=texture.height;var pixels=texture.GetPixels();
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){int i=y*w+x;Color c=pixels[i];float grain=Mathf.Sin(x*12.3f+y*6.7f)*.015f;bool road=c.r>.94f&&c.g>.93f;bool edge=Mathf.Abs(c.r-c.g)<.04f&&c.r<.8f;Color paper=new Color(.91f+grain,.82f+grain,.63f+grain);pixels[i]=road?new Color(.81f,.67f,.45f):edge?new Color(.40f,.30f,.20f):Color.Lerp(paper,new Color(.62f,.59f,.38f),c.g>c.r?.12f:.23f);}
            Vector2 uv=new Vector2((chest.transform.position.x-data.Center.x)/data.Size.x+.5f,(chest.transform.position.z-data.Center.y)/data.Size.y+.5f);int cx=Mathf.RoundToInt(uv.x*w),cy=Mathf.RoundToInt(uv.y*h);
            for(int y=Mathf.Max(0,cy-29);y<Mathf.Min(h,cy+30);y++)for(int x=Mathf.Max(0,cx-29);x<Mathf.Min(w,cx+30);x++){int dx=x-cx,dy=y-cy;float r=Mathf.Sqrt(dx*dx+dy*dy);if(Mathf.Abs(r-26)<2||Mathf.Abs(dx-dy)<5||Mathf.Abs(dx+dy)<5)pixels[y*w+x]=new Color(.67f,.16f,.12f);}
            texture.SetPixels(pixels);texture.Apply();string path=UArtSetup.ArtPath+"/treasure-map.png";File.WriteAllBytes(path,texture.EncodeToPNG());Object.DestroyImmediate(texture);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);File.WriteAllText("/Users/shary/Documents/ChatGPT/Unity/UI_Refinement_v3/寶藏座標.txt","寶箱世界座標："+chest.transform.position+"\n地圖相對座標："+uv);
        }finally{EditorSceneManager.ClosePreviewScene(scene);}
    }
}
#endif

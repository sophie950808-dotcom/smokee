#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>還原上一輪誤改的巢狀畫布，並在正式場景查看對話。</summary>
[InitializeOnLoad]
public static class UDialogueRecovery
{
    static UDialogueRecovery(){EditorApplication.playModeStateChanged+=Changed;}
    [MenuItem("Smokee/U 美術/30 還原對話與巢狀畫布")]
    public static void Restore()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode){Debug.LogWarning("請先停止 Play。");return;}
        foreach(string name in new[]{"DialogueUI","InventoryUI","BossHealthBar","QteBarUI"})
        {
            string path="Assets/_Project/Prefabs/"+name+".prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var canvas=root.GetComponent<Canvas>();
                canvas.renderMode=RenderMode.WorldSpace;
                var scaler=root.GetComponent<CanvasScaler>();if(scaler)Object.DestroyImmediate(scaler);
                var rect=(RectTransform)root.transform;
                rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.pivot=new Vector2(.5f,.5f);
                rect.sizeDelta=Vector2.zero;rect.anchoredPosition=Vector2.zero;
                rect.localPosition=Vector3.zero;rect.localRotation=Quaternion.identity;rect.localScale=Vector3.one;
                PrefabUtility.SaveAsPrefabAsset(root,path);
                Debug.Log($"DIALOGUE_RECOVERY restored {name} scale={rect.localScale} mode={canvas.renderMode}");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
    }
    [MenuItem("Smokee/U 美術/31 進入正式對話檢查")]
    public static void Start()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode||EditorSceneManager.GetActiveScene().isDirty){Debug.LogWarning("請先停止 Play；有未儲存場景時不切換。");return;}
        SessionState.SetString("UDialogueRecovery.Previous",EditorSceneManager.GetActiveScene().path);
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/GameScene.unity");
        EditorApplication.isPlaying=true;
    }
    [MenuItem("Smokee/U 美術/32 顯示正式對話並讀取尺寸")]
    public static void Inspect()
    {
        if(!Application.isPlaying||!DialogueUI.Instance){Debug.LogWarning("請先進入正式場景 Play。");return;}
        var ui=DialogueUI.Instance;
        if(!ui.IsShowing)ui.Show(new[]{new DialogueLine{Speaker="胡奶奶",Text="謝謝你願意幫忙！讓我們一起把城市變得更乾淨吧。"},new DialogueLine{Speaker="胡奶奶",Text="二手菸會危害周遭的人，謝謝你守護家人的健康。"}},null);
        Canvas.ForceUpdateCanvases();
        foreach(var c in ui.GetComponentsInChildren<Canvas>(true))
            Debug.Log($"DIALOGUE_RECOVERY LIVE {c.name} root={c.isRootCanvas} scale={c.transform.localScale} rect={((RectTransform)c.transform).rect.size} parent={c.transform.parent}");
        Debug.Log($"DIALOGUE_RECOVERY showing={ui.IsShowing}");
    }
    private static void Changed(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredEditMode)return;
        string previous=SessionState.GetString("UDialogueRecovery.Previous","");SessionState.EraseString("UDialogueRecovery.Previous");
        if(!string.IsNullOrEmpty(previous))EditorApplication.delayCall+=()=>EditorSceneManager.OpenScene(previous);
    }
}
#endif

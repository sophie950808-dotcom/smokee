#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
/// <summary>用正式場景與既有開發跳關檢查 Boss 登場；不寫入場景。</summary>
[InitializeOnLoad]
public static class UBossSyncReview
{
    static UBossSyncReview(){EditorApplication.playModeStateChanged+=Changed;}
    [MenuItem("Smokee/U 美術/19 從正式 Boss 登場驗收")]
    public static void Start()
    {
        if(EditorApplication.isPlaying){Debug.LogWarning("請先停止 Play 再進入正式 Boss 驗收。");return;}
        if(EditorSceneManager.GetActiveScene().isDirty){Debug.LogWarning("場景有未儲存的變更，未切換驗收場景。");return;}
        SessionState.SetString("UBossSyncReview.Previous",EditorSceneManager.GetActiveScene().path);
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/GameScene.unity");
        SessionState.SetBool("UBossSyncReview.Jump",true);EditorApplication.isPlaying=true;
    }
    private static void Changed(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("UBossSyncReview.Jump",false))
        {
            SessionState.SetBool("UBossSyncReview.Jump",false);
            EditorApplication.delayCall+=()=>{if(PhaseManager.Instance)PhaseManager.Instance.DevJumpToPhase3();};
        }
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            string previous=SessionState.GetString("UBossSyncReview.Previous","");SessionState.EraseString("UBossSyncReview.Previous");
            if(!string.IsNullOrEmpty(previous))EditorApplication.delayCall+=()=>EditorSceneManager.OpenScene(previous);
        }
    }
}
#endif

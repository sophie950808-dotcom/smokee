#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
/// <summary>僅供編輯器驗收；使用範例數據，不寫入場景。</summary>
public static class UR3Review
{
    private static double _readyAt;
    [MenuItem("Smokee/U 美術/16 Play 預覽結算與結束頁")]
    public static void Preview()
    {
        if(!EditorApplication.isPlaying){EditorApplication.playModeStateChanged-=Entered;EditorApplication.playModeStateChanged+=Entered;EditorApplication.isPlaying=true;}
        else Show();
    }
    private static void Entered(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;
        EditorApplication.playModeStateChanged-=Entered;_readyAt=EditorApplication.timeSinceStartup+.5;EditorApplication.update+=Wait;
    }
    private static void Wait(){if(EditorApplication.timeSinceStartup<_readyAt)return;EditorApplication.update-=Wait;if(EditorApplication.isPlaying)Show();}
    private static void Show()
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/C141628/EndScreens_C14C28.prefab");
        var go=Object.Instantiate(prefab);go.name="R3_RuntimeReview_NotSaved";
        var result=go.GetComponentInChildren<ResultUI>(true);result.gameObject.SetActive(true);
        result.ShowResult(new ScoreResult{IsWin=true,RemainingHp=80,ClearTimeSeconds=522,TotalScore=96,Grade="S",Title="無菸守護者"});
        Debug.Log("R3_REVIEW: 已開啟正式 Prefab 的結算預覽，數據為範例。停止 Play 自動清除，不存場景。");
    }
}
#endif

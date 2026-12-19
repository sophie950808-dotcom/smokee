#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
/// <summary>由 Unity 正式匯入使用者提供的 Babble Voice 套件，保留套件 GUID。</summary>
public static class UBabbleImport
{
    [MenuItem("Smokee/U 美術/14 匯入 Babble Voice")]
    public static void Import()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new System.InvalidOperationException("請先停止 Play。");
        if(AssetDatabase.IsValidFolder("Assets/BabbleVoice")){Debug.Log("BABBLE_IMPORT: 套件已存在，略過重複匯入。");return;}
        AssetDatabase.ImportPackage("/Users/shary/Desktop/BabbleVoice/BabbleVoice.unitypackage",false);
        Debug.Log("BABBLE_IMPORT: 已由使用者提供的套件匯入。");
    }
}
#endif

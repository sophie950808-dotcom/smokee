#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Linq;
using UnityEngine;
/// <summary>以現有素材檢查骨架、手機與登場音效；停止 Play 自動移除演出物件。</summary>
public sealed class UStoryMotionReview:EditorWindow
{
    [MenuItem("Smokee/U 美術/18 檢查角色手機動畫")]
    public static void Open(){var window=GetWindow<UStoryMotionReview>("角色動畫檢查");window._showCough=false;window._role=-1;}
    private bool _showCough;
    private int _role=-1;
    private Scene _sourceScene;
    private Transform _source;
    private string _roleName;
    [MenuItem("Smokee/U 美術/21 驗收接受路線 老奶奶")]
    public static void Grandma()=>Role(0);
    [MenuItem("Smokee/U 美術/22 驗收接受路線 小朋友")]
    public static void Child()=>Role(1);
    [MenuItem("Smokee/U 美術/23 驗收接受路線 媽媽")]
    public static void Mom()=>Role(2);
    private static void Role(int index)
    {
        var window=GetWindow<UStoryMotionReview>("角色動畫檢查");window._showCough=true;window._role=index;
        if(!window._sourceScene.IsValid())window._sourceScene=EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/GameScene.unity");
        var opening=window._sourceScene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<OpeningSequence>(true)).First();
        var profiles=new SerializedObject(opening).FindProperty("_passerbyProfiles");var profile=profiles.GetArrayElementAtIndex(index);
        window._source=profile.FindPropertyRelative("passerbyTransform").objectReferenceValue as Transform;
        window._roleName=profile.FindPropertyRelative("roleName").stringValue;
        Debug.Log($"ROLE_REVIEW {window._roleName}: {window._source}");
    }
    private void OnEnable(){EditorApplication.playModeStateChanged+=PlayChanged;}
    private void PlayChanged(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredEditMode)CloseSource();}
    private void CloseSource(){if(_sourceScene.IsValid())EditorSceneManager.ClosePreviewScene(_sourceScene);_sourceScene=default;_source=null;}
    private void OnDisable(){EditorApplication.playModeStateChanged-=PlayChanged;CloseSource();}

    [MenuItem("Smokee/U 美術/20 檢查人物咳嗽動畫")]
    public static void OpenCough(){var window=GetWindow<UStoryMotionReview>("角色動畫檢查");window._showCough=true;}
    private void OnInspectorUpdate(){Repaint();}
    private void OnGUI()
    {
        if(!Application.isPlaying){GUILayout.Label("請在 Play 模式開啟此檢查窗；不儲存場景。");return;}
        var data=Resources.Load<UStoryAnimationLibrary>("UStoryAnimationLibrary");
        if(!data){GUILayout.Label("動畫資料未接上");return;}
        if(_showCough){GUILayout.Label(_role>=0?_roleName:"咳嗽預覽");var source=_role>=0?_source:data.DramaB.transform;if(source)UStoryModelPreview.WarningInRect(new Rect(0,40,position.width,position.height-150),source);}

        else UStoryModelPreview.Phone(new Rect(0,20,position.width,position.height-120),Mathf.FloorToInt(Time.unscaledTime/2)%3);
        if(GUI.Button(new Rect(10,position.height-95,220,32),_showCough?"檢查手機":"檢查人物咳嗽"))_showCough=!_showCough;
        if(GUI.Button(new Rect(10,position.height-55,220,40),"預聽 Boss 玻璃與邪笑")){UStageAudio.Cue("boss-glass-shatter",1);UStageAudio.Cue("boss-evil-laugh",.95f);}
    }
}
#endif

using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// A12 的 Editor 選單工具（Unity 上方選單 Tools/Smokee）。
/// 1. 建立教學發光提示 Prefab（巢狀結構，A 和 B 分開改不同檔案）：
///    - TutorialMarker.prefab（A）└ TutorialMarkerVisual.prefab（B）：暫時是半透明黃色圓柱，沒有碰撞體
///    B 的 Visual Prefab 已經存在時不會覆蓋。
/// 2. 在 TestScene_A 放發光位置與教學菸怪，並拖進 TutorialManager 的欄位。
/// </summary>
public static class TutorialSetupTools
{
    private const string PrefabFolder = "Assets/_Project/Prefabs/Tutorial";
    private const string MarkerPrefabPath = PrefabFolder + "/TutorialMarker.prefab";
    private const string VisualPrefabPath = PrefabFolder + "/TutorialMarkerVisual.prefab";
    private const string MaterialFolder = "Assets/_Project/Materials/Tutorial";
    private const string MaterialPath = MaterialFolder + "/TutorialMarker_Placeholder.mat";
    private const string MonsterPrefabPath = "Assets/_Project/Prefabs/SmokeMonster_Small.prefab";
    private const string ScenePath = "Assets/_Project/Scenes/TestScene_A.unity";
    private const string RootName = "A12_TutorialTest";

    /// <summary>第 2 步的發光位置、第 3／4 步的教學菸怪（玩家出生點右後方的空地）。</summary>
    private static readonly Vector3 MoveTargetPosition = new Vector3(14f, 0f, -24f);
    private static readonly Vector3 MonsterPosition = new Vector3(14f, 1.07f, -34f);

    /// <summary>選單：在 TestScene_A 放新手教學測試區（重複執行會先刪掉舊的再重放）。</summary>
    [MenuItem("Tools/Smokee/A - A12 放置新手教學測試區")]
    public static void BuildTutorialTestMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            EditorUtility.DisplayDialog("找不到場景", "找不到 " + ScenePath + "，請確認場景存在。", "好");
            return;
        }
        GameObject monsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabPath);
        if (monsterPrefab == null)
        {
            EditorUtility.DisplayDialog("找不到菸怪 Prefab", "找不到 " + MonsterPrefabPath + "。", "好");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        CreateMarkerPrefabs();
        GameObject markerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MarkerPrefabPath);

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            if (rootObject.name == RootName)
            {
                Object.DestroyImmediate(rootObject);
            }
        }

        TutorialManager tutorial = Object.FindFirstObjectByType<TutorialManager>(FindObjectsInactive.Include);
        if (tutorial == null)
        {
            EditorUtility.DisplayDialog("找不到 TutorialManager",
                "TestScene_A 裡沒有 TutorialManager，請先執行「A - A11 設定 TestScene_A」。", "好");
            return;
        }

        Transform root = new GameObject(RootName).transform;

        Transform moveTarget = new GameObject("Tutorial_MoveTarget").transform;
        moveTarget.SetParent(root, false);
        moveTarget.position = MoveTargetPosition;

        GameObject monster = (GameObject)PrefabUtility.InstantiatePrefab(monsterPrefab, scene);
        monster.name = "Tutorial_Monster";
        monster.transform.SetParent(root, false);
        monster.transform.position = MonsterPosition;

        SerializedObject serialized = new SerializedObject(tutorial);
        serialized.FindProperty("_moveTarget").objectReferenceValue = moveTarget;
        serialized.FindProperty("_tutorialMonster").objectReferenceValue = monster.GetComponent<SmokeMonster>();
        serialized.FindProperty("_markerPrefab").objectReferenceValue = markerPrefab;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        EditorUtility.DisplayDialog("完成",
            "新手教學測試區已放好並存檔：玩家出生點右後方（東南邊）。\n" +
            "・Tutorial_MoveTarget：第 2 步的發光位置\n" +
            "・Tutorial_Monster：教學菸怪\n" +
            "・GameManager 的 TutorialManager 三個欄位已經拖好\n\n" +
            "測試：按 Play → F6 拒絕香菸 → F7 開場結束 → 按照左上角的任務提示做。", "好");
    }

    /// <summary>建立 TutorialMarkerVisual.prefab（B）與 TutorialMarker.prefab（A）；已經存在就不覆蓋。</summary>
    private static void CreateMarkerPrefabs()
    {
        EnsureFolder(PrefabFolder);

        if (AssetDatabase.LoadAssetAtPath<GameObject>(VisualPrefabPath) == null)
        {
            GameObject visualRoot = new GameObject("TutorialMarkerVisual");
            GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder.name = "Placeholder_Beam";
            cylinder.transform.SetParent(visualRoot.transform, false);
            // Unity 的圓柱原本高 2、直徑 1：放大成直徑 1.6、高 4，中心比目標高 1 公尺
            cylinder.transform.localPosition = new Vector3(0f, 1f, 0f);
            cylinder.transform.localScale = new Vector3(1.6f, 2f, 1.6f);
            Object.DestroyImmediate(cylinder.GetComponent<Collider>());
            Renderer renderer = cylinder.GetComponent<Renderer>();
            renderer.sharedMaterial = GetOrCreateMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            PrefabUtility.SaveAsPrefabAsset(visualRoot, VisualPrefabPath);
            Object.DestroyImmediate(visualRoot);
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(MarkerPrefabPath) == null)
        {
            GameObject markerRoot = new GameObject("TutorialMarker");
            GameObject visualAsset = AssetDatabase.LoadAssetAtPath<GameObject>(VisualPrefabPath);
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(visualAsset);
            visual.transform.SetParent(markerRoot.transform, false);

            PrefabUtility.SaveAsPrefabAsset(markerRoot, MarkerPrefabPath);
            Object.DestroyImmediate(markerRoot);
        }

        AssetDatabase.SaveAssets();
    }

    /// <summary>半透明的黃色材質（URP Unlit，不受光影影響，看起來像在發光）。</summary>
    private static Material GetOrCreateMaterial()
    {
        EnsureFolder(MaterialFolder);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null)
        {
            return material;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            Debug.LogWarning("TutorialSetupTools：找不到 URP Unlit Shader，改用 Standard。");
            shader = Shader.Find("Standard");
        }

        material = new Material(shader);
        Color color = new Color(1f, 0.9f, 0.2f, 0.35f);
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }
        else
        {
            material.color = color;
        }

        // 切成透明
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent;

        AssetDatabase.CreateAsset(material, MaterialPath);
        return material;
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
        {
            return;
        }

        string parent = Path.GetDirectoryName(folderPath).Replace('\\', '/');
        string folderName = Path.GetFileName(folderPath);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folderName);
    }
}

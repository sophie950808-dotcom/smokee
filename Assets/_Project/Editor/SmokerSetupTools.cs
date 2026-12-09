using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// A16-2 的 Editor 選單工具（Unity 上方選單 Tools/Smokee）。
/// 1. 建立 4 位吸菸 NPC 的 Prefab（巢狀結構，A 和 B 分開改不同檔案），放在 Assets/_Project/Prefabs/Smokers/：
///    - SmokerNPC_Dad／FriendA／FriendB／Grandpa.prefab（A）：SmokerNPC、SmokeSource（半徑 4、不受拒絕影響、一開始不冒煙）、膠囊碰撞體
///      └ SmokerNPCVisual_○○.prefab（B）：外觀（暫時是棕色膠囊＋手上的橘色小方塊當作菸，沒有碰撞體）
///    B 的 Visual Prefab 已經存在時不會覆蓋；A 的 Prefab 已經存在時會先詢問。
/// 2. 在 TestScene_A 的 BOSS 戰測試區四個角落放 4 位吸菸 NPC（重複執行會先刪掉舊的再重放）。
/// </summary>
public static class SmokerSetupTools
{
    private const string PrefabFolder = "Assets/_Project/Prefabs/Smokers";
    private const string MaterialFolder = "Assets/_Project/Materials/Smokers";
    private const string ScenePath = "Assets/_Project/Scenes/TestScene_A.unity";
    private const string RootName = "A16_SmokerNPCs";
    private const float SmokeRadius = 4f;

    /// <summary>4 位吸菸者：檔名用的代號、顯示名字、暫時外觀顏色。</summary>
    private static readonly (string key, string displayName, Color color)[] Smokers =
    {
        ("Dad", "爸爸", new Color(0.45f, 0.32f, 0.22f)),
        ("FriendA", "北友會朋友（一）", new Color(0.5f, 0.38f, 0.25f)),
        ("FriendB", "北友會朋友（二）", new Color(0.4f, 0.28f, 0.2f)),
        ("Grandpa", "阿公", new Color(0.55f, 0.45f, 0.35f)),
    };

    /// <summary>測試區（中心 (0, 0, 45)，30 x 30）四個角落附近，彼此和 BOSS 的煙霧都不重疊。</summary>
    private static readonly Vector3[] TestPositions =
    {
        new Vector3(-11f, 0f, 34f),
        new Vector3(11f, 0f, 34f),
        new Vector3(-11f, 0f, 57f),
        new Vector3(11f, 0f, 57f),
    };

    private static readonly Vector3 ArenaCenter = new Vector3(0f, 0f, 45f);

    /// <summary>選單：建立（或更新）4 位吸菸 NPC 的 Prefab。</summary>
    [MenuItem("Tools/Smokee/A - A16 建立吸菸 NPC Prefab")]
    public static void CreatePrefabsMenu()
    {
        string report = CreatePrefabs(true);
        EditorUtility.DisplayDialog("A16 吸菸 NPC Prefab", (string.IsNullOrEmpty(report) ? "沒有需要建立的 Prefab。" : report) +
            "\n\nB 之後換外觀：只打開 SmokerNPCVisual_○○.prefab，刪掉暫時的膠囊，放入模型、動畫、菸的粒子。" +
            "不要改 SmokerNPC_○○.prefab，Visual 裡不要加碰撞體或腳本邏輯。", "好");
    }

    /// <summary>選單：在 TestScene_A 放 4 位吸菸 NPC。</summary>
    [MenuItem("Tools/Smokee/A - A16 放置吸菸 NPC 測試物件")]
    public static void PlaceInTestSceneMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            EditorUtility.DisplayDialog("找不到場景", "找不到 " + ScenePath + "，請確認場景存在。", "好");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        string prefabReport = CreatePrefabs(false);

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        bool hasBoss = false;
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            if (rootObject.name == RootName)
            {
                Object.DestroyImmediate(rootObject);
                continue;
            }
            if (rootObject.GetComponentInChildren<BossController>(true) != null)
            {
                hasBoss = true;
            }
        }
        bool hasOtherSmokers = Object.FindFirstObjectByType<SmokerNPC>(FindObjectsInactive.Include) != null;

        Transform root = new GameObject(RootName).transform;
        for (int i = 0; i < Smokers.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(Smokers[i].key));
            if (prefab == null)
            {
                Debug.LogWarning("SmokerSetupTools：找不到 " + PrefabPath(Smokers[i].key) + "。");
                continue;
            }
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetParent(root, false);
            instance.transform.position = TestPositions[i];
            Vector3 toCenter = ArenaCenter - TestPositions[i];
            toCenter.y = 0f;
            instance.transform.rotation = Quaternion.LookRotation(toCenter);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string message = "已在 BOSS 戰測試區四個角落放好 4 位吸菸 NPC 並存檔（" + RootName + "）。\n" +
                         (string.IsNullOrEmpty(prefabReport) ? "" : prefabReport + "\n") +
                         "\n他們在第一、二階段會藏起來；按 Shift + 2 進入第三階段後出現，BOSS 戰開始後抽菸。";
        if (!hasBoss)
        {
            message += "\n\n注意：場景裡沒有 BOSS。請先執行「A - A14 放置 BOSS 戰測試區」。";
        }
        if (hasOtherSmokers)
        {
            message += "\n\n注意：場景裡原本就有其他 SmokerNPC（不在 " + RootName + " 底下），請確認是不是多放了。";
        }
        EditorUtility.DisplayDialog("完成", message, "好");
    }

    private static string PrefabPath(string key) => PrefabFolder + "/SmokerNPC_" + key + ".prefab";
    private static string VisualPath(string key) => PrefabFolder + "/SmokerNPCVisual_" + key + ".prefab";

    /// <summary>建立 4 組 Prefab。askOverwrite = true 時 A 的 Prefab 已經存在會詢問；false 時跳過。回傳做了什麼。</summary>
    private static string CreatePrefabs(bool askOverwrite)
    {
        EnsureFolder(PrefabFolder);
        EnsureFolder(MaterialFolder);
        string report = "";
        bool? overwriteAll = null;

        foreach (var smoker in Smokers)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(VisualPath(smoker.key)) == null)
            {
                CreateVisualPrefab(smoker.key, smoker.color);
                report += "已建立 SmokerNPCVisual_" + smoker.key + ".prefab（B 負責，暫時外觀）。\n";
            }

            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(smoker.key)) != null;
            if (exists)
            {
                if (!askOverwrite)
                {
                    continue;
                }
                if (overwriteAll == null)
                {
                    overwriteAll = EditorUtility.DisplayDialog("覆蓋吸菸 NPC Prefab？",
                        "SmokerNPC_○○.prefab 已經存在。覆蓋會把 Inspector 數值恢復成預設（場景裡的引用不會斷）。\nB 的 Visual Prefab 不會被覆蓋。",
                        "覆蓋", "保留原本的");
                }
                if (overwriteAll == false)
                {
                    continue;
                }
            }

            CreateNpcPrefab(smoker.key, smoker.displayName);
            report += "已建立 SmokerNPC_" + smoker.key + ".prefab（" + smoker.displayName + "）。\n";
        }

        AssetDatabase.SaveAssets();
        return report.TrimEnd('\n');
    }

    /// <summary>SmokerNPCVisual_○○.prefab：棕色膠囊（高 1.8）＋手上的橘色小方塊（菸），都沒有碰撞體。</summary>
    private static void CreateVisualPrefab(string key, Color color)
    {
        Material bodyMaterial = GetOrCreateMaterial("Smoker_" + key + "_Placeholder", color);
        Material cigaretteMaterial = GetOrCreateMaterial("Smoker_Cigarette_Placeholder", new Color(1f, 0.55f, 0.1f));

        GameObject root = new GameObject("SmokerNPCVisual_" + key);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Placeholder_Body";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.GetComponent<Renderer>().sharedMaterial = bodyMaterial;

        GameObject cigarette = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cigarette.name = "Placeholder_Cigarette";
        cigarette.transform.SetParent(root.transform, false);
        cigarette.transform.localPosition = new Vector3(0.3f, 1.3f, 0.4f);
        cigarette.transform.localScale = new Vector3(0.05f, 0.05f, 0.2f);
        Object.DestroyImmediate(cigarette.GetComponent<Collider>());
        cigarette.GetComponent<Renderer>().sharedMaterial = cigaretteMaterial;

        PrefabUtility.SaveAsPrefabAsset(root, VisualPath(key));
        Object.DestroyImmediate(root);
    }

    /// <summary>SmokerNPC_○○.prefab：SmokerNPC（名字）、SmokeSource（半徑 4）、膠囊碰撞體（實心）＋巢狀外觀。</summary>
    private static void CreateNpcPrefab(string key, string displayName)
    {
        GameObject root = new GameObject("SmokerNPC_" + key);

        CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
        collider.center = new Vector3(0f, 0.9f, 0f);
        collider.height = 1.8f;
        collider.radius = 0.35f;

        SmokeSource smokeSource = root.AddComponent<SmokeSource>();
        SmokerNPC npc = root.AddComponent<SmokerNPC>();

        GameObject visual = AssetDatabase.LoadAssetAtPath<GameObject>(VisualPath(key));
        if (visual != null)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(visual);
            instance.transform.SetParent(root.transform, false);
        }

        SerializedObject serializedSmoke = new SerializedObject(smokeSource);
        serializedSmoke.FindProperty("_radius").floatValue = SmokeRadius;
        serializedSmoke.FindProperty("_affectedByRefusal").boolValue = false;
        serializedSmoke.FindProperty("_isEmitting").boolValue = false;
        serializedSmoke.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject serializedNpc = new SerializedObject(npc);
        serializedNpc.FindProperty("_displayName").stringValue = displayName;
        serializedNpc.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(key));
        Object.DestroyImmediate(root);
    }

    private static Material GetOrCreateMaterial(string materialName, Color color)
    {
        string path = MaterialFolder + "/" + materialName + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogWarning("SmokerSetupTools：找不到 URP Lit Shader，改用 Standard。");
            shader = Shader.Find("Standard");
        }

        material = new Material(shader);
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
        }
        else
        {
            material.color = color;
        }

        AssetDatabase.CreateAsset(material, path);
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

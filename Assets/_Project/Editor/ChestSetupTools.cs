using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// A17 的 Editor 選單工具（Unity 上方選單 Tools/Smokee）。
/// 1. 建立寶箱 Prefab（巢狀結構，A 和 B 分開改不同檔案）：
///    - TreasureChest.prefab（A）：TreasureChest 腳本、InteractPoint、VisualRoot（實心碰撞體）
///      └ TreasureChestVisual.prefab（B）：外觀（暫時是棕色方塊＋金色長條，沒有碰撞體）
///    B 的 Visual Prefab 已經存在時不會覆蓋；A 的 Prefab 已經存在時會先詢問。
/// 2. 在 TestScene_A 放寶箱，並放入 C 的背包 InventoryUI.prefab（只放一份實例，不修改 C 的 Prefab）。
/// </summary>
public static class ChestSetupTools
{
    private const string ChestPrefabFolder = "Assets/_Project/Prefabs/Chest";
    private const string ChestPrefabPath = ChestPrefabFolder + "/TreasureChest.prefab";
    private const string ChestVisualPrefabPath = ChestPrefabFolder + "/TreasureChestVisual.prefab";
    private const string MaterialFolder = "Assets/_Project/Materials/Chest";
    private const string InventoryPrefabPath = "Assets/_Project/Prefabs/InventoryUI.prefab";
    private const string ScenePath = "Assets/_Project/Scenes/TestScene_A.unity";
    private const string RootName = "A17_ChestTest";

    /// <summary>寶箱在 TestScene_A 的位置（玩家出生點的左側，避開舊的測試物件與煙霧來源）。</summary>
    private static readonly Vector3 ChestPosition = new Vector3(-18f, 0f, -12f);

    /// <summary>選單：建立（或更新）寶箱 Prefab。</summary>
    [MenuItem("Tools/Smokee/A - A17 建立寶箱 Prefab")]
    public static void CreateChestPrefabsMenu()
    {
        string report = CreateChestPrefabs(true);
        EditorUtility.DisplayDialog("A17 寶箱 Prefab",
            (string.IsNullOrEmpty(report) ? "沒有變更（保留原本的 Prefab）。" : report) +
            "\n\nB 之後換外觀：只打開 TreasureChestVisual.prefab，刪掉暫時的方塊，放入模型與動畫。" +
            "不要改 TreasureChest.prefab，Visual 裡不要加碰撞體或腳本邏輯。", "好");
    }

    /// <summary>選單：在 TestScene_A 放寶箱與背包（重複執行會先刪掉舊的再重放）。</summary>
    [MenuItem("Tools/Smokee/A - A17 放置寶箱測試區")]
    public static void BuildChestTestMenu()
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

        // Prefab 還沒建立就先建（已經存在就不詢問、不覆蓋）
        string prefabReport = CreateChestPrefabs(false);
        GameObject chestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChestPrefabPath);
        if (chestPrefab == null)
        {
            EditorUtility.DisplayDialog("失敗", "找不到 " + ChestPrefabPath + "，請先執行「A - A17 建立寶箱 Prefab」。", "好");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        bool hasPlayer = false;
        bool hasPhaseManager = false;
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            if (rootObject.name == RootName)
            {
                Object.DestroyImmediate(rootObject);
                continue;
            }
            if (rootObject.GetComponentInChildren<PlayerController>(true) != null)
            {
                hasPlayer = true;
            }
            if (rootObject.GetComponentInChildren<PhaseManager>(true) != null)
            {
                hasPhaseManager = true;
            }
        }

        bool hasOtherChest = Object.FindFirstObjectByType<TreasureChest>(FindObjectsInactive.Include) != null;
        bool hasInventory = Object.FindFirstObjectByType<Inventory>(FindObjectsInactive.Include) != null;

        Transform root = new GameObject(RootName).transform;

        GameObject chest = (GameObject)PrefabUtility.InstantiatePrefab(chestPrefab, scene);
        chest.name = "TreasureChest";
        chest.transform.SetParent(root, false);
        chest.transform.position = ChestPosition;
        chest.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

        string inventoryReport = hasInventory ? "場景裡原本就有背包。" : PlaceInventory(scene, root);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string message = "寶箱已放在玩家出生點左邊（西邊）約 18 公尺並存檔。拿到藏寶圖之前看不到它是正常的。\n" +
                         inventoryReport +
                         (string.IsNullOrEmpty(prefabReport) ? "" : "\n" + prefabReport) +
                         "\n\n快速測試：按 Play → 拒絕香菸（F6、F7）→ F1 → 按 O 直接打開寶箱。";
        if (!hasPlayer)
        {
            message += "\n\n注意：場景裡沒有 Player。請先執行「A - 建立 TestScene_A 測試環境」。";
        }
        if (!hasPhaseManager)
        {
            message += "\n\n注意：場景裡沒有 PhaseManager。請先執行「A - A11 設定 TestScene_A」。";
        }
        if (hasOtherChest)
        {
            message += "\n\n注意：場景裡原本就有另一個寶箱（不在 " + RootName + " 底下），請刪掉多的那一個。";
        }
        EditorUtility.DisplayDialog("完成", message, "好");
    }

    /// <summary>放一個畫面用的 Canvas，底下放 C 的 InventoryUI.prefab 實例。回傳結果說明。</summary>
    private static string PlaceInventory(Scene scene, Transform root)
    {
        GameObject inventoryPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(InventoryPrefabPath);
        if (inventoryPrefab == null)
        {
            return "注意：找不到 " + InventoryPrefabPath + "（C 的背包），沒有放背包。請先從 develop 拉下 C 的版本。";
        }

        // C 的背包 Prefab 是設計放在畫面 Canvas 底下的，所以先建一個 Canvas
        GameObject canvasObject = new GameObject("TestInventoryCanvas", typeof(RectTransform));
        canvasObject.transform.SetParent(root, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject inventory = (GameObject)PrefabUtility.InstantiatePrefab(inventoryPrefab, scene);
        inventory.transform.SetParent(canvasObject.transform, false);
        return "已放入 C 的背包（畫面下方三格）。";
    }

    /// <summary>
    /// 建立 2 個 Prefab。askOverwrite = true 時，A 的 Prefab 已經存在會詢問要不要覆蓋；false 時已經存在就跳過。
    /// 回傳做了什麼（給對話框顯示）。
    /// </summary>
    private static string CreateChestPrefabs(bool askOverwrite)
    {
        EnsureFolder(ChestPrefabFolder);
        string report = "";

        // B 的外觀 Prefab：已經存在就不動
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ChestVisualPrefabPath) == null)
        {
            CreateVisualPrefab();
            report += "已建立 TreasureChestVisual.prefab（B 負責，暫時外觀）。\n";
        }

        bool build = AssetDatabase.LoadAssetAtPath<GameObject>(ChestPrefabPath) == null;
        if (!build && askOverwrite)
        {
            build = EditorUtility.DisplayDialog("覆蓋 TreasureChest.prefab？",
                "TreasureChest.prefab 已經存在。覆蓋會把 Inspector 數值恢復成預設。\nB 的 Visual Prefab 不會被覆蓋。",
                "覆蓋", "保留原本的");
        }
        if (build)
        {
            CreateChestPrefab();
            report += "已建立 TreasureChest.prefab。\n";
        }

        AssetDatabase.SaveAssets();
        return report.TrimEnd('\n');
    }

    /// <summary>TreasureChestVisual.prefab：棕色箱子＋金色長條（約 1.2 × 0.8 × 0.8 公尺；沒有碰撞體）。</summary>
    private static void CreateVisualPrefab()
    {
        Material wood = GetOrCreateMaterial("Chest_Wood_Placeholder", new Color(0.45f, 0.27f, 0.12f));
        Material gold = GetOrCreateMaterial("Chest_Gold_Placeholder", new Color(0.95f, 0.75f, 0.15f));

        GameObject root = new GameObject("TreasureChestVisual");
        CreateBlock("Placeholder_Box", root.transform, new Vector3(0f, 0.4f, 0f), new Vector3(1.2f, 0.8f, 0.8f), wood);
        CreateBlock("Placeholder_Band", root.transform, new Vector3(0f, 0.55f, 0f), new Vector3(1.25f, 0.12f, 0.85f), gold);

        PrefabUtility.SaveAsPrefabAsset(root, ChestVisualPrefabPath);
        Object.DestroyImmediate(root);
    }

    /// <summary>
    /// TreasureChest.prefab：根物件放腳本；InteractPoint 算互動距離；
    /// VisualRoot（拿到藏寶圖前隱藏）放實心碰撞體與巢狀 TreasureChestVisual.prefab。
    /// </summary>
    private static void CreateChestPrefab()
    {
        GameObject root = new GameObject("TreasureChest");
        TreasureChest chest = root.AddComponent<TreasureChest>();

        GameObject point = new GameObject("InteractPoint");
        point.transform.SetParent(root.transform, false);
        point.transform.localPosition = new Vector3(0f, 0.5f, 0f);

        GameObject visualRoot = new GameObject("VisualRoot");
        visualRoot.transform.SetParent(root.transform, false);
        BoxCollider collider = visualRoot.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0.4f, 0f);
        collider.size = new Vector3(1.2f, 0.8f, 0.8f);

        GameObject visualAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ChestVisualPrefabPath);
        if (visualAsset != null)
        {
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(visualAsset);
            visual.transform.SetParent(visualRoot.transform, false);
        }
        else
        {
            Debug.LogWarning("ChestSetupTools：找不到 " + ChestVisualPrefabPath + "，外觀沒有放進去。");
        }

        SerializedObject serialized = new SerializedObject(chest);
        serialized.FindProperty("_visualRoot").objectReferenceValue = visualRoot;
        serialized.FindProperty("_interactPoint").objectReferenceValue = point.transform;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, ChestPrefabPath);
        Object.DestroyImmediate(root);
    }

    private static void CreateBlock(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent, false);
        block.transform.localPosition = position;
        block.transform.localScale = scale;
        Object.DestroyImmediate(block.GetComponent<Collider>());
        block.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static Material GetOrCreateMaterial(string materialName, Color color)
    {
        EnsureFolder(MaterialFolder);
        string path = MaterialFolder + "/" + materialName + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogWarning("ChestSetupTools：找不到 URP Lit Shader，改用 Standard。");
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

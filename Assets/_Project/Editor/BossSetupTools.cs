using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// A14 的 Editor 選單工具（Unity 上方選單 Tools/Smokee）。
/// 1. 建立 BOSS 與菸圈的 Prefab（巢狀結構，A 和 B 分開改不同檔案）：
///    - Boss.prefab（A）：BossController、BossHealth、BossAttack、SmokeSource（半徑 7）、膠囊碰撞體、RingMuzzle（菸圈發射點）
///      └ BossVisual.prefab（B）：外觀（暫時是約玩家 2 倍大的灰色膠囊，沒有碰撞體）
///    - SmokeRing.prefab（A）：BossSmokeRing（沒有碰撞體）
///      └ SmokeRingVisual.prefab（B）：外觀（暫時是扁扁的淺灰色球）
///    - 🆕A16 SmokeZone.prefab（A）：BossSmokeZone、SmokeSource（半徑 3）
///      └ SmokeZoneVisual.prefab（B）：外觀（暫時是深灰色扁圓盤）
///    B 的 Visual Prefab 已經存在時不會覆蓋（保護 B 改好的外觀）；A 的 Prefab 已經存在時會先詢問。
/// 2. 在 TestScene_A 放一塊 BOSS 戰測試區（空地、圍牆、兩面掩護牆）並放入 Boss.prefab；同時移除 A13 的假 BOSS。
/// </summary>
public static class BossSetupTools
{
    private const string BossPrefabFolder = "Assets/_Project/Prefabs/Boss";
    private const string BossPrefabPath = BossPrefabFolder + "/Boss.prefab";
    private const string BossVisualPrefabPath = BossPrefabFolder + "/BossVisual.prefab";
    private const string RingPrefabPath = BossPrefabFolder + "/SmokeRing.prefab";
    private const string RingVisualPrefabPath = BossPrefabFolder + "/SmokeRingVisual.prefab";
    private const string ZonePrefabPath = BossPrefabFolder + "/SmokeZone.prefab";
    private const string ZoneVisualPrefabPath = BossPrefabFolder + "/SmokeZoneVisual.prefab";
    private const float DefaultZoneRadius = 3f;
    private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
    private const string DevNoseName = "DevNose";
    private const float RingLifetime = 10f;
    private const float SprayRange = 50f;
    private const string MaterialFolder = "Assets/_Project/Materials/Boss";
    private const string TestMaterialFolder = "Assets/_Project/Materials/TestA";
    private const string ScenePath = "Assets/_Project/Scenes/TestScene_A.unity";
    private const string ArenaRootName = "A14_BossArena";
    private const string A13RootName = "A13_ItemTestObjects";
    private const string FakeBossName = "FakeBoss";

    /// <summary>BOSS 測試區中心（玩家出生在 (0, 0, -10)；避開 A6 的兩個假煙霧來源）。</summary>
    private static readonly Vector3 ArenaCenter = new Vector3(0f, 0f, 45f);

    /// <summary>選單：建立（或更新）BOSS 與菸圈的 Prefab。</summary>
    [MenuItem("Tools/Smokee/A - A14 建立 BOSS Prefab")]
    public static void CreateBossPrefabsMenu()
    {
        string report = CreateBossPrefabs(true);
        EditorUtility.DisplayDialog("A14 BOSS Prefab", report +
            "\n\nB 之後換外觀：只打開 BossVisual.prefab／SmokeRingVisual.prefab，刪掉暫時的膠囊或球，放入模型、動畫、粒子。" +
            "不要改 Boss.prefab、SmokeRing.prefab，Visual 裡不要加碰撞體或腳本邏輯。", "好");
    }

    /// <summary>選單：在 TestScene_A 放 BOSS 戰測試區並放入 Boss.prefab（重複執行會先刪掉舊的再重放）。</summary>
    [MenuItem("Tools/Smokee/A - A14 放置 BOSS 戰測試區")]
    public static void BuildBossArenaMenu()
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
        string prefabReport = CreateBossPrefabs(false);
        GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
        if (bossPrefab == null)
        {
            EditorUtility.DisplayDialog("失敗", "找不到 " + BossPrefabPath + "，請先執行「A - A14 建立 BOSS Prefab」。", "好");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        bool hasPlayer = false;
        bool hasPhaseManager = false;
        bool removedFakeBoss = false;
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            if (rootObject.name == ArenaRootName)
            {
                Object.DestroyImmediate(rootObject);
                continue;
            }
            if (rootObject.name == A13RootName)
            {
                Transform fakeBoss = rootObject.transform.Find(FakeBossName);
                if (fakeBoss != null)
                {
                    Object.DestroyImmediate(fakeBoss.gameObject);
                    removedFakeBoss = true;
                }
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

        // 場景裡其他地方還有 BOSS（不在測試區底下）時提醒，避免有兩個 BOSS
        bool hasOtherBoss = Object.FindFirstObjectByType<BossController>(FindObjectsInactive.Include) != null;

        BuildArena(bossPrefab);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string message = "BOSS 戰測試區已放好並存檔：玩家出生點正前方（北邊）約 40 公尺，南邊牆中間有入口。\n" +
                         (string.IsNullOrEmpty(prefabReport) ? "" : prefabReport + "\n") +
                         (removedFakeBoss ? "已從場景移除 A13 的假 BOSS（FakeBoss）。請在 Project 視窗刪除 Scripts/DevTools/FakeBoss.cs。\n" : "") +
                         "\n測試：按 Shift + 2 進入第三階段（沒有登場演出與規則視窗時直接開始 BOSS 戰）。";
        if (!hasPlayer)
        {
            message += "\n\n注意：場景裡沒有 Player。請先執行「A - 建立 TestScene_A 測試環境」。";
        }
        if (!hasPhaseManager)
        {
            message += "\n\n注意：場景裡沒有 PhaseManager，Shift + 2 無法進入第三階段。請先執行「A - A11 設定 TestScene_A」。";
        }
        if (hasOtherBoss)
        {
            message += "\n\n注意：場景裡原本就有另一個 BOSS（不在 " + ArenaRootName + " 底下），請刪掉多的那一個。";
        }
        EditorUtility.DisplayDialog("完成", message, "好");
    }

    /// <summary>
    /// 選單（A16-1）：建立煙霧區 Prefab（SmokeZone.prefab ＋ 巢狀 SmokeZoneVisual.prefab），
    /// 並拖進現有 Boss.prefab 的 BossAttack「煙霧區 Prefab」欄位（Boss.prefab 的其他數值不會被改）。
    /// </summary>
    [MenuItem("Tools/Smokee/A - A16 建立煙霧區 Prefab")]
    public static void CreateZonePrefabsMenu()
    {
        EnsureFolder(BossPrefabFolder);
        EnsureFolder(MaterialFolder);
        string report = CreateZonePrefabs(true);

        if (AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath) == null)
        {
            report += "\n找不到 Boss.prefab，請先執行「A - A14 建立 BOSS Prefab」（新建的 BOSS 會自動接上煙霧區）。";
        }
        else
        {
            report += "\n" + AssignZoneToBossPrefab();
        }

        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("A16 煙霧區 Prefab", report.Trim() +
            "\n\nB 之後換外觀：只打開 SmokeZoneVisual.prefab，刪掉暫時的圓盤，放入煙霧粒子（半徑 3 公尺；" +
            "要配合半徑請讀根物件 BossSmokeZone.Radius）。不要改 SmokeZone.prefab，Visual 裡不要加碰撞體。", "好");
    }

    /// <summary>
    /// 選單（A16-1 調整）：只改下面三個數值／物件，其他 Inspector 數值不動。
    /// - Boss.prefab：BossAttack 菸圈存在時間 → 10 秒；根物件底下加 DevNose（紅色小方塊，看轉向用；已經有就不重複加）
    /// - Player.prefab：PlayerEffects 噴霧最遠距離 → 50 公尺
    /// </summary>
    [MenuItem("Tools/Smokee/A - A16 套用調整（菸圈 10 秒、噴霧 50 公尺、鼻子）")]
    public static void ApplyA16TuningMenu()
    {
        string report = "";

        if (AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath) == null)
        {
            report += "找不到 Boss.prefab，請先執行「A - A14 建立 BOSS Prefab」。\n";
        }
        else
        {
            GameObject boss = PrefabUtility.LoadPrefabContents(BossPrefabPath);
            try
            {
                BossAttack attack = boss.GetComponent<BossAttack>();
                if (attack != null)
                {
                    SerializedObject serializedAttack = new SerializedObject(attack);
                    serializedAttack.FindProperty("_smokeRingLifetime").floatValue = RingLifetime;
                    serializedAttack.ApplyModifiedPropertiesWithoutUndo();
                    report += "Boss.prefab：菸圈存在時間改成 " + RingLifetime + " 秒。\n";
                }
                else
                {
                    report += "Boss.prefab 上沒有 BossAttack，菸圈時間沒有改。\n";
                }

                report += AddDevNose(boss.transform) ? "Boss.prefab：已加上 DevNose（紅色鼻子）。\n" : "Boss.prefab：已經有 DevNose，沒有重複加。\n";
                PrefabUtility.SaveAsPrefabAsset(boss, BossPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(boss);
            }
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
        {
            report += "找不到 " + PlayerPrefabPath + "，噴霧距離沒有改。\n";
        }
        else
        {
            GameObject player = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                PlayerEffects effects = player.GetComponentInChildren<PlayerEffects>(true);
                if (effects != null)
                {
                    SerializedObject serializedEffects = new SerializedObject(effects);
                    serializedEffects.FindProperty("_sprayRange").floatValue = SprayRange;
                    serializedEffects.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(player, PlayerPrefabPath);
                    report += "Player.prefab：噴霧最遠距離改成 " + SprayRange + " 公尺。\n";
                }
                else
                {
                    report += "Player.prefab 上沒有 PlayerEffects，噴霧距離沒有改。\n";
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(player);
            }
        }

        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("A16 套用調整", report.Trim() +
            "\n\n注意：場景裡的 BOSS、玩家如果在 Inspector 手動改過這兩個數值（欄位是粗體），會沿用場景裡的值，請在場景物件上按右鍵 Revert。", "好");
    }

    /// <summary>
    /// 在 BOSS 根物件底下加 DevNose：紅色小方塊、沒有碰撞體，放在正面（+Z）看轉向用。
    /// 放在 A 的 Boss.prefab（不是 B 的 BossVisual），B 換上正式模型後由 A 刪除。已經有就回傳 false。
    /// </summary>
    private static bool AddDevNose(Transform bossRoot)
    {
        if (bossRoot.Find(DevNoseName) != null)
        {
            return false;
        }

        Material material = GetOrCreateMaterial(MaterialFolder, "Boss_DevNose", new Color(0.9f, 0.15f, 0.15f));
        GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
        nose.name = DevNoseName;
        nose.transform.SetParent(bossRoot, false);
        nose.transform.localPosition = new Vector3(0f, 3f, 1.15f);
        nose.transform.localScale = new Vector3(0.3f, 0.3f, 0.5f);
        Object.DestroyImmediate(nose.GetComponent<Collider>());
        nose.GetComponent<Renderer>().sharedMaterial = material;
        return true;
    }

    /// <summary>
    /// 建立煙霧區的兩個 Prefab：B 的 Visual 已經存在就不動；A 的 SmokeZone.prefab 已經存在時依 askOverwrite 詢問或跳過。
    /// 回傳做了什麼。
    /// </summary>
    private static string CreateZonePrefabs(bool askOverwrite)
    {
        string report = "";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ZoneVisualPrefabPath) == null)
        {
            CreateZoneVisualPrefab();
            report += "已建立 SmokeZoneVisual.prefab（B 負責，暫時外觀）。\n";
        }
        if (ShouldBuild(ZonePrefabPath, "SmokeZone.prefab", askOverwrite))
        {
            CreateZonePrefab();
            report += "已建立 SmokeZone.prefab。\n";
        }
        return report;
    }

    /// <summary>SmokeZoneVisual.prefab：空的根物件＋暫時的深灰色扁圓盤（直徑 6 = 半徑 3；沒有碰撞體）。</summary>
    private static void CreateZoneVisualPrefab()
    {
        Material material = GetOrCreateMaterial(MaterialFolder, "SmokeZone_Placeholder", new Color(0.35f, 0.33f, 0.3f));
        GameObject root = new GameObject("SmokeZoneVisual");
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "Placeholder_Disc";
        disc.transform.SetParent(root.transform, false);
        disc.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        disc.transform.localScale = new Vector3(DefaultZoneRadius * 2f, 0.02f, DefaultZoneRadius * 2f);
        Object.DestroyImmediate(disc.GetComponent<Collider>());
        disc.GetComponent<Renderer>().sharedMaterial = material;

        PrefabUtility.SaveAsPrefabAsset(root, ZoneVisualPrefabPath);
        Object.DestroyImmediate(root);
    }

    /// <summary>SmokeZone.prefab：BossSmokeZone ＋ SmokeSource（半徑 3、不受拒絕影響、生成前不冒煙；沒有碰撞體）＋巢狀 SmokeZoneVisual.prefab。</summary>
    private static void CreateZonePrefab()
    {
        GameObject root = new GameObject("SmokeZone");
        SmokeSource smokeSource = root.AddComponent<SmokeSource>();
        root.AddComponent<BossSmokeZone>();
        AddNestedPrefab(ZoneVisualPrefabPath, root.transform);

        SerializedObject serializedSmoke = new SerializedObject(smokeSource);
        serializedSmoke.FindProperty("_radius").floatValue = DefaultZoneRadius;
        serializedSmoke.FindProperty("_affectedByRefusal").boolValue = false;
        serializedSmoke.FindProperty("_isEmitting").boolValue = false;
        serializedSmoke.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, ZonePrefabPath);
        Object.DestroyImmediate(root);
    }

    /// <summary>打開 Boss.prefab，只設定 BossAttack 的 _smokeZonePrefab 再存檔。</summary>
    private static string AssignZoneToBossPrefab()
    {
        BossSmokeZone zonePrefab = AssetDatabase.LoadAssetAtPath<BossSmokeZone>(ZonePrefabPath);
        if (zonePrefab == null)
        {
            return "找不到 SmokeZone.prefab，沒有接到 BOSS。";
        }

        GameObject contents = PrefabUtility.LoadPrefabContents(BossPrefabPath);
        try
        {
            BossAttack attack = contents.GetComponent<BossAttack>();
            if (attack == null)
            {
                return "Boss.prefab 上沒有 BossAttack，沒有接上煙霧區。";
            }
            SerializedObject serializedAttack = new SerializedObject(attack);
            serializedAttack.FindProperty("_smokeZonePrefab").objectReferenceValue = zonePrefab;
            serializedAttack.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(contents, BossPrefabPath);
            return "已把 SmokeZone.prefab 接到 Boss.prefab 的 BossAttack。";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    /// <summary>
    /// 建立 6 個 Prefab。askOverwrite = true 時，A 的 Prefab 已經存在會詢問要不要覆蓋；false 時已經存在就跳過。
    /// 回傳做了什麼（給對話框顯示）。
    /// </summary>
    private static string CreateBossPrefabs(bool askOverwrite)
    {
        EnsureFolder(BossPrefabFolder);
        EnsureFolder(MaterialFolder);
        string report = "";

        // 1. B 的外觀 Prefab：已經存在就不動
        if (AssetDatabase.LoadAssetAtPath<GameObject>(BossVisualPrefabPath) == null)
        {
            CreateBossVisualPrefab();
            report += "已建立 BossVisual.prefab（B 負責，暫時外觀）。\n";
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(RingVisualPrefabPath) == null)
        {
            CreateRingVisualPrefab();
            report += "已建立 SmokeRingVisual.prefab（B 負責，暫時外觀）。\n";
        }

        // 2. A 的 Prefab：菸圈要先建，BOSS 才能引用它
        if (ShouldBuild(RingPrefabPath, "SmokeRing.prefab", askOverwrite))
        {
            CreateRingPrefab();
            report += "已建立 SmokeRing.prefab。\n";
        }
        report += CreateZonePrefabs(false);
        if (ShouldBuild(BossPrefabPath, "Boss.prefab", askOverwrite))
        {
            CreateBossPrefab();
            report += "已建立 Boss.prefab。\n";
        }

        AssetDatabase.SaveAssets();
        return report.TrimEnd('\n');
    }

    private static bool ShouldBuild(string path, string displayName, bool askOverwrite)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            return true;
        }
        if (!askOverwrite)
        {
            return false;
        }
        return EditorUtility.DisplayDialog("覆蓋 " + displayName + "？",
            displayName + " 已經存在。覆蓋會把 Inspector 數值恢復成預設（場景裡的 BOSS 引用不會斷）。\n" +
            "B 的 Visual Prefab 不會被覆蓋。",
            "覆蓋", "保留原本的");
    }

    /// <summary>BossVisual.prefab：空的根物件＋暫時的膠囊（高 4 公尺、半徑 1，約玩家 2 倍大；沒有碰撞體）。</summary>
    private static void CreateBossVisualPrefab()
    {
        Material material = GetOrCreateMaterial(MaterialFolder, "Boss_Placeholder", new Color(0.3f, 0.3f, 0.32f));
        GameObject root = new GameObject("BossVisual");
        GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        capsule.name = "Placeholder_Capsule";
        capsule.transform.SetParent(root.transform, false);
        capsule.transform.localPosition = new Vector3(0f, 2f, 0f);
        capsule.transform.localScale = new Vector3(2f, 2f, 2f);
        Object.DestroyImmediate(capsule.GetComponent<Collider>());
        capsule.GetComponent<Renderer>().sharedMaterial = material;

        PrefabUtility.SaveAsPrefabAsset(root, BossVisualPrefabPath);
        Object.DestroyImmediate(root);
    }

    /// <summary>SmokeRingVisual.prefab：空的根物件＋暫時的扁球（直徑 1.6 = 命中半徑 0.8；面向飛行方向；沒有碰撞體）。</summary>
    private static void CreateRingVisualPrefab()
    {
        Material material = GetOrCreateMaterial(MaterialFolder, "SmokeRing_Placeholder", new Color(0.8f, 0.8f, 0.8f));
        GameObject root = new GameObject("SmokeRingVisual");
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Placeholder_Ring";
        sphere.transform.SetParent(root.transform, false);
        sphere.transform.localScale = new Vector3(1.6f, 1.6f, 0.5f);
        Object.DestroyImmediate(sphere.GetComponent<Collider>());
        sphere.GetComponent<Renderer>().sharedMaterial = material;

        PrefabUtility.SaveAsPrefabAsset(root, RingVisualPrefabPath);
        Object.DestroyImmediate(root);
    }

    /// <summary>SmokeRing.prefab：BossSmokeRing（沒有碰撞體，用程式判定命中）＋巢狀 SmokeRingVisual.prefab。</summary>
    private static void CreateRingPrefab()
    {
        GameObject root = new GameObject("SmokeRing");
        root.AddComponent<BossSmokeRing>();
        AddNestedPrefab(RingVisualPrefabPath, root.transform);

        PrefabUtility.SaveAsPrefabAsset(root, RingPrefabPath);
        Object.DestroyImmediate(root);
    }

    /// <summary>
    /// Boss.prefab：根物件放 4 個腳本與膠囊碰撞體（實心，玩家穿不過去；近戰、噴霧打得到），
    /// 子物件 RingMuzzle（菸圈發射點，離地 2 公尺）＋巢狀 BossVisual.prefab。
    /// </summary>
    private static void CreateBossPrefab()
    {
        GameObject root = new GameObject("Boss");

        CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
        collider.center = new Vector3(0f, 2f, 0f);
        collider.height = 4f;
        collider.radius = 1f;

        root.AddComponent<BossController>();
        root.AddComponent<BossHealth>();
        BossAttack attack = root.AddComponent<BossAttack>();
        SmokeSource smokeSource = root.AddComponent<SmokeSource>();

        GameObject muzzle = new GameObject("RingMuzzle");
        muzzle.transform.SetParent(root.transform, false);
        muzzle.transform.localPosition = new Vector3(0f, 2f, 0f);

        AddNestedPrefab(BossVisualPrefabPath, root.transform);
        AddDevNose(root.transform);

        // SmokeSource：BOSS 半徑 7、不受拒絕影響（BossController 會在 BOSS 戰開始時才讓它冒煙）
        SerializedObject serializedSmoke = new SerializedObject(smokeSource);
        serializedSmoke.FindProperty("_radius").floatValue = 7f;
        serializedSmoke.FindProperty("_affectedByRefusal").boolValue = false;
        serializedSmoke.ApplyModifiedPropertiesWithoutUndo();

        // BossAttack：菸圈 Prefab 與發射點
        SerializedObject serializedAttack = new SerializedObject(attack);
        serializedAttack.FindProperty("_smokeRingPrefab").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<BossSmokeRing>(RingPrefabPath);
        serializedAttack.FindProperty("_ringMuzzle").objectReferenceValue = muzzle.transform;
        serializedAttack.FindProperty("_smokeZonePrefab").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<BossSmokeZone>(ZonePrefabPath);
        serializedAttack.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, BossPrefabPath);
        Object.DestroyImmediate(root);
    }

    private static void AddNestedPrefab(string prefabPath, Transform parent)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (asset == null)
        {
            Debug.LogWarning("BossSetupTools：找不到 " + prefabPath + "，外觀沒有放進去。");
            return;
        }
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        instance.transform.SetParent(parent, false);
    }

    /// <summary>
    /// 測試區（中心 (0, 0, 45)，30 x 30）：北、東、西三面牆，南牆中間留 6 公尺入口；
    /// 中間偏南有兩面掩護牆（躲在後面菸圈會撞牆消失）；BOSS 在中心往北 7 公尺。
    /// </summary>
    private static void BuildArena(GameObject bossPrefab)
    {
        Material wallMaterial = GetOrCreateMaterial(TestMaterialFolder, "TestA_ArenaWall", new Color(0.55f, 0.6f, 0.7f));
        Transform root = new GameObject(ArenaRootName).transform;
        root.position = ArenaCenter;

        CreateBlock("Wall_North", root, new Vector3(0f, 2f, 15f), new Vector3(30f, 4f, 0.5f), wallMaterial);
        CreateBlock("Wall_East", root, new Vector3(15f, 2f, 0f), new Vector3(0.5f, 4f, 30f), wallMaterial);
        CreateBlock("Wall_West", root, new Vector3(-15f, 2f, 0f), new Vector3(0.5f, 4f, 30f), wallMaterial);
        CreateBlock("Wall_South_Left", root, new Vector3(-9f, 2f, -15f), new Vector3(12f, 4f, 0.5f), wallMaterial);
        CreateBlock("Wall_South_Right", root, new Vector3(9f, 2f, -15f), new Vector3(12f, 4f, 0.5f), wallMaterial);
        CreateBlock("Cover_Left", root, new Vector3(-5f, 1.5f, -3f), new Vector3(4f, 3f, 0.5f), wallMaterial);
        CreateBlock("Cover_Right", root, new Vector3(5f, 1.5f, -3f), new Vector3(4f, 3f, 0.5f), wallMaterial);

        GameObject boss = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab);
        boss.name = "Boss";
        boss.transform.SetParent(root, false);
        boss.transform.localPosition = new Vector3(0f, 0f, 7f);
    }

    private static GameObject CreateBlock(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent, false);
        block.transform.localPosition = position;
        block.transform.localScale = scale;
        block.GetComponent<Renderer>().sharedMaterial = material;
        return block;
    }

    private static Material GetOrCreateMaterial(string folder, string materialName, Color color)
    {
        EnsureFolder(folder);
        string path = folder + "/" + materialName + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogWarning("BossSetupTools：找不到 URP Lit Shader，改用 Standard。");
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

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// I4 整合用的 Editor 選單工具（Unity 上方選單 Tools/Integration/Setup GameScene）。
/// 對「目前開啟的 GameScene」做以下事情（不會自動存檔，檢查後請自己按 Ctrl+S）：
/// 1. 檢查管理器、玩家、攝影機、EventSystem、C 的 UI 是不是剛好一個；少了就補，多了只警告
/// 2. A、C 的物件整理到 _Managers、_UI 底下（B 的物件不搬）
/// 3. 第三階段群組底下放 Phase3_PlayerStart（第三階段玩家起始位置標記，A19 才會用到）
/// 4. 空的 Inspector 引用自動接上（已經接好的不覆蓋）
/// 5. 寶箱離地超過 0.3 公尺就貼到地面
/// 6. 故事地點的菸怪出生點疊在一起時，排成半徑 3 公尺的三角形
/// 7. 移除已作廢的 AlleyExitTrigger 元件
/// 8. 開發者模式打開、開發者面板完全隱藏（按 ` 才出現）
/// 最後在 Console 印出「還需要手動處理的項目」。可以重複執行，不會重複產生物件；整個動作可以用 Ctrl+Z 一次復原。
/// </summary>
public static class I4SetupTools
{
    private const string GameScenePath = "Assets/_Project/Scenes/GameScene.unity";
    private const string PrefabFolder = "Assets/_Project/Prefabs/";
    private const string MonsterPrefabPath = PrefabFolder + "SmokeMonster_Small.prefab";
    private const string MarkerPrefabPath = PrefabFolder + "Tutorial/TutorialMarker.prefab";
    private const string PlayerPrefabPath = PrefabFolder + "Player.prefab";
    private const string BossPrefabPath = PrefabFolder + "Boss/Boss.prefab";
    private const string ChestPrefabPath = PrefabFolder + "Chest/TreasureChest.prefab";
    private const string SmokerPrefabFolder = PrefabFolder + "Smokers/SmokerNPC_";

    private const string ManagersRootName = "_Managers";
    private const string UiRootName = "_UI";
    private const string Phase3GroupName = "第三階段";
    private const string Phase3FallbackGroupName = "_Phase3";
    private const string UiCanvasName = "GameUI_Canvas";
    private const string Phase3StartName = "Phase3_PlayerStart";
    private const string BossGroundPointName = "BossGroundPoint";
    private const string SmokingRoomName = "SmokingRoom";
    private const string LogPrefix = "[I4] ";

    /// <summary>第三階段起始位置離 BOSS 地面點多遠（公尺）。</summary>
    private const float Phase3StartDistance = 8f;

    /// <summary>寶箱離地超過這個高度（公尺）才貼地。</summary>
    private const float ChestGroundTolerance = 0.3f;

    /// <summary>故事菸怪出生點之間小於這個距離（公尺）就算「疊在一起」。</summary>
    private const float SpawnOverlapDistance = 1f;

    /// <summary>故事菸怪出生點重新排列時的三角形半徑（公尺）。</summary>
    private const float SpawnSpreadRadius = 3f;

    private static readonly string[] SmokerNames = { "Dad", "Grandpa", "FriendA", "FriendB" };

    /// <summary>C 的 UI：元件型別、Prefab 名稱、是不是放在 GameUI_Canvas 底下的子畫布。</summary>
    private static readonly (System.Type type, string prefab, bool subCanvas)[] CUiList =
    {
        (typeof(InventoryUI), "InventoryUI", true),
        (typeof(DialogueUI), "DialogueUI", true),
        (typeof(HelpPromptUI), "HelpPromptUI", true),
        (typeof(RulesIntroWindow), "RulesIntroWindow", true),
        (typeof(QteBarUI), "QteBarUI", true),
        (typeof(BossHealthBar), "BossHealthBar", true),
        (typeof(ExposureWarning), "ExposureWarningText", true),
        (typeof(C2OpeningDialog), "C2OpeningDialog", true),
        (typeof(HUD), "HUD", false),
        (typeof(ResultUI), "ResultScreen", false),
        (typeof(MiniMap), "MiniMap", false),
    };

    private static List<string> _done;
    private static List<string> _manual;
    private static Scene _scene;

    /// <summary>選單：把整局需要的物件放進目前開啟的 GameScene、接好引用，最後在 Console 列出還要手動處理的項目。</summary>
    [MenuItem("Tools/Integration/Setup GameScene")]
    public static void SetupGameSceneMenu()
    {
        _scene = SceneManager.GetActiveScene();
        if (_scene.path != GameScenePath)
        {
            EditorUtility.DisplayDialog("請先開啟 GameScene",
                "這個工具只處理 GameScene。\n請先在 Project 視窗雙擊開啟：\n" + GameScenePath, "好");
            return;
        }

        _done = new List<string>();
        _manual = new List<string>();
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("I4 Setup GameScene");
        int undoGroup = Undo.GetCurrentGroup();
        Physics.SyncTransforms();

        Transform managersRoot = GetOrCreateRoot(ManagersRootName);
        Transform uiRoot = GetOrCreateRoot(UiRootName);

        // 1. 管理器、攝影機、EventSystem、玩家
        GameObject managerObject = SetupManagers(managersRoot);
        SetupCameraAndEventSystem(managersRoot);
        Transform player = SetupPlayer();

        // 2. C 的 UI
        SetupCUi(uiRoot);

        // 3. 第三階段：BOSS、寶箱、吸菸 NPC、玩家起始位置
        Transform phase3Group = SetupPhase3(player);

        // 4. 引用
        SetupReferences(managerObject, player);

        // 5. 寶箱貼地
        GroundTreasureChest();

        // 6. 故事菸怪出生點
        SpreadStorySpawnPoints();

        // 7. 舊元件
        RemoveObsoleteComponents();

        // 8. 檢查只能有一個的東西（補完之後再檢查一次）
        CheckSingletons();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(_scene);
        if (phase3Group != null)
        {
            Selection.activeTransform = phase3Group;
        }

        AddFixedManualItems();
        PrintReport();
        EditorUtility.DisplayDialog("I4 完成（還沒存檔）",
            "完成了 " + _done.Count + " 個動作，還有 " + _manual.Count + " 個項目需要手動處理。\n" +
            "詳細內容請看 Console（黃色是警告、白色是清單）。\n\n" +
            "檢查沒問題後，請按 Ctrl+S 存檔。\n不滿意可以按 Ctrl+Z 一次復原整個工具做的事。", "好");
    }

    // ───────────── 1. 管理器、攝影機、EventSystem、玩家 ─────────────

    private static GameObject SetupManagers(Transform managersRoot)
    {
        GameManager gameManager = FindOne<GameManager>();
        GameObject managerObject;
        if (gameManager == null)
        {
            managerObject = CreateObject("GameManager", managersRoot);
            AddComponentLogged<GameManager>(managerObject);
            _done.Add("新增 GameManager 物件");
        }
        else
        {
            managerObject = gameManager.gameObject;
            MoveToRootGroup(managerObject, managersRoot);
        }

        // GameManager 物件上應該有的 A 元件（每個全場景只能有一個，別的地方已經有就不加）
        EnsureComponentOn<PhaseManager>(managerObject);
        EnsureComponentOn<TutorialManager>(managerObject);
        EnsureComponentOn<RefusalMonsterSpawner>(managerObject);
        EnsureComponentOn<DevOverlay>(managerObject);
        EnsureComponentOn<DevHotkeys>(managerObject);

        RouteManager routeManager = FindOne<RouteManager>();
        if (routeManager == null)
        {
            GameObject routeObject = CreateObject("RouteManager", managersRoot);
            AddComponentLogged<RouteManager>(routeObject);
            _done.Add("新增 RouteManager 物件");
        }
        else
        {
            MoveToRootGroup(routeManager.gameObject, managersRoot);
        }

        if (FindOne<ExposureScreenEffect>() == null)
        {
            GameObject effectObject = CreateObject("ScreenEffectManager", managersRoot);
            AddComponentLogged<ExposureScreenEffect>(effectObject);
            _done.Add("新增 ScreenEffectManager（暴露值畫面效果，按 Play 時自己建立 URP Volume）");
        }

        // B 的管理器：沒辦法自動建立（需要 B 擺好的位置與資料），只提醒
        WarnIfMissing<OpeningSequence>("OpeningSequence（B 的開場）");
        WarnIfMissing<StoryEventDirector>("StoryEventDirector（B 的故事事件）");
        WarnIfMissing<SmokeMonsterSpawner>("SmokeMonsterSpawner（B 的菸怪生成）");
        return managerObject;
    }

    private static void SetupCameraAndEventSystem(Transform managersRoot)
    {
        Camera mainCamera = null;
        foreach (Camera camera in FindAll<Camera>())
        {
            if (camera.CompareTag("MainCamera"))
            {
                mainCamera = camera;
                break;
            }
        }
        if (mainCamera == null)
        {
            GameObject cameraObject = CreateObject("Main Camera", null);
            cameraObject.tag = "MainCamera";
            mainCamera = AddComponentLogged<Camera>(cameraObject);
            AddComponentLogged<AudioListener>(cameraObject);
            Warn("場景裡沒有 Tag 為 MainCamera 的攝影機，已新增一台 Main Camera（位置請確認）。");
            _done.Add("新增 Main Camera");
        }
        if (FindAll<AudioListener>().Count == 0)
        {
            AddComponentLogged<AudioListener>(mainCamera.gameObject);
            _done.Add("Main Camera 加上 AudioListener");
        }

        EventSystem eventSystem = FindOne<EventSystem>();
        if (eventSystem == null)
        {
            GameObject eventObject = CreateObject("EventSystem", managersRoot);
            AddComponentLogged<EventSystem>(eventObject);
            AddComponentLogged<InputSystemUIInputModule>(eventObject);
            _done.Add("新增 EventSystem（新版 Input System 的 UI 模組），UI 按鈕才按得下去");
        }
        else
        {
            if (eventSystem.GetComponent<BaseInputModule>() == null)
            {
                AddComponentLogged<InputSystemUIInputModule>(eventSystem.gameObject);
                _done.Add("EventSystem 加上 InputSystemUIInputModule");
            }
            MoveToRootGroup(eventSystem.gameObject, managersRoot);
        }
    }

    private static Transform SetupPlayer()
    {
        PlayerController controller = FindOne<PlayerController>();
        if (controller != null)
        {
            return controller.transform;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (prefab == null)
        {
            Manual("場景沒有玩家，也找不到 " + PlayerPrefabPath + "，請手動放入玩家。");
            return null;
        }
        GameObject player = InstantiatePrefab(prefab, null);
        GarageExitTrigger garageExit = FindOne<GarageExitTrigger>();
        player.transform.position = garageExit != null
            ? GroundPoint(garageExit.transform.position - garageExit.transform.forward * 5f, null)
            : Vector3.up;
        Warn("場景沒有玩家，已放入 Player.prefab（暫時位置 " + player.transform.position + "），請拖到死巷裡的開場位置。");
        _done.Add("放入 Player");
        return player.transform;
    }

    // ───────────── 2. C 的 UI ─────────────

    private static void SetupCUi(Transform uiRoot)
    {
        Transform uiCanvas = FindByName(UiCanvasName);
        if (uiCanvas == null || uiCanvas.GetComponent<Canvas>() == null)
        {
            GameObject canvasObject = CreateObject(UiCanvasName, uiRoot);
            Canvas canvas = AddComponentLogged<Canvas>(canvasObject);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = AddComponentLogged<CanvasScaler>(canvasObject);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            AddComponentLogged<GraphicRaycaster>(canvasObject);
            uiCanvas = canvasObject.transform;
            _done.Add("新增 " + UiCanvasName + "（螢幕疊加畫布）");
        }
        else
        {
            MoveToRootGroup(uiCanvas.gameObject, uiRoot);
        }

        foreach (var (type, prefabName, subCanvas) in CUiList)
        {
            Object existing = FindFirstOfType(type);
            if (existing != null)
            {
                if (!subCanvas)
                {
                    MoveToRootGroup(OutermostRoot(((Component)existing).gameObject), uiRoot);
                }
                continue;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + prefabName + ".prefab");
            if (prefab == null)
            {
                Manual("場景沒有 " + type.Name + "，也找不到 " + PrefabFolder + prefabName + ".prefab，請找 C 確認。");
                continue;
            }
            GameObject instance = InstantiatePrefab(prefab, subCanvas ? uiCanvas : uiRoot);
            instance.name = prefabName;
            if (subCanvas)
            {
                RectTransform rect = instance.GetComponent<RectTransform>();
                if (rect != null)
                {
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = Vector2.zero;
                    rect.offsetMax = Vector2.zero;
                    rect.localScale = Vector3.one;
                    rect.localRotation = Quaternion.identity;
                }
            }
            _done.Add("放入 C 的 " + prefabName);
        }
    }

    // ───────────── 3. 第三階段 ─────────────

    private static Transform SetupPhase3(Transform player)
    {
        Transform smokingRoom = FindByName(SmokingRoomName);
        Transform groundPoint = FindByName(BossGroundPointName);

        // 第三階段群組：優先用 B 的「第三階段」，其次用 BOSS 地面點的父物件，都沒有才新建
        Transform group = FindByName(Phase3GroupName);
        if (group == null && groundPoint != null && groundPoint.parent != null)
        {
            group = groundPoint.parent;
        }
        if (group == null)
        {
            group = GetOrCreateRoot(Phase3FallbackGroupName);
            if (smokingRoom != null)
            {
                group.position = smokingRoom.position;
            }
            Warn("找不到「" + Phase3GroupName + "」群組，已新增 " + Phase3FallbackGroupName + "。");
        }

        if (groundPoint == null)
        {
            groundPoint = CreateObject(BossGroundPointName, group).transform;
            groundPoint.position = GroundPoint(smokingRoom != null ? smokingRoom.position : group.position, null);
            Warn("找不到 BOSS 地面點，已新增 " + BossGroundPointName + "（暫時位置 " + groundPoint.position + "），請拖到吸菸室前面。");
        }

        // BOSS
        if (FindOne<BossController>() == null)
        {
            GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
            if (bossPrefab != null)
            {
                GameObject boss = InstantiatePrefab(bossPrefab, group);
                boss.transform.position = groundPoint.position;
                Warn("場景沒有 BOSS，已放入 Boss.prefab（在 BOSS 地面點上）。");
                _done.Add("放入 Boss");
            }
            else
            {
                Manual("場景沒有 BOSS，也找不到 " + BossPrefabPath + "。");
            }
        }

        // 吸菸 NPC ×4
        List<SmokerNPC> smokers = FindAll<SmokerNPC>();
        foreach (string smokerName in SmokerNames)
        {
            bool exists = false;
            foreach (SmokerNPC smoker in smokers)
            {
                if (smoker.gameObject.name.Contains(smokerName))
                {
                    exists = true;
                }
            }
            if (exists)
            {
                continue;
            }
            GameObject smokerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SmokerPrefabFolder + smokerName + ".prefab");
            if (smokerPrefab == null)
            {
                Manual("場景沒有吸菸 NPC「" + smokerName + "」，也找不到它的 Prefab。");
                continue;
            }
            GameObject instance = InstantiatePrefab(smokerPrefab, group);
            Transform streetPoint = FindByName("StreetPoint_" + smokerName);
            instance.transform.position = streetPoint != null ? streetPoint.position : groundPoint.position + Vector3.right * 3f;
            if (streetPoint == null)
            {
                Warn("吸菸 NPC「" + smokerName + "」找不到 StreetPoint_" + smokerName + "，暫時放在 BOSS 旁邊。");
            }
            _done.Add("放入吸菸 NPC " + smokerName);
        }

        // 寶箱
        if (FindOne<TreasureChest>() == null)
        {
            GameObject chestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChestPrefabPath);
            if (chestPrefab != null)
            {
                GameObject chest = InstantiatePrefab(chestPrefab, group);
                Vector3 basePosition = smokingRoom != null ? smokingRoom.position : groundPoint.position;
                chest.transform.position = GroundPoint(basePosition + Vector3.forward * 3f, null);
                Warn("場景沒有寶箱，已放入 TreasureChest.prefab（暫時放在吸菸室旁 " + chest.transform.position + "）。");
                _done.Add("放入寶箱");
            }
            else
            {
                Manual("場景沒有寶箱，也找不到 " + ChestPrefabPath + "。");
            }
        }

        // 第三階段玩家起始位置：BOSS 地面點往「離開吸菸室」的方向 8 公尺
        if (FindByName(Phase3StartName) == null)
        {
            Vector3 direction = Vector3.forward;
            if (smokingRoom != null)
            {
                Vector3 away = groundPoint.position - smokingRoom.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.01f)
                {
                    direction = away.normalized;
                }
            }
            else
            {
                Warn("找不到 " + SmokingRoomName + "，第三階段起始位置用 BOSS 地面點往 +Z 方向放。");
            }
            Transform start = CreateObject(Phase3StartName, group).transform;
            start.position = GroundPoint(groundPoint.position + direction * Phase3StartDistance, player);
            start.rotation = Quaternion.LookRotation(-direction, Vector3.up); // 面向 BOSS
            _done.Add("新增 " + Phase3StartName + "（" + start.position + "，面向 BOSS）");
            Manual("在 Scene 視窗確認 " + Phase3StartName + " 在街道上、沒有卡在建築物裡（目前只是位置標記，A19 才會用到）。");
        }
        return group;
    }

    // ───────────── 4. 引用 ─────────────

    private static void SetupReferences(GameObject managerObject, Transform player)
    {
        GameObject monsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabPath);
        GameObject markerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MarkerPrefabPath);

        // GameManager：開發者模式打開
        GameManager gameManager = FindOne<GameManager>();
        if (gameManager != null)
        {
            SetBool(gameManager, "_devMode", true, "GameManager 勾選 devMode（展示用開發者按鍵）");
        }

        // DevOverlay：預設隱藏，而且隱藏時連小框都不顯示
        DevOverlay overlay = FindOne<DevOverlay>();
        if (overlay != null)
        {
            SetBool(overlay, "_startVisible", false, "DevOverlay 按 Play 時隱藏");
            SetBool(overlay, "_showCollapsedHint", false, "DevOverlay 隱藏時不顯示小框（按 ` 才出現）");
        }

        // TutorialManager
        TutorialManager tutorial = FindOne<TutorialManager>();
        if (tutorial != null)
        {
            Transform moveTarget = FindByName("Tutorial_MoveTarget");
            Transform tutorialMonster = FindByName("Tutorial_Monster");
            FillIfEmpty(tutorial, "_moveTarget", moveTarget, "TutorialManager 的發光位置");
            FillIfEmpty(tutorial, "_tutorialMonster",
                tutorialMonster != null ? tutorialMonster.GetComponent<SmokeMonster>() : null, "TutorialManager 的教學菸怪");
            FillIfEmpty(tutorial, "_markerPrefab", markerPrefab, "TutorialManager 的發光標記 Prefab");
            if (IsEmpty(tutorial, "_moveTarget") || IsEmpty(tutorial, "_tutorialMonster"))
            {
                Manual("TutorialManager 的發光位置或教學菸怪是空的（教學會略過那一步）。可以執行「Tools/Smokee/I3 - GameScene 掛上階段管理器」放好。");
            }
        }

        RefusalMonsterSpawner refusalSpawner = FindOne<RefusalMonsterSpawner>();
        if (refusalSpawner != null)
        {
            FillIfEmpty(refusalSpawner, "_monsterPrefab", monsterPrefab, "RefusalMonsterSpawner 的菸怪 Prefab");
        }

        DevHotkeys hotkeys = FindOne<DevHotkeys>();
        if (hotkeys != null)
        {
            FillIfEmpty(hotkeys, "_devMonsterPrefab", monsterPrefab, "DevHotkeys 的菸怪 Prefab（按 \\ 生成菸怪）");
        }

        // BOSS 地面點
        BossController boss = FindOne<BossController>();
        if (boss != null)
        {
            FillIfEmpty(boss, "_groundPoint", FindByName(BossGroundPointName), "Boss 的地面點");
        }

        // 吸菸 NPC 的街上位置
        foreach (SmokerNPC smoker in FindAll<SmokerNPC>())
        {
            foreach (string smokerName in SmokerNames)
            {
                if (smoker.gameObject.name.Contains(smokerName))
                {
                    FillIfEmpty(smoker, "_streetPoint", FindByName("StreetPoint_" + smokerName),
                        smoker.gameObject.name + " 的街上位置");
                }
            }
            if (IsEmpty(smoker, "_streetPoint"))
            {
                Manual(smoker.gameObject.name + " 的 Street Point 是空的，請在 Inspector 拖入它在街上的位置。");
            }
        }

        // 小地圖的吸菸室
        MiniMap miniMap = FindOne<MiniMap>();
        Transform smokingRoom = FindByName(SmokingRoomName);
        if (miniMap != null)
        {
            SerializedObject serializedMap = new SerializedObject(miniMap);
            SerializedProperty rooms = serializedMap.FindProperty("_smokingRooms");
            if (rooms != null && rooms.arraySize == 0)
            {
                if (smokingRoom != null)
                {
                    rooms.arraySize = 1;
                    rooms.GetArrayElementAtIndex(0).objectReferenceValue = smokingRoom;
                    serializedMap.ApplyModifiedProperties();
                    _done.Add("MiniMap 的吸菸室拖入 " + SmokingRoomName);
                }
                else
                {
                    Manual("MiniMap 的 Smoking Rooms 是空的，請拖入吸菸室物件。");
                }
            }
        }

        // B 的物件：只補「玩家」與「菸怪 Prefab」這種純場景引用，其他空欄位只提醒
        if (player != null)
        {
            StoryEventDirector director = FindOne<StoryEventDirector>();
            if (director != null)
            {
                FillIfEmpty(director, "player", player, "StoryEventDirector 的玩家");
                ReportEmpty(director, "StoryEventDirector",
                    "streetReturnPoint", "boyStreetNPC", "girlStreetNPC", "grandmaStreetNPC",
                    "storyPoint1", "storyPoint2", "storyPoint3");
            }
            OpeningSequence opening = FindOne<OpeningSequence>();
            if (opening != null)
            {
                FillIfEmpty(opening, "player", player, "OpeningSequence 的玩家");
                ReportEmpty(opening, "OpeningSequence", "smokingNPC", "passerby", "garageDoor");
            }
        }
        SmokeMonsterSpawner spawner = FindOne<SmokeMonsterSpawner>();
        if (spawner != null)
        {
            FillIfEmpty(spawner, "smokeMonsterPrefab", monsterPrefab, "SmokeMonsterSpawner 的菸怪 Prefab");
            CheckSpawnArray(spawner.stage1StreetSpawnPoints, 5, "第一階段（stage1StreetSpawnPoints）");
            CheckSpawnArray(spawner.story1SpawnPoints, 3, "事件一（story1SpawnPoints）");
            CheckSpawnArray(spawner.story2SpawnPoints, 3, "事件二（story2SpawnPoints）");
            CheckSpawnArray(spawner.story3SpawnPoints, 3, "事件三（story3SpawnPoints）");
            CheckSpawnArray(spawner.intermission1SpawnPoints, 2, "空檔一（intermission1SpawnPoints）");
            CheckSpawnArray(spawner.intermission2SpawnPoints, 2, "空檔二（intermission2SpawnPoints）");
        }
    }

    private static void CheckSpawnArray(Transform[] points, int expected, string label)
    {
        int count = 0;
        if (points != null)
        {
            foreach (Transform point in points)
            {
                if (point != null)
                {
                    count++;
                }
            }
        }
        if (count < expected)
        {
            Manual("SmokeMonsterSpawner 的 " + label + " 只有 " + count + " 個出生點（需要 " + expected +
                   " 個），淨化值會湊不到 60%，請在 Inspector 補上。");
        }
    }

    // ───────────── 5. 寶箱貼地 ─────────────

    private static void GroundTreasureChest()
    {
        TreasureChest chest = FindOne<TreasureChest>();
        if (chest == null)
        {
            return;
        }
        Transform chestTransform = chest.transform;
        if (!TryFindGround(chestTransform.position + Vector3.up * 0.5f, 6f, chestTransform, out Vector3 ground))
        {
            Manual("寶箱下方 5 公尺內找不到地面，請在 Scene 視窗確認寶箱的位置。");
            return;
        }
        float gap = chestTransform.position.y - ground.y;
        if (gap > ChestGroundTolerance)
        {
            Undo.RecordObject(chestTransform, "Ground chest");
            chestTransform.position = new Vector3(chestTransform.position.x, ground.y, chestTransform.position.z);
            _done.Add("寶箱往下移 " + gap.ToString("0.00") + " 公尺，貼到地面");
            Manual("在 Scene 視窗確認寶箱有貼在地面上（寶箱在拿到藏寶圖前是隱藏的，可以暫時看 TreasureChest 的 Visual 子物件）。");
        }
    }

    // ───────────── 6. 故事菸怪出生點 ─────────────

    private static void SpreadStorySpawnPoints()
    {
        SmokeMonsterSpawner spawner = FindOne<SmokeMonsterSpawner>();
        if (spawner == null)
        {
            return;
        }
        SpreadIfOverlapping(spawner.story1SpawnPoints, "事件一");
        SpreadIfOverlapping(spawner.story2SpawnPoints, "事件二");
        SpreadIfOverlapping(spawner.story3SpawnPoints, "事件三");
    }

    private static void SpreadIfOverlapping(Transform[] points, string label)
    {
        if (points == null)
        {
            return;
        }
        List<Transform> valid = new List<Transform>();
        foreach (Transform point in points)
        {
            if (point != null && !valid.Contains(point))
            {
                valid.Add(point);
            }
        }
        if (valid.Count < 2)
        {
            return;
        }

        bool overlapping = false;
        for (int i = 0; i < valid.Count && !overlapping; i++)
        {
            for (int j = i + 1; j < valid.Count; j++)
            {
                Vector3 a = valid[i].position;
                Vector3 b = valid[j].position;
                a.y = 0f;
                b.y = 0f;
                if (Vector3.Distance(a, b) < SpawnOverlapDistance)
                {
                    overlapping = true;
                    break;
                }
            }
        }
        if (!overlapping)
        {
            return;
        }

        Vector3 center = Vector3.zero;
        foreach (Transform point in valid)
        {
            center += point.position;
        }
        center /= valid.Count;

        for (int i = 0; i < valid.Count; i++)
        {
            float angle = 90f + 360f / valid.Count * i;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * SpawnSpreadRadius;
            Undo.RecordObject(valid[i], "Spread spawn points");
            valid[i].position = new Vector3(center.x + offset.x, valid[i].position.y, center.z + offset.z);
        }
        _done.Add(label + "的 " + valid.Count + " 個菸怪出生點原本疊在一起，已排成半徑 " + SpawnSpreadRadius + " 公尺的三角形");
        Manual("在 Scene 視窗確認" + label + "的菸怪出生點沒有卡在牆或吸菸者身上（Hierarchy：StoryLocation_X/Spawn_SX_1~3）。");
    }

    // ───────────── 7. 舊元件 ─────────────

    private static void RemoveObsoleteComponents()
    {
        // 用名字判斷，避免直接寫出已標記 [Obsolete] 的類別而在 Console 產生黃色警告
        foreach (MonoBehaviour behaviour in FindAll<MonoBehaviour>())
        {
            if (behaviour != null && behaviour.GetType().Name == "AlleyExitTrigger")
            {
                string owner = behaviour.gameObject.name;
                Undo.DestroyObjectImmediate(behaviour);
                _done.Add("移除 " + owner + " 上已作廢的 AlleyExitTrigger 元件");
            }
        }
    }

    // ───────────── 8. 只能有一個 ─────────────

    private static void CheckSingletons()
    {
        WarnIfMoreThanOne<GameManager>("GameManager");
        WarnIfMoreThanOne<PhaseManager>("PhaseManager");
        WarnIfMoreThanOne<TutorialManager>("TutorialManager");
        WarnIfMoreThanOne<RefusalMonsterSpawner>("RefusalMonsterSpawner");
        WarnIfMoreThanOne<RouteManager>("RouteManager");
        WarnIfMoreThanOne<StoryEventDirector>("StoryEventDirector");
        WarnIfMoreThanOne<SmokeMonsterSpawner>("SmokeMonsterSpawner");
        WarnIfMoreThanOne<OpeningSequence>("OpeningSequence");
        WarnIfMoreThanOne<DevOverlay>("DevOverlay");
        WarnIfMoreThanOne<DevHotkeys>("DevHotkeys");
        WarnIfMoreThanOne<ExposureScreenEffect>("ExposureScreenEffect");
        WarnIfMoreThanOne<EventSystem>("EventSystem");
        WarnIfMoreThanOne<AudioListener>("AudioListener");
        WarnIfMoreThanOne<PlayerController>("玩家（PlayerController）");
        WarnIfMoreThanOne<Inventory>("Inventory（背包資料）");
        WarnIfMoreThanOne<BossController>("BOSS");
        WarnIfMoreThanOne<TreasureChest>("寶箱");
        foreach (var entry in CUiList)
        {
            Object[] found = Object.FindObjectsByType(entry.type, FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (found.Length > 1)
            {
                Warn("C 的 " + entry.type.Name + " 有 " + found.Length + " 個（應該只有 1 個），請刪掉多的。");
            }
        }

        int mainCameraCount = 0;
        foreach (Camera camera in FindAll<Camera>())
        {
            if (camera.CompareTag("MainCamera"))
            {
                mainCameraCount++;
            }
        }
        if (mainCameraCount > 1)
        {
            Warn("Tag 為 MainCamera 的攝影機有 " + mainCameraCount + " 台（應該只有 1 台），請刪掉多的。");
        }
        if (FindAll<SmokerNPC>().Count != SmokerNames.Length)
        {
            Warn("吸菸 NPC 有 " + FindAll<SmokerNPC>().Count + " 位（應該是 4 位）。");
        }
        if (FindOne<Inventory>() == null)
        {
            Manual("場景沒有 Inventory（背包資料，通常在 InventoryUI 上），噴霧、貼片、口嚼錠會無法使用。");
        }
    }

    private static void AddFixedManualItems()
    {
        Manual("B 的 StoryEventDirector 一直在讀 7、8、9 鍵（觸發事件一、二、三），和開發者鍵 7、8、9（用道具、開始 BOSS 戰）撞在一起：展示時不要按 7、8、9。");
        Manual("按 Ctrl+S 存檔，再看 Console 有沒有紅字（工具自己的黃色警告可以照內容處理）。");
        Manual("按 Play 從開場走一次：拒絕香菸 → 教學 4 步 → 第一階段 5 隻 → 三個事件 → 寶箱 → BOSS。");
    }

    // ───────────── 共用小工具 ─────────────

    private static Transform GetOrCreateRoot(string name)
    {
        foreach (GameObject rootObject in _scene.GetRootGameObjects())
        {
            if (rootObject.name == name)
            {
                return rootObject.transform;
            }
        }
        GameObject created = CreateObject(name, null);
        _done.Add("新增父物件 " + name);
        return created.transform;
    }

    private static GameObject CreateObject(string name, Transform parent)
    {
        GameObject gameObject = new GameObject(name);
        SceneManager.MoveGameObjectToScene(gameObject, _scene);
        Undo.RegisterCreatedObjectUndo(gameObject, "Create " + name);
        if (parent != null)
        {
            gameObject.transform.SetParent(parent, false);
        }
        return gameObject;
    }

    private static GameObject InstantiatePrefab(GameObject prefab, Transform parent)
    {
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _scene);
        Undo.RegisterCreatedObjectUndo(instance, "Instantiate " + prefab.name);
        if (parent != null)
        {
            instance.transform.SetParent(parent, false);
        }
        return instance;
    }

    /// <summary>只搬「在場景最上層」的物件，已經在別的父物件底下就不動。</summary>
    private static void MoveToRootGroup(GameObject target, Transform group)
    {
        if (target == null || target.transform.parent != null || target.transform == group)
        {
            return;
        }
        Undo.SetTransformParent(target.transform, group, "Move to " + group.name);
        _done.Add(target.name + " 搬到 " + group.name + " 底下");
    }

    private static GameObject OutermostRoot(GameObject target)
    {
        GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(target);
        return root != null ? root : target;
    }

    private static T AddComponentLogged<T>(GameObject target) where T : Component
    {
        return Undo.AddComponent<T>(target);
    }

    private static void EnsureComponentOn<T>(GameObject target) where T : Component
    {
        if (FindOne<T>() != null)
        {
            return;
        }
        AddComponentLogged<T>(target);
        _done.Add(target.name + " 加上 " + typeof(T).Name);
    }

    private static T FindOne<T>() where T : Object
    {
        T[] found = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        return found.Length > 0 ? found[0] : null;
    }

    private static Object FindFirstOfType(System.Type type)
    {
        Object[] found = Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None);
        return found.Length > 0 ? found[0] : null;
    }

    private static List<T> FindAll<T>() where T : Object
    {
        return new List<T>(Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None));
    }

    /// <summary>在目前場景所有物件（含停用的）中找指定名稱的物件。</summary>
    private static Transform FindByName(string name)
    {
        foreach (GameObject rootObject in _scene.GetRootGameObjects())
        {
            foreach (Transform child in rootObject.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }
        }
        return null;
    }

    private static void WarnIfMissing<T>(string label) where T : Object
    {
        if (FindOne<T>() == null)
        {
            Manual("場景沒有 " + label + "，工具無法自動建立，請找 B 確認。");
        }
    }

    private static void WarnIfMoreThanOne<T>(string label) where T : Component
    {
        List<T> found = FindAll<T>();
        if (found.Count <= 1)
        {
            return;
        }
        string names = "";
        foreach (T component in found)
        {
            names += (names.Length > 0 ? "、" : "") + component.gameObject.name;
        }
        Warn(label + " 有 " + found.Count + " 個（應該只有 1 個）：" + names + "。工具不會自動刪除，請手動刪掉多的。");
    }

    private static bool IsEmpty(Object target, string propertyName)
    {
        SerializedProperty property = new SerializedObject(target).FindProperty(propertyName);
        return property != null && property.objectReferenceValue == null;
    }

    private static void FillIfEmpty(Object target, string propertyName, Object value, string label)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null)
        {
            Warn("找不到欄位 " + target.GetType().Name + "." + propertyName + "（程式可能改名了），" + label + " 沒有設定。");
            return;
        }
        if (property.objectReferenceValue != null)
        {
            return;
        }
        if (value == null)
        {
            Manual(label + " 是空的，而且場景裡找不到可以自動拖入的物件，請手動拖。");
            return;
        }
        property.objectReferenceValue = value;
        serialized.ApplyModifiedProperties();
        _done.Add(label + " 拖入 " + value.name);
    }

    private static void ReportEmpty(Object target, string label, params string[] propertyNames)
    {
        SerializedObject serialized = new SerializedObject(target);
        foreach (string propertyName in propertyNames)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null && property.objectReferenceValue == null)
            {
                Manual(label + " 的 " + propertyName + " 是空的，請在 Inspector 拖入（B 的欄位，工具不自動猜）。");
            }
        }
    }

    private static void SetBool(Object target, string propertyName, bool value, string label)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null)
        {
            Warn("找不到欄位 " + target.GetType().Name + "." + propertyName + "，" + label + " 沒有設定。");
            return;
        }
        if (property.boolValue == value)
        {
            return;
        }
        property.boolValue = value;
        serialized.ApplyModifiedProperties();
        _done.Add(label);
    }

    /// <summary>從上方往下找地面；找不到就回傳原本的位置。ignoreRoot 底下的碰撞體不算地面。</summary>
    private static Vector3 GroundPoint(Vector3 position, Transform ignoreRoot)
    {
        return TryFindGround(position + Vector3.up * 10f, 30f, ignoreRoot, out Vector3 ground) ? ground : position;
    }

    private static bool TryFindGround(Vector3 start, float distance, Transform ignoreRoot, out Vector3 ground)
    {
        RaycastHit[] hits = Physics.RaycastAll(start, Vector3.down, distance, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (ignoreRoot != null && hit.collider.transform.IsChildOf(ignoreRoot))
            {
                continue;
            }
            ground = hit.point;
            return true;
        }
        ground = start;
        return false;
    }

    private static void Warn(string message)
    {
        Debug.LogWarning(LogPrefix + message);
    }

    private static void Manual(string message)
    {
        if (!_manual.Contains(message))
        {
            _manual.Add(message);
        }
    }

    private static void PrintReport()
    {
        string done = LogPrefix + "Setup GameScene 做了這些事（" + _done.Count + " 項，還沒存檔）：\n";
        if (_done.Count == 0)
        {
            done += "・沒有需要改的地方（場景已經設定好了）\n";
        }
        foreach (string line in _done)
        {
            done += "・" + line + "\n";
        }
        Debug.Log(done);

        string manual = LogPrefix + "還需要手動處理的項目（" + _manual.Count + " 項）：\n";
        for (int i = 0; i < _manual.Count; i++)
        {
            manual += (i + 1) + ". " + _manual[i] + "\n";
        }
        Debug.Log(manual);
    }
}

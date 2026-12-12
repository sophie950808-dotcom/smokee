using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// I3 整合用的 Editor 選單工具（Unity 上方選單 Tools/Smokee）。
/// 「I3 - GameScene 掛上階段管理器」：
/// 1. GameManager 物件掛上 PhaseManager、TutorialManager、RefusalMonsterSpawner（已有就不重複加）
/// 2. RefusalMonsterSpawner 拖入 SmokeMonster_Small.prefab
/// 3. 放教學用的發光位置與教學菸怪（群組 I3_Tutorial），並拖進 TutorialManager 的欄位
/// 重複執行會先刪掉舊的 I3_Tutorial 再重放。
/// 「I3 - GameScene 放入 C 的 UI」：放入 C 的 5 個 UI Prefab（已有就不重複放；A21 拿掉已刪除的 HelpPromptUI、RulesIntroWindow），MiniMap 拖入吸菸室。
/// MiniMap 是獨立畫布放最上層；其餘 6 個是子畫布，放在 GameUI_Canvas 底下並填滿畫面。
/// 「I3 - 背包改成三格快捷欄」：重新排 C 的 InventoryUI.prefab（下方正中間三格，組長決定的樣式）。
/// 「I3 - 對話框加上大頭貼」：C 的 DialogueUI.prefab 左上角加大頭貼框、翻頁提示改成左鍵。
/// 「I3 - 小地圖只留地圖」：C 的 MiniMap.prefab 隱藏標題、說明、「北」字與標記字母，地圖撐滿正方形外框。
/// 「I3 - 事件地點加上長方形範圍」：GameScene 三個事件地點底下加上 EventArea（長方形範圍，預設 30×30 公尺）。
/// </summary>
public static class I3SetupTools
{
    private const string GameScenePath = "Assets/_Project/Scenes/GameScene.unity";
    private const string MonsterPrefabPath = "Assets/_Project/Prefabs/SmokeMonster_Small.prefab";
    private const string MarkerPrefabPath = "Assets/_Project/Prefabs/Tutorial/TutorialMarker.prefab";
    private const string TutorialRootName = "I3_Tutorial";
    private const string UiCanvasName = "GameUI_Canvas";

    /// <summary>發光位置離車庫出口多遠（公尺）。</summary>
    private const float MoveTargetDistance = 5f;

    /// <summary>教學菸怪離車庫出口多遠（公尺）。</summary>
    private const float MonsterDistance = 15f;

    /// <summary>選單：GameScene 掛上 PhaseManager、TutorialManager、RefusalMonsterSpawner，並放教學物件。</summary>
    [MenuItem("Tools/Smokee/I3 - GameScene 掛上階段管理器")]
    public static void SetupPhaseManagersMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) == null)
        {
            EditorUtility.DisplayDialog("找不到場景", "找不到 " + GameScenePath + "。", "好");
            return;
        }
        GameObject monsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabPath);
        GameObject markerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MarkerPrefabPath);
        if (monsterPrefab == null || markerPrefab == null)
        {
            EditorUtility.DisplayDialog("找不到 Prefab",
                "請確認以下 Prefab 都存在：\n" + MonsterPrefabPath + "\n" + MarkerPrefabPath, "好");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

        // 刪掉上次放的教學物件
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            if (rootObject.name == TutorialRootName)
            {
                Object.DestroyImmediate(rootObject);
            }
        }

        GameManager gameManager = Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
        if (gameManager == null)
        {
            EditorUtility.DisplayDialog("找不到 GameManager",
                "GameScene 裡沒有 GameManager，請先執行「I1 - 組裝 GameScene」。", "好");
            return;
        }

        string report = "";

        // 1. 三個元件
        GameObject managerObject = gameManager.gameObject;
        if (managerObject.GetComponent<PhaseManager>() == null)
        {
            managerObject.AddComponent<PhaseManager>();
            report += "・GameManager 物件加上 PhaseManager\n";
        }
        TutorialManager tutorial = managerObject.GetComponent<TutorialManager>();
        if (tutorial == null)
        {
            tutorial = managerObject.AddComponent<TutorialManager>();
            report += "・GameManager 物件加上 TutorialManager\n";
        }
        RefusalMonsterSpawner spawner = managerObject.GetComponent<RefusalMonsterSpawner>();
        if (spawner == null)
        {
            spawner = managerObject.AddComponent<RefusalMonsterSpawner>();
            report += "・GameManager 物件加上 RefusalMonsterSpawner\n";
        }

        // 2. 拒絕時補生成的菸怪 Prefab
        SerializedObject serializedSpawner = new SerializedObject(spawner);
        serializedSpawner.FindProperty("_monsterPrefab").objectReferenceValue = monsterPrefab;
        serializedSpawner.ApplyModifiedPropertiesWithoutUndo();
        report += "・RefusalMonsterSpawner 拖入 SmokeMonster_Small\n";

        // 3. 教學物件：以車庫出口為基準，往「玩家 → 出口」的方向延伸
        Vector3 origin;
        Vector3 direction;
        string basis;
        GarageExitTrigger garageExit = Object.FindFirstObjectByType<GarageExitTrigger>(FindObjectsInactive.Include);
        PlayerController player = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
        if (garageExit != null)
        {
            origin = garageExit.transform.position;
            direction = garageExit.transform.forward;
            if (player != null)
            {
                Vector3 toExit = origin - player.transform.position;
                toExit.y = 0f;
                if (toExit.sqrMagnitude > 0.01f)
                {
                    direction = toExit;
                }
            }
            basis = "車庫出口（GarageExit_Trigger）";
        }
        else if (player != null)
        {
            origin = player.transform.position;
            direction = player.transform.forward;
            basis = "玩家位置（找不到車庫出口）";
        }
        else
        {
            origin = Vector3.zero;
            direction = Vector3.forward;
            basis = "世界原點（找不到車庫出口與玩家）";
        }
        direction.y = 0f;
        direction = direction.sqrMagnitude > 0.01f ? direction.normalized : Vector3.forward;

        Transform root = new GameObject(TutorialRootName).transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, scene);

        Transform moveTarget = new GameObject("Tutorial_MoveTarget").transform;
        moveTarget.SetParent(root, false);
        moveTarget.position = GroundPoint(origin + direction * MoveTargetDistance, origin.y);

        GameObject monster = (GameObject)PrefabUtility.InstantiatePrefab(monsterPrefab, scene);
        monster.name = "Tutorial_Monster";
        monster.transform.SetParent(root, false);
        Vector3 monsterGround = GroundPoint(origin + direction * MonsterDistance, origin.y);
        monster.transform.position = monsterGround + Vector3.up * monsterPrefab.transform.position.y;

        SerializedObject serializedTutorial = new SerializedObject(tutorial);
        serializedTutorial.FindProperty("_moveTarget").objectReferenceValue = moveTarget;
        serializedTutorial.FindProperty("_tutorialMonster").objectReferenceValue = monster.GetComponent<SmokeMonster>();
        serializedTutorial.FindProperty("_markerPrefab").objectReferenceValue = markerPrefab;
        serializedTutorial.ApplyModifiedPropertiesWithoutUndo();
        report += "・放好 I3_Tutorial（發光位置、教學菸怪），基準：" + basis + "\n";
        report += "・TutorialManager 的三個欄位已拖好\n";

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = root.gameObject;

        EditorUtility.DisplayDialog("完成",
            "GameScene 已存檔：\n" + report +
            "\n請在 Scene 視窗確認 I3_Tutorial 底下兩個物件的位置，不合適就直接拖動。", "好");
    }

    /// <summary>C 的 UI Prefab（每個都有自己的 Canvas，放在場景最上層）。</summary>
    private static readonly string[] CUiPrefabNames =
    {
        "InventoryUI", "DialogueUI", "QteBarUI", "BossHealthBar", "MiniMap",
    };

    /// <summary>選單：把 C 的 5 個 UI Prefab 放進 GameScene（已有就跳過），MiniMap 拖入吸菸室。</summary>
    [MenuItem("Tools/Smokee/I3 - GameScene 放入 C 的 UI")]
    public static void PlaceCUiMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) == null)
        {
            EditorUtility.DisplayDialog("找不到場景", "找不到 " + GameScenePath + "。", "好");
            return;
        }
        string missing = "";
        foreach (string prefabName in CUiPrefabNames)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabPath(prefabName)) == null)
            {
                missing += UiPrefabPath(prefabName) + "\n";
            }
        }
        if (missing.Length > 0)
        {
            EditorUtility.DisplayDialog("找不到 Prefab", "請確認以下 Prefab 存在：\n" + missing, "好");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        string report = "";
        GameObject miniMapObject = null;

        // 除了 MiniMap，C 的 UI 都是「子畫布」，要放在螢幕疊加的畫布底下（I1 建立的 GameUI_Canvas）
        Transform uiCanvas = null;
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            if (rootObject.name == UiCanvasName && rootObject.GetComponent<Canvas>() != null)
            {
                uiCanvas = rootObject.transform;
            }
        }
        if (uiCanvas == null)
        {
            EditorUtility.DisplayDialog("找不到 GameUI_Canvas",
                "GameScene 裡沒有 " + UiCanvasName + "，請先執行「I1 - 組裝 GameScene」。", "好");
            return;
        }

        foreach (string prefabName in CUiPrefabNames)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabPath(prefabName));
            GameObject instance = FindPrefabInstance(scene, prefab);
            if (instance != null)
            {
                report += "・" + prefabName + "：場景已經有了";
            }
            else
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.name = prefabName;
                report += "・" + prefabName + "：已放入";
            }

            if (prefabName == "MiniMap")
            {
                miniMapObject = instance;
                report += "\n";
                continue;
            }

            // 子畫布：搬到 GameUI_Canvas 底下並填滿畫面
            if (instance.transform.parent != uiCanvas)
            {
                instance.transform.SetParent(uiCanvas, false);
                report += "，搬到 " + UiCanvasName + " 底下";
            }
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
            report += "\n";
        }

        // MiniMap 的吸菸室欄位：場景中名稱含 SmokingRoom 的物件
        if (miniMapObject != null)
        {
            MiniMap miniMap = miniMapObject.GetComponentInChildren<MiniMap>(true);
            if (miniMap != null)
            {
                System.Collections.Generic.List<Transform> rooms = new System.Collections.Generic.List<Transform>();
                foreach (GameObject rootObject in scene.GetRootGameObjects())
                {
                    foreach (Transform child in rootObject.GetComponentsInChildren<Transform>(true))
                    {
                        if (child.name.Contains("SmokingRoom"))
                        {
                            rooms.Add(child);
                        }
                    }
                }

                SerializedObject serializedMiniMap = new SerializedObject(miniMap);
                SerializedProperty roomsProperty = serializedMiniMap.FindProperty("_smokingRooms");
                roomsProperty.arraySize = rooms.Count;
                for (int i = 0; i < rooms.Count; i++)
                {
                    roomsProperty.GetArrayElementAtIndex(i).objectReferenceValue = rooms[i];
                }
                serializedMiniMap.ApplyModifiedPropertiesWithoutUndo();
                report += "・MiniMap 的吸菸室欄位拖入 " + rooms.Count + " 個物件" +
                          (rooms.Count == 0 ? "（找不到，請手動拖）" : "") + "\n";
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        EditorUtility.DisplayDialog("完成", "GameScene 已存檔：\n" + report, "好");
    }

    private static string UiPrefabPath(string prefabName)
    {
        return "Assets/_Project/Prefabs/" + prefabName + ".prefab";
    }

    /// <summary>找場景裡最外層是這個 Prefab 的物件；沒有就回傳 null。</summary>
    private static GameObject FindPrefabInstance(Scene scene, GameObject prefab)
    {
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            foreach (Transform child in rootObject.GetComponentsInChildren<Transform>(true))
            {
                if (PrefabUtility.IsOutermostPrefabInstanceRoot(child.gameObject) &&
                    PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject) == prefab)
                {
                    return child.gameObject;
                }
            }
        }
        return null;
    }

    private const string InventoryPrefabPath = "Assets/_Project/Prefabs/InventoryUI.prefab";
    private const string InventoryFontPath = "Assets/_Project/UI/Fonts/C7Inventory_NotoSansTC SDF.asset";
    private const string ItemDataFolder = "Assets/_Project/ScriptableObjects/Items/";
    private const float SlotSize = 90f;
    private const float SlotSpacing = 12f;
    private const float HotbarBottom = 24f;

    /// <summary>背包的顯示順序：比所有 UI 都低（GameUI_Canvas 是 0）。</summary>
    private const int InventorySortingOrder = -10;

    /// <summary>選單：把 C 的 InventoryUI.prefab 重新排成畫面下方正中間的三格快捷欄（保留最外層的背包本體）。</summary>
    [MenuItem("Tools/Smokee/I3 - 背包改成三格快捷欄")]
    public static void RebuildInventoryHotbarMenu()
    {
        string[] itemNames = { "NicotinePatch", "NicotineGum", "NicotineSpray" };
        Color[] placeholderColors =
        {
            new Color(0.95f, 0.85f, 0.60f), // 貼片：米黃
            new Color(0.60f, 0.90f, 0.60f), // 口嚼錠：淺綠
            new Color(0.55f, 0.80f, 1.00f), // 噴霧：淺藍
        };
        HealthItemData[] data = new HealthItemData[itemNames.Length];
        for (int i = 0; i < itemNames.Length; i++)
        {
            data[i] = AssetDatabase.LoadAssetAtPath<HealthItemData>(ItemDataFolder + itemNames[i] + ".asset");
        }
        TMPro.TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(InventoryFontPath);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(InventoryPrefabPath) == null || font == null ||
            data[0] == null || data[1] == null || data[2] == null)
        {
            EditorUtility.DisplayDialog("找不到資料",
                "請確認以下檔案都存在：\n" + InventoryPrefabPath + "\n" + InventoryFontPath + "\n" +
                ItemDataFolder + "（NicotinePatch、NicotineGum、NicotineSpray）", "好");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(InventoryPrefabPath);
        try
        {
            InventoryUI ui = root.GetComponent<InventoryUI>();
            if (ui == null)
            {
                EditorUtility.DisplayDialog("Prefab 結構不同", "InventoryUI.prefab 最外層沒有 InventoryUI 元件，沒有修改。", "好");
                return;
            }

            // 背包畫在所有 UI 最下面（開場選擇框、對話框、視窗都蓋在它上面）
            Canvas inventoryCanvas = root.GetComponent<Canvas>();
            if (inventoryCanvas != null)
            {
                inventoryCanvas.overrideSorting = true;
                inventoryCanvas.sortingOrder = InventorySortingOrder;
            }

            // 刪掉舊的格子與文字（最外層的 Canvas、Inventory、InventoryUI 保留）
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
            }

            float hotbarWidth = SlotSize * 3f + SlotSpacing * 2f;
            RectTransform hotbar = NewRect("Hotbar", root.transform);
            hotbar.anchorMin = new Vector2(0.5f, 0f);
            hotbar.anchorMax = new Vector2(0.5f, 0f);
            hotbar.pivot = new Vector2(0.5f, 0f);
            hotbar.sizeDelta = new Vector2(hotbarWidth, SlotSize);
            hotbar.anchoredPosition = new Vector2(0f, HotbarBottom);

            // 選取名稱：快捷欄上方置中
            TMPro.TextMeshProUGUI selectedName = NewText("SelectedName", root.transform, font, 26f,
                TMPro.TextAlignmentOptions.Center);
            RectTransform nameRect = selectedName.rectTransform;
            nameRect.anchorMin = new Vector2(0.5f, 0f);
            nameRect.anchorMax = new Vector2(0.5f, 0f);
            nameRect.pivot = new Vector2(0.5f, 0f);
            nameRect.sizeDelta = new Vector2(400f, 36f);
            nameRect.anchoredPosition = new Vector2(0f, HotbarBottom + SlotSize + 8f);
            selectedName.color = new Color(1f, 1f, 1f, 0f);

            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            SerializedObject serializedUi = new SerializedObject(ui);
            SerializedProperty slots = serializedUi.FindProperty("_slots");
            slots.arraySize = 3;
            Image sprayCooldown = null;

            for (int i = 0; i < 3; i++)
            {
                RectTransform slot = NewRect("Slot_" + itemNames[i], hotbar);
                slot.anchorMin = new Vector2(0f, 0.5f);
                slot.anchorMax = new Vector2(0f, 0.5f);
                slot.pivot = new Vector2(0f, 0.5f);
                slot.sizeDelta = new Vector2(SlotSize, SlotSize);
                slot.anchoredPosition = new Vector2(i * (SlotSize + SlotSpacing), 0f);
                Image background = slot.gameObject.AddComponent<Image>();
                background.raycastTarget = false;
                background.color = new Color(0.12f, 0.16f, 0.22f, 0.80f);

                RectTransform iconRect = NewRect("Icon", slot);
                iconRect.anchorMin = Vector2.zero;
                iconRect.anchorMax = Vector2.one;
                iconRect.offsetMin = new Vector2(12f, 12f);
                iconRect.offsetMax = new Vector2(-12f, -12f);
                Image icon = iconRect.gameObject.AddComponent<Image>();
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                icon.enabled = false;

                if (i == 2)
                {
                    RectTransform cooldownRect = NewRect("CooldownFill", slot);
                    cooldownRect.anchorMin = Vector2.zero;
                    cooldownRect.anchorMax = Vector2.one;
                    cooldownRect.offsetMin = Vector2.zero;
                    cooldownRect.offsetMax = Vector2.zero;
                    sprayCooldown = cooldownRect.gameObject.AddComponent<Image>();
                    sprayCooldown.sprite = uiSprite;
                    sprayCooldown.color = new Color(0f, 0f, 0f, 0.6f);
                    sprayCooldown.raycastTarget = false;
                    sprayCooldown.type = Image.Type.Filled;
                    sprayCooldown.fillMethod = Image.FillMethod.Vertical;
                    sprayCooldown.fillOrigin = (int)Image.OriginVertical.Top;
                    sprayCooldown.fillAmount = 0f;
                }

                TMPro.TextMeshProUGUI count = NewText("Count", slot, font, 22f, TMPro.TextAlignmentOptions.BottomRight);
                RectTransform countRect = count.rectTransform;
                countRect.anchorMin = Vector2.zero;
                countRect.anchorMax = Vector2.one;
                countRect.offsetMin = new Vector2(4f, 2f);
                countRect.offsetMax = new Vector2(-6f, -4f);

                SerializedProperty item = slots.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("Data").objectReferenceValue = data[i];
                item.FindPropertyRelative("Name").objectReferenceValue = null;
                item.FindPropertyRelative("Count").objectReferenceValue = count;
                item.FindPropertyRelative("Icon").objectReferenceValue = icon;
                item.FindPropertyRelative("Background").objectReferenceValue = background;
                item.FindPropertyRelative("PlaceholderColor").colorValue = placeholderColors[i];
            }

            serializedUi.FindProperty("_description").objectReferenceValue = null;
            serializedUi.FindProperty("_cooldownText").objectReferenceValue = null;
            serializedUi.FindProperty("_cooldownFill").objectReferenceValue = sprayCooldown;
            serializedUi.FindProperty("_selectedName").objectReferenceValue = selectedName;
            serializedUi.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, InventoryPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        EditorUtility.DisplayDialog("完成",
            "InventoryUI.prefab 已改成畫面下方正中間的三格快捷欄，顯示順序 -10（所有 UI 最下面）。\n" +
            "場景裡已放好的背包會自動更新，不用重放。\n\n" +
            "注意：不要再執行 C 的 C7 背包設定工具，否則會變回舊樣子。", "好");
    }

    private const string DialoguePrefabPath = "Assets/_Project/Prefabs/DialogueUI.prefab";
    private const float PortraitSize = 150f;

    /// <summary>選單：C 的 DialogueUI.prefab 在對話框左上角加大頭貼框，並把翻頁提示改成「左鍵：下一句」。</summary>
    [MenuItem("Tools/Smokee/I3 - 對話框加上大頭貼")]
    public static void AddDialoguePortraitMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(DialoguePrefabPath) == null)
        {
            EditorUtility.DisplayDialog("找不到 Prefab", "找不到 " + DialoguePrefabPath + "。", "好");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        string report = "";
        GameObject root = PrefabUtility.LoadPrefabContents(DialoguePrefabPath);
        try
        {
            DialogueUI ui = root.GetComponent<DialogueUI>();
            Transform panel = FindChildByName(root.transform, "DialoguePanel");
            if (ui == null || panel == null)
            {
                EditorUtility.DisplayDialog("Prefab 結構不同",
                    "DialogueUI.prefab 找不到 DialogueUI 元件或 DialoguePanel 子物件，沒有修改。", "好");
                return;
            }

            // 大頭貼：放在「看得到的對話框」（Background）左上角，凸出在對話框上方
            // （DialoguePanel 是整個畫面大小，放在它的左上角會跑到畫面外）
            Transform box = FindChildByName(root.transform, "Background");
            if (box == null)
            {
                box = panel;
            }
            Transform existing = FindChildByName(root.transform, "Portrait");
            RectTransform portrait = existing != null ? (RectTransform)existing : NewRect("Portrait", box);
            portrait.SetParent(box, false);
            portrait.SetAsLastSibling();
            portrait.anchorMin = new Vector2(0f, 1f);
            portrait.anchorMax = new Vector2(0f, 1f);
            portrait.pivot = new Vector2(0f, 0f);
            portrait.sizeDelta = new Vector2(PortraitSize, PortraitSize);
            portrait.anchoredPosition = new Vector2(24f, 8f);
            Image image = portrait.GetComponent<Image>();
            if (image == null)
            {
                image = portrait.gameObject.AddComponent<Image>();
            }
            image.raycastTarget = false;
            image.preserveAspect = true;
            portrait.gameObject.SetActive(false);
            report += existing != null ? "・大頭貼框已存在，重新設定位置\n" : "・對話框左上角加上大頭貼框\n";

            SerializedObject serializedUi = new SerializedObject(ui);
            serializedUi.FindProperty("_portraitImage").objectReferenceValue = image;
            serializedUi.ApplyModifiedPropertiesWithoutUndo();

            // 翻頁提示文字
            Transform hint = FindChildByName(root.transform, "ClickHint");
            TMPro.TMP_Text hintText = hint != null ? hint.GetComponent<TMPro.TMP_Text>() : null;
            if (hintText != null)
            {
                hintText.text = "左鍵：下一句";
                report += "・翻頁提示改成「左鍵：下一句」\n";
            }
            else
            {
                report += "・找不到 ClickHint 文字，翻頁提示沒有修改\n";
            }

            PrefabUtility.SaveAsPrefabAsset(root, DialoguePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        EditorUtility.DisplayDialog("完成", "DialogueUI.prefab 已更新：\n" + report +
            "\n沒有圖片的台詞會顯示灰色方塊；旁白不顯示大頭貼。", "好");
    }

    // ───────────── 小地圖只留地圖 ─────────────

    private const string MiniMapPrefabPath = "Assets/_Project/Prefabs/MiniMap.prefab";
    private const float MiniMapCompactSize = 340f;
    private const float MiniMapExpandedSize = 700f;
    private const float MiniMapMargin = 0.04f;

    /// <summary>選單：C 的 MiniMap.prefab 只留地圖：隱藏標題、說明、「北」字與標記字母，地圖撐滿正方形外框（組長決定）。</summary>
    [MenuItem("Tools/Smokee/I3 - 小地圖只留地圖")]
    public static void SimplifyMiniMapTextMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(MiniMapPrefabPath) == null)
        {
            EditorUtility.DisplayDialog("找不到 Prefab", "找不到 " + MiniMapPrefabPath + "。", "好");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        string report = "";
        GameObject root = PrefabUtility.LoadPrefabContents(MiniMapPrefabPath);
        try
        {
            MiniMap miniMap = root.GetComponentInChildren<MiniMap>(true);
            if (miniMap == null)
            {
                EditorUtility.DisplayDialog("Prefab 結構不同", "MiniMap.prefab 找不到 MiniMap 元件，沒有修改。", "好");
                return;
            }

            // 標題：組長決定整個隱藏，只留地圖
            Transform title = FindChildByName(root.transform, "Title");
            if (title != null)
            {
                title.gameObject.SetActive(false);
                report += "・隱藏標題\n";
            }
            else
            {
                report += "・找不到 Title，標題沒有修改\n";
            }

            // 地圖區域撐滿外框（四周留 4%）
            RectTransform mapArea = FindChildByName(root.transform, "MapArea") as RectTransform;
            if (mapArea != null)
            {
                mapArea.anchorMin = new Vector2(MiniMapMargin, MiniMapMargin);
                mapArea.anchorMax = new Vector2(1f - MiniMapMargin, 1f - MiniMapMargin);
                mapArea.offsetMin = Vector2.zero;
                mapArea.offsetMax = Vector2.zero;
                report += "・地圖撐滿外框\n";
            }
            else
            {
                report += "・找不到 MapArea，地圖大小沒有修改\n";
            }

            // 下方說明（▲玩家 M菸怪 …）
            Transform legend = FindChildByName(root.transform, "Legend");
            if (legend != null)
            {
                legend.gameObject.SetActive(false);
                report += "・隱藏下方說明文字\n";
            }
            else
            {
                report += "・找不到 Legend，說明文字沒有修改\n";
            }

            // 「北」字與標記字母：只關掉文字元件，物件本身保留（程式會控制它們的顯示與位置）
            SerializedObject serializedMap = new SerializedObject(miniMap);
            int hiddenCount = 0;
            hiddenCount += DisableTexts(serializedMap.FindProperty("_northMarker").objectReferenceValue as RectTransform);
            hiddenCount += DisableTexts(serializedMap.FindProperty("_markerTemplate").objectReferenceValue as RectTransform);
            hiddenCount += DisableTexts(FindChildByName(root.transform, "North"));
            report += "・隱藏「北」字與標記字母（" + hiddenCount + " 個文字）\n";

            // 滑鼠感應區跟著小地圖搬到左上角（平常位置由 MiniMap.cs 控制，感應區是固定的）
            RectTransform hitArea = serializedMap.FindProperty("_compactHitArea").objectReferenceValue as RectTransform;
            if (hitArea != null)
            {
                hitArea.anchorMin = new Vector2(0f, 1f);
                hitArea.anchorMax = new Vector2(0f, 1f);
                hitArea.pivot = new Vector2(0f, 1f);
                hitArea.anchoredPosition = new Vector2(20f, -20f);
                hitArea.sizeDelta = new Vector2(MiniMapCompactSize, MiniMapCompactSize);
                report += "・滑鼠感應區移到左上角\n";
            }

            // 外框改成正方形（平常、放大時）
            serializedMap.FindProperty("_compactSize").vector2Value = new Vector2(MiniMapCompactSize, MiniMapCompactSize);
            serializedMap.FindProperty("_expandedSize").vector2Value = new Vector2(MiniMapExpandedSize, MiniMapExpandedSize);
            serializedMap.ApplyModifiedPropertiesWithoutUndo();
            report += "・外框改成正方形（" + MiniMapCompactSize + "，放大 " + MiniMapExpandedSize + "）\n";

            PrefabUtility.SaveAsPrefabAsset(root, MiniMapPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        EditorUtility.DisplayDialog("完成", "MiniMap.prefab 已更新：\n" + report +
            "\n玩家的 ▲ 箭頭保留。位置（左上角）由 MiniMap.cs 控制。", "好");
    }

    // ───────────── 事件地點長方形範圍 ─────────────

    private const string EventAreaName = "EventArea";
    private static readonly Vector3 EventAreaDefaultSize = new Vector3(30f, 4f, 30f);

    /// <summary>選單：GameScene 每個事件地點（StoryLocationController）底下加上長方形範圍 EventArea（已有就跳過）。</summary>
    [MenuItem("Tools/Smokee/I3 - 事件地點加上長方形範圍")]
    public static void AddEventAreasMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) == null)
        {
            EditorUtility.DisplayDialog("找不到場景", "找不到 " + GameScenePath + "。", "好");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        string report = "";
        StoryLocationController[] locations =
            Object.FindObjectsByType<StoryLocationController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (StoryLocationController location in locations)
        {
            SerializedObject serializedLocation = new SerializedObject(location);
            SerializedProperty areaProperty = serializedLocation.FindProperty("eventArea");
            if (areaProperty.objectReferenceValue != null)
            {
                report += "・" + location.name + "：已經有範圍，跳過\n";
                continue;
            }

            Transform area = location.transform.Find(EventAreaName);
            if (area == null)
            {
                area = new GameObject(EventAreaName).transform;
                area.SetParent(location.transform, false);
            }
            area.localPosition = Vector3.zero;
            area.localRotation = Quaternion.identity;
            // 不管事件地點本身有沒有縮放，範圍的實際大小都是預設值
            Vector3 parentScale = location.transform.lossyScale;
            area.localScale = new Vector3(
                EventAreaDefaultSize.x / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)),
                EventAreaDefaultSize.y / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)),
                EventAreaDefaultSize.z / Mathf.Max(0.0001f, Mathf.Abs(parentScale.z)));

            areaProperty.objectReferenceValue = area;
            serializedLocation.ApplyModifiedPropertiesWithoutUndo();
            report += "・" + location.name + "：加上 " + EventAreaName + "（" + EventAreaDefaultSize.x + " × " + EventAreaDefaultSize.z + " 公尺）\n";
        }
        if (locations.Length == 0)
        {
            report = "・場景裡找不到 StoryLocationController，沒有修改\n";
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        EditorUtility.DisplayDialog("完成", "GameScene 已存檔：\n" + report +
            "\n請在 Hierarchy 選 StoryLocation_X 底下的 EventArea，用 W 移動、R 縮放、E 旋轉調整綠色框；" +
            "框內要包含吸菸者、3 個菸怪出生點、玩家傳送到的位置。", "好");
    }

    /// <summary>關掉指定物件（含子物件）上所有啟用中的 TMP 文字元件，回傳關掉幾個。</summary>
    private static int DisableTexts(Transform target)
    {
        if (target == null)
        {
            return 0;
        }
        int count = 0;
        foreach (TMPro.TMP_Text text in target.GetComponentsInChildren<TMPro.TMP_Text>(true))
        {
            if (text.enabled)
            {
                text.enabled = false;
                count++;
            }
        }
        return count;
    }

    /// <summary>在所有子孫物件中找指定名稱的物件（包含停用的）。</summary>
    private static Transform FindChildByName(Transform root, string name)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child != root && child.name == name)
            {
                return child;
            }
        }
        return null;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.layer = parent.gameObject.layer;
        RectTransform rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static TMPro.TextMeshProUGUI NewText(string name, Transform parent, TMPro.TMP_FontAsset font, float size,
        TMPro.TextAlignmentOptions alignment)
    {
        RectTransform rect = NewRect(name, parent);
        TMPro.TextMeshProUGUI text = rect.gameObject.AddComponent<TMPro.TextMeshProUGUI>();
        text.font = font;
        text.fontSize = size;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.text = "";
        return text;
    }

    /// <summary>從上方往下打射線找地面；找不到就用備用高度。</summary>
    private static Vector3 GroundPoint(Vector3 position, float fallbackY)
    {
        Vector3 start = new Vector3(position.x, fallbackY + 10f, position.z);
        if (Physics.Raycast(start, Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore))
        {
            return hit.point;
        }
        return new Vector3(position.x, fallbackY, position.z);
    }
}

using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>僅在 TestScene_C 建立 C13 功能原型、既有 Prefab 測試實例及畫面按鈕。</summary>
internal static class C13MiniMapSetup
{
    private const string ScenePath = "Assets/_Project/Scenes/TestScene_C.unity";
    private const string PrefabPath = "Assets/_Project/Prefabs/MiniMap.prefab";
    /// <summary>建立小地圖 Prefab 與 C 組測試場景。</summary>
    [MenuItem("C13/建立小地圖與畫面測試")]
    public static void SetUp()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || SceneManager.sceneCount != 1 || scene.isDirty)
            throw new InvalidOperationException("Open saved TestScene_C first; unsaved scene changes will not be overwritten.");
        if (UnityEngine.Object.FindFirstObjectByType<MiniMap>() || AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath))
            throw new InvalidOperationException("C13 already exists. Setup will not overwrite it.");
        PlayerController player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        if (!player || UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None).Length != 1)
            throw new InvalidOperationException("C13 reuses one existing player.");
        if (!UnityEngine.Object.FindFirstObjectByType<GameManager>() || !UnityEngine.Object.FindFirstObjectByType<PhaseManager>())
            throw new InvalidOperationException("Existing core managers required.");
        if (UnityEngine.Object.FindFirstObjectByType<TreasureChest>()) throw new InvalidOperationException("Existing chest detected; do not create duplicate.");
        Canvas host = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true)).First(c => c.name == "OpeningDialogCanvas");
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/UI/Fonts/C9UI_NotoSansTC SDF.asset");
        string monsterPath = "Assets/_Project/Prefabs/SmokeMonster_Small.prefab";
        string chestPath = "Assets/_Project/Prefabs/Chest/TreasureChest.prefab";
        string[] smokerPaths = { "Dad", "FriendA", "FriendB", "Grandpa" };
        if (!font || !AssetDatabase.LoadAssetAtPath<GameObject>(monsterPath) || !AssetDatabase.LoadAssetAtPath<GameObject>(chestPath)
            || smokerPaths.Any(n => !AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Smokers/SmokerNPC_" + n + ".prefab")))
            throw new InvalidOperationException("Existing C font / A-B prefabs are missing.");
        string glyphs = System.IO.File.ReadAllText("Assets/_Project/Scripts/UI/C13MiniMapTest.cs")
            + System.IO.File.ReadAllText("Assets/_Project/Scripts/UI/Editor/C13MiniMapSetup.cs") + "▲北MSTtNn";
        if (!font.TryAddCharacters(new string(glyphs.Where(c => !char.IsControl(c)).Distinct().ToArray()), out string missing))
            throw new InvalidOperationException("Font missing glyphs: " + missing);
        EditorUtility.SetDirty(font); AssetDatabase.SaveAssetIfDirty(font);

        RectTransform root = Rect("MiniMap", null, Vector2.zero, Vector2.one);
        Canvas canvas = root.gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 120;
        CanvasScaler scaler = root.gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        root.gameObject.AddComponent<GraphicRaycaster>();
        MiniMap map = root.gameObject.AddComponent<MiniMap>();
        RectTransform hit = CompactRect("CompactHitArea", root);
        RectTransform panel = CompactRect("Panel", root);
        Image frame = panel.gameObject.AddComponent<Image>(); frame.color = new Color(0.08f, 0.11f, 0.15f, 0.98f);
        Label("Title", panel, new Vector2(0, 0.90f), Vector2.one, font, "小地圖（玩家附近）", 22);
        Label("Legend", panel, Vector2.zero, new Vector2(1, 0.21f), font,
            "▲ 玩家　M 菸怪　S 吸菸室　T 寶箱\nN 灰：未開始／橘：抽菸　n 綠：熄菸\nTab／滑鼠移入放大", 16);
        RectTransform area = Rect("MapArea", panel, new Vector2(0.05f, 0.23f), new Vector2(0.95f, 0.88f));
        RectTransform plot = Rect("Plot", area, Vector2.zero, Vector2.one);
        AspectRatioFitter aspect = plot.gameObject.AddComponent<AspectRatioFitter>(); aspect.aspectRatio = 1; aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        plot.gameObject.AddComponent<Image>().color = new Color(0.17f, 0.21f, 0.25f);
        foreach (float point in new[] { 0.25f, 0.5f, 0.75f })
        {
            RectTransform v = Rect("GridVertical", plot, new Vector2(point, 0), new Vector2(point, 1)); v.sizeDelta = new Vector2(1, 0);
            RectTransform h = Rect("GridHorizontal", plot, new Vector2(0, point), new Vector2(1, point)); h.sizeDelta = new Vector2(0, 1);
            foreach (RectTransform line in new[] { v, h }) { Image image = line.gameObject.AddComponent<Image>(); image.color = new Color(1, 1, 1, 0.10f); image.raycastTarget = false; }
        }
        RectTransform template = CenterRect("MarkerTemplate", plot, new Vector2(22, 22));
        template.gameObject.AddComponent<Image>().raycastTarget = false;
        Label("Label", template, Vector2.zero, Vector2.one, font, "M", 17);
        template.gameObject.SetActive(false);
        RectTransform playerMarker = CenterRect("PlayerMarker", plot, new Vector2(28, 28));
        TMP_Text arrow = Label("Arrow", playerMarker, Vector2.zero, Vector2.one, font, "▲", 27); arrow.color = Color.cyan;
        RectTransform north = CenterRect("NorthMarker", plot, new Vector2(24, 24));
        Label("North", north, Vector2.zero, Vector2.one, font, "北", 16);
        Fields(map, ("_panel", panel), ("_compactHitArea", hit), ("_plot", plot), ("_markerTemplate", template),
            ("_playerMarker", playerMarker), ("_northMarker", north), ("_canvas", canvas));
        if (!PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, PrefabPath, InteractionMode.UserAction)) throw new InvalidOperationException("MiniMap prefab save failed.");

        var fixture = new GameObject("C13MapFixtures");
        var origin = new GameObject("C13Origin").transform; origin.SetParent(fixture.transform); origin.position = new Vector3(1000, 10, 1000);
        var floor = new GameObject("TestFloor"); floor.transform.SetParent(fixture.transform); floor.transform.position = origin.position + Vector3.down;
        BoxCollider ground = floor.AddComponent<BoxCollider>(); ground.size = new Vector3(160, 1, 160);
        var room = new GameObject("C13SmokingRoomAnchor").transform; room.SetParent(fixture.transform); room.position = origin.position + new Vector3(20, 0, 15);
        SmokeMonster[] monsters = new[] {
            Instance(monsterPath, fixture.transform, origin.position + new Vector3(0, 0, 20)).GetComponent<SmokeMonster>(),
            Instance(monsterPath, fixture.transform, origin.position + new Vector3(15, 0, 0)).GetComponent<SmokeMonster>() };
        TreasureChest chest = Instance(chestPath, fixture.transform, origin.position + new Vector3(-20, 0, 25)).GetComponent<TreasureChest>();
        SmokerNPC[] smokers = new SmokerNPC[4];
        Vector3[] points = { new Vector3(-15, 0, -15), new Vector3(-5, 0, -20), new Vector3(10, 0, -20), new Vector3(20, 0, -10) };
        for (int i = 0; i < 4; i++)
        {
            smokers[i] = Instance("Assets/_Project/Prefabs/Smokers/SmokerNPC_" + smokerPaths[i] + ".prefab", fixture.transform, origin.position + points[i]).GetComponent<SmokerNPC>();
            var data = new SerializedObject(smokers[i]); data.FindProperty("_streetPoint").objectReferenceValue = null;
            data.FindProperty("_hiddenUntilPhase3").boolValue = true; data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(smokers[i]);
        }
        var mapData = new SerializedObject(map); mapData.FindProperty("_player").objectReferenceValue = player.transform;
        SetArray(mapData, "_smokingRooms", new UnityEngine.Object[] { room }); mapData.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(map);

        RectTransform controls = Rect("C13TestControls", host.transform, Vector2.zero, Vector2.one);
        Canvas controlsCanvas = controls.gameObject.AddComponent<Canvas>(); controlsCanvas.overrideSorting = true; controlsCanvas.sortingOrder = 300;
        controls.gameObject.AddComponent<GraphicRaycaster>();
        C13MiniMapTest tester = controls.gameObject.AddComponent<C13MiniMapTest>();
        RectTransform background = Rect("Background", controls, new Vector2(0.02f, 0.36f), new Vector2(0.62f, 0.86f));
        Image bg = background.gameObject.AddComponent<Image>(); bg.color = new Color(0.08f, 0.11f, 0.15f, 0.97f); bg.raycastTarget = false;
        Label("Title", controls, new Vector2(0.04f, 0.75f), new Vector2(0.60f, 0.84f), font, "C13 小地圖功能測試", 32);
        TMP_Text status = Label("Status", controls, new Vector2(0.04f, 0.60f), new Vector2(0.60f, 0.74f), font, "按 Play 後操作右側小地圖與下方按鈕。", 25);
        Button("Rotate", controls, new Vector2(0.04f, 0.51f), new Vector2(0.21f, 0.58f), font, "轉向 90 度", tester.RotatePlayer);
        Button("Move", controls, new Vector2(0.23f, 0.51f), new Vector2(0.40f, 0.58f), font, "前進 5 公尺", tester.MovePlayer);
        Button("Monster", controls, new Vector2(0.42f, 0.51f), new Vector2(0.60f, 0.58f), font, "切換菸怪", tester.ToggleMonster);
        Button("NextStage", controls, new Vector2(0.04f, 0.40f), new Vector2(0.21f, 0.48f), font, "下一階段", tester.AdvanceDemo);
        Button("RunChecks", controls, new Vector2(0.23f, 0.40f), new Vector2(0.43f, 0.48f), font, "C13 自動驗證", tester.RunChecks);
        Button("Exit", controls, new Vector2(0.45f, 0.40f), new Vector2(0.60f, 0.48f), font, "其他測試", tester.ExitPreview);
        Fields(tester, ("_player", player), ("_map", map), ("_plot", plot), ("_panel", panel), ("_hitArea", hit), ("_origin", origin),
            ("_room", room), ("_monsterPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(monsterPath)), ("_chest", chest), ("_status", status));
        var testerData = new SerializedObject(tester);
        SetArray(testerData, "_monsters", monsters.Cast<UnityEngine.Object>().ToArray()); SetArray(testerData, "_smokers", smokers.Cast<UnityEngine.Object>().ToArray());
        string[] names = { "C11DialogueTests", "C8DialogueTests", "C7TestControls", "C9TestControls", "C10TestControls" };
        var other = host.GetComponentsInChildren<Transform>(true).Where(t => names.Contains(t.name)).Select(t => t.gameObject).ToList();
        C2OpeningDialog opening = host.GetComponentInChildren<C2OpeningDialog>(true); if (opening) other.Add(opening.gameObject);
        SetArray(testerData, "_otherViews", other.Cast<UnityEngine.Object>().ToArray()); testerData.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene); if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Scene save failed.");
        Debug.Log("C13_SETUP_COMPLETE: MiniMap prefab, test fixtures and on-screen controls in TestScene_C only.");
    }
    /// <summary>經由畫面按鈕執行 C13 驗證，也檢查按鈕的實際點選範圍。</summary>
    [MenuItem("C13/在 Play Mode 驗證小地圖")]
    public static void Check()
    {
        if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().path != ScenePath) throw new InvalidOperationException("Enter Play Mode in TestScene_C first.");
        C13MiniMapTest tester = UnityEngine.Object.FindFirstObjectByType<C13MiniMapTest>();
        if (!tester) throw new InvalidOperationException("C13 preview not active. Restart Play Mode.");
        // 從選單啟動時，Game 視窗可能仍保留滑鼠上次停在小地圖內的位置。
        // 先把展示 UI 收回，讓驗證按鈕的射線檢查有一致起點。
        MiniMap map = UnityEngine.Object.FindFirstObjectByType<MiniMap>();
        if (map && map.IsExpanded) { map.enabled = false; map.enabled = true; }
        Button button = tester.transform.Find("RunChecks").GetComponent<Button>();
        Canvas.ForceUpdateCanvases();
        RectTransform rect = (RectTransform)button.transform;
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left,
            position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)) };
        var hits = new System.Collections.Generic.List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
        if (hits.Count == 0 || ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) != button.gameObject)
            throw new InvalidOperationException("C13 button is blocked by another UI.");
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }
    private static GameObject Instance(string path, Transform parent, Vector3 position)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), parent);
        instance.transform.position = position; return instance;
    }
    private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.gameObject.layer = 5;
        if (parent) rect.SetParent(parent, false); rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero; return rect;
    }
    private static RectTransform CompactRect(string name, Transform parent)
    {
        RectTransform rect = Rect(name, parent, Vector2.one, Vector2.one); rect.pivot = Vector2.one; rect.sizeDelta = new Vector2(340, 390); rect.anchoredPosition = new Vector2(-20, -20); return rect;
    }
    private static RectTransform CenterRect(string name, Transform parent, Vector2 size)
    {
        RectTransform rect = Rect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f)); rect.sizeDelta = size; return rect;
    }
    private static TMP_Text Label(string name, Transform parent, Vector2 min, Vector2 max, TMP_FontAsset font, string value, float size)
    {
        var text = Rect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>(); text.font = font; text.fontSize = size; text.text = value;
        text.color = Color.white; text.raycastTarget = false; text.alignment = TextAlignmentOptions.Center; return text;
    }
    private static void Button(string name, Transform parent, Vector2 min, Vector2 max, TMP_FontAsset font, string label, UnityAction action)
    {
        RectTransform rect = Rect(name, parent, min, max); Image image = rect.gameObject.AddComponent<Image>(); image.color = new Color(0.13f, 0.30f, 0.38f);
        Button button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image; button.navigation = new Navigation { mode = Navigation.Mode.None };
        Label("Label", rect, Vector2.zero, Vector2.one, font, label, 24); UnityEventTools.AddPersistentListener(button.onClick, action);
    }
    private static void Fields(UnityEngine.Object target, params (string name, UnityEngine.Object value)[] pairs)
    {
        var fields = new SerializedObject(target); foreach (var pair in pairs) fields.FindProperty(pair.name).objectReferenceValue = pair.value; fields.ApplyModifiedPropertiesWithoutUndo();
    }
    private static void SetArray(SerializedObject fields, string name, UnityEngine.Object[] values)
    {
        SerializedProperty array = fields.FindProperty(name); array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}

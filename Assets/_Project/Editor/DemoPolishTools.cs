using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 12/03 Demo 前的調整（A）。對「目前開啟的 GameScene」做以下事情（不會自動存檔，檢查後請自己按 Ctrl+S）：
/// 1. BOSS 揮拳預備時間改 1.5 秒（Boss.prefab 與場景裡的 BOSS）
/// 2. 把 Play 時調過的 UI 數值寫進場景（RulesIntroWindow、BossHealthBar、QteBarUI；只改場景，不改 C 的 Prefab 檔）
/// 3. _Managers 底下放 PhaseLighting（光線與霧）、AmbientPedestrians（路人）＋走動範圍
/// 4. 在地圖外圍放房子、樹、草地（全部在 Backdrop 底下；重新執行會先刪掉舊的 Backdrop 再放）
/// 場景的改動可以用 Ctrl+Z 一次復原；Boss.prefab 的改動不能 Ctrl+Z（要復原請把 Melee Windup 改回 0.6）。
/// </summary>
public static class DemoPolishTools
{
    private const string GameScenePath = "Assets/_Project/Scenes/GameScene.unity";
    private const string BossPrefabPath = "Assets/_Project/Prefabs/Boss/Boss.prefab";
    private const string LpcPrefabs = "Assets/LowPolyCityFree/Prefabs/";
    private const string MapRootName = "culdesac";
    private const string BackdropName = "Backdrop";
    private const string LogPrefix = "[Demo 調整] ";
    private const float MeleeWindup = 1.5f;

    private static readonly string[] BuildingPrefabs =
    {
        LpcPrefabs + "Buildings/BLD_LPC_HouseDetached.prefab",
        LpcPrefabs + "Buildings/BLD_LPC_HouseLarge.prefab",
        LpcPrefabs + "Buildings/BLD_LPC_HouseSemi.prefab",
        LpcPrefabs + "Buildings/BLD_LPC_GarageDetached.prefab",
    };

    private static readonly string[] TreePrefabs =
    {
        LpcPrefabs + "08_Parks_Plants/SM_LPC_Park_TreeConiferSpruce_01.prefab",
        LpcPrefabs + "08_Parks_Plants/SM_LPC_Park_TreeBroadleafMature_01.prefab",
        LpcPrefabs + "08_Parks_Plants/SM_LPC_Park_TreeBroadleafSpreading_01.prefab",
        LpcPrefabs + "08_Parks_Plants/SM_LPC_Park_TreeBroadleafYoung_01.prefab",
    };

    private static List<string> _done;
    private static List<string> _manual;
    private static Scene _scene;

    /// <summary>選單 1：BOSS 揮拳預備 1.5 秒、_Managers 底下放 PhaseLighting 與 AmbientPedestrians（已經有的不重複放）。</summary>
    [MenuItem("Tools/Smokee/A - 1203 調整 1：管理器與 BOSS")]
    public static void RunManagersAndBoss()
    {
        if (!Begin("1203 管理器與 BOSS"))
        {
            return;
        }
        SetBossWindup();
        Transform managers = FindByName("_Managers");
        if (managers == null)
        {
            managers = new GameObject("_Managers").transform;
            Undo.RegisterCreatedObjectUndo(managers.gameObject, "建立 _Managers");
        }
        Bounds mapBounds;
        Bounds streetBounds;
        bool hasMap = TryGetMapBounds(out mapBounds, out streetBounds);
        SetupPhaseLighting(managers);
        SetupPedestrians(managers, hasMap, streetBounds);
        End();
    }

    /// <summary>選單 2：把 Play 時調過的 UI 數值寫進場景（RulesIntroWindow、BossHealthBar、QteBarUI）。</summary>
    [MenuItem("Tools/Smokee/A - 1203 調整 2：UI 數值")]
    public static void RunUiValues()
    {
        if (!Begin("1203 UI 數值"))
        {
            return;
        }
        ApplyUiValues();
        End();
    }

    /// <summary>選單 3：外圍造景（素材包草地、房子、樹）＋玩家活動範圍的看不見的牆。重新執行會先刪掉舊的再放。</summary>
    [MenuItem("Tools/Smokee/A - 1203 調整 3：外圍造景與看不見的牆")]
    public static void RunBackdropAndWalls()
    {
        if (!Begin("1203 外圍造景與牆"))
        {
            return;
        }
        RemoveOldBackdropAndWalls();
        Bounds mapBounds;
        Bounds streetBounds;
        if (TryGetMapBounds(out mapBounds, out streetBounds))
        {
            float groundY = FindWalkableGroundY(streetBounds);
            Bounds playArea = BuildWalls(mapBounds, groundY);
            BuildBackdrop(playArea, groundY);
        }
        else
        {
            _manual.Add("找不到地圖根物件「" + MapRootName + "」，沒有放外圍造景和牆。");
        }
        End();
    }

    private static int _undoGroup;

    private static bool Begin(string undoName)
    {
        _scene = SceneManager.GetActiveScene();
        if (_scene.path != GameScenePath)
        {
            EditorUtility.DisplayDialog("請先開啟 GameScene", "這個工具只處理 GameScene。\n請先在 Project 視窗雙擊開啟：\n" + GameScenePath, "好");
            return false;
        }
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("請先停止 Play", "Play 中的改動不會保存，請先按停止再執行。", "好");
            return false;
        }
        _done = new List<string>();
        _manual = new List<string>();
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName(undoName);
        _undoGroup = Undo.GetCurrentGroup();
        Physics.SyncTransforms();
        return true;
    }

    private static void End()
    {
        Undo.CollapseUndoOperations(_undoGroup);
        EditorSceneManager.MarkSceneDirty(_scene);

        string report = LogPrefix + "完成。\n已處理：\n・" + string.Join("\n・", _done);
        if (_manual.Count > 0)
        {
            report += "\n\n還需要手動處理：\n・" + string.Join("\n・", _manual);
        }
        report += "\n\n檢查沒問題後請按 Ctrl+S 存檔。";
        Debug.Log(report);
        EditorUtility.DisplayDialog("完成", "詳細內容請看 Console。\n檢查沒問題後請按 Ctrl+S 存檔。", "好");
    }

    // ───────────── 1. BOSS 揮拳預備 ─────────────

    private static void SetBossWindup()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(BossPrefabPath);
        if (root == null)
        {
            _manual.Add("找不到 " + BossPrefabPath + "，請手動把 BossAttack 的 Melee Windup 改成 1.5。");
        }
        else
        {
            BossAttack attack = root.GetComponent<BossAttack>();
            if (attack != null)
            {
                SerializedObject so = new SerializedObject(attack);
                so.FindProperty("_meleeWindup").floatValue = MeleeWindup;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, BossPrefabPath);
                _done.Add("Boss.prefab 的揮拳預備時間改成 " + MeleeWindup + " 秒");
            }
            PrefabUtility.UnloadPrefabContents(root);
        }

        // 場景裡的 BOSS 如果有自己的數值（覆寫），也一起改
        foreach (BossAttack attack in FindInScene<BossAttack>())
        {
            SerializedObject so = new SerializedObject(attack);
            SerializedProperty prop = so.FindProperty("_meleeWindup");
            if (!Mathf.Approximately(prop.floatValue, MeleeWindup))
            {
                prop.floatValue = MeleeWindup;
                so.ApplyModifiedProperties();
                _done.Add("場景裡 " + attack.name + " 的揮拳預備時間改成 " + MeleeWindup + " 秒");
            }
        }
    }

    // ───────────── 2. UI 數值 ─────────────

    private static void ApplyUiValues()
    {
        // RulesIntroWindow（12/03 第二次調整的數值）
        SetPosSize("RulesIntroWindow/Panel/Card", new Vector2(3f, 11f), new Vector2(2937.313f, 1660.229f));
        SetScale("RulesIntroWindow/Panel/Card", 0.47f);
        SetOffsets("RulesIntroWindow/Panel/Card/Title", 0f, 7f, 0f, -7f);
        SetText("RulesIntroWindow/Panel/Card/Title", 108.45f, true);
        SetOffsets("RulesIntroWindow/Panel/Card/Rules", 725.2812f, -61.99f, -60.71881f, -53.99f);
        SetText("RulesIntroWindow/Panel/Card/Rules", 49.9f, null);
        SetOffsets("RulesIntroWindow/Panel/Card/StartBattle/Label", 0f, 0f, 0f, 0f);
        SetText("RulesIntroWindow/Panel/Card/StartBattle/Label", 67.3f, true);

        // BossHealthBar
        SetOffsets("BossHealthBar/Panel/Title", 0f, 10f, 0f, -10f);
        SetText("BossHealthBar/Panel/Title", 28f, null);
        SetOffsets("BossHealthBar/Panel/HealthTrack", 0f, 14f, 0f, -14f);
        SetOffsets("BossHealthBar/Panel/HealthText", 0f, 14f, 0f, -14f);
        SetText("BossHealthBar/Panel/HealthText", 22f, null);

        // QteBarUI
        SetPosSize("QteBarUI/Panel", new Vector2(3f, -4f), new Vector2(636.9997f, 403.8447f));
        RectTransform qtePanel = FindRect("QteBarUI/Panel");
        if (qtePanel != null)
        {
            Image image = qtePanel.GetComponent<Image>();
            if (image != null)
            {
                Undo.RecordObject(image, "QTE 面板顏色");
                image.color = new Color32(20, 26, 36, 164);
                PrefabUtility.RecordPrefabInstancePropertyModifications(image);
                _done.Add("QteBarUI/Panel 顏色 141A24、透明度 164");
            }
        }
    }

    /// <summary>
    /// 設定「拉伸」錨點的四邊（就是 Inspector 上的 Left、Top、Right、Bottom）。
    /// Unity 的換算：Left = offsetMin.x、Bottom = offsetMin.y、Right = -offsetMax.x、Top = -offsetMax.y。
    /// </summary>
    private static void SetOffsets(string path, float left, float top, float right, float bottom)
    {
        RectTransform rect = FindRect(path);
        if (rect == null)
        {
            return;
        }
        Undo.RecordObject(rect, "UI 位置");
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
        PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
        _done.Add(path + "：Left " + left + "、Top " + top + "、Right " + right + "、Bottom " + bottom);
    }

    /// <summary>設定置中錨點的 Pos X、Pos Y、Width、Height。</summary>
    private static void SetPosSize(string path, Vector2 position, Vector2 size)
    {
        RectTransform rect = FindRect(path);
        if (rect == null)
        {
            return;
        }
        Undo.RecordObject(rect, "UI 位置");
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
        _done.Add(path + "：位置 " + position + "、大小 " + size);
    }

    private static void SetScale(string path, float scale)
    {
        RectTransform rect = FindRect(path);
        if (rect == null)
        {
            return;
        }
        Undo.RecordObject(rect, "UI 縮放");
        rect.localScale = Vector3.one * scale;
        PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
        _done.Add(path + "：縮放 " + scale);
    }

    private static void SetText(string path, float fontSize, bool? bold)
    {
        RectTransform rect = FindRect(path);
        TextMeshProUGUI text = rect != null ? rect.GetComponent<TextMeshProUGUI>() : null;
        if (text == null)
        {
            if (rect != null)
            {
                _manual.Add(path + " 上沒有 TextMeshPro 文字，字體大小請手動改成 " + fontSize);
            }
            return;
        }
        Undo.RecordObject(text, "UI 字體");
        text.fontSize = fontSize;
        if (bold.HasValue)
        {
            text.fontStyle = bold.Value ? (text.fontStyle | FontStyles.Bold) : (text.fontStyle & ~FontStyles.Bold);
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(text);
        _done.Add(path + "：字體大小 " + fontSize + (bold == true ? "、粗體" : ""));
    }

    /// <summary>用「根物件名稱/子物件/...」找場景裡的 UI（根物件可以在 _UI、GameUI_Canvas 底下）。</summary>
    private static RectTransform FindRect(string path)
    {
        string[] parts = path.Split('/');
        foreach (GameObject rootObject in _scene.GetRootGameObjects())
        {
            foreach (Transform candidate in rootObject.GetComponentsInChildren<Transform>(true))
            {
                if (candidate.name != parts[0])
                {
                    continue;
                }
                Transform current = candidate;
                for (int i = 1; i < parts.Length && current != null; i++)
                {
                    current = current.Find(parts[i]);
                }
                if (current != null && current is RectTransform rect)
                {
                    return rect;
                }
            }
        }
        _manual.Add("場景裡找不到 UI「" + path + "」，這一項沒有改，請手動改。");
        return null;
    }

    // ───────────── 3. 光線、路人 ─────────────

    private static void SetupPhaseLighting(Transform managers)
    {
        PhaseLighting lighting = FirstInScene<PhaseLighting>();
        if (lighting == null)
        {
            GameObject go = new GameObject("PhaseLighting");
            Undo.RegisterCreatedObjectUndo(go, "建立 PhaseLighting");
            go.transform.SetParent(managers, false);
            lighting = Undo.AddComponent<PhaseLighting>(go);
            _done.Add("_Managers 底下新增 PhaseLighting（早上／下午／黃昏光線與霧）");
        }

        Transform sun = FindByName("Directional Light");
        if (sun != null && sun.GetComponent<Light>() != null)
        {
            SerializedObject so = new SerializedObject(lighting);
            SerializedProperty prop = so.FindProperty("_sun");
            if (prop.objectReferenceValue == null)
            {
                prop.objectReferenceValue = sun.GetComponent<Light>();
                so.ApplyModifiedProperties();
                _done.Add("PhaseLighting 的太陽拖入 Directional Light");
            }
        }
    }

    private static void SetupPedestrians(Transform managers, bool hasMap, Bounds mapBounds)
    {
        AmbientPedestrians pedestrians = FirstInScene<AmbientPedestrians>();
        if (pedestrians == null)
        {
            GameObject go = new GameObject("AmbientPedestrians");
            Undo.RegisterCreatedObjectUndo(go, "建立 AmbientPedestrians");
            go.transform.SetParent(managers, false);
            pedestrians = Undo.AddComponent<AmbientPedestrians>(go);
            _done.Add("_Managers 底下新增 AmbientPedestrians（第一、二階段的 5 個路人）");
        }

        SerializedObject so = new SerializedObject(pedestrians);
        SerializedProperty areaProp = so.FindProperty("_area");
        if (areaProp.objectReferenceValue != null)
        {
            return; // 已經有範圍了，不覆蓋（你可能已經調整過）
        }

        GameObject area = new GameObject("PedestrianArea");
        Undo.RegisterCreatedObjectUndo(area, "建立 PedestrianArea");
        area.transform.SetParent(pedestrians.transform, false);

        Vector3 center;
        Vector3 size;
        Transform player = FirstInScene<PlayerController>() != null ? FirstInScene<PlayerController>().transform : null;
        if (hasMap)
        {
            center = mapBounds.center;
            size = new Vector3(mapBounds.size.x * 0.6f, 1f, mapBounds.size.z * 0.6f);
        }
        else
        {
            center = player != null ? player.position : Vector3.zero;
            size = new Vector3(30f, 1f, 30f);
        }

        // 高度放在地面（從上往下打，挑最低的平地）
        float groundY = player != null ? player.position.y : center.y;
        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(center.x, center.y + 50f, center.z), Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.normal.y > 0.7f && (player == null || Mathf.Abs(hit.point.y - player.position.y) < 2f))
            {
                groundY = hit.point.y;
            }
        }
        area.transform.position = new Vector3(center.x, groundY, center.z);
        area.transform.localScale = size;

        areaProp.objectReferenceValue = area.transform;
        so.ApplyModifiedProperties();
        _done.Add("新增路人走動範圍 PedestrianArea（大小 " + size.x.ToString("F0") + " × " + size.z.ToString("F0") + " 公尺）");
        _manual.Add("請在 Scene 視窗看 PedestrianArea 的青色框，用縮放、移動工具調整成路人該走的街道範圍（框要放在地面高度）。");
    }

    // ───────────── 4. 外圍造景 ─────────────

    /// <summary>bounds = 外圍造景要避開的範圍；streetBounds = 只算地圖外觀的範圍（路人用）。</summary>
    private static bool TryGetMapBounds(out Bounds bounds, out Bounds streetBounds)
    {
        bounds = new Bounds();
        streetBounds = new Bounds();
        Transform map = FindByName(MapRootName);
        if (map == null)
        {
            return false;
        }
        bool any = false;
        foreach (Renderer r in map.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer)
            {
                continue;
            }
            if (!any)
            {
                bounds = r.bounds;
                any = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }
        if (!any)
        {
            return false;
        }
        streetBounds = bounds;

        // 看不見的牆（有碰撞體、沒有外觀、不是 Trigger）也包進來，房子才會放在牆外面
        int walls = 0;
        foreach (Collider c in FindInScene<Collider>())
        {
            if (c.isTrigger || c.GetComponent<Renderer>() != null || c.GetComponentInParent<CharacterController>() != null)
            {
                continue;
            }
            if (c.bounds.size.magnitude < 3f || c.bounds.size.magnitude > 1000f)
            {
                continue; // 太小（道具）或大得離譜的不算
            }
            bounds.Encapsulate(c.bounds);
            walls++;
        }
        if (walls > 0)
        {
            _done.Add("地圖範圍包含 " + walls + " 個沒有外觀的碰撞體（看不見的牆）");
        }

        // 故事地點、吸菸室、事件範圍也要包進來（外圍造景不能蓋到它們），每個再多留 8 公尺
        Transform locations = FindByName("-- WORLD_LOCATIONS --");
        if (locations != null)
        {
            foreach (Transform child in locations.GetComponentsInChildren<Transform>(true))
            {
                if (child == locations)
                {
                    continue;
                }
                Vector3 pad = Vector3.one * 16f;
                if (child.name == "EventArea")
                {
                    pad += new Vector3(Mathf.Abs(child.lossyScale.x), 0f, Mathf.Abs(child.lossyScale.z));
                }
                bounds.Encapsulate(new Bounds(child.position, pad));
            }
        }
        return true;
    }

    private const string WallsName = "PlayAreaWalls";
    private const string GrassTilePath = LpcPrefabs + "05_Ground_Paving/SM_LPC_Ground_GroundGrassFlat_01.prefab";

    /// <summary>玩家實際踩的地面高度：從玩家位置往下打；找不到玩家時用地圖中心往下打。</summary>
    private static float FindWalkableGroundY(Bounds street)
    {
        PlayerController player = FirstInScene<PlayerController>();
        Vector3 from = player != null ? player.transform.position + Vector3.up * 1f : new Vector3(street.center.x, street.max.y + 5f, street.center.z);
        float best = float.MaxValue;
        float y = street.min.y;
        foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 100f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (player != null && hit.transform.IsChildOf(player.transform))
            {
                continue;
            }
            if (hit.normal.y > 0.7f && hit.distance < best)
            {
                best = hit.distance;
                y = hit.point.y;
            }
        }
        _done.Add("地面高度 y = " + y.ToString("F2") + (player != null ? "（玩家腳下）" : "（地圖中心）"));
        return y;
    }

    /// <summary>刪掉舊的外圍造景與牆（重新計算地圖範圍前要先刪，不然會把舊的也算進去）。</summary>
    private static void RemoveOldBackdropAndWalls()
    {
        foreach (string name in new[] { BackdropName, WallsName })
        {
            Transform old = FindByName(name);
            if (old != null)
            {
                Undo.DestroyObjectImmediate(old.gameObject);
            }
        }
        Physics.SyncTransforms();
    }

    /// <summary>沿著玩家活動範圍外框建 4 面看不見的牆（只有碰撞體），回傳範圍。</summary>
    private static Bounds BuildWalls(Bounds area, float groundY)
    {
        GameObject root = new GameObject(WallsName);
        Undo.RegisterCreatedObjectUndo(root, "建立 PlayAreaWalls");

        const float height = 30f;
        const float thickness = 2f;
        float cy = groundY - 2f + height / 2f;
        Vector3 c = area.center;
        CreateWall(root.transform, "Wall_North", new Vector3(c.x, cy, area.max.z + thickness / 2f), new Vector3(area.size.x + thickness * 2f, height, thickness));
        CreateWall(root.transform, "Wall_South", new Vector3(c.x, cy, area.min.z - thickness / 2f), new Vector3(area.size.x + thickness * 2f, height, thickness));
        CreateWall(root.transform, "Wall_East", new Vector3(area.max.x + thickness / 2f, cy, c.z), new Vector3(thickness, height, area.size.z));
        CreateWall(root.transform, "Wall_West", new Vector3(area.min.x - thickness / 2f, cy, c.z), new Vector3(thickness, height, area.size.z));

        _done.Add("看不見的牆：PlayAreaWalls 底下 4 面（範圍 " + area.size.x.ToString("F0") + " × " + area.size.z.ToString("F0") + " 公尺，中心 " + new Vector2(c.x, c.z) + "）");
        _manual.Add("請在 Scene 視窗選 PlayAreaWalls 底下的牆（綠色框）確認位置；要調整就直接移動那面牆。");
        return area;
    }

    private static void CreateWall(Transform parent, string name, Vector3 position, Vector3 size)
    {
        GameObject wall = new GameObject(name);
        wall.transform.SetParent(parent, false);
        wall.transform.position = position;
        BoxCollider box = wall.AddComponent<BoxCollider>();
        box.size = size;
    }

    private static void BuildBackdrop(Bounds map, float groundY)
    {
        GameObject backdrop = new GameObject(BackdropName);
        Undo.RegisterCreatedObjectUndo(backdrop, "建立 Backdrop");

        Random.State savedRandom = Random.state;
        Random.InitState(1203); // 固定亂數，每次執行結果一樣

        int tiles = PlaceGrassTiles(backdrop.transform, map, groundY);

        int houses = 0;
        int trees = 0;
        // 兩圈房子、三圈樹，越外圈越稀疏（遠處有霧）
        houses += PlaceRing(backdrop.transform, map, groundY, 12f, 18f, BuildingPrefabs, true);
        trees += PlaceRing(backdrop.transform, map, groundY, 26f, 9f, TreePrefabs, false);
        houses += PlaceRing(backdrop.transform, map, groundY, 42f, 22f, BuildingPrefabs, true);
        trees += PlaceRing(backdrop.transform, map, groundY, 58f, 11f, TreePrefabs, false);
        trees += PlaceRing(backdrop.transform, map, groundY, 80f, 14f, TreePrefabs, false);

        Random.state = savedRandom;
        _done.Add("外圍造景：Backdrop 底下放了 " + tiles + " 塊素材包草地、" + houses + " 棟房子、" + trees + " 棵樹，全部對齊地面高度");
        _manual.Add("外圍造景如果有房子歪掉、擋到視線，可以直接選那棟刪掉或移動；整組不要時刪掉 Backdrop。");
    }

    /// <summary>
    /// 用素材包的草地（GroundGrassFlat）放大後鋪滿外圍，顏色和原本地圖一樣。
    /// 草地表面比玩家踩的地面低 8 公分：原本地圖的地面會蓋在上面，不會閃爍。
    /// </summary>
    private static int PlaceGrassTiles(Transform parent, Bounds map, float groundY)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrassTilePath);
        if (prefab == null)
        {
            _manual.Add("找不到素材包草地 " + GrassTilePath + "，外圍沒有鋪草地。");
            return 0;
        }

        // 先放一塊在原點量大小（含 Prefab 本身的縮放）
        GameObject probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        probe.transform.position = Vector3.zero;
        Renderer[] renderers = probe.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            Object.DestroyImmediate(probe);
            _manual.Add("素材包草地沒有外觀，外圍沒有鋪草地。");
            return 0;
        }
        Bounds tb = renderers[0].bounds;
        foreach (Renderer r in renderers)
        {
            tb.Encapsulate(r.bounds);
        }
        Vector3 baseScale = probe.transform.localScale;
        Object.DestroyImmediate(probe);

        const float tileSize = 20f;
        float sx = tileSize / Mathf.Max(0.01f, tb.size.x);
        float sz = tileSize / Mathf.Max(0.01f, tb.size.z);
        // 放大後，物件原點到「草地中心、表面」的偏移
        Vector3 offset = new Vector3(tb.center.x * sx, tb.max.y, tb.center.z * sz);

        const float extra = 140f;
        float minX = map.min.x - extra;
        float maxX = map.max.x + extra;
        float minZ = map.min.z - extra;
        float maxZ = map.max.z + extra;
        int count = 0;
        for (float x = minX; x < maxX; x += tileSize)
        {
            for (float z = minZ; z < maxZ; z += tileSize)
            {
                GameObject tile = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                tile.transform.localScale = new Vector3(baseScale.x * sx, baseScale.y, baseScale.z * sz);
                Vector3 center = new Vector3(x + tileSize / 2f, groundY - 0.08f, z + tileSize / 2f);
                tile.transform.position = center - offset;
                count++;
            }
        }
        return count;
    }

    /// <summary>沿著地圖外框往外 margin 公尺的長方形，每隔 spacing 公尺放一個物件（面向地圖中心、有一點隨機偏移）。</summary>
    private static int PlaceRing(Transform parent, Bounds map, float groundY, float margin, float spacing, string[] prefabPaths, bool faceCenter)
    {
        List<GameObject> prefabs = new List<GameObject>();
        foreach (string path in prefabPaths)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
            {
                prefabs.Add(prefab);
            }
        }
        if (prefabs.Count == 0)
        {
            _manual.Add("找不到 LowPolyCity 的 Prefab（" + prefabPaths[0] + "），這一圈沒有放。");
            return 0;
        }

        float minX = map.min.x - margin;
        float maxX = map.max.x + margin;
        float minZ = map.min.z - margin;
        float maxZ = map.max.z + margin;
        Vector3[] corners =
        {
            new Vector3(minX, groundY, minZ), new Vector3(maxX, groundY, minZ),
            new Vector3(maxX, groundY, maxZ), new Vector3(minX, groundY, maxZ),
        };

        int count = 0;
        for (int side = 0; side < 4; side++)
        {
            Vector3 a = corners[side];
            Vector3 b = corners[(side + 1) % 4];
            float length = Vector3.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.FloorToInt(length / spacing));
            for (int i = 0; i < steps; i++)
            {
                Vector3 pos = Vector3.Lerp(a, b, (i + Random.Range(0.2f, 0.8f)) / steps);
                pos += new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f));
                pos.y = groundY;

                GameObject prefab = prefabs[Random.Range(0, prefabs.Count)];
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                instance.transform.position = pos;
                if (faceCenter)
                {
                    Vector3 toCenter = map.center - pos;
                    toCenter.y = 0f;
                    // 對齊到 90 度，看起來像沿著街道排
                    float yaw = Mathf.Round(Quaternion.LookRotation(toCenter).eulerAngles.y / 90f) * 90f;
                    instance.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                }
                else
                {
                    instance.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    instance.transform.localScale *= Random.Range(0.85f, 1.3f);
                }
                count++;
            }
        }
        return count;
    }

    // ───────────── 共用 ─────────────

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

    private static List<T> FindInScene<T>() where T : Component
    {
        List<T> list = new List<T>();
        foreach (GameObject rootObject in _scene.GetRootGameObjects())
        {
            list.AddRange(rootObject.GetComponentsInChildren<T>(true));
        }
        return list;
    }

    private static T FirstInScene<T>() where T : Component
    {
        List<T> list = FindInScene<T>();
        return list.Count > 0 ? list[0] : null;
    }
}

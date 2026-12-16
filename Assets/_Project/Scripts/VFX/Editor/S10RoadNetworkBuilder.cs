using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// S10 參考中心主街格局：全地圖整齊馬路網＋外圍社區房屋重排工具
/// - 100% 保留中心原本的核心遊戲區（culdesac 主幹道、原本兩排房子、車庫、吸菸室、故事一二三、NPC）。
/// - 暫時隱藏 Backdrop 裡原本零散亂擺的外圍房子與樹（保留草地，支援一鍵還原）。
/// - 以原本主幹道（z = 0）為基準，向外延伸並鋪設完整的整齊棋盤格馬路網（十字路口＋轉彎路，精準高出草地 3cm 絕不埋在草地裡）。
/// - 在每條外圍馬路兩側整齊排佈面向馬路的同款 LowPolyCityFree 房屋與行道樹，結構清楚分成 Roads 與 HousesAndTrees，方便你隨時手動微調單棟房子！
/// </summary>
public static class S10RoadNetworkBuilder
{
    private const string RoadFolder = "Assets/LowPolyCityFree/Prefabs/04_Roads";
    private const string BuildingFolder = "Assets/LowPolyCityFree/Prefabs/Buildings";
    private const string PlantFolder = "Assets/LowPolyCityFree/Prefabs/08_Parks_Plants";

    private const string StraightPath = RoadFolder + "/SM_LPC_Road_RoadStraightTwoLane_01.prefab";
    private const string CrossPath = RoadFolder + "/SM_LPC_Road_RoadCrossPlain_01.prefab";
    private const string CornerPath = RoadFolder + "/SM_LPC_Road_RoadCornerRight_01.prefab";

    private const string RootName = "ExpandedRoadNetwork_S10";
    private const string HiddenTagPrefix = "[S10Hidden]_";

    private const float TileStep = 4f; // 與原本 culdesac 主幹道 4m 網格完全對齊

    // 中心原本核心區保護範圍（涵蓋原本主街、車庫、吸菸室與三個故事地點，絕對不動裡面的東西）
    private static readonly Bounds ProtectedCenterBounds = new Bounds(
        new Vector3(62f, 2f, 0f),
        new Vector3(136f, 20f, 56f) // X: -6..130, Z: -28..+28
    );

    [MenuItem("Smokee/B - 場景佈置與音效/S10：參考中心主街重排全地圖馬路與外圍房屋")]
    public static void BuildGridCityAndRoads()
    {
        GameObject straightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StraightPath);
        GameObject crossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrossPath);
        GameObject cornerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CornerPath);

        if (straightPrefab == null || crossPrefab == null || cornerPrefab == null)
        {
            EditorUtility.DisplayDialog(
                "找不到馬路素材",
                $"請確認 {RoadFolder} 內有 SM_LPC_Road_RoadStraightTwoLane_01 / RoadCrossPlain_01 / RoadCornerRight_01！",
                "知道了");
            return;
        }

        // 載入外圍社區房屋與行道樹 Prefab
        List<GameObject> housePrefabs = LoadHousePrefabs();
        List<GameObject> treePrefabs = LoadTreePrefabs();

        // 先還原之前鋪過的與隱藏的物件，避免重疊
        RestoreHiddenObjects();
        GameObject oldRoot = FindSceneObjectIncludingInactive(RootName);
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot);

        // 量測馬路模組大小與實際草地高度
        Bounds straightBounds = MeasurePrefabBounds(straightPrefab);
        Bounds crossBounds = MeasurePrefabBounds(crossPrefab);
        bool isWideCross = crossBounds.size.x >= 6f;
        float crossHalf = Mathf.Max(TileStep * 0.5f, crossBounds.extents.x);
        float straightShift = isWideCross ? (TileStep * 0.5f) : 0f;

        float grassTopY = DetectGrassSurfaceY();
        float roadSpawnY = grassTopY - straightBounds.max.y + 0.03f;

        // 1. 暫時隱藏 Backdrop 裡亂擺的外圍房屋與樹（保留草地！）
        int hiddenBackdropCount = HideMessyBackdropProps();

        // 2. 讀取原本中心主幹道直路與房屋朝向（讓外圍房子與中心完全一致）
        List<GameObject> existingMainRoads = CollectExistingMainRoadTiles();
        DetectCenterHouseYaw(out float northSideYaw, out float southSideYaw);

        // 3. 緊湊一圈外環馬路座標（只包住中心主街外圍一圈，不再過大）
        float[] nsRoadsX = isWideCross
            ? new[] { -12f, 132f }
            : new[] { -10f, 134f };
        float[] ewRoadsZ = isWideCross
            ? new[] { -44f, 0f, 44f }
            : new[] { -42f, 0f, 42f };

        float minX = nsRoadsX[0];
        float maxX = nsRoadsX[nsRoadsX.Length - 1];
        float minZ = ewRoadsZ[0];
        float maxZ = ewRoadsZ[ewRoadsZ.Length - 1];

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build S10 City & Roads");

        GameObject roadsRoot = new GameObject("Roads");
        roadsRoot.transform.SetParent(root.transform, false);

        GameObject housesRoot = new GameObject("HousesAndTrees");
        housesRoot.transform.SetParent(root.transform, false);

        int crossCount = 0;
        int cornerCount = 0;
        int straightCount = 0;
        int houseCount = 0;
        int treeCount = 0;

        var intersections = new List<Vector2>();

        // 4. 鋪設所有十字路口與四角轉彎
        for (int xi = 0; xi < nsRoadsX.CountSafe(); xi++)
        {
            float rx = nsRoadsX[xi];
            bool isWest = (xi == 0);
            bool isEast = (xi == nsRoadsX.Length - 1);

            for (int zi = 0; zi < ewRoadsZ.Length; zi++)
            {
                float rz = ewRoadsZ[zi];
                bool isSouth = (zi == 0);
                bool isNorth = (zi == ewRoadsZ.Length - 1);

                Vector3 pos = new Vector3(rx, roadSpawnY, rz);
                if (Mathf.Approximately(rz, 0f))
                {
                    HideOverlappingMainTiles(existingMainRoads, rx, crossHalf + 0.5f);
                }

                if (isWest && isNorth)
                {
                    SpawnPrefab(cornerPrefab, $"Corner_NW_X{rx:0}_Z{rz:0}", pos, 90f, roadsRoot.transform);
                    cornerCount++;
                }
                else if (isEast && isNorth)
                {
                    SpawnPrefab(cornerPrefab, $"Corner_NE_X{rx:0}_Z{rz:0}", pos, 180f, roadsRoot.transform);
                    cornerCount++;
                }
                else if (isWest && isSouth)
                {
                    SpawnPrefab(cornerPrefab, $"Corner_SW_X{rx:0}_Z{rz:0}", pos, 0f, roadsRoot.transform);
                    cornerCount++;
                }
                else if (isEast && isSouth)
                {
                    SpawnPrefab(cornerPrefab, $"Corner_SE_X{rx:0}_Z{rz:0}", pos, 270f, roadsRoot.transform);
                    cornerCount++;
                }
                else
                {
                    SpawnPrefab(crossPrefab, $"Cross_X{rx:0}_Z{rz:0}", pos, 0f, roadsRoot.transform);
                    crossCount++;
                }

                intersections.Add(new Vector2(rx, rz));
            }
        }

        // 5. 鋪設南北向直路（rotY = 90）
        foreach (float rx in nsRoadsX)
        {
            for (float z = minZ + TileStep + straightShift; z <= maxZ - TileStep - straightShift + 0.01f; z += TileStep)
            {
                if (IsNearAnyIntersection(rx, z, intersections, crossHalf + 0.5f)) continue;
                Vector3 pos = new Vector3(rx, roadSpawnY, z);
                SpawnPrefab(straightPrefab, $"Road_NS_X{rx:0}_Z{z:0}", pos, 90f, roadsRoot.transform);
                straightCount++;
            }
        }

        // 6. 鋪設東西向直路（rotY = 0；z = 0 只補原本 culdesac 沒蓋到的東西兩側延伸段）
        foreach (float rz in ewRoadsZ)
        {
            bool isMainRoad = Mathf.Approximately(rz, 0f);
            for (float x = minX + TileStep + straightShift; x <= maxX - TileStep - straightShift + 0.01f; x += TileStep)
            {
                if (IsNearAnyIntersection(x, rz, intersections, crossHalf + 0.5f)) continue;
                if (isMainRoad && HasActiveMainRoadTileAt(existingMainRoads, x)) continue;
                Vector3 pos = new Vector3(x, roadSpawnY, rz);
                SpawnPrefab(straightPrefab, $"Road_EW_X{x:0}_Z{rz:0}", pos, 0f, roadsRoot.transform);
                straightCount++;
            }
        }

        // 確保所有新馬路都有碰撞體可走
        foreach (MeshFilter mf in roadsRoot.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>();
        }

        // 7. 沿著外圍馬路兩側整齊排佈房屋與行道樹（參考中心主街格局，面向馬路、絕不壓路、絕不碰中心區）
        if (housePrefabs.Count > 0)
        {
            const float lotSpacing = 18f;
            const float houseSetback = 15.0f;
            const float treeSetback = 7.5f;
            const float intersectionClearance = 14.5f;
            int lotIndex = 0;

            foreach (float rz in ewRoadsZ)
            {
                // 馬路北側（+1）與南側（-1）
                int[] sides = { 1, -1 };
                foreach (int side in sides)
                {
                    float houseZ = rz + side * houseSetback;
                    float treeZ = rz + side * treeSetback;
                    float yaw = (side > 0) ? northSideYaw : southSideYaw;

                    // 不要超出最外圍馬路太多
                    if (houseZ > maxZ + 18f || houseZ < minZ - 18f) continue;

                    for (float x = minX + 14f; x <= maxX - 14f; x += lotSpacing)
                    {
                        // 避開所有南北向馬路與交叉口
                        if (IsNearAnyRoadX(x, nsRoadsX, intersectionClearance)) continue;
                        // 避開其他東西向馬路
                        if (IsNearAnyRoadZ(houseZ, ewRoadsZ, 10.5f)) continue;

                        Vector3 hPos = new Vector3(x, grassTopY, houseZ);
                        // 絕對不侵犯中心核心區
                        if (ProtectedCenterBounds.Contains(new Vector3(hPos.x, ProtectedCenterBounds.center.y, hPos.z)))
                            continue;

                        GameObject hPrefab = housePrefabs[(lotIndex * 3 + (side > 0 ? 1 : 0)) % housePrefabs.Count];
                        SpawnPrefab(hPrefab, $"OuterHouse_{++houseCount:00}", hPos, yaw, housesRoot.transform);
                        lotIndex++;

                        // 在相鄰兩棟房子中間的行道側放一棵整齊行道樹
                        if (treePrefabs.Count > 0)
                        {
                            float tx = x + lotSpacing * 0.5f;
                            if (!IsNearAnyRoadX(tx, nsRoadsX, 8.5f)
                                && !ProtectedCenterBounds.Contains(new Vector3(tx, ProtectedCenterBounds.center.y, treeZ)))
                            {
                                GameObject tPrefab = treePrefabs[treeCount % treePrefabs.Count];
                                float treeYaw = (treeCount * 67f) % 360f;
                                SpawnPrefab(tPrefab, $"StreetTree_{++treeCount:00}", new Vector3(tx, grassTopY, treeZ), treeYaw, housesRoot.transform);
                            }
                        }
                    }
                }
            }
        }

        // 8. #18 強化遠處景深霧（讓外圍背景柔和融入遠景霧氣）
        EnhanceDepthFog();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        string msg =
            $"✔ 全地圖整齊馬路網＋外圍社區房屋重排完成（集中在 {RootName}）：\n" +
            $"• 十字路口：{crossCount} 個 ／ 轉彎路口：{cornerCount} 個 ／ 銜接直路：{straightCount} 段\n" +
            $"• 外圍整齊房屋：{houseCount} 棟 ／ 行道樹：{treeCount} 棵\n" +
            $"• 已暫時收起原本 Backdrop 亂排的物件：{hiddenBackdropCount} 個（草地與中心主街 100% 保留）\n\n" +
            "提示：展開 ExpandedRoadNetwork_S10 裡面的 Roads 和 HousesAndTrees，隨時可以單獨微調或刪減任何一棟房子；記得按 Ctrl + S 儲存 GameScene 喔！";

        Debug.Log("[S10RoadNetwork] " + msg);
        EditorUtility.DisplayDialog("S10 全地圖馬路與房屋重排完成", msg, "太棒了");
    }

    [MenuItem("Smokee/B - 場景佈置與音效/S10：還原移除重排馬路與房屋")]
    public static void RemoveGridCityAndRoads()
    {
        RestoreHiddenObjects();
        GameObject oldRoot = FindSceneObjectIncludingInactive(RootName);
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot);
        // 8. #18 強化遠處景深霧（讓外圍背景柔和融入遠景霧氣）
        EnhanceDepthFog();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("已還原", "已移除重排的馬路與房屋，並恢復原本的 Backdrop 與主幹道。", "了解");
    }

    private static void EnhanceDepthFog()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.015f;

        PhaseLighting pl = Object.FindFirstObjectByType<PhaseLighting>(FindObjectsInactive.Include);
        if (pl != null)
        {
            SerializedObject so = new SerializedObject(pl);
            SerializedProperty enFog = so.FindProperty("_enableFog");
            if (enFog != null) enFog.boolValue = true;
            SetFogDensity(so, "_morning", 0.015f);
            SetFogDensity(so, "_afternoon", 0.013f);
            SetFogDensity(so, "_dusk", 0.018f);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(pl);
        }
    }

    private static void SetFogDensity(SerializedObject so, string fieldName, float density)
    {
        SerializedProperty p = so.FindProperty(fieldName);
        if (p == null) return;
        SerializedProperty d = p.FindPropertyRelative("FogDensity");
        if (d != null) d.floatValue = density;
    }

    private static int CountSafe(this float[] arr) => arr != null ? arr.Length : 0;

    private static List<GameObject> LoadHousePrefabs()
    {
        string[] names = { "BLD_LPC_HouseDetached", "BLD_LPC_HouseSemi", "BLD_LPC_HouseLarge", "BLD_LPC_GarageDetached" };
        var list = new List<GameObject>();
        foreach (string n in names)
        {
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>($"{BuildingFolder}/{n}.prefab");
            if (p != null) list.Add(p);
        }
        return list;
    }

    private static List<GameObject> LoadTreePrefabs()
    {
        string[] names =
        {
            "SM_LPC_Park_TreeBroadleafYoung_01",
            "SM_LPC_Park_TreeBroadleafMature_01",
            "SM_LPC_Park_TreeBroadleafSpreading_01"
        };
        var list = new List<GameObject>();
        foreach (string n in names)
        {
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>($"{PlantFolder}/{n}.prefab");
            if (p != null) list.Add(p);
        }
        return list;
    }

    private static void DetectCenterHouseYaw(out float northSideYaw, out float southSideYaw)
    {
        northSideYaw = 180f;
        southSideYaw = 0f;

        GameObject culdesac = FindSceneObjectIncludingInactive("culdesac");
        if (culdesac == null) return;

        bool foundNorth = false;
        bool foundSouth = false;
        foreach (Transform child in culdesac.transform)
        {
            if (child == null || !child.name.Contains("House")) continue;
            float y = child.eulerAngles.y;
            float snapped = Mathf.Round(y / 90f) * 90f;
            if (child.position.z > 4f && !foundNorth) { northSideYaw = snapped; foundNorth = true; }
            if (child.position.z < -4f && !foundSouth) { southSideYaw = snapped; foundSouth = true; }
            if (foundNorth && foundSouth) break;
        }
    }

    private static int HideMessyBackdropProps()
    {
        int hidden = 0;
        GameObject backdrop = FindSceneObjectIncludingInactive("Backdrop");
        if (backdrop == null) return 0;

        foreach (Transform child in backdrop.transform)
        {
            if (child == null || !child.gameObject.activeSelf) continue;
            string n = child.name;
            // 保留草地與地面，只收起外圍散落的房子、車庫與樹
            if (n.Contains("Ground") || n.Contains("Grass") || n.Contains("Floor") || n.Contains("Plane") || n.Contains("Road"))
                continue;

            if (n.Contains("BLD_") || n.Contains("House") || n.Contains("Garage") || n.Contains("Tree") || n.Contains("Park_") || n.Contains("Bush"))
            {
                Undo.RecordObject(child.gameObject, "Hide Messy Backdrop Prop");
                if (!child.name.StartsWith(HiddenTagPrefix)) child.name = HiddenTagPrefix + child.name;
                child.gameObject.SetActive(false);
                hidden++;
            }
        }
        return hidden;
    }

    private static float DetectGrassSurfaceY()
    {
        Vector3[] probes =
        {
            new Vector3(-30f, 15f, 44f),
            new Vector3(60f, 15f, -44f),
            new Vector3(60f, 15f, 44f),
            new Vector3(145f, 15f, 0f),
            new Vector3(-30f, 15f, -44f)
        };

        float bestY = 0.20f;
        bool found = false;
        foreach (Vector3 p in probes)
        {
            foreach (RaycastHit hit in Physics.RaycastAll(p, Vector3.down, 25f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y < 0.9f) continue;
                if (hit.point.y > 1.5f || hit.point.y < -1f) continue;
                if (!found || hit.point.y > bestY)
                {
                    bestY = hit.point.y;
                    found = true;
                }
            }
        }
        return bestY;
    }

    private static void SpawnPrefab(GameObject prefab, string name, Vector3 pos, float yaw, Transform parent)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one;
        Undo.RegisterCreatedObjectUndo(go, "Spawn S10 City Object");
    }

    private static bool IsNearAnyIntersection(float x, float z, List<Vector2> intersections, float clearance)
    {
        for (int i = 0; i < intersections.Count; i++)
        {
            if (Mathf.Abs(x - intersections[i].x) < clearance && Mathf.Abs(z - intersections[i].y) < clearance)
                return true;
        }
        return false;
    }

    private static bool IsNearAnyRoadX(float x, float[] roadsX, float clearance)
    {
        for (int i = 0; i < roadsX.Length; i++)
        {
            if (Mathf.Abs(x - roadsX[i]) < clearance) return true;
        }
        return false;
    }

    private static bool IsNearAnyRoadZ(float z, float[] roadsZ, float clearance)
    {
        for (int i = 0; i < roadsZ.Length; i++)
        {
            if (Mathf.Abs(z - roadsZ[i]) < clearance) return true;
        }
        return false;
    }

    private static List<GameObject> CollectExistingMainRoadTiles()
    {
        var result = new List<GameObject>();
        GameObject culdesac = FindSceneObjectIncludingInactive("culdesac");
        if (culdesac == null) return result;
        foreach (Transform child in culdesac.transform)
        {
            if (child != null && child.name.Contains("RoadStraightTwoLane"))
            {
                result.Add(child.gameObject);
            }
        }
        return result;
    }

    private static bool HasActiveMainRoadTileAt(List<GameObject> mainTiles, float x)
    {
        for (int i = 0; i < mainTiles.Count; i++)
        {
            GameObject tile = mainTiles[i];
            if (tile != null && tile.activeSelf && Mathf.Abs(tile.transform.position.x - x) < 2.2f)
                return true;
        }
        return false;
    }

    private static void HideOverlappingMainTiles(List<GameObject> mainTiles, float crossX, float halfSpan)
    {
        for (int i = 0; i < mainTiles.Count; i++)
        {
            GameObject tile = mainTiles[i];
            if (tile == null || !tile.activeSelf) continue;
            if (Mathf.Abs(tile.transform.position.x - crossX) < halfSpan)
            {
                Undo.RecordObject(tile, "Hide Main Road Tile Under Cross");
                if (!tile.name.StartsWith(HiddenTagPrefix)) tile.name = HiddenTagPrefix + tile.name;
                tile.SetActive(false);
            }
        }
    }

    private static void RestoreHiddenObjects()
    {
        var activeScene = EditorSceneManager.GetActiveScene();
        foreach (GameObject root in activeScene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t.name.StartsWith(HiddenTagPrefix))
                {
                    Undo.RecordObject(t.gameObject, "Restore S10 Hidden Object");
                    t.name = t.name.Substring(HiddenTagPrefix.Length);
                    t.gameObject.SetActive(true);
                }
            }
        }

        foreach (GameObject tile in CollectExistingMainRoadTiles())
        {
            if (tile != null && !tile.activeSelf)
            {
                Undo.RecordObject(tile, "Restore Main Road Tile");
                tile.SetActive(true);
            }
        }
    }

    private static Bounds MeasurePrefabBounds(GameObject prefab)
    {
        MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null) return mf.sharedMesh.bounds;
        return new Bounds(Vector3.zero, new Vector3(4f, 0.2f, 4f));
    }

    private static GameObject FindSceneObjectIncludingInactive(string objectName)
    {
        var activeScene = EditorSceneManager.GetActiveScene();
        foreach (GameObject root in activeScene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == objectName) return t.gameObject;
        }
        return null;
    }
}

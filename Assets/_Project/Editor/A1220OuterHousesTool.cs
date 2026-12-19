using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 【A，2026-12-20】主街兩端和外圍空草皮補房子、樹。
/// 全部放在 OuterEndHouses_A1220 底下，不改 B 的馬路（ExpandedRoadNetwork_S10）和中心街道；
/// 重新執行會先刪掉上次放的再重放。放之前會量大小，壓到馬路、房子、樹的位置就不放。
/// 某一棟不喜歡：直接在 Hierarchy 選它移動或刪掉；整組不要就刪掉 OuterEndHouses_A1220。
/// </summary>
public static class A1220OuterHousesTool
{
    private const string RootName = "OuterEndHouses_A1220";
    private const string RoadRootName = "ExpandedRoadNetwork_S10";
    private const string BuildingFolder = "Assets/LowPolyCityFree/Prefabs/Buildings/";
    private const string PlantFolder = "Assets/LowPolyCityFree/Prefabs/08_Parks_Plants/";
    private const float RoadToHouseFront = 8.5f; // 馬路中心到房子正面
    private const float MinCenterSetback = 15f;  // 和 B 排的外圍房子同一條線

    private static readonly string[] HouseNames =
        { "BLD_LPC_HouseLarge", "BLD_LPC_HouseDetached", "BLD_LPC_HouseSemi", "BLD_LPC_GarageDetached" };
    private static readonly string[] TreeNames =
        { "SM_LPC_Park_TreeBroadleafMature_01", "SM_LPC_Park_TreeBroadleafSpreading_01", "SM_LPC_Park_TreeConiferSpruce_01" };

    private static readonly List<Rect> _occupied = new List<Rect>();
    private static List<GameObject> _houses;
    private static List<GameObject> _trees;
    private static Transform _root;
    private static float _y;
    private static int _next, _houseCount, _treeCount;

    [MenuItem("Tools/Smokee/A - 12-20 道路兩端：補外圍房子")]
    private static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("補外圍房子", "請先停止 Play 再執行。", "好");
            return;
        }
        GameObject roads = GameObject.Find(RoadRootName);
        _houses = Load(BuildingFolder, HouseNames);
        _trees = Load(PlantFolder, TreeNames);
        if (roads == null || _houses.Count == 0)
        {
            EditorUtility.DisplayDialog("補外圍房子",
                "找不到 " + RoadRootName + " 或房子素材，沒有修改任何東西。\n請確認打開的是 GameScene。", "好");
            return;
        }

        GameObject old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        CollectOccupied();

        // 高度和 B 排的外圍房子一樣
        _y = 0.098f;
        Transform existing = roads.transform.Find("HousesAndTrees");
        if (existing != null && existing.childCount > 0) _y = existing.GetChild(0).position.y;

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "補外圍房子");
        _root = root.transform;
        _next = _houseCount = _treeCount = 0;

        // 1. 東西向馬路兩側（z = 0 是主街），只補左右兩端空著的街區
        foreach (float roadZ in new[] { 0f, -44f, 44f, -88f, 88f })
        {
            foreach (int side in new[] { -1, 1 })
            {
                foreach (Vector2 lot in new[] { new Vector2(-43f, -17f), new Vector2(-7f, 12f), new Vector2(137f, 167f) })
                {
                    FillRow(new Vector3(0f, 0f, roadZ), Vector3.right, Vector3.forward * side, lot.x, lot.y);
                }
            }
        }
        // 2. 最外圈左右兩條馬路的外側：面向馬路排一整排，擋住主街盡頭的空景
        FillRow(new Vector3(-48f, 0f, 0f), Vector3.forward, Vector3.left, -100f, 100f);
        FillRow(new Vector3(172f, 0f, 0f), Vector3.forward, Vector3.right, -100f, 100f);

        // 3. 剩下的空草皮種樹（固定亂數：每次執行結果一樣）
        System.Random random = new System.Random(1220);
        ScatterTrees(random, new Rect(-43f, -100f, 26f, 200f), 34);
        ScatterTrees(random, new Rect(137f, -100f, 30f, 200f), 34);
        ScatterTrees(random, new Rect(-95f, -100f, 40f, 200f), 30);
        ScatterTrees(random, new Rect(180f, -100f, 40f, 200f), 30);

        EditorSceneManager.MarkSceneDirty(root.scene);
        string message = "放了 " + _houseCount + " 棟房子、" + _treeCount + " 棵樹，都在 " + RootName + " 底下。\n請按 Ctrl + S 儲存場景。";
        Debug.Log("[12-20] 外圍房子：" + message);
        EditorUtility.DisplayDialog("補外圍房子完成", message, "好");
        _occupied.Clear();
    }

    /// <summary>沿著馬路（along 方向）從 from 排到 to；outward = 馬路往房子的方向，房子正面朝馬路。</summary>
    private static void FillRow(Vector3 roadPoint, Vector3 along, Vector3 outward, float from, float to)
    {
        const float gap = 3f;
        float cursor = from;
        while (cursor < to - 4f)
        {
            float used = 0f;
            for (int i = 0; i < _houses.Count && used <= 0f; i++)
            {
                used = TryPlaceHouse(_houses[(_next + i) % _houses.Count], roadPoint, along, outward, cursor, to);
            }
            if (used > 0f)
            {
                cursor += used + gap;
                _next++;
            }
            else
            {
                cursor += 2f; // 這裡放不下，往前挪一點再試
            }
        }
    }

    private static float TryPlaceHouse(GameObject prefab, Vector3 roadPoint, Vector3 along, Vector3 outward, float start, float end)
    {
        GameObject house = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _root);
        // 這套房子不旋轉時正面朝 -Z，所以背面（+Z）朝 outward 就是面向馬路
        house.transform.SetPositionAndRotation(new Vector3(0f, _y, 0f), Quaternion.LookRotation(outward));
        Bounds b = BoundsOf(house);
        float width = Mathf.Abs(Vector3.Dot(b.size, along));
        float depth = Mathf.Abs(Vector3.Dot(b.size, outward));
        if (start + width <= end)
        {
            float setback = Mathf.Max(MinCenterSetback, RoadToHouseFront + depth * 0.5f);
            Vector3 center = roadPoint + along * (start + width * 0.5f) + outward * setback;
            Vector3 move = center - b.center;
            move.y = 0f;
            house.transform.position += move;
            b.center += move;
            Rect rect = ToRect(b, 1f);
            if (IsFree(rect))
            {
                _occupied.Add(rect);
                house.name = "EndHouse_" + (++_houseCount).ToString("00");
                return width;
            }
        }
        Object.DestroyImmediate(house);
        return 0f;
    }

    private static void ScatterTrees(System.Random random, Rect area, int count)
    {
        if (_trees.Count == 0) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 position = new Vector3(
                Mathf.Lerp(area.xMin, area.xMax, (float)random.NextDouble()), _y,
                Mathf.Lerp(area.yMin, area.yMax, (float)random.NextDouble()));
            float yaw = (float)random.NextDouble() * 360f;
            GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(_trees[i % _trees.Count], _root);
            tree.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Rect rect = ToRect(BoundsOf(tree), 0f);
            if (IsFree(rect))
            {
                _occupied.Add(rect);
                tree.name = "EndTree_" + (++_treeCount).ToString("00");
            }
            else
            {
                Object.DestroyImmediate(tree);
            }
        }
    }

    /// <summary>記下場景裡已經被佔用的位置（草皮、牆、特效不算）。</summary>
    private static void CollectOccupied()
    {
        _occupied.Clear();
        foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (!renderer.enabled || IsGrass(renderer.transform)) continue;
            Bounds b = renderer.bounds;
            if (b.size.x > 60f || b.size.z > 60f || b.min.y > 12f) continue; // 大地板、天空中的東西
            _occupied.Add(ToRect(b, -0.2f));
        }
    }

    private static bool IsGrass(Transform t)
    {
        for (int i = 0; i < 3 && t != null; i++, t = t.parent)
        {
            if (t.name.Contains("GroundGrass")) return true;
        }
        return false;
    }

    private static bool IsFree(Rect rect)
    {
        foreach (Rect other in _occupied)
        {
            if (other.Overlaps(rect)) return false;
        }
        return true;
    }

    private static Rect ToRect(Bounds b, float margin)
    {
        return Rect.MinMaxRect(b.min.x - margin, b.min.z - margin, b.max.x + margin, b.max.z + margin);
    }

    private static Bounds BoundsOf(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(target.transform.position, Vector3.one);
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    private static List<GameObject> Load(string folder, string[] names)
    {
        List<GameObject> list = new List<GameObject>();
        foreach (string name in names)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(folder + name + ".prefab");
            if (prefab != null) list.Add(prefab);
        }
        return list;
    }
}

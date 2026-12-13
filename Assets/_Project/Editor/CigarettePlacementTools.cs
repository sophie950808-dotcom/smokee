using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// D01 第四段：把 Item_Cigarette 放到吸菸者手上（Unity 上方選單 Tools/Smokee）。只改外觀，不加腳本、不改碰撞與參數。
/// 1. 「換掉吸菸 NPC 的暫代香菸」：B 的 SmokerNPCVisual_Dad／FriendA／FriendB／Grandpa.prefab，
///    刪掉橘色小方塊 Placeholder_Cigarette，在同一個位置放 Item_Cigarette（名稱 HeldCigarette）。
///    外層 SmokerNPC_○○.prefab（A）與場景裡的實體會自動更新。
/// 2. 「故事 NPC 與車庫朋友放香菸」：GameScene 的 NPC_Father、NPC_Friend a、NPC_Friend b、NPC_Grandpa、SmokingNPC，
///    在右手位置加一支 Item_Cigarette（名稱 HeldCigarette）。執行後場景不會自動存檔，請檢查後再按 Ctrl + S。
/// 兩個選單都可以重複執行：已經有 HeldCigarette 的會略過。
/// </summary>
public static class CigarettePlacementTools
{
    private const string CigarettePrefabPath = "Assets/_Project/Prefabs/Items/Item_Cigarette.prefab";
    private const string GameScenePath = "Assets/_Project/Scenes/GameScene.unity";
    private const string HeldName = "HeldCigarette";
    private const string PlaceholderName = "Placeholder_Cigarette";

    private static readonly string[] SmokerVisualPaths =
    {
        "Assets/_Project/Prefabs/Smokers/SmokerNPCVisual_Dad.prefab",
        "Assets/_Project/Prefabs/Smokers/SmokerNPCVisual_FriendA.prefab",
        "Assets/_Project/Prefabs/Smokers/SmokerNPCVisual_FriendB.prefab",
        "Assets/_Project/Prefabs/Smokers/SmokerNPCVisual_Grandpa.prefab",
    };

    private static readonly string[] StoryNpcNames = { "NPC_Father", "NPC_Friend a", "NPC_Friend b", "NPC_Grandpa", "SmokingNPC" };

    /// <summary>B 的 4 個 SmokerNPCVisual Prefab：暫代方塊換成 Item_Cigarette。</summary>
    [MenuItem("Tools/Smokee/A - D01 換掉吸菸 NPC 的暫代香菸（B 的 4 個 Visual Prefab）")]
    public static void ReplaceSmokerPlaceholders()
    {
        GameObject cigarette = LoadCigarette();
        if (cigarette == null) return;

        if (!EditorUtility.DisplayDialog("換掉吸菸 NPC 的暫代香菸",
                "會修改 B 的 4 個 Prefab：\nSmokerNPCVisual_Dad／FriendA／FriendB／Grandpa\n\n" +
                "刪掉橘色小方塊 Placeholder_Cigarette，在同一個位置放 Item_Cigarette。\n" +
                "請先確認 B 現在沒有在改這 4 個 Prefab。",
                "確認修改", "取消"))
        {
            return;
        }

        string report = "";
        foreach (string path in SmokerVisualPaths)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (FindChildRecursive(root.transform, HeldName) != null)
                {
                    report += "略過（已經有香菸）：" + path + "\n";
                    continue;
                }

                Transform placeholder = FindChildRecursive(root.transform, PlaceholderName);
                if (placeholder == null)
                {
                    report += "⚠ 找不到 Placeholder_Cigarette，沒有修改：" + path + "\n";
                    continue;
                }

                var held = (GameObject)PrefabUtility.InstantiatePrefab(cigarette, placeholder.parent);
                held.name = HeldName;
                held.transform.localPosition = placeholder.localPosition;
                held.transform.localRotation = placeholder.localRotation;
                held.transform.localScale = Vector3.one;
                held.transform.SetSiblingIndex(placeholder.GetSiblingIndex());
                Object.DestroyImmediate(placeholder.gameObject);

                PrefabUtility.SaveAsPrefabAsset(root, path);
                report += "已替換：" + path + "\n";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        Debug.Log("[CigarettePlacementTools]\n" + report);
        EditorUtility.DisplayDialog("換掉吸菸 NPC 的暫代香菸", report +
            "\n暫代材質 Materials/Smokers/Smoker_Cigarette_Placeholder.mat 沒有刪除（之後確認沒用到再刪）。", "好");
    }

    /// <summary>GameScene 的故事 NPC 與車庫朋友：右手位置加一支 Item_Cigarette。</summary>
    [MenuItem("Tools/Smokee/A - D01 故事 NPC 與車庫朋友放香菸（GameScene）")]
    public static void PlaceStoryCigarettes()
    {
        GameObject cigarette = LoadCigarette();
        if (cigarette == null) return;

        if (!EditorUtility.DisplayDialog("故事 NPC 與車庫朋友放香菸",
                "會打開並修改 GameScene：在 NPC_Father、NPC_Friend a、NPC_Friend b、NPC_Grandpa、SmokingNPC 的右手位置加一支香菸。\n\n" +
                "執行後場景不會自動存檔：請在 Scene 視窗檢查位置，沒問題再按 Ctrl + S（不滿意可以按 Ctrl + Z 復原）。",
                "確認", "取消"))
        {
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

        string report = "";
        foreach (string npcName in StoryNpcNames)
        {
            List<Transform> found = FindAllInScene(scene, npcName);
            if (found.Count != 1)
            {
                report += "⚠ 找到 " + found.Count + " 個「" + npcName + "」（應該只有 1 個），沒有修改\n";
                continue;
            }

            Transform npc = found[0];
            if (FindChildRecursive(npc, HeldName) != null)
            {
                report += "略過（已經有香菸）：" + npcName + "\n";
                continue;
            }

            if (!TryGetBodyBounds(npc, out Vector3 bottom, out float height))
            {
                report += "⚠ " + npcName + " 底下找不到模型（MeshFilter），沒有修改\n";
                continue;
            }

            // 和 SmokerSetupTools 的暫代方塊同樣的比例：1.8 公尺高的身體，右 0.3、高 1.3、前 0.4
            float k = height / 1.8f;
            Vector3 world = bottom + npc.right * (0.3f * k) + Vector3.up * (1.3f * k) + npc.forward * (0.4f * k);

            var held = (GameObject)PrefabUtility.InstantiatePrefab(cigarette, scene);
            Undo.RegisterCreatedObjectUndo(held, "放香菸");
            held.name = HeldName;
            held.transform.SetPositionAndRotation(world, Quaternion.LookRotation(Flat(npc.forward), Vector3.up));
            held.transform.SetParent(npc, true);
            Vector3 s = npc.lossyScale;
            held.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z); // 抵銷 NPC 的縮放（例如阿公 Y 0.8），香菸維持原尺寸
            report += "已放香菸：" + npcName + "\n";
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[CigarettePlacementTools]\n" + report);
        EditorUtility.DisplayDialog("故事 NPC 與車庫朋友放香菸", report + "\n請檢查位置，沒問題再按 Ctrl + S 存檔。", "好");
    }

    // ─────────────────────────── 共用小工具 ───────────────────────────

    private static GameObject LoadCigarette()
    {
        GameObject cigarette = AssetDatabase.LoadAssetAtPath<GameObject>(CigarettePrefabPath);
        if (cigarette == null)
        {
            EditorUtility.DisplayDialog("找不到香菸 Prefab",
                "找不到 " + CigarettePrefabPath + "。\n請先執行 Tools/Smokee/A - D01-D05 建立道具模型。", "好");
        }
        return cigarette;
    }

    private static Transform FindChildRecursive(Transform parent, string childName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == childName) return child;
            Transform deeper = FindChildRecursive(child, childName);
            if (deeper != null) return deeper;
        }
        return null;
    }

    /// <summary>找場景中所有叫這個名字的物件（包含隱藏中的）。</summary>
    private static List<Transform> FindAllInScene(Scene scene, string objectName)
    {
        var result = new List<Transform>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == objectName) result.Add(t);
            }
        }
        return result;
    }

    /// <summary>
    /// 用 MeshFilter 的網格範圍算出身體的腳底中心與高度（物件隱藏時 Renderer.bounds 是 0，所以改用網格自己的範圍）。
    /// </summary>
    private static bool TryGetBodyBounds(Transform npc, out Vector3 bottom, out float height)
    {
        bottom = Vector3.zero;
        height = 0f;
        bool any = false;
        Bounds world = new Bounds();
        foreach (MeshFilter filter in npc.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || filter.name == HeldName) continue;
            Bounds local = filter.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = filter.transform.TransformPoint(corner);
                if (!any) { world = new Bounds(p, Vector3.zero); any = true; }
                else world.Encapsulate(p);
            }
        }
        if (!any) return false;
        bottom = new Vector3(world.center.x, world.min.y, world.center.z);
        height = world.size.y;
        return height > 0.01f;
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized;
    }
}

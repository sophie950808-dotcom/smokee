using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// B26 街道四類環境 NPC 一鍵配置工具：
/// 在 GameScene 街道人行道擺放 8 位使用 Hodaart Low Poly Character 模型的環境 NPC（吸菸、一般路人、戒菸、提示型各 2 位）：
/// - 吸菸型 × 2（附 V01/V02 視覺火星與吐煙，不扣玩家暴露值）
/// - 一般路人型 × 2
/// - 戒菸型 × 2
/// - 提示型 × 2（1 位在故事觸發區／街道入口，1 位在寶箱與吸菸室附近）
/// 不動組員 A 負責的玩家與故事主要 NPC！
/// </summary>
public static class B26StreetAmbientNpcSetup
{
    private const string HodaartPrefabFolder = "Assets/Hodaart/HodaartLowPolyCharacterCollection3/Prefabs";

    private struct NpcSpec
    {
        public string Name;
        public string CharacterPrefabName;
        public AmbientNpcType Type;
        public Vector3 WorldPos;
        public float Yaw;
        public bool AddCigaretteVfx;
    }

    [MenuItem("Smokee/B - 街道與環境 NPC/B26：一鍵配置街道環境 NPC（重建全部）")]
    public static void PlaceStreetAmbientNpcs()
    {
        // 移除舊的 AmbientNPCs_B26 避免重複
        GameObject old = FindSceneObjectIncludingInactive("AmbientNPCs_B26");
        if (old != null) Undo.DestroyObjectImmediate(old);

        // 抓取場景關鍵座標（車庫出口、吸菸室、寶箱）讓擺放精準貼合街道
        GameObject smokingRoom = FindSceneObjectIncludingInactive("SmokingRoom");
        GameObject garageNpc = FindSceneObjectIncludingInactive("SmokingNPC");
        GameObject chest = FindSceneObjectIncludingInactive("TreasureChest");

        Vector3 srPos = smokingRoom != null ? smokingRoom.transform.position : new Vector3(45f, 0.5f, 0f);
        Vector3 garagePos = garageNpc != null ? garageNpc.transform.position : new Vector3(25f, 0.5f, -14f);
        Vector3 chestPos = chest != null ? chest.transform.position : srPos + new Vector3(-3.2f, 0f, 2.6f);

        // 街道沿線 8 位環境 NPC（每類各 2 位，全部站人行道邊緣面向街道中央）
        NpcSpec[] specs =
        {
            // 1. 提示型 × 2（故事觸發區／街道入口＋寶箱附近）
            new NpcSpec { Name = "Ambient_Hint_1_Entrance", CharacterPrefabName = "Character 01", Type = AmbientNpcType.Hint,
                WorldPos = new Vector3(garagePos.x + 2.5f, garagePos.y, garagePos.z + 7.5f), Yaw = 180f },
            new NpcSpec { Name = "Ambient_Hint_2_Chest", CharacterPrefabName = "Character 02", Type = AmbientNpcType.Hint,
                WorldPos = new Vector3(chestPos.x - 2.2f, chestPos.y, chestPos.z + 1.5f), Yaw = 150f },

            // 2. 吸菸型 × 4（分佈街道兩側＋實體 3D 香菸與吐煙，第一階段街道 4 隻菸怪會各自繞著他們走動）
            new NpcSpec { Name = "Ambient_Smoker_1", CharacterPrefabName = "Character 03", Type = AmbientNpcType.Smoker,
                WorldPos = new Vector3(31.5f, srPos.y, 5.8f), Yaw = 180f, AddCigaretteVfx = true },
            new NpcSpec { Name = "Ambient_Smoker_2", CharacterPrefabName = "Character 04", Type = AmbientNpcType.Smoker,
                WorldPos = new Vector3(38.0f, srPos.y, -5.8f), Yaw = 0f, AddCigaretteVfx = true },
            new NpcSpec { Name = "Ambient_Smoker_3", CharacterPrefabName = "Character 09", Type = AmbientNpcType.Smoker,
                WorldPos = new Vector3(25.5f, srPos.y, 5.6f), Yaw = 165f, AddCigaretteVfx = true },
            new NpcSpec { Name = "Ambient_Smoker_4", CharacterPrefabName = "Character 10", Type = AmbientNpcType.Smoker,
                WorldPos = new Vector3(srPos.x - 5.5f, srPos.y, srPos.z + 5.2f), Yaw = 200f, AddCigaretteVfx = true },

            // 3. 一般路人型 × 2（街道兩側）
            new NpcSpec { Name = "Ambient_Passerby_1", CharacterPrefabName = "Character 05", Type = AmbientNpcType.Passerby,
                WorldPos = new Vector3(28.0f, srPos.y, -5.6f), Yaw = 15f },
            new NpcSpec { Name = "Ambient_Passerby_2", CharacterPrefabName = "Character 06", Type = AmbientNpcType.Passerby,
                WorldPos = new Vector3(36.0f, srPos.y, 5.6f), Yaw = 195f },

            // 4. 戒菸型 × 2（街道中段與吸菸室旁）
            new NpcSpec { Name = "Ambient_Quitter_1", CharacterPrefabName = "Character 07", Type = AmbientNpcType.Quitter,
                WorldPos = new Vector3(33.5f, srPos.y, -5.6f), Yaw = -15f },
            new NpcSpec { Name = "Ambient_Quitter_2", CharacterPrefabName = "Character 08", Type = AmbientNpcType.Quitter,
                WorldPos = new Vector3(srPos.x - 4.2f, srPos.y, srPos.z - 4.5f), Yaw = 25f }
        };

        GameObject root = new GameObject("AmbientNPCs_B26");
        Undo.RegisterCreatedObjectUndo(root, "B26 Create Street Ambient NPCs");

        var report = new StringBuilder();
        int placed = 0;

        for (int i = 0; i < specs.Length; i++)
        {
            NpcSpec sp = specs[i];
            string prefabPath = $"{HodaartPrefabFolder}/{sp.CharacterPrefabName}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            GameObject npcGo;
            if (prefab != null)
            {
                npcGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            }
            else
            {
                npcGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                npcGo.transform.SetParent(root.transform, false);
            }

            npcGo.name = sp.Name;

            // 貼齊地面
            Vector3 pos = sp.WorldPos;
            if (Physics.Raycast(pos + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 14f, ~0, QueryTriggerInteraction.Ignore))
            {
                pos.y = hit.point.y;
            }
            npcGo.transform.position = pos;
            npcGo.transform.rotation = Quaternion.Euler(0f, sp.Yaw, 0f);

            // 掛上 AmbientDialogue 並設定對應類型與氣泡高度
            AmbientDialogue dlg = npcGo.GetComponent<AmbientDialogue>();
            if (dlg == null) dlg = npcGo.AddComponent<AmbientDialogue>();
            dlg.NpcType = sp.Type;
            dlg.BubbleOffset = new Vector3(0f, 2.2f, 0f);

            // 掛上走路／待機動作＋實體剛體防穿模
            AmbientNpcWanderAndIdle mover = npcGo.GetComponent<AmbientNpcWanderAndIdle>();
            if (mover == null) mover = npcGo.AddComponent<AmbientNpcWanderAndIdle>();
            mover.canWander = sp.Type != AmbientNpcType.Hint;
            mover.EnsureSolidPhysics();

            // 吸菸型環境 NPC 順便加上視覺火星與吐煙（不掛 SmokeSource，不影響暴露值）
            if (sp.AddCigaretteVfx && npcGo.GetComponent<CigaretteAndExhaleVfx>() == null)
            {
                npcGo.AddComponent<CigaretteAndExhaleVfx>();
            }

            placed++;
            report.AppendLine($"• {sp.Name}（{sp.Type} / {sp.CharacterPrefabName}）");
        }

        WireAmbientPedestriansVisualsInternal(out int wiredCount);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        string msg =
            $"✔ 已在街道配置 {placed} 位環境 NPC（打包在 AmbientNPCs_B26，四類各 2 位）：\n" +
            report +
            $"\n✔ 已順便把自動生成路人（AmbientPedestrians）接上 {wiredCount} 個 Hodaart 3D 路人 Prefab！\n" +
            "（沒動到組員 A 的玩家與故事 NPC；隨時可在 Scene 視窗微調個別位置！）\n記得按 Ctrl + S 儲存 GameScene 喔！";

        Debug.Log("[B26]\n" + msg);
        EditorUtility.DisplayDialog("B26 環境 NPC 配置完成", msg, "太棒了");
    }

    [MenuItem("Smokee/B - 街道與環境 NPC/B26：只補齊街道抽菸 NPC 到 4 位（保留你調好的位置）")]
    public static void AddExtraStreetSmokersMenu()
    {
        GameObject root = FindSceneObjectIncludingInactive("AmbientNPCs_B26");
        if (root == null)
        {
            root = new GameObject("AmbientNPCs_B26");
            Undo.RegisterCreatedObjectUndo(root, "Create AmbientNPCs_B26");
        }

        GameObject smokingRoom = FindSceneObjectIncludingInactive("SmokingRoom");
        Vector3 srPos = smokingRoom != null ? smokingRoom.transform.position : new Vector3(45f, 0.5f, 0f);

        // 確保原本已存在的 Ambient_Smoker_1 / 2 也有掛上 CigaretteAndExhaleVfx
        foreach (AmbientDialogue existing in root.GetComponentsInChildren<AmbientDialogue>(true))
        {
            if (existing.NpcType == AmbientNpcType.Smoker && existing.GetComponent<CigaretteAndExhaleVfx>() == null)
            {
                existing.gameObject.AddComponent<CigaretteAndExhaleVfx>();
            }
        }

        NpcSpec[] extras =
        {
            new NpcSpec { Name = "Ambient_Smoker_3", CharacterPrefabName = "Character 09", Type = AmbientNpcType.Smoker,
                WorldPos = new Vector3(25.5f, srPos.y, 5.6f), Yaw = 165f, AddCigaretteVfx = true },
            new NpcSpec { Name = "Ambient_Smoker_4", CharacterPrefabName = "Character 10", Type = AmbientNpcType.Smoker,
                WorldPos = new Vector3(srPos.x - 5.5f, srPos.y, srPos.z + 5.2f), Yaw = 200f, AddCigaretteVfx = true }
        };

        int added = 0;
        for (int i = 0; i < extras.Length; i++)
        {
            NpcSpec sp = extras[i];
            if (FindSceneObjectIncludingInactive(sp.Name) != null) continue;

            string prefabPath = $"{HodaartPrefabFolder}/{sp.CharacterPrefabName}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject npcGo = prefab != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform)
                : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            if (prefab == null) npcGo.transform.SetParent(root.transform, false);

            npcGo.name = sp.Name;
            Vector3 pos = sp.WorldPos;
            if (Physics.Raycast(pos + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 14f, ~0, QueryTriggerInteraction.Ignore))
            {
                pos.y = hit.point.y;
            }
            npcGo.transform.position = pos;
            npcGo.transform.rotation = Quaternion.Euler(0f, sp.Yaw, 0f);

            AmbientDialogue dlg = npcGo.AddComponent<AmbientDialogue>();
            dlg.NpcType = AmbientNpcType.Smoker;
            dlg.BubbleOffset = new Vector3(0f, 2.2f, 0f);

            AmbientNpcWanderAndIdle mover = npcGo.AddComponent<AmbientNpcWanderAndIdle>();
            mover.canWander = true;
            mover.EnsureSolidPhysics();

            npcGo.AddComponent<CigaretteAndExhaleVfx>();
            Undo.RegisterCreatedObjectUndo(npcGo, "Add Extra Street Smoker");
            added++;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        string msg = added > 0
            ? $"✔ 已補齊 {added} 位新的街道抽菸 NPC（共 4 位抽菸 NPC，全部戴上 3D 香菸＋吐煙特效），並完整保留你原本調好的位置！\n\n第一階段與空檔生成的街道小菸怪，都會自動出現在這 4 位抽菸 NPC 身邊來回走動！\n記得按 Ctrl + S 儲存 GameScene 喔！"
            : "✔ 場景裡已經有 4 位街道抽菸 NPC 了，且都已確認掛上 3D 香菸與吐煙特效！";
        Debug.Log("[B26] " + msg);
        EditorUtility.DisplayDialog("街道抽菸 NPC 補齊完成", msg, "太棒了");
    }

    [MenuItem("Smokee/B - 街道與環境 NPC/B26：幫所有路上 NPC 補上剛體與防穿模碰撞")]
    public static void AddRigidbodiesToStreetNpcsMenu()
    {
        int fixedCount = 0;
        GameObject root = FindSceneObjectIncludingInactive("AmbientNPCs_B26");
        if (root != null)
        {
            foreach (Transform child in root.transform)
            {
                if (child == null) continue;
                AmbientNpcWanderAndIdle mover = child.GetComponent<AmbientNpcWanderAndIdle>();
                if (mover == null) mover = child.gameObject.AddComponent<AmbientNpcWanderAndIdle>();
                mover.EnsureSolidPhysics();
                EditorUtility.SetDirty(child.gameObject);
                fixedCount++;
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog(
            "路上 NPC 防穿模完成",
            $"✔ 已幫 {fixedCount} 位街道環境 NPC 補上 CapsuleCollider＋鎖定旋轉 Rigidbody（不會傾倒、不會跟玩家或建築穿模）！\n" +
            "（自動生成的 AmbientPedestrians 原本就有膠囊碰撞體，也會自動避開障礙。）\n記得按 Ctrl + S 儲存 GameScene 喔！",
            "太棒了");
    }

    [MenuItem("Smokee/B - 街道與環境 NPC/B26：把自動生成路人（AmbientPedestrians）接上 Hodaart 3D 角色")]
    public static void WireAmbientPedestriansVisualsMenu()
    {
        if (!WireAmbientPedestriansVisualsInternal(out int wiredCount))
        {
            EditorUtility.DisplayDialog(
                "找不到物件或 Prefab",
                "請確認目前開啟的是 GameScene，且專案內有 CharacterVisual_Passerby01～09 或 Hodaart 角色 Prefab。",
                "知道了");
            return;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        string msg =
            $"✔ 已將 GameScene 內的 AmbientPedestrians 接上 {wiredCount} 個 Hodaart 3D 路人 Prefab！\n\n" +
            "• 新手教學結束進入第一、二階段時，自動生出的路人就會變成這套 3D 角色、自然關節走路，且靠近會浮現頭頂對話框。\n" +
            "• 完全不會影響你原本調整好的 AmbientNPCs_B26 位置！\n\n記得按 Ctrl + S 儲存 GameScene 喔！";
        Debug.Log("[B26] " + msg);
        EditorUtility.DisplayDialog("自動生成路人替換完成", msg, "太棒了");
    }

    private static bool WireAmbientPedestriansVisualsInternal(out int wiredCount)
    {
        wiredCount = 0;
        AmbientPedestrians spawner = Object.FindFirstObjectByType<AmbientPedestrians>(FindObjectsInactive.Include);
        if (spawner == null) return false;

        // 優先使用組員 A 打包好（腳底對齊原點＋關掉 Root Motion）的 CharacterVisual_Passerby01..09，找不到再退回 Hodaart 原始 Prefab
        var prefabs = new System.Collections.Generic.List<GameObject>();
        const string passerbyFolder = "Assets/_Project/Prefabs/Characters/Passersby";
        for (int i = 1; i <= 9; i++)
        {
            GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>($"{passerbyFolder}/CharacterVisual_Passerby{i:00}.prefab");
            if (p != null) prefabs.Add(p);
        }

        if (prefabs.Count == 0)
        {
            for (int i = 1; i <= 10; i++)
            {
                GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>($"{HodaartPrefabFolder}/Character {i:00}.prefab");
                if (p != null) prefabs.Add(p);
            }
        }

        if (prefabs.Count == 0) return false;

        SerializedObject so = new SerializedObject(spawner);
        SerializedProperty arr = so.FindProperty("_visualPrefabs");
        if (arr == null || !arr.isArray) return false;

        arr.arraySize = prefabs.Count;
        for (int i = 0; i < prefabs.Count; i++)
        {
            arr.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
        }
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(spawner);

        wiredCount = prefabs.Count;
        return true;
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

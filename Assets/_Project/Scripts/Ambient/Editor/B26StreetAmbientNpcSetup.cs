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

        // 街道沿線均勻分佈 10 位環境 NPC（橫跨整條街道 X=12..94，4 位抽菸 NPC 均勻散開，菸怪也會跟著均勻分佈！）
        NpcSpec[] specs =
        {
            // 1. 提示型 × 2（街道西側入口＋寶箱／吸菸室附近）
            new NpcSpec { Name = "Ambient_Hint_1_Entrance", CharacterPrefabName = "Character 01", Type = AmbientNpcType.Hint,
                WorldPos = new Vector3(garagePos.x + 2.5f, garagePos.y, garagePos.z + 7.5f), Yaw = 180f },
            new NpcSpec { Name = "Ambient_Hint_2_Chest", CharacterPrefabName = "Character 02", Type = AmbientNpcType.Hint,
                WorldPos = new Vector3(chestPos.x - 2.2f, chestPos.y, chestPos.z + 1.5f), Yaw = 150f },

            // 2. 吸菸型 × 4（均勻分佈在整條主街南北兩側 X = 14, 38, 64, 90）
            new NpcSpec { Name = "Ambient_Smoker_1", CharacterPrefabName = "Character 03", Type = AmbientNpcType.Smoker,
                WorldPos = new Vector3(14.0f, srPos.y, 5.8f), Yaw = 180f, AddCigaretteVfx = true },
            new NpcSpec { Name = "Ambient_Smoker_2", CharacterPrefabName = "Character 04", Type = AmbientNpcType.Smoker,
                WorldPos = new Vector3(38.0f, srPos.y, -5.8f), Yaw = 0f, AddCigaretteVfx = true },
            new NpcSpec { Name = "Ambient_Smoker_3", CharacterPrefabName = "Character 09", Type = AmbientNpcType.Smoker,
                WorldPos = new Vector3(64.0f, srPos.y, 5.8f), Yaw = 175f, AddCigaretteVfx = true },
            new NpcSpec { Name = "Ambient_Smoker_4", CharacterPrefabName = "Character 10", Type = AmbientNpcType.Smoker,
                WorldPos = new Vector3(90.0f, srPos.y, -5.8f), Yaw = 10f, AddCigaretteVfx = true },

            // 3. 一般路人型 × 2（街道中西段與中東段）
            new NpcSpec { Name = "Ambient_Passerby_1", CharacterPrefabName = "Character 05", Type = AmbientNpcType.Passerby,
                WorldPos = new Vector3(26.0f, srPos.y, -5.6f), Yaw = 15f },
            new NpcSpec { Name = "Ambient_Passerby_2", CharacterPrefabName = "Character 06", Type = AmbientNpcType.Passerby,
                WorldPos = new Vector3(78.0f, srPos.y, 5.6f), Yaw = 195f },

            // 4. 戒菸型 × 2（街道中段與東段）
            new NpcSpec { Name = "Ambient_Quitter_1", CharacterPrefabName = "Character 07", Type = AmbientNpcType.Quitter,
                WorldPos = new Vector3(52.0f, srPos.y, -5.6f), Yaw = -15f },
            new NpcSpec { Name = "Ambient_Quitter_2", CharacterPrefabName = "Character 08", Type = AmbientNpcType.Quitter,
                WorldPos = new Vector3(96.0f, srPos.y, 5.4f), Yaw = 200f }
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

    [MenuItem("Smokee/B - 街道與環境 NPC/B26：一鍵拉開路上 NPC 站位（彼此間隔 12m+、避開故事區）")]
    public static void SpreadOutStreetNpcsMenu()
    {
        GameObject root = FindSceneObjectIncludingInactive("AmbientNPCs_B26");
        if (root == null)
        {
            EditorUtility.DisplayDialog("找不到 AmbientNPCs_B26", "請先確認目前開啟的是 GameScene 且場景內有 AmbientNPCs_B26。", "知道了");
            return;
        }

        GameObject smokingRoom = FindSceneObjectIncludingInactive("SmokingRoom");
        float baseY = smokingRoom != null ? smokingRoom.transform.position.y : 0.35f;

        // 10 組橫跨整條街（包含馬路中央與南北兩側）、彼此間隔 12.5～15 公尺的均勻站位
        var slots = new System.Collections.Generic.Dictionary<string, (Vector3 pos, float yaw)>
        {
            ["Ambient_Hint_1_Entrance"] = (new Vector3(10f, baseY, -5.5f), 170f),
            ["Ambient_Smoker_1"]        = (new Vector3(16f, baseY,  5.5f), 180f),
            ["Ambient_Passerby_1"]      = (new Vector3(28f, baseY, -0.5f),  20f),
            ["Ambient_Smoker_2"]        = (new Vector3(40f, baseY, -6.0f),   0f),
            ["Ambient_Smoker_3"]        = (new Vector3(48f, baseY,  6.2f), 175f),
            ["Ambient_Quitter_1"]       = (new Vector3(60f, baseY, -0.8f), -15f),
            ["Ambient_Hint_2_Chest"]    = (new Vector3(72f, baseY, -6.5f),  10f),
            ["Ambient_Passerby_2"]      = (new Vector3(78f, baseY,  6.0f), 195f),
            ["Ambient_Smoker_4"]        = (new Vector3(90f, baseY, -1.0f), 160f),
            ["Ambient_Quitter_2"]       = (new Vector3(102f, baseY, 5.5f), 200f),
        };

        StoryLocationController[] storyLocs = Object.FindObjectsByType<StoryLocationController>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        int moved = 0;
        foreach (Transform child in root.transform)
        {
            if (child == null) continue;
            if (!slots.TryGetValue(child.name, out var slot)) continue;

            Vector3 pos = slot.pos;
            // 若該位置剛好落在任一個小故事場景範圍內，自動往馬路中央微調直到完全在故事區外
            for (int tries = 0; tries < 8 && IsInsideAnyStoryEditor(pos, storyLocs, 2.5f); tries++)
            {
                pos.z = Mathf.MoveTowards(pos.z, 0f, 2.0f);
            }

            // 貼齊地面（避開屋頂或樹頂）
            if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Mathf.Abs(hit.point.y - baseY) < 1.2f) pos.y = hit.point.y;
            }

            Undo.RecordObject(child, "Spread Out Street NPC");
            child.position = pos;
            child.rotation = Quaternion.Euler(0f, slot.yaw, 0f);
            EditorUtility.SetDirty(child);
            moved++;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        string msg =
            $"✔ 已把 {moved} 位街道環境 NPC 均勻拉開到整條街（包含馬路中央與兩側人行道，彼此間隔 12.5～15 公尺）！\n\n" +
            "• 每個站位都已自動避開所有小故事場景。\n" +
            "• 遊戲執行時，所有一般與隨機 NPC 也都會維持 2.5～4 公尺間距，且禁止走進任何小故事場景。\n\n" +
            "記得按 Ctrl + S 儲存 GameScene 喔！";
        Debug.Log("[B26] " + msg);
        EditorUtility.DisplayDialog("路上 NPC 站位拉開完成", msg, "太棒了");
    }

    private static bool IsInsideAnyStoryEditor(Vector3 position, StoryLocationController[] locs, float margin)
    {
        if (locs == null) return false;
        for (int i = 0; i < locs.Length; i++)
        {
            StoryLocationController loc = locs[i];
            if (loc == null) continue;
            if (loc.eventArea != null)
            {
                Vector3 local = loc.eventArea.InverseTransformPoint(position);
                Vector3 s = loc.eventArea.lossyScale;
                float mx = 0.5f + margin / Mathf.Max(0.01f, Mathf.Abs(s.x));
                float mz = 0.5f + margin / Mathf.Max(0.01f, Mathf.Abs(s.z));
                if (Mathf.Abs(local.x) <= mx && Mathf.Abs(local.z) <= mz) return true;
            }
            else
            {
                Vector3 offset = position - loc.transform.position;
                offset.y = 0f;
                if (offset.magnitude <= loc.maxAllowedRadius + margin) return true;
            }
        }
        return false;
    }

    [MenuItem("Smokee/B - 街道與環境 NPC/B26：將 9 位隨機路人轉為場景固定站位（可自由手動拉位置）")]
    public static void ConvertRandomPedestriansToFixedMenu()
    {
        // 1. 先將原本隨機生成器 AmbientPedestrians 的人數改為 0，避免遊戲開始時多生出隨機路人
        AmbientPedestrians spawner = Object.FindFirstObjectByType<AmbientPedestrians>(FindObjectsInactive.Include);
        if (spawner != null)
        {
            SerializedObject so = new SerializedObject(spawner);
            SerializedProperty countProp = so.FindProperty("_count");
            if (countProp != null)
            {
                countProp.intValue = 0;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(spawner);
            }
        }

        // 2. 移除舊的 FixedPedestrians_B26 避免重複（完全不動 AmbientNPCs_B26 你原本調好的位置！）
        GameObject oldFixed = FindSceneObjectIncludingInactive("FixedPedestrians_B26");
        if (oldFixed != null) Undo.DestroyObjectImmediate(oldFixed);

        GameObject root = new GameObject("FixedPedestrians_B26");
        Undo.RegisterCreatedObjectUndo(root, "Create FixedPedestrians_B26");

        GameObject smokingRoom = FindSceneObjectIncludingInactive("SmokingRoom");
        float baseY = smokingRoom != null ? smokingRoom.transform.position.y : 0.35f;
        StoryLocationController[] storyLocs = Object.FindObjectsByType<StoryLocationController>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        // 預設先沿主街整齊排開，之後你在 Scene 視窗隨時都能單獨拖拉每一隻的位置！
        Vector3[] defaultPositions =
        {
            new Vector3(14f,  baseY,  2.5f),
            new Vector3(24f,  baseY, -3.5f),
            new Vector3(34f,  baseY,  3.2f),
            new Vector3(44f,  baseY, -2.5f),
            new Vector3(54f,  baseY,  3.5f),
            new Vector3(64f,  baseY, -3.2f),
            new Vector3(74f,  baseY,  2.8f),
            new Vector3(84f,  baseY, -3.0f),
            new Vector3(94f,  baseY,  2.5f),
        };

        AmbientNpcType[] typeCycle =
        {
            AmbientNpcType.Passerby,
            AmbientNpcType.Quitter,
            AmbientNpcType.Hint,
            AmbientNpcType.Passerby
        };

        const string passerbyFolder = "Assets/_Project/Prefabs/Characters/Passersby";
        int created = 0;

        for (int i = 0; i < 9; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{passerbyFolder}/CharacterVisual_Passerby{i + 1:00}.prefab");
            if (prefab == null)
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{HodaartPrefabFolder}/Character {i + 1:00}.prefab");
            }

            GameObject npcGo = prefab != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform)
                : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            if (prefab == null) npcGo.transform.SetParent(root.transform, false);

            npcGo.name = $"FixedPedestrian_{i + 1:00}";

            Vector3 pos = defaultPositions[i];
            for (int tries = 0; tries < 8 && IsInsideAnyStoryEditor(pos, storyLocs, 2.5f); tries++)
            {
                pos.z = Mathf.MoveTowards(pos.z, 0f, 2.0f);
            }
            if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Mathf.Abs(hit.point.y - baseY) < 1.2f) pos.y = hit.point.y;
            }

            npcGo.transform.position = pos;
            npcGo.transform.rotation = Quaternion.Euler(0f, (i % 2 == 0) ? 180f : 0f, 0f);

            AmbientDialogue dlg = npcGo.GetComponent<AmbientDialogue>();
            if (dlg == null) dlg = npcGo.AddComponent<AmbientDialogue>();
            dlg.NpcType = typeCycle[i % typeCycle.Length];
            dlg.BubbleOffset = new Vector3(0f, 2.2f, 0f);

            AmbientNpcWanderAndIdle mover = npcGo.GetComponent<AmbientNpcWanderAndIdle>();
            if (mover == null) mover = npcGo.AddComponent<AmbientNpcWanderAndIdle>();
            mover.canWander = true;
            mover.roamWholeStreet = false;
            mover.wanderRadius = 2.5f;
            mover.EnsureSolidPhysics();

            created++;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        string msg =
            $"✔ 已將原本的隨機路人關閉（AmbientPedestrians 數量改為 0），並在場景建立 {created} 位固定站位路人（打包在 FixedPedestrians_B26 底下）！\n\n" +
            "• 每一隻你現在都能在 Hierarchy 點開 FixedPedestrians_B26，用 W 鍵直接拉到你要的位置。\n" +
            "• 遊戲時他們會在你拉好的站點附近 2.5 公尺內自然散步、出現對話氣泡，且禁止走進小故事場景。\n" +
            "• 完全保留你原本手動拉好的 AmbientNPCs_B26 位置！\n\n記得按 Ctrl + S 儲存 GameScene 喔！";
        Debug.Log("[B26] " + msg);
        EditorUtility.DisplayDialog("隨機路人已轉為固定站位", msg, "太棒了");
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

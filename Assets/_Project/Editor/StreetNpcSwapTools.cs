using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 12/16（A 決定，代改 B 的 GameScene 配置）：B26 的 10 位街道環境 NPC（AmbientNPCs_B26）換成路人外觀並加上 NPC 動畫。
/// 原因：B26 直接用素材包原始的 Character 01–10，和故事 NPC、玩家撞臉（例如女孩、奶奶在街上抽菸）。
/// 做法（每一位）：
/// 1. 建一個同名、同位置的新根物件，搬過去 AmbientDialogue（類型照舊）、AmbientNpcWanderAndIdle、吸菸者的 CigaretteAndExhaleVfx。
/// 2. 底下放換過配色的路人外觀 CharacterVisual_PasserbyNN（子物件 Visual），加 A 的 NpcAnimationDriver（待機、走、跑、吸菸）。
/// 3. 4 位吸菸者手上放一支 Item_Cigarette（HeldCigarette），一開始就吸菸；菸怪照舊會繞著吸菸者生成（B 的 SmokeMonsterSpawner）。
/// 4. 全部 10 位都在整個路人走動範圍內隨意走動（roamWholeStreet）。
/// 5. 刪掉舊的物件。
/// 已經換過的（有 NpcAnimationDriver）會略過，可以重複執行。不自動存檔。
/// ⚠ B 之後不要再執行 B26「一鍵配置街道環境 NPC（重建全部）」，會把這裡的修改蓋掉。
/// </summary>
public static class StreetNpcSwapTools
{
    private const string GameScenePath = "Assets/_Project/Scenes/GameScene.unity";
    private const string RootName = "AmbientNPCs_B26";
    private const string PasserbyFolder = "Assets/_Project/Prefabs/Characters/Passersby";
    private const string ControllerPath = "Assets/_Project/Models/Animations/NPC/NpcAnimator.controller";
    private const string CigarettePath = "Assets/_Project/Prefabs/Items/Item_Cigarette.prefab";

    /// <summary>每位街道 NPC 換成哪個路人外觀（吸菸者都用大人）。沒列到的名稱依序輪流。</summary>
    private static readonly Dictionary<string, int> PasserbyByName = new Dictionary<string, int>
    {
        { "Ambient_Hint_1_Entrance", 8 }, // 上班族女
        { "Ambient_Hint_2_Chest", 5 },    // 阿嬤
        { "Ambient_Smoker_1", 1 },        // 上班族男
        { "Ambient_Smoker_2", 2 },        // 休閒大叔
        { "Ambient_Smoker_3", 7 },        // 中年男
        { "Ambient_Smoker_4", 4 },        // 年輕女性
        { "Ambient_Passerby_1", 6 },      // 小學生
        { "Ambient_Passerby_2", 9 },      // 女學生
        { "Ambient_Quitter_1", 3 },       // 婦人
        { "Ambient_Quitter_2", 2 },       // 休閒大叔（9 種外觀不夠 10 位，重複一位）
    };

    /// <summary>選單：GameScene 的 B26 街道 NPC 換成路人外觀、加上動畫、整條街走動。</summary>
    [MenuItem("Tools/Smokee/A - 街道 NPC（B26）換成路人外觀並加上動畫")]
    public static void SwapStreetNpcs()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("請先停止 Play", "這個工具要在沒有按 Play 的時候執行。", "好");
            return;
        }
        if (!EditorUtility.DisplayDialog("街道 NPC 換成路人外觀",
                "會打開並修改 GameScene 的 " + RootName + "（B 的 10 位街道 NPC）：\n\n" +
                "・換成換過配色的路人外觀，加上 NPC 動畫（待機、走路）\n" +
                "・4 位吸菸者手上拿香菸、一開始就吸菸\n" +
                "・全部在路人走動範圍內隨意走動\n\n" +
                "不會自動存檔：檢查後請按 Ctrl + S（不滿意可以按 Ctrl + Z 復原）。", "繼續", "取消"))
        {
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (EditorSceneManager.GetActiveScene().path != GameScenePath)
        {
            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        }
        var scene = EditorSceneManager.GetActiveScene();

        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        GameObject cigarette = AssetDatabase.LoadAssetAtPath<GameObject>(CigarettePath);
        if (controller == null || cigarette == null)
        {
            EditorUtility.DisplayDialog("找不到資產",
                "找不到 " + (controller == null ? ControllerPath : CigarettePath) + "。\n" +
                "請先執行 Tools/Smokee/A - ANI05 2.（Animator Controller）或 A - D01-D05（道具模型）。", "好");
            return;
        }

        Transform root = null;
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == RootName) { root = t; break; }
            }
            if (root != null) break;
        }
        if (root == null)
        {
            EditorUtility.DisplayDialog("找不到物件", "GameScene 裡找不到 " + RootName + "。", "好");
            return;
        }

        var report = new StringBuilder();
        var olds = new List<Transform>();
        foreach (Transform child in root) olds.Add(child);

        int fallbackIndex = 0;
        foreach (Transform old in olds)
        {
            if (old.GetComponent<NpcAnimationDriver>() != null)
            {
                report.AppendLine("略過（已經換過）：" + old.name);
                continue;
            }
            AmbientDialogue oldDialogue = old.GetComponent<AmbientDialogue>();
            if (oldDialogue == null)
            {
                report.AppendLine("⚠ 略過（沒有 AmbientDialogue，不是街道 NPC）：" + old.name);
                continue;
            }

            int passerbyIndex = PasserbyByName.TryGetValue(old.name, out int mapped) ? mapped : (fallbackIndex++ % 9) + 1;
            string visualPath = $"{PasserbyFolder}/CharacterVisual_Passerby{passerbyIndex:00}.prefab";
            GameObject visualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(visualPath);
            if (visualPrefab == null)
            {
                report.AppendLine("⚠ 找不到 " + visualPath + "，沒有修改：" + old.name);
                continue;
            }

            bool isSmoker = oldDialogue.NpcType == AmbientNpcType.Smoker;

            // 1. 新根物件（同名、同位置、同順序）
            var npc = new GameObject(old.name);
            Undo.RegisterCreatedObjectUndo(npc, "街道 NPC 換外觀");
            npc.transform.SetParent(root, false);
            npc.transform.SetPositionAndRotation(old.position, old.rotation);
            npc.transform.SetSiblingIndex(old.GetSiblingIndex());

            // 2. 外觀
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(visualPrefab, scene);
            visual.name = "Visual";
            visual.transform.SetParent(npc.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            Animator animator = visual.GetComponentInChildren<Animator>(true);
            float height = ModelHeight(visual, npc.transform.position.y);

            // 3. 環境對話（類型、設定照舊，泡泡放在頭頂上方 0.3 公尺）
            var dialogue = npc.AddComponent<AmbientDialogue>();
            EditorUtility.CopySerialized(oldDialogue, dialogue);
            dialogue.BubbleOffset = new Vector3(0f, height + 0.3f, 0f);

            // 4. 走動：整條街隨意走動；碰撞體配合模型身高
            var mover = npc.AddComponent<AmbientNpcWanderAndIdle>();
            AmbientNpcWanderAndIdle oldMover = old.GetComponent<AmbientNpcWanderAndIdle>();
            if (oldMover != null) EditorUtility.CopySerialized(oldMover, mover);
            mover.canWander = true;
            mover.roamWholeStreet = true;
            mover.EnsureSolidPhysics();
            CapsuleCollider capsule = npc.GetComponent<CapsuleCollider>();
            if (capsule != null)
            {
                capsule.height = Mathf.Max(0.9f, height);
                capsule.center = new Vector3(0f, capsule.height / 2f, 0f);
                capsule.radius = 0.3f;
            }

            // 5. 吸菸者：手上的香菸（NpcAnimationDriver 執行時會移到右手）＋ B 的火星與吐煙
            if (isSmoker)
            {
                var held = (GameObject)PrefabUtility.InstantiatePrefab(cigarette, scene);
                held.name = "HeldCigarette";
                held.transform.SetParent(npc.transform, false);
                held.transform.localPosition = new Vector3(0.3f, height * 0.7f, 0.3f);
                held.transform.localRotation = Quaternion.identity;
                CigaretteAndExhaleVfx oldVfx = old.GetComponent<CigaretteAndExhaleVfx>();
                var vfx = npc.AddComponent<CigaretteAndExhaleVfx>();
                if (oldVfx != null) EditorUtility.CopySerialized(oldVfx, vfx);
            }

            // 6. NPC 動畫（待機、走、跑，吸菸者一開始就吸菸）
            var driver = npc.AddComponent<NpcAnimationDriver>();
            var so = new SerializedObject(driver);
            so.FindProperty("_animator").objectReferenceValue = animator;
            so.FindProperty("_controller").objectReferenceValue = controller;
            so.FindProperty("_smokeOnStart").boolValue = isSmoker;
            so.ApplyModifiedProperties();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                EditorUtility.SetDirty(animator);
            }

            // 7. 刪掉舊的
            Undo.DestroyObjectImmediate(old.gameObject);

            report.AppendLine($"完成：{npc.name} ← Passerby{passerbyIndex:00}" + (isSmoker ? "（拿香菸、吸菸）" : ""));
        }

        EditorSceneManager.MarkSceneDirty(scene);
        report.AppendLine("\n還沒存檔：檢查後請按 Ctrl + S。");
        report.AppendLine("⚠ 請通知 B：之後不要再執行 B26「一鍵配置街道環境 NPC（重建全部）」。");
        Debug.Log("[StreetNpcSwapTools]\n" + report);
        EditorUtility.DisplayDialog("街道 NPC 換外觀完成", report.ToString(), "好");
    }

    /// <summary>模型從腳底（groundY）到頭頂的高度；量不到就用 1.7 公尺。</summary>
    private static float ModelHeight(GameObject model, float groundY)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return 1.7f;
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return Mathf.Max(0.8f, b.max.y - groundY);
    }
}

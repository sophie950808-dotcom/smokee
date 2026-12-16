using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 【D09–D12＋ART01（故事 NPC 部分），A，2026-12-15】故事 NPC 換成角色模型、手上拿故事道具。
///
/// 選單 1「Tools/Smokee/A - D09-D12 建立手拿道具的角色變體」：
///   做 4 個 Prefab Variant（變體：以原本的角色 Prefab 為底，多加手上的道具；原本的 Prefab 不動，
///   所以開場路人、第三階段吸菸 NPC 用到同一個角色時不會拿著故事道具）：
///   P03 小男孩＋全家福（右手）、P05 女孩＋粉紅手機（右手）、P08 老奶奶＋藏寶圖（右手）、P09 阿公＋深藍手機（左手；右手拿香菸）。
///   道具放在手部骨頭底下的空物件 PropSocket_R／PropSocket_L：位置與角度是用素材包的待機動畫（Idle）姿勢算的，
///   想微調就打開變體 Prefab，選 PropSocket_○ 調整。
///
/// 選單 2「Tools/Smokee/A - ART01 GameScene 故事 NPC 換成角色模型」：
///   打開 GameScene，把 7 個故事 NPC 的灰色膠囊換成 P03–P09 的角色模型：
///   NPC_Boy（P03＋畫）、NPC_Father（P04）、NPC_Girl（P05＋手機）、NPC_Friend a（P06）、NPC_Friend b（P07）、
///   NPC_Grandma（P08＋地圖）、NPC_Grandpa（P09＋手機）。
///   ・NPC 根物件（名稱、腳本、碰撞體、位置）都不動，只拿掉膠囊的外觀（MeshFilter＋MeshRenderer），
///     模型放在子物件 Visual，腳底對齊膠囊底部、抵銷根物件的縮放（模型維持正確身高）
///   ・吸菸者的 HeldCigarette 移到模型的右手（PropSocket_R）；捏熄掉落靠 HeldCigarette.DropAllUnder，找得到子物件裡的香菸
///   ・已經換過（有 Visual 子物件）的 NPC 會略過，可以重複執行
///   ・執行後不會自動存檔：請檢查後按 Ctrl + S。GameScene 是 B 的檔案（A 已授權），改完請通知 B
/// </summary>
public static class StoryNpcModelTools
{
    private const string CharacterRoot = "Assets/_Project/Prefabs/Characters";
    private const string ItemFolder = "Assets/_Project/Prefabs/Items";
    private const string GameScenePath = "Assets/_Project/Scenes/GameScene.unity";
    private const string IdleClipPath = "Assets/Hodaart/HodaartLowPolyCharacterCollection3/Animations/Idle.anim";
    private const string VisualName = "Visual";
    private const string HeldCigaretteName = "HeldCigarette";

    private enum PropKind { Paper, Phone }

    private struct VariantSpec
    {
        public string BasePath;
        public string VariantPath;
        public string PropPrefab;
        public PropKind Kind;
        public bool LeftHand;

        public VariantSpec(string folder, string baseName, string suffix, string prop, PropKind kind, bool leftHand)
        {
            BasePath = CharacterRoot + "/" + folder + "/" + baseName + ".prefab";
            VariantPath = CharacterRoot + "/" + folder + "/" + baseName + "_" + suffix + ".prefab";
            PropPrefab = ItemFolder + "/" + prop + ".prefab";
            Kind = kind;
            LeftHand = leftHand;
        }
    }

    private static readonly VariantSpec[] Variants =
    {
        new VariantSpec("P03_Boy", "CharacterVisual_P03_Boy", "Drawing", "Item_FamilyDrawing", PropKind.Paper, false),
        new VariantSpec("P05_Girl", "CharacterVisual_P05_Girl", "Phone", "Item_Phone_Girl", PropKind.Phone, false),
        new VariantSpec("P08_Grandma", "CharacterVisual_P08_Grandma", "Map", "Item_TreasureMap", PropKind.Paper, false),
        new VariantSpec("P09_Grandpa", "CharacterVisual_P09_Grandpa", "Phone", "Item_Phone_Grandpa", PropKind.Phone, true),
    };

    /// <summary>GameScene 的 NPC 名稱 → 要換上的角色 Prefab。</summary>
    private static readonly string[,] SceneNpcs =
    {
        { "NPC_Boy", "P03_Boy/CharacterVisual_P03_Boy_Drawing" },
        { "NPC_Father", "P04_Dad/CharacterVisual_P04_Dad" },
        { "NPC_Girl", "P05_Girl/CharacterVisual_P05_Girl_Phone" },
        { "NPC_Friend a", "P06_ClubFriendA/CharacterVisual_P06_ClubFriendA" },
        { "NPC_Friend b", "P07_ClubFriendB/CharacterVisual_P07_ClubFriendB" },
        { "NPC_Grandma", "P08_Grandma/CharacterVisual_P08_Grandma_Map" },
        { "NPC_Grandpa", "P09_Grandpa/CharacterVisual_P09_Grandpa_Phone" },
    };

    // ─────────────────────────── 選單 1：手拿道具的變體 ───────────────────────────

    /// <summary>建立（或重新產生）4 個手上拿故事道具的角色變體 Prefab。</summary>
    [MenuItem("Tools/Smokee/A - D09-D12 建立手拿道具的角色變體")]
    public static void CreatePropVariants()
    {
        AnimationClip idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
        if (idle == null)
        {
            EditorUtility.DisplayDialog("角色變體", "找不到待機動畫：\n" + IdleClipPath + "\n已取消。", "好");
            return;
        }

        var missing = new StringBuilder();
        foreach (VariantSpec spec in Variants)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(spec.BasePath) == null) missing.AppendLine(spec.BasePath);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(spec.PropPrefab) == null) missing.AppendLine(spec.PropPrefab);
        }
        if (missing.Length > 0)
        {
            EditorUtility.DisplayDialog("角色變體",
                "找不到下面的 Prefab，已取消：\n" + missing +
                "\n道具請先執行「A - D10-D11 建立手機」與「A - D09-D12 建立畫與藏寶圖紙片」。", "好");
            return;
        }

        if (!EditorUtility.DisplayDialog("角色變體",
                "會建立（或重新產生）4 個角色變體 Prefab：\n" +
                "P03 小男孩＋全家福、P05 女孩＋手機、P08 老奶奶＋藏寶圖、P09 阿公＋手機\n\n" +
                "原本的角色 Prefab 不會改。重新產生時，你在變體裡手動調過的 PropSocket 位置會被蓋掉。\n\n要繼續嗎？",
                "繼續", "取消"))
        {
            return;
        }

        var report = new StringBuilder();
        foreach (VariantSpec spec in Variants)
        {
            report.AppendLine(CreateVariant(spec, idle));
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[角色變體]\n" + report);
        EditorUtility.DisplayDialog("角色變體",
            report + "\n道具位置是用待機姿勢估算的，要微調請打開變體 Prefab，選手部骨頭底下的 PropSocket_R／PropSocket_L。", "好");
    }

    private static string CreateVariant(VariantSpec spec, AnimationClip idle)
    {
        GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.BasePath);
        GameObject propPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.PropPrefab);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        try
        {
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Animator animator = instance.GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman)
            {
                return "略過（不是 Humanoid）：" + spec.BasePath;
            }

            if (!ComputeHandPose(animator, idle, spec.LeftHand, instance.transform,
                    (grip, forward, outward) => PropWorldPose(spec.Kind, grip, forward, outward),
                    out Vector3 localPos, out Quaternion localRot))
            {
                return "略過（找不到手部骨頭）：" + spec.BasePath;
            }

            Transform hand = animator.GetBoneTransform(spec.LeftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform socket = CreateSocket(hand, spec.LeftHand, localPos, localRot);
            var prop = (GameObject)PrefabUtility.InstantiatePrefab(propPrefab, socket);
            prop.transform.localPosition = Vector3.zero;
            prop.transform.localRotation = Quaternion.identity;
            prop.transform.localScale = InverseScale(socket.lossyScale); // 抵銷模型的縮放，道具維持原本的真實尺寸

            PrefabUtility.SaveAsPrefabAsset(instance, spec.VariantPath, out bool ok);
            return (ok ? "完成：" : "失敗：") + spec.VariantPath;
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    // ─────────────────────────── 選單 2：GameScene 換模型 ───────────────────────────

    /// <summary>把 GameScene 7 個故事 NPC 的膠囊換成角色模型（變體），吸菸者的香菸移到右手。</summary>
    [MenuItem("Tools/Smokee/A - ART01 GameScene 故事 NPC 換成角色模型")]
    public static void SwapStoryNpcModels()
    {
        AnimationClip idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
        if (idle == null)
        {
            EditorUtility.DisplayDialog("故事 NPC 換模型", "找不到待機動畫：\n" + IdleClipPath + "\n已取消。", "好");
            return;
        }
        for (int i = 0; i < SceneNpcs.GetLength(0); i++)
        {
            string path = CharacterRoot + "/" + SceneNpcs[i, 1] + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                EditorUtility.DisplayDialog("故事 NPC 換模型",
                    "找不到：\n" + path + "\n\n請先執行「A - D09-D12 建立手拿道具的角色變體」。已取消。", "好");
                return;
            }
        }

        if (!EditorUtility.DisplayDialog("故事 NPC 換模型",
                "會打開 GameScene（B 的場景），把 7 個故事 NPC 的灰色膠囊換成角色模型：\n" +
                "NPC_Boy、NPC_Father、NPC_Girl、NPC_Friend a、NPC_Friend b、NPC_Grandma、NPC_Grandpa\n\n" +
                "・NPC 的名稱、腳本、碰撞體、位置都不動，只拿掉膠囊外觀，模型放在子物件 Visual\n" +
                "・吸菸者的 HeldCigarette 移到模型右手\n" +
                "・執行後不會自動存檔，請檢查後按 Ctrl + S\n\n要繼續嗎？",
                "繼續", "取消"))
        {
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != GameScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        }

        var report = new StringBuilder();
        for (int i = 0; i < SceneNpcs.GetLength(0); i++)
        {
            string npcName = SceneNpcs[i, 0];
            Transform npc = FindInScene(scene, npcName);
            if (npc == null)
            {
                report.AppendLine("找不到：" + npcName);
                continue;
            }
            if (npc.Find(VisualName) != null)
            {
                report.AppendLine("略過（已經換過）：" + npcName);
                continue;
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterRoot + "/" + SceneNpcs[i, 1] + ".prefab");
            report.AppendLine(SwapOne(npc, prefab, idle));
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[故事 NPC 換模型]\n" + report);
        EditorUtility.DisplayDialog("故事 NPC 換模型",
            report + "\n請在 Scene 視窗檢查每個 NPC，沒問題再按 Ctrl + S 存檔。", "好");
    }

    private static string SwapOne(Transform npc, GameObject prefab, AnimationClip idle)
    {
        Undo.SetCurrentGroupName("故事 NPC 換模型 " + npc.name);

        // 1. 膠囊的底部（腳底的位置）：用膠囊網格的範圍，沒有網格就用 CapsuleCollider
        if (!TryGetCapsuleBottom(npc, out Vector3 bottom))
        {
            return "略過（量不到膠囊底部）：" + npc.name;
        }

        // 2. 拿掉膠囊外觀（碰撞體留著，互動與故事流程照舊）
        var meshRenderer = npc.GetComponent<MeshRenderer>();
        if (meshRenderer != null) Undo.DestroyObjectImmediate(meshRenderer);
        var meshFilter = npc.GetComponent<MeshFilter>();
        if (meshFilter != null) Undo.DestroyObjectImmediate(meshFilter);

        // 3. 放模型：腳底對齊膠囊底部、面向 NPC 的前方、抵銷根物件的縮放
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, npc.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(visual, "建立 Visual");
        visual.name = VisualName;
        visual.transform.SetParent(npc, false);
        visual.transform.SetPositionAndRotation(bottom, Quaternion.LookRotation(Flat(npc.forward), Vector3.up));
        visual.transform.localScale = InverseScale(npc.lossyScale);

        string result = "完成：" + npc.name + " ← " + prefab.name;

        // 4. 香菸移到右手
        Transform cigarette = npc.Find(HeldCigaretteName);
        if (cigarette != null)
        {
            Animator animator = visual.GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman &&
                ComputeHandPose(animator, idle, false, visual.transform,
                    (grip, forward, outward) => (grip + forward * 0.03f, Quaternion.LookRotation(forward, Vector3.up)),
                    out Vector3 localPos, out Quaternion localRot))
            {
                Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                Transform socket = hand.Find("PropSocket_R");
                if (socket == null)
                {
                    socket = CreateSocket(hand, false, localPos, localRot);
                    Undo.RegisterCreatedObjectUndo(socket.gameObject, "建立 PropSocket_R");
                }
                Undo.SetTransformParent(cigarette, socket, "香菸移到右手");
                cigarette.localPosition = Vector3.zero;
                cigarette.localRotation = Quaternion.identity;
                cigarette.localScale = InverseScale(socket.lossyScale);
                result += "（香菸移到右手）";
            }
            else
            {
                result += "（⚠ 找不到右手骨頭，香菸沒有移動）";
            }
        }
        return result;
    }

    // ─────────────────────────── 共用 ───────────────────────────

    private delegate (Vector3 position, Quaternion rotation) WorldPoseFunc(Vector3 grip, Vector3 forward, Vector3 outward);

    /// <summary>
    /// 用待機動畫的第一格擺好姿勢，算出道具相對於手部骨頭的位置與角度。
    /// grip = 手掌中間（手腕與食指根部之間）；forward = 角色正前方；outward = 往身體外側（右手 = 角色右邊）。
    /// </summary>
    private static bool ComputeHandPose(Animator animator, AnimationClip idle, bool leftHand, Transform characterRoot,
        WorldPoseFunc worldPose, out Vector3 localPos, out Quaternion localRot)
    {
        localPos = Vector3.zero;
        localRot = Quaternion.identity;
        AnimationMode.StartAnimationMode();
        try
        {
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(animator.gameObject, idle, 0f);
            AnimationMode.EndSampling();

            Transform hand = animator.GetBoneTransform(leftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (hand == null) return false;
            Transform index = animator.GetBoneTransform(leftHand ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            Vector3 grip = index != null ? Vector3.Lerp(hand.position, index.position, 0.7f) : hand.position + Vector3.down * 0.06f;

            Vector3 forward = Flat(characterRoot.forward);
            Vector3 outward = Flat(characterRoot.right) * (leftHand ? -1f : 1f);
            (Vector3 pos, Quaternion rot) = worldPose(grip, forward, outward);

            localPos = hand.InverseTransformPoint(pos);
            localRot = Quaternion.Inverse(hand.rotation) * rot;
            return true;
        }
        finally
        {
            AnimationMode.StopAnimationMode(); // 姿勢還原成原本的樣子，只留下算好的數字
        }
    }

    /// <summary>道具在待機姿勢下的世界位置與角度。</summary>
    private static (Vector3, Quaternion) PropWorldPose(PropKind kind, Vector3 grip, Vector3 forward, Vector3 outward)
    {
        if (kind == PropKind.Phone)
        {
            // 手機直立、螢幕朝前，握在手裡（中心點在手掌，稍微往外、往前，避免插進大腿）
            return (grip + outward * 0.03f + forward * 0.03f, Quaternion.LookRotation(forward, Vector3.up));
        }

        // 紙片（中心點 = 下緣中央）：圖朝前、捏著紙的上緣內側角往下垂，紙往身體外側展開
        const float paperHeightGuess = 0.20f; // 全家福 18.75 cm、藏寶圖 20 cm
        const float paperHalfWidth = 0.15f;
        Vector3 position = grip - Vector3.up * (paperHeightGuess - 0.02f) + outward * (paperHalfWidth - 0.04f) + forward * 0.04f;
        return (position, Quaternion.LookRotation(forward, Vector3.up));
    }

    private static Transform CreateSocket(Transform hand, bool leftHand, Vector3 localPos, Quaternion localRot)
    {
        var socket = new GameObject(leftHand ? "PropSocket_L" : "PropSocket_R").transform;
        socket.SetParent(hand, false);
        socket.localPosition = localPos;
        socket.localRotation = localRot;
        socket.localScale = Vector3.one;
        return socket;
    }

    private static bool TryGetCapsuleBottom(Transform npc, out Vector3 bottom)
    {
        bottom = Vector3.zero;
        var filter = npc.GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null)
        {
            Bounds local = filter.sharedMesh.bounds;
            float minY = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                minY = Mathf.Min(minY, npc.TransformPoint(corner).y);
            }
            bottom = new Vector3(npc.position.x, minY, npc.position.z);
            return true;
        }

        var capsule = npc.GetComponent<CapsuleCollider>();
        if (capsule != null)
        {
            Vector3 p = npc.TransformPoint(capsule.center - Vector3.up * (capsule.height * 0.5f));
            bottom = new Vector3(npc.position.x, p.y, npc.position.z);
            return true;
        }
        return false;
    }

    private static Transform FindInScene(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == objectName) return t;
            }
        }
        return null;
    }

    private static Vector3 InverseScale(Vector3 s)
    {
        return new Vector3(
            Mathf.Approximately(s.x, 0f) ? 1f : 1f / s.x,
            Mathf.Approximately(s.y, 0f) ? 1f : 1f / s.y,
            Mathf.Approximately(s.z, 0f) ? 1f : 1f / s.z);
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized;
    }
}

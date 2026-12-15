using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// P01–P10 人物模型的 Editor 選單工具（Unity 上方選單 Tools/Smokee）。
/// 模型來源：Hodaart「Low Poly Character Collection 3」（Assets/Hodaart/，素材包原本的檔案不修改）。
/// 每個角色做成「純外觀」Prefab：只有模型、材質、Animator，沒有腳本、碰撞體、CharacterController。
///   Assets/_Project/Prefabs/Characters/Pxx_名稱/CharacterVisual_Pxx_名稱.prefab
///     根物件（沒有任何元件，腳底 = 原點，正面朝 +Z）
///     └ Model（素材包 Character NN.prefab 的巢狀 Prefab：等比例縮放到目標身高、腳底對齊 Y = 0、Animator 關掉 Root Motion）
/// 身高以模型實際的頂點量測（含頭髮、眼鏡），不是骨頭位置。
/// 對應與身高見 docs/DECISIONS.md 3.0-D40。
/// </summary>
public static class CharacterModelTools
{
    private const string SourceFolder = "Assets/Hodaart/HodaartLowPolyCharacterCollection3";
    private const string PrefabRoot = "Assets/_Project/Prefabs/Characters";
    private const string TestScenePath = "Assets/_Project/Scenes/TestScene_A_Characters.unity";
    private const string ItemPrefabFolder = "Assets/_Project/Prefabs/Items";

    // 現有 Player.prefab 的數值（只用來比對與建議，這支工具不會修改 Player.prefab）
    private const float PlayerControllerHeight = 2f;
    private const float PlayerControllerRadius = 0.4f;
    private const float PlayerControllerCenterY = 1f;
    private const float PlayerCameraPivotY = 1.6f;
    private const float PlayerThirdPersonDistance = 4f;
    private const float PlayerThirdPersonHeightOffset = 0.3f;

    private struct CharacterSpec
    {
        public string Code;       // P01
        public string Name;       // Player（資料夾與 Prefab 名稱用）
        public string Label;      // 玩家（給人看的名稱）
        public int SourceNumber;  // 素材包的 Character 編號
        public float Height;      // 目標身高（公尺）

        public string FolderName => Code + "_" + Name;
        public string PrefabName => "CharacterVisual_" + FolderName;
        public string PrefabPath => PrefabRoot + "/" + FolderName + "/" + PrefabName + ".prefab";
        public string SourcePrefabPath => SourceFolder + "/Prefabs/Character " + SourceNumber.ToString("00") + ".prefab";
        public string SourceModelPath =>
            SourceFolder + "/Models/Character " + SourceNumber.ToString("00") + "/Character " + SourceNumber.ToString("00") + " T-Pose.fbx";
    }

    /// <summary>DECISIONS 3.0-D40 的對應表。</summary>
    private static readonly CharacterSpec[] Specs =
    {
        new CharacterSpec { Code = "P01", Name = "Player",       Label = "玩家（中性）",           SourceNumber = 1,  Height = 1.70f },
        new CharacterSpec { Code = "P02", Name = "Friend",       Label = "開場朋友",               SourceNumber = 6,  Height = 1.70f },
        new CharacterSpec { Code = "P03", Name = "Boy",          Label = "小男孩",                 SourceNumber = 2,  Height = 1.20f },
        new CharacterSpec { Code = "P04", Name = "Dad",          Label = "爸爸",                   SourceNumber = 3,  Height = 1.70f },
        new CharacterSpec { Code = "P05", Name = "Girl",         Label = "女孩",                   SourceNumber = 4,  Height = 1.60f },
        new CharacterSpec { Code = "P06", Name = "ClubFriendA",  Label = "北友會朋友 A（女）",     SourceNumber = 5,  Height = 1.62f },
        new CharacterSpec { Code = "P07", Name = "ClubFriendB",  Label = "北友會朋友 B（男）",     SourceNumber = 10, Height = 1.65f },
        new CharacterSpec { Code = "P08", Name = "Grandma",      Label = "老奶奶",                 SourceNumber = 9,  Height = 1.50f },
        new CharacterSpec { Code = "P09", Name = "Grandpa",      Label = "阿公",                   SourceNumber = 8,  Height = 1.60f },
        new CharacterSpec { Code = "P10", Name = "Mom",          Label = "開場媽媽",               SourceNumber = 7,  Height = 1.62f },
    };

    // ─────────────────────────── 選單 ───────────────────────────

    /// <summary>P01：檢查骨架、建立玩家的純外觀 Prefab，並和現有 CharacterController、鏡頭高度比對。</summary>
    [MenuItem("Tools/Smokee/A - P01 建立玩家外觀")]
    public static void CreatePlayerVisual()
    {
        CharacterSpec spec = Specs[0];
        if (!ConfirmOverwrite(new[] { spec })) return;

        var report = new StringBuilder();
        if (!BuildCharacter(spec, report, out Result result))
        {
            ShowReport("P01 建立玩家外觀（失敗）", report.ToString());
            return;
        }

        AppendPlayerChecks(report, result);
        AssetDatabase.SaveAssets();
        ShowReport("P01 建立玩家外觀", report.ToString());
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(spec.PrefabPath);
    }

    /// <summary>P02–P10：依序建立其他九個角色的純外觀 Prefab（一個失敗就停下來，前面成功的會保留）。</summary>
    [MenuItem("Tools/Smokee/A - P02-P10 建立 NPC 外觀")]
    public static void CreateNpcVisuals()
    {
        var specs = new CharacterSpec[Specs.Length - 1];
        System.Array.Copy(Specs, 1, specs, 0, specs.Length);
        if (!ConfirmOverwrite(specs)) return;

        var report = new StringBuilder();
        var summary = new StringBuilder();
        int done = 0;
        foreach (CharacterSpec spec in specs)
        {
            EditorUtility.DisplayProgressBar("建立 NPC 外觀", spec.Code + " " + spec.Label, (float)done / specs.Length);
            bool ok = BuildCharacter(spec, report, out Result result);
            report.AppendLine();
            if (!ok)
            {
                summary.AppendLine($"✗ {spec.Code} {spec.Label}：失敗，已停止（後面的角色沒有建立）");
                break;
            }
            summary.AppendLine($"✓ {spec.Code} {spec.Label}：{result.Height:0.00} m（縮放 {result.Scale:0.000}）");
            done++;
        }
        EditorUtility.ClearProgressBar();
        AssetDatabase.SaveAssets();

        Debug.Log("[P02-P10 建立 NPC 外觀 詳細報告]\n" + report);
        EditorUtility.DisplayDialog("P02-P10 建立 NPC 外觀",
            summary + "\n詳細報告（骨架、眼睛高度、手部骨頭）印在 Console，可以複製貼給 Claude。\n" +
            "建好後再執行一次「A - 建立角色測試場景」，所有角色會排成一排。",
            "好");
    }

    /// <summary>建立（或重建）暫時的角色測試場景：地板、燈光、已建立的角色外觀、道具比例參考、CharacterController 參考線框、第一／第三人稱攝影機。</summary>
    [MenuItem("Tools/Smokee/A - 建立角色測試場景")]
    public static void CreateTestScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (File.Exists(TestScenePath) &&
            !EditorUtility.DisplayDialog("建立角色測試場景",
                "TestScene_A_Characters 已經存在。要重新建立嗎？\n（你在這個測試場景裡手動擺的東西會不見）",
                "重新建立", "取消"))
        {
            return;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(3f, 1f, 3f);

        // 角色排成一排：P01 在原點，其他依序往 +X 排，每個間隔 1.5 公尺
        int placed = 0;
        foreach (CharacterSpec spec in Specs)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.PrefabPath);
            if (prefab == null) continue;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = new Vector3(1.5f * placed, 0f, 0f);
            placed++;
        }

        // P01 的 CharacterController 參考線框（和 Player.prefab 相同尺寸；只在 Scene 視窗看得到綠色線框）
        var ccReference = new GameObject("CC_Reference（Player 的 CharacterController 尺寸）");
        var cc = ccReference.AddComponent<CharacterController>();
        cc.height = PlayerControllerHeight;
        cc.radius = PlayerControllerRadius;
        cc.center = new Vector3(0f, PlayerControllerCenterY, 0f);

        // 鏡頭支點參考：Player.prefab 的 CameraPivot 高度
        var pivotReference = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        pivotReference.name = "CameraPivot_Reference（高 1.6）";
        Object.DestroyImmediate(pivotReference.GetComponent<Collider>());
        pivotReference.transform.position = new Vector3(0f, PlayerCameraPivotY, 0f);
        pivotReference.transform.localScale = Vector3.one * 0.05f;

        // 第三人稱：和遊戲相同（支點往上 0.3、往後 4 公尺，水平看向前方 +Z）→ 看到玩家的背
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            mainCamera.name = "ThirdPersonCamera（Main Camera）";
            mainCamera.transform.SetPositionAndRotation(
                new Vector3(0f, PlayerCameraPivotY + PlayerThirdPersonHeightOffset, -PlayerThirdPersonDistance), Quaternion.identity);
        }

        // 第一人稱：鏡頭放在支點（關閉中，要看時把它打開、把 Main Camera 關掉）
        var firstPerson = new GameObject("FirstPersonCamera（關閉中）");
        firstPerson.AddComponent<Camera>();
        firstPerson.transform.SetPositionAndRotation(new Vector3(0f, PlayerCameraPivotY, 0f), Quaternion.identity);
        firstPerson.SetActive(false);

        // 正面：從前方看所有角色（關閉中）
        var front = new GameObject("FrontViewCamera（關閉中）");
        front.AddComponent<Camera>();
        front.transform.SetPositionAndRotation(
            new Vector3(Mathf.Max(0, placed - 1) * 0.75f, 1.1f, 5f), Quaternion.Euler(5f, 180f, 0f));
        front.SetActive(false);

        // 道具比例參考：放在 P01 左邊、大約手的高度
        PlaceProp("Item_Cane", new Vector3(-1.0f, 0.85f, 0f));
        PlaceProp("Item_Lollipop", new Vector3(-1.4f, 0.85f, 0f));
        PlaceProp("Item_Hanger", new Vector3(-1.9f, 0.85f, 0f));

        EditorSceneManager.SaveScene(scene, TestScenePath);
        EditorUtility.DisplayDialog("建立角色測試場景",
            "完成！已建立 " + TestScenePath + "（已放入 " + placed + " 個角色外觀）。\n\n" +
            "・按 Play：角色會播素材包的預設動畫（待機）。要看其他動作，選角色的 Model，在 Animator 視窗點其他狀態\n" +
            "・Scene 視窗的綠色線框 = 玩家的 CharacterController；小球 = 鏡頭支點（高 1.6）\n" +
            "・第一人稱：打開 FirstPersonCamera、關掉 Main Camera\n" +
            "・這是暫時的測試場景，沒有加進 Build Settings",
            "好");
    }

    // ─────────────────────────── 建立單一角色 ───────────────────────────

    private struct Result
    {
        public float Height;
        public float Scale;
        public float EyeHeight;
        public float HeadTop;
        public float Depth;
        public float TorsoHalfWidth;
        public string RightHand;
        public string LeftHand;
    }

    private static bool BuildCharacter(CharacterSpec spec, StringBuilder report, out Result result)
    {
        result = default;
        report.AppendLine($"【{spec.Code} {spec.Label}】來源：Character {spec.SourceNumber:00}，目標身高 {spec.Height:0.00} m");

        // 1. 骨架：匯入設定必須是 Humanoid，而且 Avatar 有效（這支工具不會自己改匯入設定）
        var importer = AssetImporter.GetAtPath(spec.SourceModelPath) as ModelImporter;
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(spec.SourcePrefabPath);
        if (importer == null || source == null)
        {
            report.AppendLine("✗ 找不到素材包的模型或 Prefab：\n  " + spec.SourceModelPath + "\n  " + spec.SourcePrefabPath);
            return false;
        }
        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            report.AppendLine($"✗ 模型的 Rig 不是 Humanoid（目前是 {importer.animationType}）。已停止，請告訴 Claude。");
            return false;
        }
        Avatar avatar = null;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(spec.SourceModelPath))
        {
            if (asset is Avatar a) avatar = a;
        }
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
        {
            report.AppendLine("✗ Avatar 無效（骨架對應失敗）。已停止，請到模型的 Rig 分頁按 Configure 看紅色的骨頭，並告訴 Claude。");
            return false;
        }
        report.AppendLine("✓ 骨架：Humanoid，Avatar 有效");

        // 2. 組合：根物件 + Model（巢狀 Prefab）
        var root = new GameObject(spec.PrefabName);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
        model.name = "Model";
        model.transform.SetParent(root.transform, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        var animator = model.GetComponent<Animator>();
        if (animator == null)
        {
            report.AppendLine("✗ 素材包的 Prefab 上沒有 Animator。已停止。");
            Object.DestroyImmediate(root);
            return false;
        }
        animator.applyRootMotion = false; // 移動交給 PlayerController／NPC 腳本，不讓動畫自己移動角色
        animator.Rebind();

        // 3. 檢查重要骨頭有沒有對應到
        var missing = new List<string>();
        foreach (HumanBodyBones bone in new[]
                 {
                     HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head,
                     HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
                     HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                     HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
                     HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
                 })
        {
            if (animator.GetBoneTransform(bone) == null) missing.Add(bone.ToString());
        }
        if (missing.Count > 0)
        {
            report.AppendLine("✗ 這些重要骨頭沒有對應到：" + string.Join("、", missing) + "。已停止，請告訴 Claude。");
            Object.DestroyImmediate(root);
            return false;
        }
        var fingers = new List<string>();
        foreach (HumanBodyBones bone in new[]
                 {
                     HumanBodyBones.RightThumbProximal, HumanBodyBones.RightIndexProximal, HumanBodyBones.RightMiddleProximal,
                     HumanBodyBones.RightRingProximal, HumanBodyBones.RightLittleProximal,
                 })
        {
            if (animator.GetBoneTransform(bone) != null) fingers.Add(bone.ToString().Replace("Right", "").Replace("Proximal", ""));
        }
        report.AppendLine("✓ 頭、脊椎、手、腳都有對應；手指（右手）：" + (fingers.Count > 0 ? string.Join("、", fingers) : "沒有"));

        // 4. 量身高 → 等比例縮放 → 腳底對齊 Y = 0
        if (!MeasureY(root, out float minY, out float maxY) || maxY - minY < 0.01f)
        {
            report.AppendLine("✗ 量不到模型的大小（沒有可量的網格）。已停止。");
            Object.DestroyImmediate(root);
            return false;
        }
        float originalHeight = maxY - minY;
        float scale = spec.Height / originalHeight;
        model.transform.localScale = Vector3.one * scale;
        MeasureY(root, out minY, out _);
        model.transform.localPosition = new Vector3(0f, -minY, 0f);
        MeasureBounds(root, out Bounds bounds);

        Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
        Transform leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        Transform rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);

        result.Height = bounds.max.y - bounds.min.y;
        result.Scale = scale;
        result.HeadTop = bounds.max.y;
        result.EyeHeight = FindEyeHeight(root, head);
        result.Depth = bounds.size.z;
        result.TorsoHalfWidth = (leftArm != null && rightArm != null)
            ? Mathf.Abs(leftArm.position.x - rightArm.position.x) * 0.5f
            : 0f;
        result.RightHand = rightHand.name;
        result.LeftHand = leftHand.name;

        report.AppendLine($"✓ 大小：原始 {originalHeight:0.000} m → 縮放 {scale:0.000} 倍 → 身高 {result.Height:0.000} m，腳底 Y = {bounds.min.y:0.000}");
        report.AppendLine($"  眼睛高度約 {result.EyeHeight:0.00} m；前後厚度約 {result.Depth:0.00} m；兩肩骨頭的半寬約 {result.TorsoHalfWidth:0.00} m");
        report.AppendLine($"  手部骨頭（給道具綁手用）：右手 {result.RightHand}、左手 {result.LeftHand}");

        string controllerName = animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "（沒有）";
        string defaultState = "";
        if (animator.runtimeAnimatorController is AnimatorController ac && ac.layers.Length > 0 && ac.layers[0].stateMachine.defaultState != null)
        {
            defaultState = "，預設狀態 " + ac.layers[0].stateMachine.defaultState.name;
        }
        report.AppendLine($"  Animator：Root Motion 關閉；動畫控制器暫時用素材包的 {controllerName}{defaultState}（ANI01–05 完成後再換）");

        // 5. 存成 Prefab
        EnsureFolder(PrefabRoot + "/" + spec.FolderName);
        PrefabUtility.SaveAsPrefabAsset(root, spec.PrefabPath);
        Object.DestroyImmediate(root);
        report.AppendLine("✓ Prefab：" + spec.PrefabPath);
        return true;
    }

    /// <summary>P01 額外比對：現有 CharacterController 與鏡頭高度（只列出建議，不修改 Player.prefab）。</summary>
    private static void AppendPlayerChecks(StringBuilder report, Result r)
    {
        report.AppendLine();
        report.AppendLine("【和現有 Player.prefab 比對（這次不修改，給 ART01 參考）】");
        report.AppendLine($"・CharacterController 高 {PlayerControllerHeight} m、半徑 {PlayerControllerRadius} m、中心 Y = {PlayerControllerCenterY}；模型身高 {r.Height:0.00} m" +
                          $" → 頭頂上方多出 {PlayerControllerHeight - r.Height:0.00} m 的空間（矮門、天花板會比看起來的更早卡到）");
        report.AppendLine($"・半徑 {PlayerControllerRadius} m 比模型的前後厚度一半（{r.Depth * 0.5f:0.00} m）大，模型不會穿出碰撞體");
        report.AppendLine($"・第一人稱鏡頭在 Y = {PlayerCameraPivotY}，模型眼睛約 {r.EyeHeight:0.00} m、頭頂 {r.HeadTop:0.00} m" +
                          $" → 鏡頭{(PlayerCameraPivotY > r.EyeHeight ? "比眼睛高 " + (PlayerCameraPivotY - r.EyeHeight).ToString("0.00") + " m" : "在眼睛附近")}，" +
                          "在頭的裡面；第一人稱時 _bodyRenderers 會隱藏模型，所以看不到自己的頭。但 ART01 一定要把模型的所有 Renderer 都放進 _bodyRenderers");
        report.AppendLine("・ART01 建議值：CharacterController 高 " + (Mathf.Ceil((r.Height + 0.05f) * 20f) / 20f).ToString("0.00") +
                          "、中心 Y = 高的一半、半徑可維持 0.4（或縮到 0.3～0.35）；CameraPivot Y 約 " + r.EyeHeight.ToString("0.00") +
                          "（眼睛高度）；第三人稱距離、高度偏移可維持 4／0.3，實際看過再調");
    }

    // ─────────────────────────── 量測 ───────────────────────────

    /// <summary>收集 root 底下所有網格的世界座標頂點（SkinnedMeshRenderer 用目前骨架姿勢烘焙）。</summary>
    private static List<Vector3> CollectWorldVertices(GameObject root)
    {
        var points = new List<Vector3>();
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (smr.sharedMesh == null) continue;
            var baked = new Mesh();
            smr.BakeMesh(baked, true); // 已套用縮放；位置、旋轉另外套
            Transform t = smr.transform;
            foreach (Vector3 v in baked.vertices) points.Add(t.position + t.rotation * v);
            Object.DestroyImmediate(baked);
        }
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            foreach (Vector3 v in mf.sharedMesh.vertices) points.Add(mf.transform.TransformPoint(v));
        }
        return points;
    }

    private static bool MeasureY(GameObject root, out float minY, out float maxY)
    {
        minY = float.MaxValue;
        maxY = float.MinValue;
        foreach (Vector3 p in CollectWorldVertices(root))
        {
            minY = Mathf.Min(minY, p.y);
            maxY = Mathf.Max(maxY, p.y);
        }
        return minY <= maxY;
    }

    private static void MeasureBounds(GameObject root, out Bounds bounds)
    {
        List<Vector3> points = CollectWorldVertices(root);
        bounds = new Bounds(points[0], Vector3.zero);
        foreach (Vector3 p in points) bounds.Encapsulate(p);
    }

    /// <summary>眼睛高度：名稱含「Eye」（不含 Eyebrow）的網格中心平均；找不到就用頭骨位置。</summary>
    private static float FindEyeHeight(GameObject root, Transform head)
    {
        float sum = 0f;
        int count = 0;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            string n = mf.name;
            if (mf.sharedMesh == null || !n.Contains("Eye") || n.Contains("Eyebrow")) continue;
            sum += mf.transform.TransformPoint(mf.sharedMesh.bounds.center).y;
            count++;
        }
        if (count > 0) return sum / count;
        return head != null ? head.position.y : 0f;
    }

    // ─────────────────────────── 共用小工具 ───────────────────────────

    private static bool ConfirmOverwrite(CharacterSpec[] specs)
    {
        var existing = new List<string>();
        foreach (CharacterSpec s in specs)
        {
            if (File.Exists(s.PrefabPath)) existing.Add(s.PrefabName);
        }
        if (existing.Count == 0) return true;
        return EditorUtility.DisplayDialog("建立角色外觀",
            "這些 Prefab 已經存在：\n" + string.Join("\n", existing) + "\n\n要重新產生嗎？\n" +
            "・Prefab 的 GUID 不變，已經用到它的地方不會斷掉\n" +
            "・你在 Prefab 裡手動加的東西會被覆蓋",
            "重新產生", "取消");
    }

    private static void PlaceProp(string prefabName, Vector3 position)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ItemPrefabFolder + "/" + prefabName + ".prefab");
        if (prefab == null) return;
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.transform.position = position;
    }

    private static void ShowReport(string title, string text)
    {
        Debug.Log("[" + title + "]\n" + text);
        EditorUtility.DisplayDialog(title, text + "\n（完整內容也印在 Console，可以複製貼給 Claude）", "好");
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}

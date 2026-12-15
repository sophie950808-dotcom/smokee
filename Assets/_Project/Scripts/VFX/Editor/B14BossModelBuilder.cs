using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// B14 卡通 LowPoly 肌肉大煙怪 BOSS 3D 模型建置工具：
/// 照定稿圖打造：
/// - 乾淨俐落的卡通 LowPoly 多面體身軀（米白菸身＋焦糖棕濾嘴＋金邊環）
/// - 尖刺深灰菸灰皇冠＋橘紅發光燃燒環＋頭頂 6 顆旋轉飄升低多邊形煙球
/// - 粗壯 LowPoly 肌肉雙臂＋舉起大拳頭威嚇姿勢
/// - 深紫高領幾何魔王披風（雙面網格、隨風微飄）
/// - 橘黃發光怒眼＋粗黑 V 字怒眉＋上下四顆尖牙大咧嘴
/// - 下半身 3 層旋轉灰煙漩渦尾（取代雙腳，懸浮感十足）
/// 並安全套用到 Assets/_Project/Prefabs/Boss/BossVisual.prefab（完全不動組員 A 的 Boss.prefab 戰鬥邏輯）。
/// </summary>
public static class B14BossModelBuilder
{
    private const string ModelFolder = "Assets/_Project/Models/Boss";
    private const string VisualModelPrefabPath = ModelFolder + "/BossVisual_LowPoly.prefab";
    private const string TargetBossVisualPath = "Assets/_Project/Prefabs/Boss/BossVisual.prefab";

    [MenuItem("Smokee/B - 模型與特效/B14：建立卡通 LowPoly 肌肉大煙怪 BOSS 並套用到 BossVisual")]
    public static void BuildAndApplyBossModel()
    {
        EnsureFolder(ModelFolder);

        // 1. 建立 LowPoly 平面著色網格資源
        Mesh cylMesh = CreateOrReplaceAsset(BuildFacetedCylinder(12, 0.5f, 1f), ModelFolder + "/Mesh_Boss_Cylinder.asset");
        Mesh icoMesh = CreateOrReplaceAsset(BuildFacetedIcosahedron(0.5f, 1), ModelFolder + "/Mesh_Boss_IcoSphere.asset");
        Mesh crownMesh = CreateOrReplaceAsset(BuildAshCrown(8, 0.54f, 0.42f, 0.62f), ModelFolder + "/Mesh_Boss_Crown.asset");
        Mesh capeMesh = CreateOrReplaceAsset(BuildDoubleSidedCape(), ModelFolder + "/Mesh_Boss_Cape.asset");
        Mesh collarMesh = CreateOrReplaceAsset(BuildDoubleSidedCollar(), ModelFolder + "/Mesh_Boss_Collar.asset");
        Mesh vortexRingMesh = CreateOrReplaceAsset(BuildFacetedTorus(12, 6, 0.46f, 0.13f), ModelFolder + "/Mesh_Boss_VortexRing.asset");
        Mesh boxMesh = CreateOrReplaceAsset(BuildCleanBox(), ModelFolder + "/Mesh_Boss_Box.asset");

        // 2. 建立乾淨柔和的 URP LowPoly 材質
        Material matPaper = CreateOrUpdateLitMat(ModelFolder + "/Mat_Boss_Paper.mat", new Color(0.95f, 0.93f, 0.87f));
        Material matFilter = CreateOrUpdateLitMat(ModelFolder + "/Mat_Boss_Filter.mat", new Color(0.83f, 0.55f, 0.27f));
        Material matGold = CreateOrUpdateLitMat(ModelFolder + "/Mat_Boss_Gold.mat", new Color(0.90f, 0.72f, 0.20f), smoothness: 0.45f, metallic: 0.35f);
        Material matCrown = CreateOrUpdateLitMat(ModelFolder + "/Mat_Boss_Crown.mat", new Color(0.32f, 0.34f, 0.38f));
        Material matEmber = CreateOrUpdateLitMat(ModelFolder + "/Mat_Boss_Ember.mat", new Color(1.0f, 0.50f, 0.10f), emission: new Color(1.0f, 0.42f, 0.06f) * 1.5f);
        Material matCape = CreateOrUpdateLitMat(ModelFolder + "/Mat_Boss_Cape.mat", new Color(0.28f, 0.21f, 0.38f));
        Material matArm = CreateOrUpdateLitMat(ModelFolder + "/Mat_Boss_Arm.mat", new Color(0.26f, 0.28f, 0.31f));
        Material matEyeGlow = CreateOrUpdateLitMat(ModelFolder + "/Mat_Boss_EyeGlow.mat", new Color(1.0f, 0.65f, 0.12f), emission: new Color(1.0f, 0.48f, 0.08f) * 1.6f);
        Material matEyeRim = CreateOrUpdateLitMat(ModelFolder + "/Mat_Boss_EyeRim.mat", new Color(0.75f, 0.24f, 0.08f));
        Material matDark = CreateOrUpdateLitMat(ModelFolder + "/Mat_Boss_Dark.mat", new Color(0.11f, 0.12f, 0.14f));
        Material matWhite = CreateOrUpdateLitMat(ModelFolder + "/Mat_Boss_White.mat", new Color(0.98f, 0.98f, 0.98f));
        Material matSmoke = CreateOrUpdateLitMat(ModelFolder + "/Mat_Boss_Smoke.mat", new Color(0.76f, 0.78f, 0.81f));

        AssetDatabase.SaveAssets();

        // 3. 組裝獨立的 BossVisual_LowPoly.prefab（總高約 4.2m，底部漩渦尾在 y = 0.05）
        GameObject root = new GameObject("BossVisual_LowPoly");
        try
        {
            BuildBossHierarchy(root.transform, cylMesh, icoMesh, crownMesh, capeMesh, collarMesh, vortexRingMesh, boxMesh,
                matPaper, matFilter, matGold, matCrown, matEmber, matCape, matArm, matEyeGlow, matEyeRim, matDark, matWhite, matSmoke);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, VisualModelPrefabPath);
            if (saved == null)
            {
                EditorUtility.DisplayDialog("B14 建置失敗", "無法儲存 " + VisualModelPrefabPath, "確定");
                return;
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        // 4. 安全套用到 Assets/_Project/Prefabs/Boss/BossVisual.prefab
        ApplyToBossVisualPrefab();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string msg =
            "✔ 已建立卡通 LowPoly 肌肉大煙怪 BOSS 模型與材質：\n" + VisualModelPrefabPath + "\n\n" +
            "✔ 已自動套用到 BossVisual.prefab 並接好 BossVisualAnimator！\n\n" +
            "【包含特色】\n" +
            "• 乾淨卡通 LowPoly 畫風，與人物包、小菸怪 100% 融合\n" +
            "• 粗壯多面體肌肉雙臂＋舉拳威嚇姿勢、深紫高領幾何魔王披風\n" +
            "• 尖刺深灰菸灰皇冠＋橘紅發光環＋頭頂 6 顆螺旋飄升煙球\n" +
            "• 橘黃發光怒眼＋粗黑 V 字眉＋上下四顆尖牙大咧嘴\n" +
            "• 下半身 3 層旋轉灰煙漩渦尾（空中／地面自動變速旋轉）\n\n" +
            "直接點開 BossVisual.prefab 就能 360 度欣賞，按 Play 進第三階段看它飛起來超帥！";

        Debug.Log("[B14] " + msg);
        EditorUtility.DisplayDialog("B14 大煙怪 BOSS 建置完成", msg, "太棒了，去看看！");
    }

    private static void BuildBossHierarchy(
        Transform root,
        Mesh cylMesh, Mesh icoMesh, Mesh crownMesh, Mesh capeMesh, Mesh collarMesh, Mesh vortexRingMesh, Mesh boxMesh,
        Material matPaper, Material matFilter, Material matGold, Material matCrown, Material matEmber,
        Material matCape, Material matArm, Material matEyeGlow, Material matEyeRim, Material matDark, Material matWhite, Material matSmoke)
    {
        // 身體主幹（從 y = 1.05 到 y = 3.55，總寬約 1.45m，厚實霸氣）
        // 1. 焦糖棕濾嘴（底部）
        CreatePart("BossFilter", root, cylMesh, matFilter,
            new Vector3(0f, 1.38f, 0f), Quaternion.identity, new Vector3(1.46f, 0.66f, 1.46f));

        // 2. 金色環帶
        CreatePart("BossGoldBand", root, cylMesh, matGold,
            new Vector3(0f, 1.75f, 0f), Quaternion.identity, new Vector3(1.50f, 0.10f, 1.50f));

        // 3. 米白菸紙主身軀
        CreatePart("BossPaperBody", root, cylMesh, matPaper,
            new Vector3(0f, 2.52f, 0f), Quaternion.identity, new Vector3(1.46f, 1.46f, 1.46f));

        // 4. 橘紅發光燃燒環
        CreatePart("BossEmberRing", root, cylMesh, matEmber,
            new Vector3(0f, 3.33f, 0f), Quaternion.identity, new Vector3(1.49f, 0.22f, 1.49f));

        // 5. 尖刺深灰菸灰皇冠
        CreatePart("BossAshCrown", root, crownMesh, matCrown,
            new Vector3(0f, 3.44f, 0f), Quaternion.identity, new Vector3(1.48f, 1.05f, 1.48f));

        // 6. 頭頂 6 顆低多邊形浮動濃煙球
        GameObject puffsRoot = new GameObject("SmokePuffsRoot");
        puffsRoot.transform.SetParent(root, false);
        puffsRoot.transform.localPosition = new Vector3(0f, 4.05f, 0f);
        for (int i = 0; i < 6; i++)
        {
            CreatePart("BossSmokePuff_" + i, puffsRoot.transform, icoMesh, matSmoke,
                new Vector3(Mathf.Cos(i) * 0.3f, 0.2f * i, Mathf.Sin(i) * 0.3f), Quaternion.identity, Vector3.one * 0.32f);
        }

        // 7. 兇猛卡通大魔王五官（面向 +Z 前方）
        GameObject faceRoot = new GameObject("FaceRoot");
        faceRoot.transform.SetParent(root, false);
        faceRoot.transform.localPosition = new Vector3(0f, 2.58f, 0.70f);

        // 橘黃發光怒眼（帶深橘外框）
        BuildBossEye(faceRoot.transform, "L", -0.27f, icoMesh, matEyeGlow, matEyeRim, isLeft: true);
        BuildBossEye(faceRoot.transform, "R", 0.27f, icoMesh, matEyeGlow, matEyeRim, isLeft: false);

        // 粗黑 V 字大濃眉
        CreatePart("Brow_L", faceRoot.transform, boxMesh, matDark,
            new Vector3(-0.27f, 0.24f, 0.11f), Quaternion.Euler(0f, -15f, -26f), new Vector3(0.42f, 0.115f, 0.11f));
        CreatePart("Brow_R", faceRoot.transform, boxMesh, matDark,
            new Vector3(0.27f, 0.24f, 0.11f), Quaternion.Euler(0f, 15f, 26f), new Vector3(0.42f, 0.115f, 0.11f));

        // 邪惡大咧嘴＋上下牙齒＋4 顆白色卡通尖牙
        GameObject mouthRoot = new GameObject("BossMouth");
        mouthRoot.transform.SetParent(faceRoot.transform, false);
        mouthRoot.transform.localPosition = new Vector3(0f, -0.32f, 0.03f);

        CreatePart("MouthCavity", mouthRoot.transform, boxMesh, matDark,
            Vector3.zero, Quaternion.identity, new Vector3(0.76f, 0.36f, 0.10f));
        CreatePart("MouthCorner_L", mouthRoot.transform, boxMesh, matDark,
            new Vector3(-0.39f, 0.08f, -0.02f), Quaternion.Euler(0f, -18f, -32f), new Vector3(0.20f, 0.22f, 0.09f));
        CreatePart("MouthCorner_R", mouthRoot.transform, boxMesh, matDark,
            new Vector3(0.39f, 0.08f, -0.02f), Quaternion.Euler(0f, 18f, 32f), new Vector3(0.20f, 0.22f, 0.09f));

        // 上排平牙＋兩顆上尖牙
        CreatePart("UpperTeethBar", mouthRoot.transform, boxMesh, matWhite,
            new Vector3(0f, 0.135f, 0.045f), Quaternion.identity, new Vector3(0.54f, 0.075f, 0.04f));
        CreatePart("UpperFang_L", mouthRoot.transform, boxMesh, matWhite,
            new Vector3(-0.24f, 0.065f, 0.05f), Quaternion.Euler(0f, 0f, -14f), new Vector3(0.085f, 0.145f, 0.045f));
        CreatePart("UpperFang_R", mouthRoot.transform, boxMesh, matWhite,
            new Vector3(0.24f, 0.065f, 0.05f), Quaternion.Euler(0f, 0f, 14f), new Vector3(0.085f, 0.145f, 0.045f));

        // 下排平牙＋兩顆下尖牙
        CreatePart("LowerTeethBar", mouthRoot.transform, boxMesh, matWhite,
            new Vector3(0f, -0.135f, 0.045f), Quaternion.identity, new Vector3(0.46f, 0.07f, 0.04f));
        CreatePart("LowerFang_L", mouthRoot.transform, boxMesh, matWhite,
            new Vector3(-0.18f, -0.075f, 0.05f), Quaternion.Euler(0f, 0f, 14f), new Vector3(0.075f, 0.12f, 0.045f));
        CreatePart("LowerFang_R", mouthRoot.transform, boxMesh, matWhite,
            new Vector3(0.18f, -0.075f, 0.05f), Quaternion.Euler(0f, 0f, -14f), new Vector3(0.075f, 0.12f, 0.045f));

        // 8. 粗壯 LowPoly 肌肉雙臂＋舉起大拳頭威嚇姿勢
        BuildMuscularArm(root, "L", -0.76f, icoMesh, cylMesh, matArm, isLeft: true);
        BuildMuscularArm(root, "R", 0.76f, icoMesh, cylMesh, matArm, isLeft: false);

        // 9. 深紫高領幾何魔王披風（立領固定在肩頸後方，披風本體掛在 CapePivot 可隨風擺動）
        CreatePart("BossCollar", root, collarMesh, matCape,
            new Vector3(0f, 2.58f, -0.10f), Quaternion.identity, Vector3.one);

        GameObject capePivot = new GameObject("CapePivot");
        capePivot.transform.SetParent(root, false);
        capePivot.transform.localPosition = new Vector3(0f, 2.70f, -0.62f);
        CreatePart("BossCape", capePivot.transform, capeMesh, matCape,
            Vector3.zero, Quaternion.identity, Vector3.one);

        // 10. 下半身 3 層旋轉灰煙漩渦尾（從 y = 0.92 漸縮到 y = 0.08）
        GameObject vortexRoot = new GameObject("VortexTailRoot");
        vortexRoot.transform.SetParent(root, false);
        vortexRoot.transform.localPosition = new Vector3(0f, 0.96f, 0f);

        CreatePart("VortexRing_0", vortexRoot.transform, vortexRingMesh, matSmoke,
            new Vector3(0f, -0.10f, 0f), Quaternion.Euler(6f, 0f, 4f), new Vector3(1.18f, 0.85f, 1.18f));
        CreatePart("VortexRing_1", vortexRoot.transform, vortexRingMesh, matSmoke,
            new Vector3(0.04f, -0.40f, 0f), Quaternion.Euler(-5f, 45f, -6f), new Vector3(0.84f, 0.80f, 0.84f));
        CreatePart("VortexRing_2", vortexRoot.transform, vortexRingMesh, matSmoke,
            new Vector3(-0.03f, -0.66f, 0f), Quaternion.Euler(8f, 90f, 5f), new Vector3(0.52f, 0.72f, 0.52f));
        CreatePart("VortexTip", vortexRoot.transform, icoMesh, matSmoke,
            new Vector3(0f, -0.86f, 0f), Quaternion.identity, new Vector3(0.24f, 0.30f, 0.24f));
    }

    private static void BuildBossEye(Transform faceRoot, string side, float x, Mesh icoMesh,
        Material matGlow, Material matRim, bool isLeft)
    {
        GameObject eyeGroup = new GameObject("EyeGroup_" + side);
        eyeGroup.transform.SetParent(faceRoot, false);
        eyeGroup.transform.localPosition = new Vector3(x, 0.04f, 0.02f);
        float zTilt = isLeft ? -16f : 16f;
        eyeGroup.transform.localRotation = Quaternion.Euler(0f, isLeft ? -12f : 12f, zTilt);

        // 深橘外框
        CreatePart("EyeRim_" + side, eyeGroup.transform, icoMesh, matRim,
            Vector3.zero, Quaternion.identity, new Vector3(0.35f, 0.25f, 0.16f));
        // 發光橘黃眼核（BossVisualAnimator 會自動抓取 BossEyeGlow_L / R 切換狀態顏色）
        CreatePart("BossEyeGlow_" + side, eyeGroup.transform, icoMesh, matGlow,
            new Vector3(0f, 0f, 0.045f), Quaternion.identity, new Vector3(0.26f, 0.17f, 0.12f));
    }

    private static void BuildMuscularArm(Transform root, string side, float x, Mesh icoMesh, Mesh cylMesh, Material matArm, bool isLeft)
    {
        float dir = isLeft ? -1f : 1f;
        GameObject pivot = new GameObject("ArmPivot_" + side);
        pivot.transform.SetParent(root, false);
        pivot.transform.localPosition = new Vector3(x, 2.38f, 0.02f);

        // 寬大三角肌肩膀
        CreatePart("Shoulder", pivot.transform, icoMesh, matArm,
            new Vector3(dir * 0.14f, 0.04f, 0f), Quaternion.identity, new Vector3(0.46f, 0.42f, 0.44f));

        // 粗壯上臂二頭肌（斜往外下伸出）
        CreatePart("UpperArm", pivot.transform, icoMesh, matArm,
            new Vector3(dir * 0.44f, -0.14f, 0.04f), Quaternion.Euler(0f, 0f, dir * -26f), new Vector3(0.56f, 0.36f, 0.38f));

        // 彎起的前臂（舉拳威嚇姿勢）
        CreatePart("ForeArm", pivot.transform, cylMesh, matArm,
            new Vector3(dir * 0.72f, 0.08f, 0.12f), Quaternion.Euler(14f, 0f, dir * 24f), new Vector3(0.32f, 0.56f, 0.32f));

        // 大多面體緊握拳頭
        CreatePart("Fist", pivot.transform, icoMesh, matArm,
            new Vector3(dir * 0.84f, 0.40f, 0.18f), Quaternion.Euler(0f, dir * -15f, dir * 18f), new Vector3(0.44f, 0.42f, 0.44f));
    }

    private static GameObject CreatePart(string name, Transform parent, Mesh mesh, Material mat,
        Vector3 localPos, Quaternion localRot, Vector3 localScale)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private static void ApplyToBossVisualPrefab()
    {
        GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VisualModelPrefabPath);
        if (modelPrefab == null) return;

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(TargetBossVisualPath);
        if (prefabRoot == null) return;

        try
        {
            // 刪除舊的 Placeholder_Capsule 與舊的 BossVisual_LowPoly
            Transform placeholder = prefabRoot.transform.Find("Placeholder_Capsule");
            if (placeholder != null) Object.DestroyImmediate(placeholder.gameObject);

            Transform oldModel = prefabRoot.transform.Find("BossVisual_LowPoly");
            if (oldModel != null) Object.DestroyImmediate(oldModel.gameObject);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, prefabRoot.transform);
            inst.name = "BossVisual_LowPoly";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            // 確保 BossVisualAnimator 存在並關閉重複的內建簡易雙眼
            BossVisualAnimator anim = prefabRoot.GetComponent<BossVisualAnimator>();
            if (anim == null) anim = prefabRoot.AddComponent<BossVisualAnimator>();
            SerializedObject so = new SerializedObject(anim);
            SerializedProperty eyesProp = so.FindProperty("_useBuiltInEyes");
            if (eyesProp != null) eyesProp.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, TargetBossVisualPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    // ==================== 程式化 LowPoly 網格產生器 ====================

    private static Mesh BuildFacetedCylinder(int sides, float radius, float height)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        float halfH = height * 0.5f;

        for (int i = 0; i < sides; i++)
        {
            float a0 = (float)i / sides * Mathf.PI * 2f;
            float a1 = (float)(i + 1) / sides * Mathf.PI * 2f;
            Vector3 b0 = new Vector3(Mathf.Cos(a0) * radius, -halfH, Mathf.Sin(a0) * radius);
            Vector3 b1 = new Vector3(Mathf.Cos(a1) * radius, -halfH, Mathf.Sin(a1) * radius);
            Vector3 t0 = new Vector3(Mathf.Cos(a0) * radius, halfH, Mathf.Sin(a0) * radius);
            Vector3 t1 = new Vector3(Mathf.Cos(a1) * radius, halfH, Mathf.Sin(a1) * radius);

            AddQuad(verts, uvs, tris, b0, t0, t1, b1);
            AddTri(verts, uvs, tris, new Vector3(0f, halfH, 0f), t1, t0);
            AddTri(verts, uvs, tris, new Vector3(0f, -halfH, 0f), b0, b1);
        }
        return FinalizeMesh("LP_Boss_Cylinder", verts, uvs, tris);
    }

    private static Mesh BuildAshCrown(int spikes, float radius, float baseH, float spikeH)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        float innerR = radius * 0.80f;
        int totalSegs = spikes * 2;

        for (int i = 0; i < totalSegs; i++)
        {
            float a0 = (float)i / totalSegs * Mathf.PI * 2f;
            float a1 = (float)(i + 1) / totalSegs * Mathf.PI * 2f;
            float h0 = (i % 2 == 0) ? spikeH : baseH;
            float h1 = ((i + 1) % 2 == 0) ? spikeH : baseH;

            Vector3 ob0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
            Vector3 ob1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
            Vector3 ot0 = new Vector3(Mathf.Cos(a0) * (radius * 1.06f), h0, Mathf.Sin(a0) * (radius * 1.06f));
            Vector3 ot1 = new Vector3(Mathf.Cos(a1) * (radius * 1.06f), h1, Mathf.Sin(a1) * (radius * 1.06f));

            Vector3 ib0 = new Vector3(Mathf.Cos(a0) * innerR, 0.12f, Mathf.Sin(a0) * innerR);
            Vector3 ib1 = new Vector3(Mathf.Cos(a1) * innerR, 0.12f, Mathf.Sin(a1) * innerR);

            // 外牆＋內牆＋頂部封口（形成立體有厚度的皇冠）
            AddQuad(verts, uvs, tris, ob0, ot0, ot1, ob1);
            AddQuad(verts, uvs, tris, ib1, ot1, ot0, ib0);
            AddTri(verts, uvs, tris, new Vector3(0f, 0.18f, 0f), ib1, ib0);
        }
        return FinalizeMesh("LP_Boss_Crown", verts, uvs, tris);
    }

    private static Mesh BuildDoubleSidedCape()
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        // 3 層寬度往下張開的幾何魔王披風
        Vector3[,] grid =
        {
            { new Vector3(-0.78f,  0.00f,  0.22f), new Vector3(-0.36f,  0.02f,  0.02f), new Vector3(0.36f,  0.02f,  0.02f), new Vector3(0.78f,  0.00f,  0.22f) },
            { new Vector3(-1.18f, -0.82f, -0.02f), new Vector3(-0.46f, -0.82f, -0.18f), new Vector3(0.46f, -0.82f, -0.18f), new Vector3(1.18f, -0.82f, -0.02f) },
            { new Vector3(-1.52f, -1.78f, -0.22f), new Vector3(-0.56f, -1.62f, -0.42f), new Vector3(0.56f, -1.62f, -0.42f), new Vector3(1.52f, -1.78f, -0.22f) }
        };

        for (int r = 0; r < 2; r++)
        {
            for (int c = 0; c < 3; c++)
            {
                Vector3 a = grid[r, c];
                Vector3 b = grid[r + 1, c];
                Vector3 d = grid[r + 1, c + 1];
                Vector3 e = grid[r, c + 1];
                // 雙面（正面與背面都畫，任何角度都不會透明消失）
                AddQuad(verts, uvs, tris, a, b, d, e);
                AddQuad(verts, uvs, tris, e, d, b, a);
            }
        }
        return FinalizeMesh("LP_Boss_Cape", verts, uvs, tris);
    }

    private static Mesh BuildDoubleSidedCollar()
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        // 環繞背後並往兩側斜上張開的高領
        int segs = 6;
        float startDeg = 195f;
        float endDeg = 345f;
        for (int i = 0; i < segs; i++)
        {
            float t0 = (float)i / segs;
            float t1 = (float)(i + 1) / segs;
            float a0 = Mathf.Lerp(startDeg, endDeg, t0) * Mathf.Deg2Rad;
            float a1 = Mathf.Lerp(startDeg, endDeg, t1) * Mathf.Deg2Rad;

            float h0 = 0.42f + 0.24f * Mathf.Abs(t0 - 0.5f) * 2f;
            float h1 = 0.42f + 0.24f * Mathf.Abs(t1 - 0.5f) * 2f;

            Vector3 b0 = new Vector3(Mathf.Cos(a0) * 0.78f, 0f, Mathf.Sin(a0) * 0.78f);
            Vector3 b1 = new Vector3(Mathf.Cos(a1) * 0.78f, 0f, Mathf.Sin(a1) * 0.78f);
            Vector3 u0 = new Vector3(Mathf.Cos(a0) * 1.28f, h0, Mathf.Sin(a0) * 1.15f);
            Vector3 u1 = new Vector3(Mathf.Cos(a1) * 1.28f, h1, Mathf.Sin(a1) * 1.15f);

            AddQuad(verts, uvs, tris, b0, u0, u1, b1);
            AddQuad(verts, uvs, tris, b1, u1, u0, b0);
        }
        return FinalizeMesh("LP_Boss_Collar", verts, uvs, tris);
    }

    private static Mesh BuildFacetedTorus(int majorSegs, int minorSegs, float majorR, float minorR)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        Vector3 TorusPoint(int i, int j)
        {
            float u = (float)i / majorSegs * Mathf.PI * 2f;
            float v = (float)j / minorSegs * Mathf.PI * 2f;
            float r = majorR + minorR * Mathf.Cos(v);
            float spiralY = Mathf.Sin(u) * 0.045f; // 微微傾斜像旋風
            return new Vector3(Mathf.Cos(u) * r, minorR * Mathf.Sin(v) + spiralY, Mathf.Sin(u) * r);
        }

        for (int i = 0; i < majorSegs; i++)
        {
            for (int j = 0; j < minorSegs; j++)
            {
                Vector3 p00 = TorusPoint(i, j);
                Vector3 p10 = TorusPoint(i + 1, j);
                Vector3 p11 = TorusPoint(i + 1, j + 1);
                Vector3 p01 = TorusPoint(i, j + 1);
                AddQuad(verts, uvs, tris, p00, p01, p11, p10);
            }
        }
        return FinalizeMesh("LP_Boss_VortexRing", verts, uvs, tris);
    }

    private static Mesh BuildFacetedIcosahedron(float radius, int subdivisions)
    {
        float phi = (1f + Mathf.Sqrt(5f)) * 0.5f;
        var baseVerts = new List<Vector3>
        {
            new Vector3(-1,  phi, 0), new Vector3( 1,  phi, 0), new Vector3(-1, -phi, 0), new Vector3( 1, -phi, 0),
            new Vector3( 0, -1,  phi), new Vector3( 0,  1,  phi), new Vector3( 0, -1, -phi), new Vector3( 0,  1, -phi),
            new Vector3( phi, 0, -1), new Vector3( phi, 0,  1), new Vector3(-phi, 0, -1), new Vector3(-phi, 0,  1)
        };
        for (int i = 0; i < baseVerts.Count; i++) baseVerts[i] = baseVerts[i].normalized;

        var faces = new List<Vector3Int>
        {
            new Vector3Int(0,11,5), new Vector3Int(0,5,1), new Vector3Int(0,1,7), new Vector3Int(0,7,10), new Vector3Int(0,10,11),
            new Vector3Int(1,5,9), new Vector3Int(5,11,4), new Vector3Int(11,10,2), new Vector3Int(10,7,6), new Vector3Int(7,1,8),
            new Vector3Int(3,9,4), new Vector3Int(3,4,2), new Vector3Int(3,2,6), new Vector3Int(3,6,8), new Vector3Int(3,8,9),
            new Vector3Int(4,9,5), new Vector3Int(2,4,11), new Vector3Int(6,2,10), new Vector3Int(8,6,7), new Vector3Int(9,8,1)
        };

        for (int s = 0; s < subdivisions; s++)
        {
            var nextFaces = new List<Vector3Int>();
            var midCache = new Dictionary<long, int>();
            int GetMid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
                if (midCache.TryGetValue(key, out int m)) return m;
                Vector3 v = ((baseVerts[a] + baseVerts[b]) * 0.5f).normalized;
                m = baseVerts.Count;
                baseVerts.Add(v);
                midCache[key] = m;
                return m;
            }

            foreach (var f in faces)
            {
                int a = GetMid(f.x, f.y);
                int b = GetMid(f.y, f.z);
                int c = GetMid(f.z, f.x);
                nextFaces.Add(new Vector3Int(f.x, a, c));
                nextFaces.Add(new Vector3Int(f.y, b, a));
                nextFaces.Add(new Vector3Int(f.z, c, b));
                nextFaces.Add(new Vector3Int(a, b, c));
            }
            faces = nextFaces;
        }

        var verts = new List<Vector3>(faces.Count * 3);
        var uvs = new List<Vector2>(faces.Count * 3);
        var tris = new List<int>(faces.Count * 3);
        foreach (var f in faces)
        {
            AddTri(verts, uvs, tris, baseVerts[f.x] * radius, baseVerts[f.y] * radius, baseVerts[f.z] * radius);
        }
        return FinalizeMesh("LP_Boss_IcoSphere", verts, uvs, tris);
    }

    private static Mesh BuildCleanBox()
    {
        GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Mesh copy = Object.Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh);
        copy.name = "LP_Boss_Box";
        copy.hideFlags = HideFlags.None;
        Object.DestroyImmediate(tmp);
        return copy;
    }

    private static void AddQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int idx = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
        uvs.Add(Vector2.zero); uvs.Add(Vector2.up); uvs.Add(Vector2.one); uvs.Add(Vector2.right);
        tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
    }

    private static void AddTri(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3 a, Vector3 b, Vector3 c)
    {
        int idx = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c);
        uvs.Add(Vector2.zero); uvs.Add(Vector2.up); uvs.Add(Vector2.right);
        tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
    }

    private static Mesh FinalizeMesh(string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
    {
        Mesh m = new Mesh { name = name, hideFlags = HideFlags.None };
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Material CreateOrUpdateLitMat(string path, Color baseColor, float smoothness = 0.14f, float metallic = 0f, Color? emission = null)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(s);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (emission.HasValue && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static T CreateOrReplaceAsset<T>(T asset, string path) where T : Object
    {
        T existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(asset, path);
        return AssetDatabase.LoadAssetAtPath<T>(path);
    }

    private static void EnsureFolder(string folderPath)
    {
        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}

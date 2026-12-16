using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// M01 壞壞 LowPoly 小菸怪 3D 模型建置工具：
/// 1. 產生真正的平面著色（Flat-Shaded）LowPoly 網格（.asset）、濾嘴點點貼圖（.png）、URP 材質（.mat）存放在 Assets/_Project/Models/SmokeMonster/。
/// 2. 組裝具備獨立四肢與壞壞表情（斜壓 V 字怒眉、半瞇壞眼皮、歪笑嘴＋小尖牙、橘紅發光燃燒線、頭頂 4 顆低多邊形煙球）的 SmokeMonsterVisual_LowPoly.prefab。
/// 3. 安全套用到 Assets/_Project/Prefabs/SmokeMonster_Small.prefab（保留原本所有戰鬥與遊走腳本、碰撞體與煙霧粒子）。
/// </summary>
public static class M01SmokeMonsterBuilder
{
    private const string ModelFolder = "Assets/_Project/Models/SmokeMonster";
    private const string VisualPrefabPath = ModelFolder + "/SmokeMonsterVisual_LowPoly.prefab";
    private const string SmallMonsterPrefabPath = "Assets/_Project/Prefabs/SmokeMonster_Small.prefab";

    [MenuItem("Smokee/B - 模型與特效/M01：建立壞壞 LowPoly 小菸怪並套用到 SmokeMonster_Small")]
    public static void BuildAndApplySmokeMonster()
    {
        EnsureFolder(ModelFolder);

        // 1. 建立並儲存 LowPoly 平面著色 Mesh 資源
        Mesh cylMesh = CreateOrReplaceAsset(BuildFacetedCylinder(12, 0.5f, 1f), ModelFolder + "/Mesh_LP_Cylinder.asset");
        Mesh icoMesh = CreateOrReplaceAsset(BuildFacetedIcosahedron(0.5f, 1), ModelFolder + "/Mesh_LP_IcoSphere.asset");
        Mesh ashMesh = CreateOrReplaceAsset(BuildIrregularAshCap(12, 0.51f, 0.24f), ModelFolder + "/Mesh_LP_AshCap.asset");
        Mesh emberMesh = CreateOrReplaceAsset(BuildWavyEmberRing(12, 0.515f, 0.11f), ModelFolder + "/Mesh_LP_EmberRing.asset");
        Mesh boxMesh = CreateOrReplaceAsset(BuildFacetedBox(), ModelFolder + "/Mesh_LP_Box.asset");

        // 2. 建立濾嘴點點貼圖與 URP 材質
        Texture2D filterTex = CreateSpeckledFilterTexture(ModelFolder + "/Tex_CigaretteFilter.png");
        Material matPaper = CreateOrUpdateLitMaterial(ModelFolder + "/Mat_Cig_Paper.mat", new Color(0.95f, 0.93f, 0.87f));
        Material matFilter = CreateOrUpdateLitMaterial(ModelFolder + "/Mat_Cig_Filter.mat", Color.white, filterTex);
        Material matAsh = CreateOrUpdateLitMaterial(ModelFolder + "/Mat_Cig_Ash.mat", new Color(0.32f, 0.34f, 0.37f));
        Material matEmber = CreateOrUpdateLitMaterial(ModelFolder + "/Mat_Cig_Ember.mat", new Color(1.0f, 0.48f, 0.12f), null, new Color(1.0f, 0.36f, 0.05f) * 1.35f);
        Material matLimb = CreateOrUpdateLitMaterial(ModelFolder + "/Mat_Cig_Limb.mat", new Color(0.24f, 0.25f, 0.28f));
        Material matWhite = CreateOrUpdateLitMaterial(ModelFolder + "/Mat_Cig_White.mat", new Color(0.98f, 0.98f, 0.98f));
        Material matDark = CreateOrUpdateLitMaterial(ModelFolder + "/Mat_Cig_Dark.mat", new Color(0.11f, 0.12f, 0.14f));
        Material matSmoke = CreateOrUpdateLitMaterial(ModelFolder + "/Mat_Cig_SmokePuff.mat", new Color(0.84f, 0.86f, 0.89f));

        AssetDatabase.SaveAssets();

        // 3. 建立獨立的 SmokeMonsterVisual_LowPoly.prefab
        GameObject root = new GameObject("SmokeMonsterVisual_LowPoly");
        try
        {
            BuildCharacterHierarchy(root.transform, cylMesh, icoMesh, ashMesh, emberMesh, boxMesh,
                matPaper, matFilter, matAsh, matEmber, matLimb, matWhite, matDark, matSmoke);

            root.AddComponent<SmokeMonsterVisualAnimator>();

            GameObject savedVisual = PrefabUtility.SaveAsPrefabAsset(root, VisualPrefabPath);
            if (savedVisual == null)
            {
                EditorUtility.DisplayDialog("M01 建置失敗", "無法儲存 " + VisualPrefabPath, "確定");
                return;
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        // 4. 安全套用到 Assets/_Project/Prefabs/SmokeMonster_Small.prefab
        ApplyToSmallMonsterPrefab();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string msg =
            "✔ 已建立壞壞 LowPoly 小菸怪模型與材質：\n" + VisualPrefabPath + "\n\n" +
            "✔ 已自動套用到 SmokeMonster_Small.prefab（保留所有戰鬥、碰撞與遊走腳本）！\n\n" +
            "【包含特色】\n" +
            "• 真正 LowPoly 多面體質感，與人物包畫風一致\n" +
            "• 壞壞表情：斜壓 V 字怒眉＋半瞇壞眼皮＋欠揍歪笑＋小尖牙\n" +
            "• 自動關節動畫：走路踏步擺手、待機呼吸、頭頂 4 顆低多邊形煙球螺旋飄動、受擊皺眉後仰\n\n" +
            "直接按 Play（▶）或在 Project 點開 SmokeMonster_Small.prefab 就能 360 度欣賞囉！";

        Debug.Log("[M01] " + msg);
        EditorUtility.DisplayDialog("M01 壞壞小菸怪建置完成", msg, "太棒了，去看看！");
    }

    private static void BuildCharacterHierarchy(
        Transform root,
        Mesh cylMesh, Mesh icoMesh, Mesh ashMesh, Mesh emberMesh, Mesh boxMesh,
        Material matPaper, Material matFilter, Material matAsh, Material matEmber,
        Material matLimb, Material matWhite, Material matDark, Material matSmoke)
    {
        // 整體高度約 1.35 公尺，鞋底精準對齊 y = 0（方便貼地）
        GameObject bodyRoot = new GameObject("BodyRoot");
        bodyRoot.transform.SetParent(root, false);
        bodyRoot.transform.localPosition = new Vector3(0f, 0.30f, 0f); // 腿長約 0.30m

        // 1. 濾嘴（下半段，暖橘棕點點）
        CreatePart("FilterBase", bodyRoot.transform, cylMesh, matFilter,
            new Vector3(0f, 0.16f, 0f), Quaternion.identity, new Vector3(0.56f, 0.32f, 0.56f));

        // 2. 米白菸紙身軀（上半段）
        CreatePart("PaperBody", bodyRoot.transform, cylMesh, matPaper,
            new Vector3(0f, 0.62f, 0f), Quaternion.identity, new Vector3(0.56f, 0.60f, 0.56f));

        // 3. 橘紅發光燃燒線
        CreatePart("EmberRing", bodyRoot.transform, emberMesh, matEmber,
            new Vector3(0f, 0.93f, 0f), Quaternion.identity, new Vector3(0.56f, 1.0f, 0.56f));

        // 4. 深灰低多邊形菸灰頭頂
        CreatePart("AshCap", bodyRoot.transform, ashMesh, matAsh,
            new Vector3(0f, 0.96f, 0f), Quaternion.identity, new Vector3(0.55f, 1.0f, 0.55f));

        // 5. 頭頂 4 顆浮動低多邊形小煙球
        GameObject puffsRoot = new GameObject("SmokePuffsRoot");
        puffsRoot.transform.SetParent(bodyRoot.transform, false);
        puffsRoot.transform.localPosition = new Vector3(0f, 1.18f, 0f);
        for (int i = 0; i < 4; i++)
        {
            CreatePart("SmokePuff_" + i, puffsRoot.transform, icoMesh, matSmoke,
                new Vector3(0.02f * i, 0.14f * i, 0f), Quaternion.identity, Vector3.one * (0.08f + 0.02f * i));
        }

        // 6. 壞壞搗蛋五官（面向 +Z 前方）
        GameObject faceRoot = new GameObject("FaceRoot");
        faceRoot.transform.SetParent(bodyRoot.transform, false);
        faceRoot.transform.localPosition = new Vector3(0f, 0.64f, 0.27f);

        // 左右白圓眼＋黑瞳孔＋半瞇壞眼皮
        BuildNaughtyEye(faceRoot.transform, "L", -0.105f, icoMesh, boxMesh, matWhite, matDark, matPaper, isLeft: true);
        BuildNaughtyEye(faceRoot.transform, "R", 0.105f, icoMesh, boxMesh, matWhite, matDark, matPaper, isLeft: false);

        // 斜壓 V 字壞眉毛
        CreatePart("Brow_L", faceRoot.transform, boxMesh, matLimb,
            new Vector3(-0.105f, 0.105f, 0.045f), Quaternion.Euler(0f, -12f, -24f), new Vector3(0.145f, 0.042f, 0.045f));
        CreatePart("Brow_R", faceRoot.transform, boxMesh, matLimb,
            new Vector3(0.105f, 0.105f, 0.045f), Quaternion.Euler(0f, 12f, 24f), new Vector3(0.145f, 0.042f, 0.045f));

        // 欠揍壞笑歪嘴（3 段低多邊形彎嘴＋右側 1 顆小白尖牙）
        GameObject mouthRoot = new GameObject("MouthRoot");
        mouthRoot.transform.SetParent(faceRoot.transform, false);
        mouthRoot.transform.localPosition = new Vector3(0.01f, -0.135f, 0.025f);
        CreatePart("Mouth_Left", mouthRoot.transform, boxMesh, matDark,
            new Vector3(-0.055f, -0.005f, 0f), Quaternion.Euler(0f, 0f, -10f), new Vector3(0.075f, 0.026f, 0.03f));
        CreatePart("Mouth_Mid", mouthRoot.transform, boxMesh, matDark,
            new Vector3(0.01f, -0.012f, 0.004f), Quaternion.Euler(0f, 0f, 8f), new Vector3(0.085f, 0.028f, 0.032f));
        CreatePart("Mouth_RightUp", mouthRoot.transform, boxMesh, matDark,
            new Vector3(0.075f, 0.012f, -0.004f), Quaternion.Euler(0f, 0f, 34f), new Vector3(0.075f, 0.026f, 0.03f));
        // 壞壞小尖牙
        CreatePart("CheekyFang", mouthRoot.transform, boxMesh, matWhite,
            new Vector3(0.055f, -0.018f, 0.012f), Quaternion.Euler(0f, 0f, 18f), new Vector3(0.026f, 0.032f, 0.022f));

        // 7. 細長深灰手臂＋小圓手（對齊圖一比例）
        BuildArm(bodyRoot.transform, "L", -0.285f, cylMesh, icoMesh, matLimb);
        BuildArm(bodyRoot.transform, "R", 0.285f, cylMesh, icoMesh, matLimb);

        // 8. 細長深灰雙腿＋圓頭小鞋（鞋底精準貼 y = 0）
        BuildLeg(root, "L", -0.12f, cylMesh, icoMesh, matLimb);
        BuildLeg(root, "R", 0.12f, cylMesh, icoMesh, matLimb);
    }

    private static void BuildNaughtyEye(Transform faceRoot, string side, float x, Mesh icoMesh, Mesh boxMesh,
        Material matWhite, Material matDark, Material matLid, bool isLeft)
    {
        GameObject eyeRoot = new GameObject("Eye_" + side);
        eyeRoot.transform.SetParent(faceRoot, false);
        eyeRoot.transform.localPosition = new Vector3(x, 0.01f, 0.005f);

        // 眼白
        CreatePart("Sclera", eyeRoot.transform, icoMesh, matWhite,
            Vector3.zero, Quaternion.identity, new Vector3(0.145f, 0.145f, 0.11f));

        // 壞壞斜視黑瞳孔（略往中間靠，眼神更狡猾）
        float pupilX = isLeft ? 0.016f : -0.016f;
        CreatePart("Pupil", eyeRoot.transform, icoMesh, matDark,
            new Vector3(pupilX, -0.008f, 0.046f), Quaternion.identity, new Vector3(0.064f, 0.064f, 0.04f));

        // 半瞇壞眼皮（微微斜壓在眼球上半部）
        float lidAngle = isLeft ? -18f : 18f;
        CreatePart("Eyelid", eyeRoot.transform, boxMesh, matLid,
            new Vector3(0f, 0.052f, 0.022f), Quaternion.Euler(0f, 0f, lidAngle), new Vector3(0.155f, 0.055f, 0.085f));
    }

    private static void BuildArm(Transform bodyRoot, string side, float x, Mesh cylMesh, Mesh icoMesh, Material matLimb)
    {
        GameObject pivot = new GameObject("ArmPivot_" + side);
        pivot.transform.SetParent(bodyRoot, false);
        pivot.transform.localPosition = new Vector3(x, 0.44f, 0f);
        float zTilt = side == "L" ? 12f : -12f;
        pivot.transform.localRotation = Quaternion.Euler(0f, 0f, zTilt);

        CreatePart("ArmTube", pivot.transform, cylMesh, matLimb,
            new Vector3(0f, -0.17f, 0f), Quaternion.identity, new Vector3(0.068f, 0.34f, 0.068f));
        CreatePart("Hand", pivot.transform, icoMesh, matLimb,
            new Vector3(0f, -0.35f, 0.01f), Quaternion.identity, new Vector3(0.11f, 0.11f, 0.11f));
    }

    private static void BuildLeg(Transform root, string side, float x, Mesh cylMesh, Mesh icoMesh, Material matLimb)
    {
        GameObject pivot = new GameObject("LegPivot_" + side);
        pivot.transform.SetParent(root, false);
        pivot.transform.localPosition = new Vector3(x, 0.32f, 0f);

        CreatePart("LegTube", pivot.transform, cylMesh, matLimb,
            new Vector3(0f, -0.13f, 0f), Quaternion.identity, new Vector3(0.075f, 0.24f, 0.075f));
        // 圓頭小鞋（底部剛好在 pivot 下方 0.32m → y = 0）
        CreatePart("Shoe", pivot.transform, icoMesh, matLimb,
            new Vector3(0f, -0.275f, 0.04f), Quaternion.identity, new Vector3(0.125f, 0.09f, 0.18f));
    }

    private static GameObject CreatePart(string name, Transform parent, Mesh mesh, Material mat,
        Vector3 localPos, Quaternion localRot, Vector3 localScale)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        return go;
    }

    private static void ApplyToSmallMonsterPrefab()
    {
        GameObject visualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VisualPrefabPath);
        if (visualPrefab == null) return;

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(SmallMonsterPrefabPath);
        if (prefabRoot == null) return;

        try
        {
            // 移除原本根物件的灰色預設圓球 MeshRenderer / MeshFilter（保留 SmokeMonster、SmokeSource、Collider、ParticleSystem）
            MeshRenderer rootMr = prefabRoot.GetComponent<MeshRenderer>();
            if (rootMr != null) Object.DestroyImmediate(rootMr);
            MeshFilter rootMf = prefabRoot.GetComponent<MeshFilter>();
            if (rootMf != null) Object.DestroyImmediate(rootMf);

            // 若已經有舊的 SmokeMonsterVisual_LowPoly，先清掉避免重複
            Transform oldVisual = prefabRoot.transform.Find("SmokeMonsterVisual_LowPoly");
            if (oldVisual != null) Object.DestroyImmediate(oldVisual.gameObject);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(visualPrefab, prefabRoot.transform);
            inst.name = "SmokeMonsterVisual_LowPoly";
            inst.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one * 0.92f;

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, SmallMonsterPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    // ==================== 程式化 LowPoly 平面著色網格產生器 ====================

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
            float u0 = (float)i / sides;
            float u1 = (float)(i + 1) / sides;

            Vector3 b0 = new Vector3(Mathf.Cos(a0) * radius, -halfH, Mathf.Sin(a0) * radius);
            Vector3 b1 = new Vector3(Mathf.Cos(a1) * radius, -halfH, Mathf.Sin(a1) * radius);
            Vector3 t0 = new Vector3(Mathf.Cos(a0) * radius, halfH, Mathf.Sin(a0) * radius);
            Vector3 t1 = new Vector3(Mathf.Cos(a1) * radius, halfH, Mathf.Sin(a1) * radius);

            // 側面四邊形（獨立頂點確保硬邊 LowPoly 切面）
            int idx = verts.Count;
            verts.Add(b0); verts.Add(t0); verts.Add(t1); verts.Add(b1);
            uvs.Add(new Vector2(u0, 0f)); uvs.Add(new Vector2(u0, 1f)); uvs.Add(new Vector2(u1, 1f)); uvs.Add(new Vector2(u1, 0f));
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);

            // 頂蓋三角形
            int topIdx = verts.Count;
            verts.Add(new Vector3(0f, halfH, 0f)); verts.Add(t1); verts.Add(t0);
            uvs.Add(new Vector2(0.5f, 0.5f)); uvs.Add(new Vector2(u1, 1f)); uvs.Add(new Vector2(u0, 1f));
            tris.Add(topIdx); tris.Add(topIdx + 1); tris.Add(topIdx + 2);

            // 底蓋三角形
            int botIdx = verts.Count;
            verts.Add(new Vector3(0f, -halfH, 0f)); verts.Add(b0); verts.Add(b1);
            uvs.Add(new Vector2(0.5f, 0.5f)); uvs.Add(new Vector2(u0, 0f)); uvs.Add(new Vector2(u1, 0f));
            tris.Add(botIdx); tris.Add(botIdx + 1); tris.Add(botIdx + 2);
        }

        return FinalizeMesh("LP_Cylinder", verts, uvs, tris);
    }

    private static Mesh BuildWavyEmberRing(int sides, float radius, float height)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        float halfH = height * 0.5f;

        for (int i = 0; i < sides; i++)
        {
            float a0 = (float)i / sides * Mathf.PI * 2f;
            float a1 = (float)(i + 1) / sides * Mathf.PI * 2f;
            float w0 = Mathf.Sin(i * 2.3f) * 0.025f;
            float w1 = Mathf.Sin((i + 1) * 2.3f) * 0.025f;

            Vector3 b0 = new Vector3(Mathf.Cos(a0) * radius, -halfH + w0, Mathf.Sin(a0) * radius);
            Vector3 b1 = new Vector3(Mathf.Cos(a1) * radius, -halfH + w1, Mathf.Sin(a1) * radius);
            Vector3 t0 = new Vector3(Mathf.Cos(a0) * (radius * 0.97f), halfH + w0 * 0.6f, Mathf.Sin(a0) * (radius * 0.97f));
            Vector3 t1 = new Vector3(Mathf.Cos(a1) * (radius * 0.97f), halfH + w1 * 0.6f, Mathf.Sin(a1) * (radius * 0.97f));

            int idx = verts.Count;
            verts.Add(b0); verts.Add(t0); verts.Add(t1); verts.Add(b1);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.up); uvs.Add(Vector2.one); uvs.Add(Vector2.right);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        return FinalizeMesh("LP_EmberRing", verts, uvs, tris);
    }

    private static Mesh BuildIrregularAshCap(int sides, float radius, float height)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        Vector3 topCenter = new Vector3(0f, height * 0.92f, 0f);

        for (int i = 0; i < sides; i++)
        {
            float a0 = (float)i / sides * Mathf.PI * 2f;
            float a1 = (float)(i + 1) / sides * Mathf.PI * 2f;
            float rTop0 = radius * (0.68f + 0.09f * Mathf.Sin(i * 3.1f));
            float rTop1 = radius * (0.68f + 0.09f * Mathf.Sin((i + 1) * 3.1f));
            float h0 = height * (0.85f + 0.14f * Mathf.Cos(i * 2.7f));
            float h1 = height * (0.85f + 0.14f * Mathf.Cos((i + 1) * 2.7f));

            Vector3 b0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
            Vector3 b1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
            Vector3 t0 = new Vector3(Mathf.Cos(a0) * rTop0, h0, Mathf.Sin(a0) * rTop0);
            Vector3 t1 = new Vector3(Mathf.Cos(a1) * rTop1, h1, Mathf.Sin(a1) * rTop1);

            int idx = verts.Count;
            verts.Add(b0); verts.Add(t0); verts.Add(t1); verts.Add(b1);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.up); uvs.Add(Vector2.one); uvs.Add(Vector2.right);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);

            int topIdx = verts.Count;
            verts.Add(topCenter); verts.Add(t1); verts.Add(t0);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.one); uvs.Add(Vector2.up);
            tris.Add(topIdx); tris.Add(topIdx + 1); tris.Add(topIdx + 2);
        }

        return FinalizeMesh("LP_AshCap", verts, uvs, tris);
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

        // 拆開每個三角形的頂點 → 產生俐落 LowPoly 切面！
        var verts = new List<Vector3>(faces.Count * 3);
        var uvs = new List<Vector2>(faces.Count * 3);
        var tris = new List<int>(faces.Count * 3);
        foreach (var f in faces)
        {
            int idx = verts.Count;
            verts.Add(baseVerts[f.x] * radius);
            verts.Add(baseVerts[f.y] * radius);
            verts.Add(baseVerts[f.z] * radius);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.up); uvs.Add(Vector2.right);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        return FinalizeMesh("LP_IcoSphere", verts, uvs, tris);
    }

    private static Mesh BuildFacetedBox()
    {
        GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Mesh src = tmp.GetComponent<MeshFilter>().sharedMesh;
        Mesh copy = Object.Instantiate(src);
        copy.name = "LP_Box";
        copy.hideFlags = HideFlags.None;
        Object.DestroyImmediate(tmp);
        return copy;
    }

    private static Mesh FinalizeMesh(string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
    {
        Mesh m = new Mesh { name = name };
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Texture2D CreateSpeckledFilterTexture(string assetPath)
    {
        const int w = 256, h = 128;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color baseColor = new Color(0.84f, 0.60f, 0.35f, 1f);
        Color stripeColor = new Color(0.92f, 0.78f, 0.56f, 1f);
        Color dotLight = new Color(0.96f, 0.87f, 0.70f, 1f);
        Color dotDark = new Color(0.74f, 0.49f, 0.25f, 1f);

        for (int y = 0; y < h; y++)
        {
            Color rowCol = y >= h - 10 ? stripeColor : baseColor;
            for (int x = 0; x < w; x++) tex.SetPixel(x, y, rowCol);
        }

        System.Random rng = new System.Random(20261215);
        for (int i = 0; i < 110; i++)
        {
            int cx = rng.Next(4, w - 4);
            int cy = rng.Next(4, h - 14);
            int rx = rng.Next(2, 5);
            int ry = rng.Next(2, 4);
            Color c = i % 3 == 0 ? dotDark : dotLight;
            for (int dy = -ry; dy <= ry; dy++)
            {
                for (int dx = -rx; dx <= rx; dx++)
                {
                    if ((dx * dx) / (float)(rx * rx) + (dy * dy) / (float)(ry * ry) <= 1f)
                    {
                        tex.SetPixel(cx + dx, cy + dy, c);
                    }
                }
            }
        }
        tex.Apply();

        File.WriteAllBytes(assetPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    private static Material CreateOrUpdateLitMaterial(string path, Color baseColor, Texture2D mainTex = null, Color? emission = null)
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
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.12f); // 柔和啞光 LowPoly 質感
        if (mainTex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
        }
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

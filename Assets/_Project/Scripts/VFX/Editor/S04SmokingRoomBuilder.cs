using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// S04＋S05 正式 LowPoly 吸菸室建置與場景替換工具：
/// 照概念圖打造現代玻璃吸菸亭：
/// - 混凝土人行道底座
/// - 深藍灰金屬骨架＋半透明淡藍玻璃牆＋半開推拉門（附銀色把手與正確碰撞體）
/// - 屋頂懸挑＋青藍色發光 LED 邊條＋深藍底發光「吸菸室」立體招牌與香菸圖示
/// - 室內：木條長椅、金屬菸灰桶、壁掛抽風機、暖色室內照明
/// - 門口兩側：兩盆低多邊形綠色小盆栽
/// 一鍵替換 GameScene 中原本的 SmokingRoom 佔位方塊（保留 SmokingRoom 根物件以免斷開小地圖與 BOSS 引用）。
/// </summary>
public static class S04SmokingRoomBuilder
{
    private const string ModelFolder = "Assets/_Project/Models/SmokingRoom";
    private const string PrefabPath = ModelFolder + "/SmokingRoom_LowPoly.prefab";

    [MenuItem("Smokee/B - 場景佈置與音效/S04＋S05：建立 LowPoly 吸菸室並替換場景原本的吸菸室")]
    public static void BuildAndReplaceSmokingRoom()
    {
        EnsureFolder(ModelFolder);

        // 1. 建立並儲存低多邊形網格
        Mesh boxMesh = CreateOrReplaceAsset(BuildCleanBox(), ModelFolder + "/Mesh_SR_Box.asset");
        Mesh cylMesh = CreateOrReplaceAsset(BuildFacetedCylinder(12, 0.5f, 1f), ModelFolder + "/Mesh_SR_Cylinder.asset");
        Mesh foliageMesh = CreateOrReplaceAsset(BuildFacetedIcosahedron(0.5f, 1), ModelFolder + "/Mesh_SR_Foliage.asset");

        // 2. 建立 URP 材質
        Material matConcrete = CreateOrUpdateLitMat(ModelFolder + "/Mat_SR_Concrete.mat", new Color(0.77f, 0.79f, 0.82f), 0.1f);
        Material matFrame = CreateOrUpdateLitMat(ModelFolder + "/Mat_SR_Frame.mat", new Color(0.30f, 0.35f, 0.42f), 0.28f, 0.25f);
        Material matRoof = CreateOrUpdateLitMat(ModelFolder + "/Mat_SR_Roof.mat", new Color(0.24f, 0.28f, 0.34f), 0.2f);
        Material matGlass = CreateOrUpdateGlassMat(ModelFolder + "/Mat_SR_Glass.mat", new Color(0.68f, 0.88f, 0.96f, 0.34f));
        Material matLed = CreateOrUpdateLitMat(ModelFolder + "/Mat_SR_LED.mat", new Color(0.45f, 0.95f, 1f), 0.2f, 0f, new Color(0.30f, 0.92f, 1f) * 2.2f);
        Material matSignBg = CreateOrUpdateLitMat(ModelFolder + "/Mat_SR_SignBg.mat", new Color(0.13f, 0.18f, 0.27f), 0.2f);
        Material matSignGlow = CreateOrUpdateLitMat(ModelFolder + "/Mat_SR_SignGlow.mat", Color.white, 0.1f, 0f, new Color(0.88f, 0.97f, 1f) * 1.8f);
        Material matWood = CreateOrUpdateLitMat(ModelFolder + "/Mat_SR_Wood.mat", new Color(0.72f, 0.48f, 0.26f), 0.18f);
        Material matMetal = CreateOrUpdateLitMat(ModelFolder + "/Mat_SR_Metal.mat", new Color(0.66f, 0.69f, 0.73f), 0.55f, 0.6f);
        Material matDark = CreateOrUpdateLitMat(ModelFolder + "/Mat_SR_Dark.mat", new Color(0.14f, 0.16f, 0.19f), 0.15f);
        Material matPot = CreateOrUpdateLitMat(ModelFolder + "/Mat_SR_Pot.mat", new Color(0.68f, 0.42f, 0.30f), 0.15f);
        Material matFoliage = CreateOrUpdateLitMat(ModelFolder + "/Mat_SR_Foliage.mat", new Color(0.45f, 0.69f, 0.32f), 0.12f);
        Material matWarmLight = CreateOrUpdateLitMat(ModelFolder + "/Mat_SR_WarmLight.mat", new Color(1f, 0.95f, 0.82f), 0.1f, 0f, new Color(1f, 0.92f, 0.72f) * 1.8f);

        AssetDatabase.SaveAssets();

        // 3. 建立獨立的 SmokingRoom_LowPoly.prefab（底座底面貼齊 y = 0，正面朝 -Z 或 +Z，統一朝 +Z）
        TMP_FontAsset chineseFont = FindProjectChineseFont();
        GameObject root = new GameObject("SmokingRoom_LowPoly");
        try
        {
            BuildSmokingRoomHierarchy(root.transform, boxMesh, cylMesh, foliageMesh, chineseFont,
                matConcrete, matFrame, matRoof, matGlass, matLed, matSignBg, matSignGlow,
                matWood, matMetal, matDark, matPot, matFoliage, matWarmLight);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (saved == null)
            {
                EditorUtility.DisplayDialog("S04 建置失敗", "無法儲存 " + PrefabPath, "確定");
                return;
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        // 4. 在 GameScene 中替換掉原本的 SmokingRoom 佔位方塊
        string replaceMsg = ReplaceInActiveScene();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string msg =
            "✔ 已建立正式 LowPoly 吸菸室 Prefab：\n" + PrefabPath + "\n\n" +
            replaceMsg + "\n\n" +
            "【包含特色】\n" +
            "• 現代玻璃亭（深藍灰骨架＋半透明淡藍玻璃牆＋半開推拉門）\n" +
            "• 屋頂青藍發光 LED 邊條＋發光「吸菸室」立體招牌與香菸圖示\n" +
            "• 室內木條長椅、金屬菸灰桶、抽風機、暖光照明＋門口兩盆低多邊形小盆栽\n\n" +
            "記得按 Ctrl + S 儲存 GameScene！（如果想轉吸菸室門的方向，點 SmokingRoom 底下的 SmokingRoom_LowPoly 旋轉 Y 軸即可）";

        Debug.Log("[S04] " + msg);
        EditorUtility.DisplayDialog("S04＋S05 吸菸室建立完成", msg, "太棒了，我去按 Ctrl+S 存檔");
    }

    private static void BuildSmokingRoomHierarchy(
        Transform root,
        Mesh boxMesh, Mesh cylMesh, Mesh foliageMesh, TMP_FontAsset font,
        Material matConcrete, Material matFrame, Material matRoof, Material matGlass, Material matLed,
        Material matSignBg, Material matSignGlow, Material matWood, Material matMetal, Material matDark,
        Material matPot, Material matFoliage, Material matWarmLight)
    {
        // 尺寸：寬 4.4m (X: -2.2 ~ +2.2)、深 3.2m (Z: -1.6 ~ +1.6)、高 2.75m，正門面向 +Z
        const float w = 4.4f;
        const float d = 3.2f;
        const float h = 2.75f;
        const float slabH = 0.14f;
        float halfW = w * 0.5f;
        float halfD = d * 0.5f;

        // 1. 混凝土人行道底座（底部貼 y = 0）
        CreatePart("SidewalkSlab", root, boxMesh, matConcrete,
            new Vector3(0f, slabH * 0.5f, 0.25f), Quaternion.identity, new Vector3(w + 1.2f, slabH, d + 1.1f), addCollider: true);
        CreatePart("InteriorFloor", root, boxMesh, matConcrete,
            new Vector3(0f, slabH + 0.015f, 0f), Quaternion.identity, new Vector3(w - 0.1f, 0.03f, d - 0.1f), addCollider: false);

        // 2. 四角主立柱與門框柱
        float postY = slabH + h * 0.5f;
        float pThick = 0.16f;
        CreatePart("Post_FL", root, boxMesh, matFrame, new Vector3(-halfW, postY, halfD), Quaternion.identity, new Vector3(pThick, h, pThick), addCollider: true);
        CreatePart("Post_FR", root, boxMesh, matFrame, new Vector3(halfW, postY, halfD), Quaternion.identity, new Vector3(pThick, h, pThick), addCollider: true);
        CreatePart("Post_BL", root, boxMesh, matFrame, new Vector3(-halfW, postY, -halfD), Quaternion.identity, new Vector3(pThick, h, pThick), addCollider: true);
        CreatePart("Post_BR", root, boxMesh, matFrame, new Vector3(halfW, postY, -halfD), Quaternion.identity, new Vector3(pThick, h, pThick), addCollider: true);

        // 左右牆中柱＋後牆中柱＋前門兩側門框柱（中間留 1.6m 寬入口）
        CreatePart("Post_MidL", root, boxMesh, matFrame, new Vector3(-halfW, postY, 0f), Quaternion.identity, new Vector3(0.10f, h, 0.10f));
        CreatePart("Post_MidR", root, boxMesh, matFrame, new Vector3(halfW, postY, 0f), Quaternion.identity, new Vector3(0.10f, h, 0.10f));
        CreatePart("Post_MidB", root, boxMesh, matFrame, new Vector3(0f, postY, -halfD), Quaternion.identity, new Vector3(0.10f, h, 0.10f));
        CreatePart("DoorJamb_L", root, boxMesh, matFrame, new Vector3(-0.85f, postY, halfD), Quaternion.identity, new Vector3(0.11f, h, 0.11f));
        CreatePart("DoorJamb_R", root, boxMesh, matFrame, new Vector3(0.85f, postY, halfD), Quaternion.identity, new Vector3(0.11f, h, 0.11f));

        // 底部與中腰橫條
        float lowerRailY = slabH + 0.62f;
        float topRailY = slabH + h - 0.08f;
        // 後牆橫條
        CreatePart("Rail_BackBot", root, boxMesh, matFrame, new Vector3(0f, slabH + 0.08f, -halfD), Quaternion.identity, new Vector3(w, 0.16f, 0.12f));
        CreatePart("Rail_BackMid", root, boxMesh, matFrame, new Vector3(0f, lowerRailY, -halfD), Quaternion.identity, new Vector3(w, 0.08f, 0.10f));
        CreatePart("Rail_BackTop", root, boxMesh, matFrame, new Vector3(0f, topRailY, -halfD), Quaternion.identity, new Vector3(w, 0.14f, 0.14f));
        // 左牆橫條
        CreatePart("Rail_LeftBot", root, boxMesh, matFrame, new Vector3(-halfW, slabH + 0.08f, 0f), Quaternion.identity, new Vector3(0.12f, 0.16f, d));
        CreatePart("Rail_LeftMid", root, boxMesh, matFrame, new Vector3(-halfW, lowerRailY, 0f), Quaternion.identity, new Vector3(0.10f, 0.08f, d));
        CreatePart("Rail_LeftTop", root, boxMesh, matFrame, new Vector3(-halfW, topRailY, 0f), Quaternion.identity, new Vector3(0.14f, 0.14f, d));
        // 右牆橫條
        CreatePart("Rail_RightBot", root, boxMesh, matFrame, new Vector3(halfW, slabH + 0.08f, 0f), Quaternion.identity, new Vector3(0.12f, 0.16f, d));
        CreatePart("Rail_RightMid", root, boxMesh, matFrame, new Vector3(halfW, lowerRailY, 0f), Quaternion.identity, new Vector3(0.10f, 0.08f, d));
        CreatePart("Rail_RightTop", root, boxMesh, matFrame, new Vector3(halfW, topRailY, 0f), Quaternion.identity, new Vector3(0.14f, 0.14f, d));
        // 前牆上橫樑
        CreatePart("Rail_FrontTop", root, boxMesh, matFrame, new Vector3(0f, topRailY, halfD), Quaternion.identity, new Vector3(w, 0.14f, 0.14f));

        // 3. 半透明淡藍玻璃牆（含碰撞體防止穿牆；正門中央留 1.7m 開口讓玩家與 NPC 自由進出）
        float glassH = h - 0.20f;
        float glassY = slabH + 0.10f + glassH * 0.5f;
        CreatePart("Glass_Back", root, boxMesh, matGlass, new Vector3(0f, glassY, -halfD), Quaternion.identity, new Vector3(w - 0.12f, glassH, 0.05f), addCollider: true);
        CreatePart("Glass_Left", root, boxMesh, matGlass, new Vector3(-halfW, glassY, 0f), Quaternion.identity, new Vector3(0.05f, glassH, d - 0.12f), addCollider: true);
        CreatePart("Glass_Right", root, boxMesh, matGlass, new Vector3(halfW, glassY, 0f), Quaternion.identity, new Vector3(0.05f, glassH, d - 0.12f), addCollider: true);
        // 前面左側與右側玻璃＋半開推拉門＋門把
        CreatePart("Glass_FrontL", root, boxMesh, matGlass, new Vector3(-1.52f, glassY, halfD), Quaternion.identity, new Vector3(1.26f, glassH, 0.05f), addCollider: true);
        CreatePart("Glass_FrontR", root, boxMesh, matGlass, new Vector3(1.52f, glassY, halfD), Quaternion.identity, new Vector3(1.26f, glassH, 0.05f), addCollider: true);
        CreatePart("SlidingDoor_Handle", root, boxMesh, matMetal, new Vector3(0.95f, slabH + 1.15f, halfD + 0.07f), Quaternion.identity, new Vector3(0.06f, 0.34f, 0.06f));

        // 4. 屋頂懸挑＋青藍色 LED 發光邊條
        float roofY = slabH + h + 0.10f;
        CreatePart("RoofSlab", root, boxMesh, matRoof, new Vector3(0f, roofY, 0f), Quaternion.identity, new Vector3(w + 0.55f, 0.22f, d + 0.55f), addCollider: true);
        CreatePart("RoofLedStrip", root, boxMesh, matLed, new Vector3(0f, roofY + 0.01f, 0f), Quaternion.identity, new Vector3(w + 0.60f, 0.065f, d + 0.60f));

        // 5. 屋頂發光立體招牌「吸菸室」＋香菸發光圖示（正反兩面清晰可見）
        float signY = roofY + 0.55f;
        GameObject signGroup = new GameObject("RooftopSign");
        signGroup.transform.SetParent(root, false);
        signGroup.transform.localPosition = new Vector3(0f, signY, 0.45f);

        CreatePart("SignBox", signGroup.transform, boxMesh, matSignBg, Vector3.zero, Quaternion.identity, new Vector3(2.65f, 0.84f, 0.18f));
        CreatePart("SignStrut_L", signGroup.transform, boxMesh, matFrame, new Vector3(-0.95f, -0.22f, -0.28f), Quaternion.Euler(35f, 0f, 0f), new Vector3(0.08f, 0.62f, 0.08f));
        CreatePart("SignStrut_R", signGroup.transform, boxMesh, matFrame, new Vector3(0.95f, -0.22f, -0.28f), Quaternion.Euler(35f, 0f, 0f), new Vector3(0.08f, 0.62f, 0.08f));

        // 正面（+Z）文字與發光香菸圖示
        CreateSignFace(signGroup.transform, "FrontFace", new Vector3(0f, 0f, 0.10f), Quaternion.Euler(0f, 180f, 0f), font, boxMesh, matSignGlow);
        // 背面（-Z）文字與發光香菸圖示
        CreateSignFace(signGroup.transform, "BackFace", new Vector3(0f, 0f, -0.10f), Quaternion.identity, font, boxMesh, matSignGlow);

        // 招牌前上方柔光
        GameObject signLightGo = new GameObject("SignGlowLight");
        signLightGo.transform.SetParent(signGroup.transform, false);
        signLightGo.transform.localPosition = new Vector3(0f, 0f, 0.9f);
        Light signLight = signLightGo.AddComponent<Light>();
        signLight.type = LightType.Point;
        signLight.color = new Color(0.55f, 0.92f, 1f);
        signLight.intensity = 5f;
        signLight.range = 9f;

        // 6. 室內設施：木條長椅、金屬菸灰桶、壁掛抽風機、暖色吸頂燈
        // 木條長椅（靠後右牆）
        GameObject bench = new GameObject("WoodenBench");
        bench.transform.SetParent(root, false);
        bench.transform.localPosition = new Vector3(0.75f, slabH, -1.05f);
        CreatePart("BenchSeat", bench.transform, boxMesh, matWood, new Vector3(0f, 0.46f, 0f), Quaternion.identity, new Vector3(1.85f, 0.08f, 0.52f), addCollider: true);
        CreatePart("BenchLeg_L", bench.transform, boxMesh, matDark, new Vector3(-0.76f, 0.22f, 0f), Quaternion.identity, new Vector3(0.08f, 0.44f, 0.44f));
        CreatePart("BenchLeg_R", bench.transform, boxMesh, matDark, new Vector3(0.76f, 0.22f, 0f), Quaternion.identity, new Vector3(0.08f, 0.44f, 0.44f));

        // 金屬立式菸灰桶（靠後左角）
        GameObject bin = new GameObject("AshtrayBin");
        bin.transform.SetParent(root, false);
        bin.transform.localPosition = new Vector3(-1.35f, slabH, -1.02f);
        CreatePart("BinBody", bin.transform, cylMesh, matMetal, new Vector3(0f, 0.42f, 0f), Quaternion.identity, new Vector3(0.46f, 0.84f, 0.46f), addCollider: true);
        CreatePart("BinTopRim", bin.transform, cylMesh, matDark, new Vector3(0f, 0.85f, 0f), Quaternion.identity, new Vector3(0.40f, 0.04f, 0.40f));
        CreatePart("BinSlot", bin.transform, boxMesh, matDark, new Vector3(0f, 0.62f, 0.21f), Quaternion.identity, new Vector3(0.18f, 0.14f, 0.06f));

        // 壁掛抽風機（後牆上方）
        GameObject fan = new GameObject("ExhaustFan");
        fan.transform.SetParent(root, false);
        fan.transform.localPosition = new Vector3(-0.35f, slabH + 2.15f, -halfD + 0.14f);
        CreatePart("FanHousing", fan.transform, boxMesh, matConcrete, Vector3.zero, Quaternion.identity, new Vector3(0.56f, 0.56f, 0.18f));
        CreatePart("FanHole", fan.transform, cylMesh, matDark, new Vector3(0f, 0f, 0.07f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.42f, 0.08f, 0.42f));
        CreatePart("FanHub", fan.transform, cylMesh, matMetal, new Vector3(0f, 0f, 0.10f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.14f, 0.08f, 0.14f));

        // 室內暖色吸頂燈
        CreatePart("CeilingLightPanel", root, boxMesh, matWarmLight, new Vector3(0f, slabH + h - 0.04f, 0f), Quaternion.identity, new Vector3(1.1f, 0.06f, 0.45f));
        GameObject interiorLightGo = new GameObject("InteriorWarmLight");
        interiorLightGo.transform.SetParent(root, false);
        interiorLightGo.transform.localPosition = new Vector3(0f, slabH + h - 0.35f, 0f);
        Light intLight = interiorLightGo.AddComponent<Light>();
        intLight.type = LightType.Point;
        intLight.color = new Color(1f, 0.90f, 0.72f);
        intLight.intensity = 4.5f;
        intLight.range = 7.5f;

        // 7. 門口兩側可愛的低多邊形綠色小盆栽
        BuildPottedShrub(root, "PottedShrub_L", new Vector3(-1.38f, slabH, halfD + 0.42f), cylMesh, foliageMesh, matPot, matFoliage);
        BuildPottedShrub(root, "PottedShrub_R", new Vector3(1.38f, slabH, halfD + 0.42f), cylMesh, foliageMesh, matPot, matFoliage);
    }

    private static void CreateSignFace(Transform parent, string name, Vector3 localPos, Quaternion localRot,
        TMP_FontAsset font, Mesh boxMesh, Material matGlow)
    {
        GameObject face = new GameObject(name);
        face.transform.SetParent(parent, false);
        face.transform.localPosition = localPos;
        face.transform.localRotation = localRot;

        // 發光「吸菸室」文字
        GameObject txtGo = new GameObject("SignText");
        txtGo.transform.SetParent(face.transform, false);
        txtGo.transform.localPosition = new Vector3(-0.32f, 0f, -0.01f);
        TextMeshPro tmp = txtGo.AddComponent<TextMeshPro>();
        if (font != null) tmp.font = font;
        tmp.text = "吸菸室";
        tmp.fontSize = 4.6f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.90f, 0.98f, 1f, 1f);
        tmp.rectTransform.sizeDelta = new Vector2(1.85f, 0.75f);

        // 右側發光香菸小圖示（傾斜白色菸身＋兩條小煙線）
        GameObject icon = new GameObject("CigaretteIcon");
        icon.transform.SetParent(face.transform, false);
        icon.transform.localPosition = new Vector3(0.84f, -0.05f, -0.015f);
        CreatePart("IconBody", icon.transform, boxMesh, matGlow, Vector3.zero, Quaternion.Euler(0f, 0f, 24f), new Vector3(0.46f, 0.085f, 0.03f));
        CreatePart("IconSmoke1", icon.transform, boxMesh, matGlow, new Vector3(0.24f, 0.22f, 0f), Quaternion.Euler(0f, 0f, -12f), new Vector3(0.035f, 0.16f, 0.025f));
        CreatePart("IconSmoke2", icon.transform, boxMesh, matGlow, new Vector3(0.32f, 0.25f, 0f), Quaternion.Euler(0f, 0f, 10f), new Vector3(0.035f, 0.18f, 0.025f));
    }

    private static void BuildPottedShrub(Transform root, string name, Vector3 localPos,
        Mesh cylMesh, Mesh foliageMesh, Material matPot, Material matFoliage)
    {
        GameObject plant = new GameObject(name);
        plant.transform.SetParent(root, false);
        plant.transform.localPosition = localPos;

        CreatePart("Pot", plant.transform, cylMesh, matPot, new Vector3(0f, 0.20f, 0f), Quaternion.identity, new Vector3(0.46f, 0.40f, 0.46f), addCollider: true);
        CreatePart("Foliage_Main", plant.transform, foliageMesh, matFoliage, new Vector3(0f, 0.56f, 0f), Quaternion.Euler(10f, 25f, 0f), Vector3.one * 0.62f);
        CreatePart("Foliage_Top", plant.transform, foliageMesh, matFoliage, new Vector3(0.06f, 0.76f, -0.04f), Quaternion.Euler(-15f, 60f, 12f), Vector3.one * 0.42f);
        CreatePart("Foliage_Side", plant.transform, foliageMesh, matFoliage, new Vector3(-0.14f, 0.54f, 0.08f), Quaternion.Euler(12f, -35f, 8f), Vector3.one * 0.36f);
    }

    private static string ReplaceInActiveScene()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) return "• 找不到吸菸室 Prefab，無法放入場景。";

        GameObject oldRoom = FindSceneObjectIncludingInactive("SmokingRoom");
        if (oldRoom == null)
        {
            GameObject created = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            created.name = "SmokingRoom_LowPoly";
            Undo.RegisterCreatedObjectUndo(created, "S04 Create SmokingRoom_LowPoly");
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return "⚠ 場景中找不到 SmokingRoom 物件，已將新吸菸室建在原點 (0,0,0)，請手動移到吸菸室位置。";
        }

        // 停用原本佔位方塊的 MeshRenderer 與 BoxCollider（保留 SmokingRoom 根物件與 Transform 引用不中斷！）
        MeshRenderer oldMr = oldRoom.GetComponent<MeshRenderer>();
        if (oldMr != null && oldMr.enabled)
        {
            Undo.RecordObject(oldMr, "S04 Disable Placeholder MeshRenderer");
            oldMr.enabled = false;
        }
        BoxCollider oldCol = oldRoom.GetComponent<BoxCollider>();
        if (oldCol != null && oldCol.enabled)
        {
            Undo.RecordObject(oldCol, "S04 Disable Placeholder BoxCollider");
            oldCol.enabled = false;
        }

        // 移除舊的獨立看板（新吸菸室屋頂已經內建更漂亮的發光招牌）
        Transform oldSign = oldRoom.transform.Find("SmokingRoomSign_S05");
        if (oldSign != null) Undo.DestroyObjectImmediate(oldSign.gameObject);

        // 若之前已經放過 SmokingRoom_LowPoly，先刪掉再重新放新版
        Transform prevModel = oldRoom.transform.Find("SmokingRoom_LowPoly");
        if (prevModel != null) Undo.DestroyObjectImmediate(prevModel.gameObject);

        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, oldRoom.transform);
        inst.name = "SmokingRoom_LowPoly";
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;

        // 往下打射線貼齊地面高度，讓混凝土底座剛好服貼在街道上
        Vector3 worldPos = oldRoom.transform.position;
        if (Physics.Raycast(worldPos + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore))
        {
            inst.transform.position = new Vector3(worldPos.x, hit.point.y, worldPos.z);
        }
        else
        {
            inst.transform.localPosition = new Vector3(0f, -0.5f, 0f);
        }

        Undo.RegisterCreatedObjectUndo(inst, "S04 Replace SmokingRoom Visual");
        EditorUtility.SetDirty(oldRoom);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        return $"✔ 已在「{oldRoom.name}」原位置替換成新吸菸室（SmokingRoom_LowPoly），並保留原本所有程式引用！";
    }

    private static GameObject CreatePart(string name, Transform parent, Mesh mesh, Material mat,
        Vector3 localPos, Quaternion localRot, Vector3 localScale, bool addCollider = false)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (addCollider) go.AddComponent<BoxCollider>();
        return go;
    }

    // ==================== 網格與材質工具 ====================

    private static Mesh BuildCleanBox()
    {
        GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Mesh copy = Object.Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh);
        copy.name = "LP_SR_Box";
        copy.hideFlags = HideFlags.None;
        Object.DestroyImmediate(tmp);
        return copy;
    }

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

            int idx = verts.Count;
            verts.Add(b0); verts.Add(t0); verts.Add(t1); verts.Add(b1);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.up); uvs.Add(Vector2.one); uvs.Add(Vector2.right);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);

            int topIdx = verts.Count;
            verts.Add(new Vector3(0f, halfH, 0f)); verts.Add(t1); verts.Add(t0);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.one); uvs.Add(Vector2.up);
            tris.Add(topIdx); tris.Add(topIdx + 1); tris.Add(topIdx + 2);

            int botIdx = verts.Count;
            verts.Add(new Vector3(0f, -halfH, 0f)); verts.Add(b0); verts.Add(b1);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.up); uvs.Add(Vector2.one);
            tris.Add(botIdx); tris.Add(botIdx + 1); tris.Add(botIdx + 2);
        }

        Mesh m = new Mesh { name = "LP_SR_Cylinder", hideFlags = HideFlags.None };
        m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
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
                if (midCache.TryGetValue(key, out int mIdx)) return mIdx;
                Vector3 v = ((baseVerts[a] + baseVerts[b]) * 0.5f).normalized;
                mIdx = baseVerts.Count;
                baseVerts.Add(v);
                midCache[key] = mIdx;
                return mIdx;
            }
            foreach (var f in faces)
            {
                int a = GetMid(f.x, f.y); int b = GetMid(f.y, f.z); int c = GetMid(f.z, f.x);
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
            int idx = verts.Count;
            verts.Add(baseVerts[f.x] * radius); verts.Add(baseVerts[f.y] * radius); verts.Add(baseVerts[f.z] * radius);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.up); uvs.Add(Vector2.right);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        Mesh m = new Mesh { name = "LP_SR_Foliage", hideFlags = HideFlags.None };
        m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static Material CreateOrUpdateLitMat(string path, Color baseColor, float smoothness = 0.15f, float metallic = 0f, Color? emission = null)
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

    private static Material CreateOrUpdateGlassMat(string path, Color tint)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(s);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.85f);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3000;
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
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private static TMP_FontAsset FindProjectChineseFont()
    {
        string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets/_Project/UI/Fonts" });
        if (guids != null && guids.Length > 0)
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
        return null;
    }

    private static GameObject FindSceneObjectIncludingInactive(string objectName)
    {
        var activeScene = EditorSceneManager.GetActiveScene();
        foreach (GameObject root in activeScene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == objectName) return t.gameObject;
            }
        }
        return null;
    }
}

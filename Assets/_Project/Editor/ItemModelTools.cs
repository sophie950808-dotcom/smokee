using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// D01、D03、D04、D05 的 Editor 選單工具（Unity 上方選單 Tools/Smokee）。
/// 用程式組合出低多邊形（平面著色）的道具模型，不需要 Blender，也不需要下載任何素材：
///   Item_Cigarette（整支香菸）、Item_CigaretteButt（菸蒂）、Item_NicotinePatch（尼古丁貼片）、
///   Item_NicotineGum（尼古丁口嚼錠）、Item_NicotineSpray（尼古丁戒菸噴霧）。
/// 產生的檔案：
///   Assets/_Project/Models/Items/    每個道具一個 Mesh（.asset）
///   Assets/_Project/Materials/Items/ URP Lit 材質（已經存在就不覆蓋，你調過的顏色會保留）
///   Assets/_Project/Prefabs/Items/   Prefab（根物件 = 中心點／握持點，子物件 Model 放模型，沒有碰撞體；
///                                    只有 Item_Cigarette 根物件掛 HeldCigarette：捏熄時掉到地上變菸蒂）
/// 尺寸：以真實尺寸乘上 CartoonScale（卡通化放大倍率）。
/// 方向：香菸、菸蒂沿 +Z（點燃端朝 +Z）；噴霧 +Y 朝上、噴嘴朝 +Z；貼片、口嚼錠平放、+Y 朝上。
/// 不使用任何真實品牌的文字或標誌。
///
/// D06、D07（NPC 手持道具，另一個選單「Tools/Smokee/A - D06-D07 建立 NPC 道具」，不會重新產生 D01–D05）：
///   Item_Cane（老奶奶的彎把手杖，ANI07）、Item_Lollipop（小朋友的彩虹螺旋棒棒糖，ANI08）。
///   這兩個依角色比例直接用公分，不乘 CartoonScale（拐杖放大 1.5 倍會比老奶奶的一半還高）。
///   拐杖：根物件 = 握把（杖身頂端），杖身朝 −Y、彎勾朝 +Z；子物件 TipPoint = 杖尖。
///   棒棒糖：根物件 = 棍子被握住的位置，棍子朝 +Y（糖在上）、糖的正面朝 +Z；子物件 CandyCenter = 糖中心。
///
/// 衣架（開場媽媽的手持道具，ANI09；選單「Tools/Smokee/A - 衣架 建立 NPC 道具」，只產生衣架）：
///   Item_Hanger：根物件 = 脖子（握持點），三角形朝 +Y、掛勾朝 −Y、正面朝 +Z；子物件 HitPoint = 橫桿中央。
/// </summary>
public static class ItemModelTools
{
    private const string ModelFolder = "Assets/_Project/Models/Items";
    private const string MaterialFolder = "Assets/_Project/Materials/Items";
    private const string PrefabFolder = "Assets/_Project/Prefabs/Items";

    /// <summary>卡通化放大倍率：1 = 真實尺寸。改這個數字再執行一次選單，就會重新產生所有道具。</summary>
    private const float CartoonScale = 1.5f;

    /// <summary>公分換算成 Unity 單位（公尺），並乘上卡通化倍率。</summary>
    private static float S(float cm) => cm * 0.01f * CartoonScale;

    private static Vector3 V(float xCm, float yCm, float zCm) => new Vector3(S(xCm), S(yCm), S(zCm));

    /// <summary>建立（或重新產生）五個道具的 Mesh、材質與 Prefab。</summary>
    [MenuItem("Tools/Smokee/A - D01-D05 建立道具模型")]
    public static void CreateAll()
    {
        if (Shader.Find("Universal Render Pipeline/Lit") == null)
        {
            EditorUtility.DisplayDialog("建立道具模型", "找不到 URP Lit Shader，已取消。請確認專案使用 URP。", "好");
            return;
        }

        bool anyPrefabExists =
            File.Exists(PrefabPath("Item_Cigarette")) || File.Exists(PrefabPath("Item_CigaretteButt")) ||
            File.Exists(PrefabPath("Item_NicotinePatch")) || File.Exists(PrefabPath("Item_NicotineGum")) ||
            File.Exists(PrefabPath("Item_NicotineSpray"));
        if (anyPrefabExists &&
            !EditorUtility.DisplayDialog("建立道具模型",
                "道具 Prefab 已經存在。要重新產生模型與 Prefab 嗎？\n\n" +
                "・Prefab 的 GUID 不變，已經用到它的地方不會斷掉\n" +
                "・你在 Prefab 裡手動加的子物件會被覆蓋\n" +
                "・材質已經存在就不覆蓋（保留你調過的顏色）",
                "重新產生", "取消"))
        {
            return;
        }

        EnsureFolder(ModelFolder);
        EnsureFolder(MaterialFolder);
        EnsureFolder(PrefabFolder);

        BuildCigaretteButt(); // 先做菸蒂：香菸的 HeldCigarette 要指向它
        BuildCigarette();
        BuildNicotinePatch();
        BuildNicotineGum();
        BuildNicotineSpray();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("建立道具模型",
            "完成！已產生 5 個 Prefab，放在 " + PrefabFolder + "：\n" +
            "Item_Cigarette、Item_CigaretteButt、Item_NicotinePatch、Item_NicotineGum、Item_NicotineSpray\n\n" +
            "請在 Project 視窗雙擊 Prefab 檢查外觀；材質在 " + MaterialFolder + " 可以直接改顏色。",
            "好");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("Item_NicotineSpray"));
    }

    // ─────────────────────────── 五個道具 ───────────────────────────

    /// <summary>D01 整支香菸：濾嘴（橘褐）＋菸紙（白）＋燃燒端（橘紅發光）＋菸灰（灰）。中心點在濾嘴中央，點燃端朝 +Z。</summary>
    private static void BuildCigarette()
    {
        Material filter = GetOrCreateMaterial("M_Item_CigFilter", new Color(0.85f, 0.55f, 0.25f), 0f, 0.25f);
        Material paper = GetOrCreateMaterial("M_Item_CigPaper", new Color(0.95f, 0.94f, 0.9f), 0f, 0.2f);
        Material ember = GetOrCreateMaterial("M_Item_CigEmber", new Color(1f, 0.35f, 0.05f), 0f, 0.3f, new Color(1f, 0.3f, 0.02f) * 2f);
        Material ash = GetOrCreateMaterial("M_Item_CigAsh", new Color(0.55f, 0.55f, 0.55f), 0f, 0.1f);

        var b = new ItemMeshBuilder(4);
        const int seg = 10;
        const float r = 0.4f;
        b.AddClosedCylinder(0, Vector3.zero, Vector3.forward, S(-1.25f), S(1.25f), S(r), seg);   // 濾嘴 2.5 cm
        b.AddClosedCylinder(1, Vector3.zero, Vector3.forward, S(1.25f), S(7.75f), S(r), seg);    // 菸紙 6.5 cm
        b.AddFrustum(2, Vector3.zero, Vector3.forward, S(7.75f), S(8.1f), S(r * 0.97f), S(r * 0.85f), seg); // 燃燒端
        b.AddFrustum(3, Vector3.zero, Vector3.forward, S(8.1f), S(8.35f), S(r * 0.8f), S(r * 0.5f), seg);   // 菸灰

        GameObject root = CreateRoot("Item_Cigarette", b.ToMesh("Mesh_Item_Cigarette"), new[] { filter, paper, ember, ash });
        AddAnchor(root, "SmokePoint", V(0f, 0f, 8.45f)); // 點燃端，給 B 的 V01 煙霧粒子當位置參考

        // D01 第四段：捏熄時掉到地上變菸蒂（HeldCigarette.DropAllUnder）
        HeldCigarette held = root.AddComponent<HeldCigarette>();
        var serializedHeld = new SerializedObject(held);
        serializedHeld.FindProperty("_buttPrefab").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("Item_CigaretteButt"));
        serializedHeld.ApplyModifiedPropertiesWithoutUndo();

        SavePrefab(root);
    }

    /// <summary>
    /// D01 菸蒂：和香菸同樣的濾嘴與菸紙，但變短（約一半）、被踩扁，燒焦的那端更扁、稍微歪向一邊。
    /// 橫躺在地上（沿 +Z），中心點在底部（放到地面剛好貼地）。
    /// </summary>
    private static void BuildCigaretteButt()
    {
        Material filter = GetOrCreateMaterial("M_Item_CigFilter", new Color(0.85f, 0.55f, 0.25f), 0f, 0.25f);
        Material paper = GetOrCreateMaterial("M_Item_CigPaper", new Color(0.95f, 0.94f, 0.9f), 0f, 0.2f);
        Material burnt = GetOrCreateMaterial("M_Item_CigBurnt", new Color(0.18f, 0.16f, 0.15f), 0f, 0.05f);

        var b = new ItemMeshBuilder(3);
        const int seg = 10;
        const float r = 0.4f;
        float radius = S(r);
        float crushStart = S(2.5f), crushEnd = S(3.8f);
        float zOffset = S(-1.9f); // 整體往後移，讓中心點在菸蒂中段
        b.Warp = p =>
        {
            // 從濾嘴末端開始越往菸頭越扁、越寬，並稍微往側邊歪
            float t = Mathf.Clamp01((p.z - crushStart) / (crushEnd - crushStart));
            float flatten = 0.75f * (1f - 0.45f * t);              // 整根先壓扁到 75%，菸頭再壓扁
            float widen = 1f + 0.25f * t;
            float bend = t * t * S(0.35f);                         // 菸頭往 +X 歪一點
            return new Vector3(p.x * widen + bend, (p.y + radius) * flatten, p.z + zOffset); // 底部永遠貼地
        };
        b.AddClosedCylinder(0, Vector3.zero, Vector3.forward, 0f, S(2.5f), radius, seg);              // 濾嘴
        b.AddClosedCylinder(1, Vector3.zero, Vector3.forward, S(2.5f), S(3.4f), radius, seg);         // 剩下的菸紙
        b.AddFrustum(2, Vector3.zero, Vector3.forward, S(3.4f), S(3.8f), radius, S(r * 0.7f), seg);   // 捏熄後燒焦的末端

        GameObject root = CreateRoot("Item_CigaretteButt", b.ToMesh("Mesh_Item_CigaretteButt"), new[] { filter, paper, burnt });
        SavePrefab(root);
    }

    /// <summary>D03 尼古丁貼片：銀色方形包裝上放一片米色圓形貼片。平放，中心點在底部中央。</summary>
    private static void BuildNicotinePatch()
    {
        Material foil = GetOrCreateMaterial("M_Item_Foil", new Color(0.62f, 0.62f, 0.6f), 0.8f, 0.55f);
        Material patch = GetOrCreateMaterial("M_Item_Patch", new Color(0.93f, 0.76f, 0.5f), 0f, 0.3f);

        var b = new ItemMeshBuilder(2);
        b.AddBox(0, V(0f, 0.05f, 0f), V(7f, 0.1f, 7f), 25f);                                  // 銀色包裝（稍微轉一點角度）
        b.AddClosedCylinder(1, V(0f, 0.1f, 0f), Vector3.up, 0f, S(0.18f), S(3f), 16);        // 米色貼片

        GameObject root = CreateRoot("Item_NicotinePatch", b.ToMesh("Mesh_Item_NicotinePatch"), new[] { foil, patch });
        SavePrefab(root);
    }

    /// <summary>D04 尼古丁口嚼錠：銀色小卡上放 3 顆白色圓角方塊。平放，中心點在底部中央。</summary>
    private static void BuildNicotineGum()
    {
        Material foil = GetOrCreateMaterial("M_Item_Foil", new Color(0.62f, 0.62f, 0.6f), 0.8f, 0.55f);
        Material gum = GetOrCreateMaterial("M_Item_Gum", new Color(0.97f, 0.97f, 0.96f), 0f, 0.35f);

        var b = new ItemMeshBuilder(2);
        b.AddBox(0, V(0f, 0.05f, 0f), V(5.4f, 0.1f, 3.8f), 0f);                                  // 銀色小卡
        b.AddRoundedSlab(1, V(-1.6f, 0.1f, -0.2f), S(1.2f), S(1.9f), S(0.65f), S(0.35f), S(0.18f), -12f); // 3 顆口嚼錠
        b.AddRoundedSlab(1, V(0f, 0.1f, 0.3f), S(1.2f), S(1.9f), S(0.65f), S(0.35f), S(0.18f), 8f);
        b.AddRoundedSlab(1, V(1.6f, 0.1f, -0.1f), S(1.2f), S(1.9f), S(0.65f), S(0.35f), S(0.18f), 20f);

        GameObject root = CreateRoot("Item_NicotineGum", b.ToMesh("Mesh_Item_NicotineGum"), new[] { foil, gum });
        SavePrefab(root);
    }

    /// <summary>
    /// D05 尼古丁戒菸噴霧：膠囊形深灰瓶身＋青綠色環＋黑色瓶蓋＋噴嘴＋藍色三角按鈕。
    /// 中心點在瓶身中段（手握的位置），+Y 朝上，噴嘴朝 +Z。子物件 SprayMuzzle = 噴嘴出口（之後給 PlayerEffects._sprayOrigin 用）。
    /// </summary>
    private static void BuildNicotineSpray()
    {
        Material body = GetOrCreateMaterial("M_Item_SprayBody", new Color(0.17f, 0.19f, 0.2f), 0.1f, 0.45f);
        Material accent = GetOrCreateMaterial("M_Item_SprayAccent", new Color(0.05f, 0.55f, 0.55f), 0.2f, 0.6f);
        Material cap = GetOrCreateMaterial("M_Item_SprayCap", new Color(0.07f, 0.07f, 0.08f), 0f, 0.5f);
        Material button = GetOrCreateMaterial("M_Item_SprayButton", new Color(0.3f, 0.3f, 0.85f), 0f, 0.5f);

        var b = new ItemMeshBuilder(4);
        const int seg = 14;
        const float r = 1.8f;
        Vector3 o = V(0f, -3.5f, 0f); // 瓶身中段 = 中心點

        // 瓶底半球（四分之一圓的輪廓旋轉一圈）
        var bottom = new List<Vector2> { new Vector2(0f, S(-r)) };
        for (int i = 1; i <= 4; i++)
        {
            float a = -90f + 90f * i / 4f;
            bottom.Add(new Vector2(S(r) * Mathf.Cos(a * Mathf.Deg2Rad), S(r) * Mathf.Sin(a * Mathf.Deg2Rad)));
        }
        bottom.Add(new Vector2(0f, 0f));
        b.AddLathe(0, o, Vector3.up, bottom, seg);

        b.AddClosedCylinder(0, o, Vector3.up, 0f, S(7f), S(r), seg);                   // 瓶身
        b.AddClosedCylinder(1, o, Vector3.up, S(7f), S(8.2f), S(r * 1.02f), seg);      // 青綠色環
        b.AddLathe(2, o, Vector3.up, new List<Vector2>                                  // 黑色瓶蓋＋圓頂
        {
            new Vector2(0f, S(8.2f)), new Vector2(S(1.75f), S(8.2f)), new Vector2(S(1.75f), S(9.6f)),
            new Vector2(S(1.4f), S(10.1f)), new Vector2(0f, S(10.3f)),
        }, seg);

        Vector3 nozzleBase = o + V(0f, 9f, 1.5f);
        b.AddFrustum(2, nozzleBase, Vector3.forward, 0f, S(0.45f), S(0.38f), S(0.3f), 8); // 噴嘴（朝 +Z）

        // 藍色三角按鈕（貼在瓶身正面，尖端朝左）
        b.AddTriPrism(3, o + V(0f, 5.6f, 0f),
            new Vector2(S(-0.55f), 0f), new Vector2(S(0.45f), S(0.65f)), new Vector2(S(0.45f), S(-0.65f)),
            S(1.55f), S(1.95f));

        GameObject root = CreateRoot("Item_NicotineSpray", b.ToMesh("Mesh_Item_NicotineSpray"), new[] { body, accent, cap, button });
        AddAnchor(root, "SprayMuzzle", nozzleBase + new Vector3(0f, 0f, S(0.5f)));
        SavePrefab(root);
    }

    // ─────────────────────────── D06、D07 NPC 手持道具 ───────────────────────────

    /// <summary>公分換算成 Unity 單位（公尺），不乘卡通化倍率（NPC 手持道具依角色比例）。</summary>
    private static float Cm(float cm) => cm * 0.01f;

    private static Vector3 VCm(float xCm, float yCm, float zCm) => new Vector3(Cm(xCm), Cm(yCm), Cm(zCm));

    /// <summary>建立（或重新產生）D06 拐杖、D07 棒棒糖的 Mesh、材質與 Prefab。不會動到 D01–D05。</summary>
    [MenuItem("Tools/Smokee/A - D06-D07 建立 NPC 道具")]
    public static void CreateNpcProps()
    {
        if (Shader.Find("Universal Render Pipeline/Lit") == null)
        {
            EditorUtility.DisplayDialog("建立 NPC 道具", "找不到 URP Lit Shader，已取消。請確認專案使用 URP。", "好");
            return;
        }

        bool anyPrefabExists = File.Exists(PrefabPath("Item_Cane")) || File.Exists(PrefabPath("Item_Lollipop"));
        if (anyPrefabExists &&
            !EditorUtility.DisplayDialog("建立 NPC 道具",
                "拐杖或棒棒糖的 Prefab 已經存在。要重新產生模型與 Prefab 嗎？\n\n" +
                "・Prefab 的 GUID 不變，已經用到它的地方不會斷掉\n" +
                "・你在 Prefab 裡手動加的子物件會被覆蓋\n" +
                "・材質已經存在就不覆蓋（保留你調過的顏色）",
                "重新產生", "取消"))
        {
            return;
        }

        EnsureFolder(ModelFolder);
        EnsureFolder(MaterialFolder);
        EnsureFolder(PrefabFolder);

        BuildCane();
        BuildLollipop();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("建立 NPC 道具",
            "完成！已產生 2 個 Prefab，放在 " + PrefabFolder + "：\n" +
            "Item_Cane（拐杖）、Item_Lollipop（棒棒糖）\n\n" +
            "請在 Project 視窗雙擊 Prefab 檢查外觀；材質在 " + MaterialFolder + " 可以直接改顏色。",
            "好");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("Item_Cane"));
    }

    /// <summary>
    /// D06 老奶奶拐杖：單支、上端彎成問號形的木頭手杖＋深灰橡膠杖尖，總長約 80 cm。
    /// 中心點在握把（杖身頂端、彎把開始的地方），杖身朝 −Y、彎勾朝 +Z，握把橫向是 X 軸。
    /// </summary>
    private static void BuildCane()
    {
        Material wood = GetOrCreateMaterial("M_Item_CaneWood", new Color(0.55f, 0.35f, 0.18f), 0f, 0.3f);
        Material tip = GetOrCreateMaterial("M_Item_CaneTip", new Color(0.15f, 0.15f, 0.15f), 0f, 0.2f);

        var b = new ItemMeshBuilder(2);
        const int seg = 8;
        float r = Cm(1.2f);

        // 杖身：握把（y = 0）往下到 y = −76 cm
        b.AddClosedCylinder(0, Vector3.zero, Vector3.down, 0f, Cm(76f), r, seg);
        // 橡膠杖尖：y = −76 到 −80 cm，比杖身粗一點
        b.AddFrustum(1, VCm(0f, -76f, 0f), Vector3.down, 0f, Cm(4f), Cm(1.5f), Cm(1.6f), seg);

        // 彎把：在 YZ 平面畫一段圓弧，從杖身頂端往上、往前（+Z）彎，再往下勾（0° → 200°）
        const float hookRadiusCm = 4.5f;
        var points = new List<Vector3>();
        const int arcSteps = 8;
        for (int i = 0; i <= arcSteps; i++)
        {
            float a = 200f * i / arcSteps * Mathf.Deg2Rad;
            points.Add(VCm(0f, hookRadiusCm * Mathf.Sin(a), hookRadiusCm * (1f - Mathf.Cos(a))));
        }
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector3 dir = points[i + 1] - points[i];
            b.AddClosedCylinder(0, points[i], dir.normalized, 0f, dir.magnitude, r, seg);
            b.AddSphere(0, points[i + 1], r, seg, 4); // 接頭補一顆小球，彎的地方才不會有縫
        }
        b.AddSphere(0, points[0], r, seg, 4);

        GameObject root = CreateRoot("Item_Cane", b.ToMesh("Mesh_Item_Cane"), new[] { wood, tip });
        AddAnchor(root, "TipPoint", VCm(0f, -80f, 0f)); // 杖尖，給 ANI07 或之後判斷命中參考
        SavePrefab(root);
    }

    /// <summary>
    /// D07 小朋友棒棒糖：一條粗糖條（直徑 1.5 cm）捲成 4.75 圈的螺旋（直徑約 15.6 cm，尾端停在棍子上），
    /// 一圈緊貼一圈，糖條上有扭轉的彩虹條紋（紅、橙、黃、綠、藍、粉紅），白色棍子。中心點在棍子被握住的位置（離棍子底端 4 cm），
    /// 棍子朝 +Y、糖的正面朝 +Z。
    /// </summary>
    private static void BuildLollipop()
    {
        Material white = GetOrCreateMaterial("M_Item_CandyWhite", new Color(0.98f, 0.96f, 0.93f), 0f, 0.6f);
        Material stick = GetOrCreateMaterial("M_Item_LollipopStick", new Color(0.97f, 0.97f, 0.95f), 0f, 0.2f);
        Material[] rainbow =
        {
            GetOrCreateMaterial("M_Item_CandyRed", new Color(0.95f, 0.2f, 0.25f), 0f, 0.6f),
            GetOrCreateMaterial("M_Item_CandyOrange", new Color(1f, 0.55f, 0.1f), 0f, 0.6f),
            GetOrCreateMaterial("M_Item_CandyYellow", new Color(1f, 0.88f, 0.15f), 0f, 0.6f),
            GetOrCreateMaterial("M_Item_CandyGreen", new Color(0.3f, 0.8f, 0.3f), 0f, 0.6f),
            GetOrCreateMaterial("M_Item_CandyBlue", new Color(0.2f, 0.5f, 0.95f), 0f, 0.6f),
            GetOrCreateMaterial("M_Item_CandyPink", new Color(1f, 0.6f, 0.75f), 0f, 0.6f),
        };

        var b = new ItemMeshBuilder(2 + rainbow.Length);
        // 糖中心：最外圈外緣在 y = 9.5 cm，棍子露出約 13.5 cm
        Vector3 candyCenter = VCm(0f, 17.3f, 0f);

        // 棍子：y = −4（底端）到 12.3 cm（插進最外圈的糖條裡）
        b.AddClosedCylinder(1, VCm(0f, -4f, 0f), Vector3.up, 0f, Cm(16.3f), Cm(0.4f), 8);

        // 粗糖條捲成的螺旋（在 XY 平面，正面朝 +Z）：糖條直徑 1.5 cm = 糖的厚度，一圈緊貼一圈
        const float ropeRadiusCm = 0.75f;
        const float pitchCm = 1.43f;         // 每繞一圈往外 1.43 cm（略小於糖條直徑，圈和圈貼緊）
        const float startRadiusCm = 0.25f;   // 螺旋中心起點（貼近中心，中間不留洞）
        const float turns = 4.75f;           // 繞 4.75 圈：從右邊（+X）開始，尾端剛好停在正下方的棍子上 → 直徑約 15.6 cm
        const float stepCm = 0.35f;          // 沿糖條每 0.35 cm 一圈頂點（條紋斜線比較平順）
        const float maxStepAngle = 20f * Mathf.Deg2Rad; // 靠近中心時每段最多轉 20 度，第一圈才不會有稜角
        float endAngle = turns * Mathf.PI * 2f;
        var centers = new List<Vector3>();
        for (float angle = 0f; ; )
        {
            float radiusCm = startRadiusCm + pitchCm * angle / (Mathf.PI * 2f);
            centers.Add(candyCenter + VCm(radiusCm * Mathf.Cos(angle), radiusCm * Mathf.Sin(angle), 0f));
            if (angle >= endAngle) break;
            angle = Mathf.Min(endAngle, angle + Mathf.Min(maxStepAngle, stepCm / radiusCm));
        }

        // 糖條橫切面 12 格：每種顏色 2 格 × 6 色（不夾白線）；每往前一圈頂點就轉一格 → 約 45 度斜斜繞著糖條的扭轉條紋
        // 圈和圈互相重疊（pitch 小於糖條直徑），不需要後面墊圓盤
        const int sides = 12;
        b.AddSweptTube(centers, Vector3.forward, Cm(ropeRadiusCm), sides, (ring, side) =>
        {
            int k = (side + ring) % sides;
            return 2 + k / 2;
        });

        // 螺旋中心起點、外圈尾端各補一顆球，頭尾是圓的（中心的球稍大，蓋住中心）
        b.AddSphere(2, centers[0], Cm(0.9f), 12, 6);
        b.AddSphere(2 + 4, centers[centers.Count - 1], Cm(ropeRadiusCm), 12, 6);

        var materials = new List<Material> { white, stick };
        materials.AddRange(rainbow);
        GameObject root = CreateRoot("Item_Lollipop", b.ToMesh("Mesh_Item_Lollipop"), materials.ToArray());
        AddAnchor(root, "CandyCenter", candyCenter); // 糖中心，給 ANI08 做飛行時參考
        SavePrefab(root);
    }

    // ─────────────────────────── 衣架（開場媽媽的手持道具，ANI09） ───────────────────────────

    /// <summary>建立（或重新產生）衣架的 Mesh、材質與 Prefab。不會動到 D01–D07。</summary>
    [MenuItem("Tools/Smokee/A - 衣架 建立 NPC 道具")]
    public static void CreateHanger()
    {
        if (Shader.Find("Universal Render Pipeline/Lit") == null)
        {
            EditorUtility.DisplayDialog("建立衣架", "找不到 URP Lit Shader，已取消。請確認專案使用 URP。", "好");
            return;
        }

        if (File.Exists(PrefabPath("Item_Hanger")) &&
            !EditorUtility.DisplayDialog("建立衣架",
                "衣架的 Prefab 已經存在。要重新產生模型與 Prefab 嗎？\n\n" +
                "・Prefab 的 GUID 不變，已經用到它的地方不會斷掉\n" +
                "・你在 Prefab 裡手動加的子物件會被覆蓋\n" +
                "・材質已經存在就不覆蓋（保留你調過的顏色）",
                "重新產生", "取消"))
        {
            return;
        }

        EnsureFolder(ModelFolder);
        EnsureFolder(MaterialFolder);
        EnsureFolder(PrefabFolder);

        BuildHanger();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("建立衣架",
            "完成！已產生 Item_Hanger（衣架），放在 " + PrefabFolder + "。\n\n" +
            "請在 Project 視窗雙擊 Prefab 檢查外觀；材質 M_Item_Hanger（塑膠）、M_Item_HangerHook（金屬掛勾）在 " +
            MaterialFolder + " 可以直接改顏色。",
            "好");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("Item_Hanger"));
    }

    /// <summary>
    /// 衣架：一般的塑膠三角衣架（寬 40 cm、高約 20 cm，管徑 1.4 cm）＋金屬掛勾（約 8 cm）。依角色比例用公分，不乘 CartoonScale。
    /// 拿法是「握住脖子、衣架倒過來當棍子揮」：中心點在掛勾和衣架身體交接的脖子（握持點），
    /// 三角形朝 +Y、橫桿在 y = 20 cm，掛勾朝 −Y（握在手裡）、勾尖彎向 +X；整個衣架畫在 XY 平面，正面朝 +Z。
    /// 子物件 HitPoint = 橫桿中央，給 ANI09 或之後判斷命中參考。
    /// </summary>
    private static void BuildHanger()
    {
        Material plastic = GetOrCreateMaterial("M_Item_Hanger", new Color(0.45f, 0.72f, 0.95f), 0f, 0.5f);
        Material hook = GetOrCreateMaterial("M_Item_HangerHook", new Color(0.78f, 0.78f, 0.8f), 0.8f, 0.6f);

        var b = new ItemMeshBuilder(2);
        const int seg = 8;
        float bodyRadius = Cm(0.7f);
        float hookRadius = Cm(0.35f);

        // 衣架身體：脖子 → 左肩 → 左端 → 橫桿 → 右端 → 右肩 → 脖子（三角形，轉角有小圓角）
        var body = new List<Vector3>
        {
            VCm(0f, 0f, 0f), VCm(0f, 2.5f, 0f),     // 脖子
            VCm(-18.5f, 17.5f, 0f), VCm(-20f, 19.5f, 0f), // 左肩斜線到左端（轉角）
            VCm(-19f, 20.5f, 0f),                     // 左端圓角
            VCm(19f, 20.5f, 0f),                      // 橫桿
            VCm(20f, 19.5f, 0f), VCm(18.5f, 17.5f, 0f), // 右端圓角到右肩斜線
            VCm(0f, 2.5f, 0f),
        };
        AddPolylineTube(b, 0, body, bodyRadius, seg);

        // 金屬掛勾：從脖子往下 4 cm，再彎一個半徑 2.5 cm 的勾（從左邊往下繞到右邊再往上，共 225°）
        var hookPoints = new List<Vector3> { VCm(0f, 0f, 0f), VCm(0f, -4f, 0f) };
        const float hookArcRadiusCm = 2.5f;
        const int arcSteps = 9;
        for (int i = 1; i <= arcSteps; i++)
        {
            float a = (180f + 225f * i / arcSteps) * Mathf.Deg2Rad;
            hookPoints.Add(VCm(hookArcRadiusCm + hookArcRadiusCm * Mathf.Cos(a), -4f + hookArcRadiusCm * Mathf.Sin(a), 0f));
        }
        AddPolylineTube(b, 1, hookPoints, hookRadius, seg);

        GameObject root = CreateRoot("Item_Hanger", b.ToMesh("Mesh_Item_Hanger"), new[] { plastic, hook });
        AddAnchor(root, "HitPoint", VCm(0f, 20.5f, 0f));
        SavePrefab(root);
    }

    /// <summary>沿一串點畫圓管：每段一個圓柱，接頭補一顆小球（轉彎處才不會有縫）。</summary>
    private static void AddPolylineTube(ItemMeshBuilder b, int sub, List<Vector3> points, float radius, int seg)
    {
        b.AddSphere(sub, points[0], radius, seg, 4);
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector3 dir = points[i + 1] - points[i];
            if (dir.sqrMagnitude < 1e-10f) continue;
            b.AddClosedCylinder(sub, points[i], dir.normalized, 0f, dir.magnitude, radius, seg);
            b.AddSphere(sub, points[i + 1], radius, seg, 4);
        }
    }

    // ─────────────────────────── 共用小工具 ───────────────────────────

    private static string PrefabPath(string name) => PrefabFolder + "/" + name + ".prefab";

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    /// <summary>根物件（中心點）＋子物件 Model（MeshFilter、MeshRenderer）。沒有碰撞體。</summary>
    private static GameObject CreateRoot(string name, Mesh mesh, Material[] materials)
    {
        var root = new GameObject(name);
        var model = new GameObject("Model");
        model.transform.SetParent(root.transform, false);
        model.AddComponent<MeshFilter>().sharedMesh = mesh;
        model.AddComponent<MeshRenderer>().sharedMaterials = materials;
        return root;
    }

    private static void AddAnchor(GameObject root, string name, Vector3 localPosition)
    {
        var anchor = new GameObject(name);
        anchor.transform.SetParent(root.transform, false);
        anchor.transform.localPosition = localPosition;
    }

    private static void SavePrefab(GameObject root)
    {
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(root.name));
        Object.DestroyImmediate(root);
    }

    /// <summary>Mesh 存成 .asset；已經存在就把新資料寫進原本的檔案（GUID 不變）。</summary>
    private static Mesh SaveMesh(Mesh mesh)
    {
        string path = ModelFolder + "/" + mesh.name + ".asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        existing.Clear();
        existing.vertices = mesh.vertices;
        existing.normals = mesh.normals;
        existing.uv = mesh.uv;
        existing.subMeshCount = mesh.subMeshCount;
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            existing.SetTriangles(mesh.GetTriangles(i), i);
        }
        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }

    /// <summary>URP Lit 材質。已經存在就直接用（不覆蓋顏色）。emission 有值時開啟自發光。</summary>
    private static Material GetOrCreateMaterial(string materialName, Color color, float metallic, float smoothness, Color? emission = null)
    {
        string path = MaterialFolder + "/" + materialName + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = materialName };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission.Value);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ─────────────────────────── 組合 Mesh 的工具 ───────────────────────────

    /// <summary>
    /// 把簡單的凸形狀（圓柱、圓錐台、方塊、三角柱、圓角方塊）組合成一個 Mesh，每種材質一個 SubMesh。
    /// 每個三角形都有自己的頂點與法線（平面著色，低多邊形風格）；用形狀內部的一點自動判斷正反面。
    /// </summary>
    private class ItemMeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<int>[] _triangles;

        /// <summary>（選填）加入三角形前先變形每個頂點，例如把菸蒂壓扁、彎曲。</summary>
        public System.Func<Vector3, Vector3> Warp;

        public ItemMeshBuilder(int subMeshCount)
        {
            _triangles = new List<int>[subMeshCount];
            for (int i = 0; i < subMeshCount; i++) _triangles[i] = new List<int>();
        }

        /// <summary>加一個三角形；inside 是這個凸形狀內部的一點，用來讓正面朝外。面積太小（退化）的三角形略過。</summary>
        private void AddTri(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            if (Warp != null)
            {
                a = Warp(a); b = Warp(b); c = Warp(c); inside = Warp(inside);
            }
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-16f) return;
            if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f)
            {
                (b, c) = (c, b);
                n = -n;
            }
            // 不用 n.Normalize()：Unity 的 Normalize 遇到長度小於 0.00001 的向量會回傳 0，
            // 小道具的三角形很小，法線會變成 0、顯示成黑色（D04 口嚼錠邊角的黑色尖角就是這個原因）
            n /= n.magnitude;
            int start = _vertices.Count;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
            _normals.Add(n); _normals.Add(n); _normals.Add(n);
            _triangles[sub].Add(start); _triangles[sub].Add(start + 1); _triangles[sub].Add(start + 2);
        }

        private void AddQuad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            AddTri(sub, a, b, c, inside);
            AddTri(sub, a, c, d, inside);
        }

        /// <summary>
        /// 旋轉體：profile 每個點是（半徑, 沿軸距離），繞 axis 轉一圈。profile 必須圍出一個凸形狀（頭尾半徑為 0 就會封口）。
        /// </summary>
        public void AddLathe(int sub, Vector3 origin, Vector3 axis, List<Vector2> profile, int segments)
        {
            axis.Normalize();
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 v = Vector3.Cross(axis, u).normalized;

            float minT = float.MaxValue, maxT = float.MinValue;
            foreach (Vector2 p in profile) { minT = Mathf.Min(minT, p.y); maxT = Mathf.Max(maxT, p.y); }
            Vector3 inside = origin + axis * ((minT + maxT) * 0.5f);

            for (int i = 0; i < profile.Count - 1; i++)
            {
                for (int j = 0; j < segments; j++)
                {
                    float a0 = Mathf.PI * 2f * j / segments;
                    float a1 = Mathf.PI * 2f * (j + 1) / segments;
                    Vector3 d0 = u * Mathf.Cos(a0) + v * Mathf.Sin(a0);
                    Vector3 d1 = u * Mathf.Cos(a1) + v * Mathf.Sin(a1);
                    Vector2 p0 = profile[i], p1 = profile[i + 1];
                    Vector3 q00 = origin + axis * p0.y + d0 * p0.x;
                    Vector3 q01 = origin + axis * p0.y + d1 * p0.x;
                    Vector3 q10 = origin + axis * p1.y + d0 * p1.x;
                    Vector3 q11 = origin + axis * p1.y + d1 * p1.x;
                    AddTri(sub, q00, q01, q11, inside);
                    AddTri(sub, q00, q11, q10, inside);
                }
            }
        }

        /// <summary>兩端封口的圓柱，沿 axis 從 t0 到 t1。</summary>
        public void AddClosedCylinder(int sub, Vector3 origin, Vector3 axis, float t0, float t1, float radius, int segments)
        {
            AddFrustum(sub, origin, axis, t0, t1, radius, radius, segments);
        }

        /// <summary>兩端封口的圓錐台（兩端半徑可以不同）。</summary>
        public void AddFrustum(int sub, Vector3 origin, Vector3 axis, float t0, float t1, float r0, float r1, int segments)
        {
            AddLathe(sub, origin, axis, new List<Vector2>
            {
                new Vector2(0f, t0), new Vector2(r0, t0), new Vector2(r1, t1), new Vector2(0f, t1),
            }, segments);
        }

        /// <summary>
        /// 沿一條平面曲線（centers，都在同一個平面上，planeNormal 是平面的法線）掃出一條圓管，頭尾不封口。
        /// 橫切面分成 sides 格，pickSub(第幾圈, 第幾格) 決定每一格用哪個 SubMesh（材質），可以做條紋。
        /// </summary>
        public void AddSweptTube(List<Vector3> centers, Vector3 planeNormal, float radius, int sides, System.Func<int, int, int> pickSub)
        {
            int last = centers.Count - 1;
            Vector3 n = planeNormal.normalized;
            var rings = new List<Vector3[]>();
            for (int i = 0; i <= last; i++)
            {
                Vector3 tangent = (centers[Mathf.Min(i + 1, last)] - centers[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 side = Vector3.Cross(tangent, n).normalized;
                var ring = new Vector3[sides];
                for (int j = 0; j < sides; j++)
                {
                    float a = Mathf.PI * 2f * j / sides;
                    ring[j] = centers[i] + (side * Mathf.Cos(a) + n * Mathf.Sin(a)) * radius;
                }
                rings.Add(ring);
            }
            for (int i = 0; i < last; i++)
            {
                Vector3 inside = (centers[i] + centers[i + 1]) * 0.5f;
                for (int j = 0; j < sides; j++)
                {
                    int k = (j + 1) % sides;
                    AddQuad(pickSub(i, j), rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j], inside);
                }
            }
        }

        /// <summary>低多邊形球：center 是球心，segments 是繞一圈的邊數，rings 是從下到上的段數。</summary>
        public void AddSphere(int sub, Vector3 center, float radius, int segments, int rings)
        {
            var profile = new List<Vector2>();
            for (int i = 0; i <= rings; i++)
            {
                float a = Mathf.PI * i / rings;
                profile.Add(new Vector2(radius * Mathf.Sin(a), -radius * Mathf.Cos(a)));
            }
            profile[0] = new Vector2(0f, -radius);
            profile[rings] = new Vector2(0f, radius);
            AddLathe(sub, center, Vector3.up, profile, segments);
        }

        /// <summary>方塊：center 是中心、size 是長寬高，yawDeg 是繞 Y 軸旋轉的角度。</summary>
        public void AddBox(int sub, Vector3 center, Vector3 size, float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + rot * new Vector3(x * h.x, y * h.y, z * h.z);
            Vector3 c000 = P(-1, -1, -1), c100 = P(1, -1, -1), c010 = P(-1, 1, -1), c110 = P(1, 1, -1);
            Vector3 c001 = P(-1, -1, 1), c101 = P(1, -1, 1), c011 = P(-1, 1, 1), c111 = P(1, 1, 1);
            AddQuad(sub, c000, c100, c110, c010, center); // -Z
            AddQuad(sub, c001, c101, c111, c011, center); // +Z
            AddQuad(sub, c000, c001, c011, c010, center); // -X
            AddQuad(sub, c100, c101, c111, c110, center); // +X
            AddQuad(sub, c000, c100, c101, c001, center); // -Y
            AddQuad(sub, c010, c110, c111, c011, center); // +Y
        }

        /// <summary>
        /// 圓角方塊（平放）：bottomCenter 是底面中心，width（X）、depth（Z）、height（Y），四個角圓角半徑 corner，
        /// 上緣再往內斜切 bevel，yawDeg 是繞 Y 軸旋轉的角度。
        /// </summary>
        public void AddRoundedSlab(int sub, Vector3 bottomCenter, float width, float depth, float height, float corner, float bevel, float yawDeg)
        {
            const int cornerSegments = 3;
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            List<Vector2> Outline(float inset)
            {
                var pts = new List<Vector2>();
                float hx = width * 0.5f - corner, hz = depth * 0.5f - corner, cr = Mathf.Max(0.0001f, corner - inset);
                Vector2[] centers = { new Vector2(hx, hz), new Vector2(-hx, hz), new Vector2(-hx, -hz), new Vector2(hx, -hz) };
                for (int c = 0; c < 4; c++)
                {
                    for (int k = 0; k <= cornerSegments; k++)
                    {
                        float a = (90f * c + 90f * k / cornerSegments) * Mathf.Deg2Rad;
                        pts.Add(centers[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * cr);
                    }
                }
                return pts;
            }
            Vector3 W(Vector2 p, float y) => bottomCenter + rot * new Vector3(p.x, y, p.y);

            List<Vector2> outer = Outline(0f);
            List<Vector2> inner = Outline(bevel);
            float sideTop = height - bevel;
            Vector3 inside = bottomCenter + Vector3.up * (height * 0.5f);
            Vector3 bottomMid = W(Vector2.zero, 0f), topMid = W(Vector2.zero, height);
            int n = outer.Count;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                AddTri(sub, bottomMid, W(outer[i], 0f), W(outer[j], 0f), inside);                                    // 底面
                AddQuad(sub, W(outer[i], 0f), W(outer[j], 0f), W(outer[j], sideTop), W(outer[i], sideTop), inside); // 側面
                AddQuad(sub, W(outer[i], sideTop), W(outer[j], sideTop), W(inner[j], height), W(inner[i], height), inside); // 斜切
                AddTri(sub, topMid, W(inner[i], height), W(inner[j], height), inside);                               // 頂面
            }
        }

        /// <summary>三角柱：三角形畫在 XY 平面（相對於 center），沿 Z 從 z0 擠出到 z1。</summary>
        public void AddTriPrism(int sub, Vector3 center, Vector2 a, Vector2 b, Vector2 c, float z0, float z1)
        {
            Vector3 P(Vector2 p, float z) => center + new Vector3(p.x, p.y, z);
            Vector3 inside = center + new Vector3((a.x + b.x + c.x) / 3f, (a.y + b.y + c.y) / 3f, (z0 + z1) * 0.5f);
            AddTri(sub, P(a, z0), P(b, z0), P(c, z0), inside);
            AddTri(sub, P(a, z1), P(b, z1), P(c, z1), inside);
            AddQuad(sub, P(a, z0), P(b, z0), P(b, z1), P(a, z1), inside);
            AddQuad(sub, P(b, z0), P(c, z0), P(c, z1), P(b, z1), inside);
            AddQuad(sub, P(c, z0), P(a, z0), P(a, z1), P(c, z1), inside);
        }

        /// <summary>輸出成 Mesh 並存檔（已存在就覆寫內容、GUID 不變）。</summary>
        public Mesh ToMesh(string meshName)
        {
            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, new List<Vector2>(new Vector2[_vertices.Count]));
            mesh.subMeshCount = _triangles.Length;
            for (int i = 0; i < _triangles.Length; i++) mesh.SetTriangles(_triangles[i], i);
            mesh.RecalculateBounds();
            return SaveMesh(mesh);
        }
    }
}

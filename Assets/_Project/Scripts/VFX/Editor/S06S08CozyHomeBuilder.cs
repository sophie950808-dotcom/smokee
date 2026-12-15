using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// S06（故事一：小男孩與爸爸的家）＋ S08（故事三：老奶奶與阿公的老家）溫馨居家佈置工具：
/// 1. 自動用射線偵測室內四面牆壁距離，鋪設與外面草地截然不同的「溫馨木紋地板（IndoorWoodFloor）」。
/// 2. 沿著牆面加上立體「居家木大門（含門框、門片、金屬門把與門口地墊）」。
/// 3. 豐富填滿客廳、餐廳、書櫃／邊櫃、落地燈、室內盆栽與故事專屬道具（中央留出順暢走道不擋 NPC）。
/// 4. 不動故事二與 BOSS 區的任何設定！
/// </summary>
public static class S06S08CozyHomeBuilder
{
    private const string Folder = "Assets/_Project/Models/CozyHome";

    [MenuItem("Smokee/B - 場景佈置與音效/S06＋S08：一鍵佈置溫馨的家（木地板＋大門＋豐富家具）")]
    public static void BuildCozyHomes()
    {
        EnsureFolder(Folder);
        var report = new StringBuilder();

        // 1. 建立溫馨木紋地板貼圖（淺暖橡木給故事一、深胡桃木給故事三）與 URP 材質
        Texture2D lightWoodTex = CreateWoodPlankTexture(Folder + "/Tex_LightWoodFloor.png",
            new Color(0.82f, 0.67f, 0.48f), new Color(0.74f, 0.58f, 0.40f), new Color(0.58f, 0.44f, 0.28f));
        Texture2D warmDarkWoodTex = CreateWoodPlankTexture(Folder + "/Tex_WarmDarkWoodFloor.png",
            new Color(0.62f, 0.43f, 0.27f), new Color(0.55f, 0.37f, 0.22f), new Color(0.40f, 0.26f, 0.15f));

        Material matFloorLight = CreateOrUpdateMat(Folder + "/Mat_Home_FloorLight.mat", Color.white, 0.22f, lightWoodTex, new Vector2(4f, 4f));
        Material matFloorDark = CreateOrUpdateMat(Folder + "/Mat_Home_FloorDark.mat", Color.white, 0.25f, warmDarkWoodTex, new Vector2(4f, 4f));

        Material matWood = CreateOrUpdateMat(Folder + "/Mat_Home_Wood.mat", new Color(0.72f, 0.50f, 0.30f), 0.18f);
        Material matWalnut = CreateOrUpdateMat(Folder + "/Mat_Home_Walnut.mat", new Color(0.42f, 0.27f, 0.17f), 0.20f);
        Material matCreamSofa = CreateOrUpdateMat(Folder + "/Mat_Home_CreamSofa.mat", new Color(0.93f, 0.88f, 0.78f), 0.08f);
        Material matCushionOrange = CreateOrUpdateMat(Folder + "/Mat_Home_CushionOrange.mat", new Color(0.92f, 0.56f, 0.30f), 0.08f);
        Material matCushionRed = CreateOrUpdateMat(Folder + "/Mat_Home_CushionRed.mat", new Color(0.66f, 0.22f, 0.22f), 0.08f);
        Material matRugWarm = CreateOrUpdateMat(Folder + "/Mat_Home_RugWarm.mat", new Color(0.86f, 0.70f, 0.52f), 0.05f);
        Material matRugRetro = CreateOrUpdateMat(Folder + "/Mat_Home_RugRetro.mat", new Color(0.70f, 0.34f, 0.26f), 0.05f);
        Material matDoorWood = CreateOrUpdateMat(Folder + "/Mat_Home_DoorWood.mat", new Color(0.56f, 0.36f, 0.21f), 0.22f);
        Material matBrass = CreateOrUpdateMat(Folder + "/Mat_Home_Brass.mat", new Color(0.90f, 0.74f, 0.28f), 0.65f);
        Material matDark = CreateOrUpdateMat(Folder + "/Mat_Home_Dark.mat", new Color(0.16f, 0.18f, 0.21f), 0.25f);
        Material matWhite = CreateOrUpdateMat(Folder + "/Mat_Home_White.mat", new Color(0.96f, 0.95f, 0.92f), 0.12f);
        Material matPot = CreateOrUpdateMat(Folder + "/Mat_Home_Pot.mat", new Color(0.70f, 0.44f, 0.32f), 0.15f);
        Material matLeaf = CreateOrUpdateMat(Folder + "/Mat_Home_Leaf.mat", new Color(0.38f, 0.66f, 0.30f), 0.12f);
        Material matLampShade = CreateOrUpdateMat(Folder + "/Mat_Home_LampShade.mat", new Color(1f, 0.93f, 0.76f), 0.1f, null, null, new Color(1f, 0.88f, 0.62f) * 1.4f);
        Material matBook1 = CreateOrUpdateMat(Folder + "/Mat_Home_BookBlue.mat", new Color(0.30f, 0.52f, 0.78f), 0.12f);
        Material matBook2 = CreateOrUpdateMat(Folder + "/Mat_Home_BookGreen.mat", new Color(0.36f, 0.65f, 0.45f), 0.12f);
        Material matBook3 = CreateOrUpdateMat(Folder + "/Mat_Home_BookYellow.mat", new Color(0.92f, 0.76f, 0.32f), 0.12f);
        Material matMetal = CreateOrUpdateMat(Folder + "/Mat_Home_Metal.mat", new Color(0.72f, 0.75f, 0.79f), 0.55f);

        AssetDatabase.SaveAssets();

        // 2. 佈置 S06：故事一「小男孩與爸爸的家」（溫馨現代小家庭）
        BuildStory1Home(report, matFloorLight, matWood, matWalnut, matCreamSofa, matCushionOrange,
            matRugWarm, matDoorWood, matBrass, matDark, matWhite, matPot, matLeaf, matLampShade, matBook1, matBook2, matBook3);

        // 3. 佈置 S08：故事三「老奶奶與阿公的老家」（懷舊溫馨老家）
        BuildStory3Home(report, matFloorDark, matWood, matWalnut, matCushionRed, matRugRetro,
            matDoorWood, matBrass, matDark, matWhite, matPot, matLeaf, matLampShade, matBook1, matBook2, matBook3, matMetal);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        string summary = report + "\n（每個家的家具都打包在 Story1_CozyHome_S06 / Story3_CozyHome_S08，隨時可點開微調單一家具或整組移動！）\n記得按 Ctrl + S 儲存 GameScene 喔！";
        Debug.Log("[S06+S08]\n" + summary);
        EditorUtility.DisplayDialog("S06＋S08 溫馨的家佈置完成", summary, "太棒了，我去按 Ctrl+S 存檔");
    }

    private static void BuildStory1Home(StringBuilder report,
        Material matFloor, Material matWood, Material matWalnut, Material matSofa, Material matCushion,
        Material matRug, Material matDoor, Material matBrass, Material matDark, Material matWhite,
        Material matPot, Material matLeaf, Material matLamp, Material matBook1, Material matBook2, Material matBook3)
    {
        GameObject loc = FindSceneObjectIncludingInactive("StoryLocation_1");
        if (loc == null) { report.AppendLine("• 找不到 StoryLocation_1"); return; }

        RemoveChildIfExists(loc.transform, "Story1_Props_S06");
        RemoveChildIfExists(loc.transform, "Story1_CozyHome_S06");

        GameObject root = CreateGroundedGroup("Story1_CozyHome_S06", loc.transform, out float halfW, out float halfD);

        // 1. 溫馨淺橡木地板（鋪滿室內，蓋過外面的綠草）
        CreateBox("IndoorWoodFloor", root.transform, matFloor, new Vector3(0f, 0.02f, 0f), Quaternion.identity, new Vector3(halfW * 2f, 0.04f, halfD * 2f));

        // 2. 居家木大門＋門框＋金屬門把＋地墊（貼在後方牆面）
        BuildFrontDoor(root.transform, new Vector3(0f, 0.04f, -halfD + 0.16f), Quaternion.identity, matDoor, matWalnut, matBrass, matRug);

        // 3. 左側：溫馨客廳區（地毯＋雙人布沙發＋暖橘抱枕＋矮茶几＋小男孩畫紙與蠟筆＋落地燈）
        float lx = -halfW + 1.35f;
        CreateBox("LivingRug", root.transform, matRug, new Vector3(lx + 1.0f, 0.05f, 0.4f), Quaternion.identity, new Vector3(2.8f, 0.02f, 3.2f));
        BuildModernSofa(root.transform, "ModernSofa", new Vector3(lx, 0.04f, 0.4f), Quaternion.Euler(0f, 90f, 0f), matSofa, matCushion, matWood);
        BuildCoffeeTableWithCrayons(root.transform, new Vector3(lx + 1.45f, 0.04f, 0.4f), matWood, matWhite, matBook1, matCushion, matBook3);
        BuildFloorLamp(root.transform, "LivingFloorLamp", new Vector3(lx - 0.1f, 0.04f, 2.25f), matWalnut, matLamp, 5.0f);

        // 4. 右側：電視櫃＋電視＋落地書櫃（塞滿彩色書本與全家福相框）
        float rx = halfW - 1.10f;
        BuildTvConsole(root.transform, new Vector3(rx, 0.04f, 0.4f), Quaternion.Euler(0f, -90f, 0f), matWood, matWalnut, matDark);
        BuildBookshelf(root.transform, "FamilyBookshelf", new Vector3(rx + 0.15f, 0.04f, -2.0f), Quaternion.Euler(0f, -90f, 0f),
            matWood, matBook1, matBook2, matBook3, matWhite);

        // 5. 前方角落：溫馨四人小餐桌＋4 張餐椅
        BuildDiningSet(root.transform, new Vector3(-halfW + 2.2f, 0.04f, halfD - 1.75f), matWood, matWalnut, matWhite);

        // 6. 四角室內綠植盆栽＋溫暖客廳吸頂光
        BuildIndoorPlant(root.transform, "HomePlant_1", new Vector3(rx, 0.04f, 2.35f), matPot, matLeaf, 1.15f);
        BuildIndoorPlant(root.transform, "HomePlant_2", new Vector3(-halfW + 0.85f, 0.04f, -halfD + 0.95f), matPot, matLeaf, 0.95f);
        BuildIndoorPlant(root.transform, "HomePlant_3", new Vector3(halfW - 0.85f, 0.04f, halfD - 0.95f), matPot, matLeaf, 1.05f);
        AddRoomWarmLight(root.transform, new Vector3(0f, 3.2f, 0f), new Color(1f, 0.94f, 0.82f), 5.5f, 14f);

        report.AppendLine($"✔ S06（故事一小男孩的家）：已鋪設淺橡木地板（{halfW * 2f:F1}m × {halfD * 2f:F1}m）、加上大門，並佈置客廳沙發、蠟筆茶几、電視櫃、書櫃、餐桌椅與盆栽");
    }

    private static void BuildStory3Home(StringBuilder report,
        Material matFloor, Material matWood, Material matWalnut, Material matCushionRed, Material matRugRetro,
        Material matDoor, Material matBrass, Material matDark, Material matWhite,
        Material matPot, Material matLeaf, Material matLamp, Material matBook1, Material matBook2, Material matBook3, Material matMetal)
    {
        GameObject loc = FindSceneObjectIncludingInactive("StoryLocation_3");
        if (loc == null) { report.AppendLine("• 找不到 StoryLocation_3"); return; }

        RemoveChildIfExists(loc.transform, "Story3_Props_S08");
        RemoveChildIfExists(loc.transform, "Story3_CozyHome_S08");

        GameObject root = CreateGroundedGroup("Story3_CozyHome_S08", loc.transform, out float halfW, out float halfD);

        // 1. 懷舊深胡桃木地板（鋪滿室內，與外面草地明顯區隔）
        CreateBox("IndoorWoodFloor", root.transform, matFloor, new Vector3(0f, 0.02f, 0f), Quaternion.identity, new Vector3(halfW * 2f, 0.04f, halfD * 2f));

        // 2. 懷舊木大門＋門框＋黃銅門把＋紅地墊
        BuildFrontDoor(root.transform, new Vector3(0f, 0.04f, -halfD + 0.16f), Quaternion.identity, matWalnut, matDoor, matBrass, matRugRetro);

        // 3. 左側：懷舊三人木沙發（酒紅軟墊）＋大地紅地毯＋原木茶几（茶壺＋兩杯茶＋打開的金婚相簿）
        float lx = -halfW + 1.35f;
        CreateBox("RetroRug", root.transform, matRugRetro, new Vector3(lx + 1.05f, 0.05f, 0.4f), Quaternion.identity, new Vector3(2.9f, 0.02f, 3.4f));
        BuildModernSofa(root.transform, "GrandpaWoodSofa", new Vector3(lx, 0.04f, 0.4f), Quaternion.Euler(0f, 90f, 0f), matCushionRed, matWhite, matWalnut);
        BuildTeaTableWithAlbum(root.transform, new Vector3(lx + 1.48f, 0.04f, 0.4f), matWalnut, matMetal, matWhite, matCushionRed, matBrass);
        BuildRetroFan(root.transform, new Vector3(lx + 0.25f, 0.04f, 2.35f), matMetal, matDark);

        // 4. 右側：懷舊木斗櫃＋復古檯燈＋夫妻相框＋高書櫃
        float rx = halfW - 1.10f;
        BuildSideboardCabinet(root.transform, new Vector3(rx, 0.04f, 0.5f), Quaternion.Euler(0f, -90f, 0f), matWalnut, matBrass, matLamp, matWhite);
        BuildBookshelf(root.transform, "MemoryBookshelf", new Vector3(rx + 0.15f, 0.04f, -2.0f), Quaternion.Euler(0f, -90f, 0f),
            matWalnut, matBook1, matBook2, matBook3, matWhite);

        // 5. 前方角落：實木圓形／方形小餐桌＋餐椅＋落地燈
        BuildDiningSet(root.transform, new Vector3(-halfW + 2.2f, 0.04f, halfD - 1.75f), matWalnut, matDoor, matWhite);
        BuildFloorLamp(root.transform, "RetroFloorLamp", new Vector3(halfW - 1.1f, 0.04f, halfD - 1.1f), matWalnut, matLamp, 4.5f);

        // 6. 懷舊室內盆栽與暖黃老家燈光
        BuildIndoorPlant(root.transform, "GrandmaPlant_1", new Vector3(-halfW + 0.85f, 0.04f, -halfD + 0.95f), matPot, matLeaf, 1.15f);
        BuildIndoorPlant(root.transform, "GrandmaPlant_2", new Vector3(halfW - 0.85f, 0.04f, -halfD + 0.95f), matPot, matLeaf, 1.0f);
        BuildIndoorPlant(root.transform, "GrandmaPlant_3", new Vector3(rx, 0.04f, 2.35f), matPot, matLeaf, 1.2f);
        AddRoomWarmLight(root.transform, new Vector3(0f, 3.2f, 0f), new Color(1f, 0.88f, 0.68f), 5.5f, 14f);

        report.AppendLine($"✔ S08（故事三阿公阿嬤老家）：已鋪設深胡桃木地板（{halfW * 2f:F1}m × {halfD * 2f:F1}m）、加上大門，並佈置懷舊木沙發、茶壺相簿茶几、復古電風扇、斗櫃檯燈、書櫃、餐桌椅與盆栽");
    }

    // ==================== 空間自動量測與家具積木 ====================

    private static GameObject CreateGroundedGroup(string name, Transform parent, out float halfW, out float halfD)
    {
        GameObject group = new GameObject(name);
        group.transform.SetParent(parent, false);
        group.transform.localPosition = Vector3.zero;
        group.transform.localRotation = Quaternion.identity;

        Vector3 center = group.transform.position;
        if (Physics.Raycast(center + Vector3.up * 3f, Vector3.down, out RaycastHit floorHit, 12f, ~0, QueryTriggerInteraction.Ignore))
        {
            center.y = floorHit.point.y;
            group.transform.position = center;
        }

        // 往四面牆打射線偵測實際室內大小（找不到牆時預設 4.8m 半寬）
        Vector3 eye = center + Vector3.up * 1.4f;
        float distR = ProbeWall(eye, Vector3.right, 4.8f);
        float distL = ProbeWall(eye, Vector3.left, 4.8f);
        float distF = ProbeWall(eye, Vector3.forward, 4.8f);
        float distB = ProbeWall(eye, Vector3.back, 4.8f);

        halfW = Mathf.Clamp(Mathf.Min(distR, distL) - 0.15f, 3.8f, 6.2f);
        halfD = Mathf.Clamp(Mathf.Min(distF, distB) - 0.15f, 3.8f, 6.2f);

        Undo.RegisterCreatedObjectUndo(group, "Create " + name);
        return group;
    }

    private static float ProbeWall(Vector3 origin, Vector3 dir, float fallback)
    {
        if (Physics.Raycast(origin, dir, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= 2.5f) return hit.distance;
        }
        return fallback;
    }

    private static void BuildFrontDoor(Transform parent, Vector3 pos, Quaternion rot,
        Material matDoor, Material matFrame, Material matBrass, Material matMat)
    {
        GameObject door = new GameObject("IndoorFrontDoor");
        door.transform.SetParent(parent, false);
        door.transform.localPosition = pos;
        door.transform.localRotation = rot;

        // 門框
        CreateBox("Frame_L", door.transform, matFrame, new Vector3(-0.62f, 1.12f, 0f), Quaternion.identity, new Vector3(0.12f, 2.24f, 0.16f));
        CreateBox("Frame_R", door.transform, matFrame, new Vector3(0.62f, 1.12f, 0f), Quaternion.identity, new Vector3(0.12f, 2.24f, 0.16f));
        CreateBox("Frame_Top", door.transform, matFrame, new Vector3(0f, 2.24f, 0f), Quaternion.identity, new Vector3(1.36f, 0.12f, 0.16f));
        // 實木門片與裝飾線板
        CreateBox("DoorLeaf", door.transform, matDoor, new Vector3(0f, 1.09f, 0f), Quaternion.identity, new Vector3(1.12f, 2.18f, 0.08f), addCol: true);
        CreateBox("Panel_Top", door.transform, matFrame, new Vector3(0f, 1.56f, 0.045f), Quaternion.identity, new Vector3(0.76f, 0.68f, 0.02f));
        CreateBox("Panel_Bot", door.transform, matFrame, new Vector3(0f, 0.64f, 0.045f), Quaternion.identity, new Vector3(0.76f, 0.68f, 0.02f));
        // 黃銅圓門把
        CreateSphere("DoorKnob", door.transform, matBrass, new Vector3(0.42f, 1.02f, 0.09f), Vector3.one * 0.10f);
        // 門口迎賓地墊
        CreateBox("WelcomeMat", door.transform, matMat, new Vector3(0f, 0.015f, 0.55f), Quaternion.identity, new Vector3(1.15f, 0.03f, 0.65f));
    }

    private static void BuildModernSofa(Transform parent, string name, Vector3 pos, Quaternion rot,
        Material matBody, Material matPillow, Material matLegs)
    {
        GameObject s = new GameObject(name);
        s.transform.SetParent(parent, false);
        s.transform.localPosition = pos;
        s.transform.localRotation = rot;

        CreateBox("SeatBase", s.transform, matBody, new Vector3(0f, 0.34f, 0f), Quaternion.identity, new Vector3(2.35f, 0.32f, 0.92f), addCol: true);
        CreateBox("Backrest", s.transform, matBody, new Vector3(0f, 0.74f, -0.36f), Quaternion.Euler(-8f, 0f, 0f), new Vector3(2.35f, 0.62f, 0.22f));
        CreateBox("Arm_L", s.transform, matBody, new Vector3(-1.08f, 0.54f, 0f), Quaternion.identity, new Vector3(0.20f, 0.44f, 0.92f));
        CreateBox("Arm_R", s.transform, matBody, new Vector3(1.08f, 0.54f, 0f), Quaternion.identity, new Vector3(0.20f, 0.44f, 0.92f));
        // 兩個可愛抱枕
        CreateBox("Pillow_L", s.transform, matPillow, new Vector3(-0.68f, 0.64f, -0.14f), Quaternion.Euler(-12f, 14f, 8f), new Vector3(0.42f, 0.36f, 0.16f));
        CreateBox("Pillow_R", s.transform, matPillow, new Vector3(0.68f, 0.64f, -0.14f), Quaternion.Euler(-12f, -16f, -6f), new Vector3(0.42f, 0.36f, 0.16f));
        // 四支木腳
        CreateBox("Leg_1", s.transform, matLegs, new Vector3(-1.02f, 0.09f, 0.35f), Quaternion.identity, new Vector3(0.08f, 0.18f, 0.08f));
        CreateBox("Leg_2", s.transform, matLegs, new Vector3(1.02f, 0.09f, 0.35f), Quaternion.identity, new Vector3(0.08f, 0.18f, 0.08f));
        CreateBox("Leg_3", s.transform, matLegs, new Vector3(-1.02f, 0.09f, -0.35f), Quaternion.identity, new Vector3(0.08f, 0.18f, 0.08f));
        CreateBox("Leg_4", s.transform, matLegs, new Vector3(1.02f, 0.09f, -0.35f), Quaternion.identity, new Vector3(0.08f, 0.18f, 0.08f));
    }

    private static void BuildCoffeeTableWithCrayons(Transform parent, Vector3 pos,
        Material matWood, Material matPaper, Material matCrayon1, Material matCrayon2, Material matCrayon3)
    {
        GameObject t = new GameObject("CoffeeTable_Drawing");
        t.transform.SetParent(parent, false);
        t.transform.localPosition = pos;

        CreateBox("Top", t.transform, matWood, new Vector3(0f, 0.44f, 0f), Quaternion.identity, new Vector3(0.85f, 0.06f, 1.35f), addCol: true);
        CreateBox("Leg1", t.transform, matWood, new Vector3(-0.34f, 0.21f, 0.56f), Quaternion.identity, new Vector3(0.07f, 0.42f, 0.07f));
        CreateBox("Leg2", t.transform, matWood, new Vector3(0.34f, 0.21f, 0.56f), Quaternion.identity, new Vector3(0.07f, 0.42f, 0.07f));
        CreateBox("Leg3", t.transform, matWood, new Vector3(-0.34f, 0.21f, -0.56f), Quaternion.identity, new Vector3(0.07f, 0.42f, 0.07f));
        CreateBox("Leg4", t.transform, matWood, new Vector3(0.34f, 0.21f, -0.56f), Quaternion.identity, new Vector3(0.07f, 0.42f, 0.07f));

        // 小男孩的畫紙與三支彩色蠟筆
        CreateBox("DrawingPaper", t.transform, matPaper, new Vector3(0f, 0.48f, 0.05f), Quaternion.Euler(0f, 8f, 0f), new Vector3(0.45f, 0.01f, 0.34f));
        CreateCyl("Crayon_Blue", t.transform, matCrayon1, new Vector3(0.18f, 0.49f, -0.26f), Quaternion.Euler(0f, 25f, 90f), new Vector3(0.025f, 0.08f, 0.025f));
        CreateCyl("Crayon_Orange", t.transform, matCrayon2, new Vector3(0.12f, 0.49f, -0.32f), Quaternion.Euler(0f, -15f, 90f), new Vector3(0.025f, 0.08f, 0.025f));
        CreateCyl("Crayon_Yellow", t.transform, matCrayon3, new Vector3(0.05f, 0.49f, -0.28f), Quaternion.Euler(0f, 40f, 90f), new Vector3(0.025f, 0.08f, 0.025f));
    }

    private static void BuildTeaTableWithAlbum(Transform parent, Vector3 pos,
        Material matWood, Material matMetal, Material matWhite, Material matAlbum, Material matBrass)
    {
        GameObject t = new GameObject("TeaTable_Album");
        t.transform.SetParent(parent, false);
        t.transform.localPosition = pos;

        CreateBox("Top", t.transform, matWood, new Vector3(0f, 0.46f, 0f), Quaternion.identity, new Vector3(0.90f, 0.07f, 1.45f), addCol: true);
        CreateBox("Shelf", t.transform, matWood, new Vector3(0f, 0.18f, 0f), Quaternion.identity, new Vector3(0.76f, 0.04f, 1.25f));
        CreateBox("Leg1", t.transform, matWood, new Vector3(-0.36f, 0.22f, 0.62f), Quaternion.identity, new Vector3(0.08f, 0.44f, 0.08f));
        CreateBox("Leg2", t.transform, matWood, new Vector3(0.36f, 0.22f, 0.62f), Quaternion.identity, new Vector3(0.08f, 0.44f, 0.08f));
        CreateBox("Leg3", t.transform, matWood, new Vector3(-0.36f, 0.22f, -0.62f), Quaternion.identity, new Vector3(0.08f, 0.44f, 0.08f));
        CreateBox("Leg4", t.transform, matWood, new Vector3(0.36f, 0.22f, -0.62f), Quaternion.identity, new Vector3(0.08f, 0.44f, 0.08f));

        // 懷舊茶壺＋兩個茶杯＋厚厚的金婚相簿
        CreateCyl("Teapot", t.transform, matMetal, new Vector3(-0.08f, 0.59f, 0.34f), Quaternion.identity, new Vector3(0.22f, 0.10f, 0.22f));
        CreateCyl("Cup_1", t.transform, matWhite, new Vector3(0.18f, 0.54f, 0.22f), Quaternion.identity, new Vector3(0.09f, 0.05f, 0.09f));
        CreateCyl("Cup_2", t.transform, matWhite, new Vector3(0.16f, 0.54f, 0.44f), Quaternion.identity, new Vector3(0.09f, 0.05f, 0.09f));
        CreateBox("GoldenWeddingAlbum", t.transform, matAlbum, new Vector3(0.02f, 0.52f, -0.25f), Quaternion.Euler(0f, -12f, 0f), new Vector3(0.42f, 0.06f, 0.54f));
        CreateBox("AlbumGoldTrim", t.transform, matBrass, new Vector3(0.02f, 0.555f, -0.25f), Quaternion.Euler(0f, -12f, 0f), new Vector3(0.28f, 0.01f, 0.12f));
    }

    private static void BuildTvConsole(Transform parent, Vector3 pos, Quaternion rot,
        Material matWood, Material matDarkWood, Material matScreen)
    {
        GameObject tv = new GameObject("TvConsole");
        tv.transform.SetParent(parent, false);
        tv.transform.localPosition = pos;
        tv.transform.localRotation = rot;

        CreateBox("Cabinet", tv.transform, matWood, new Vector3(0f, 0.28f, 0f), Quaternion.identity, new Vector3(1.95f, 0.56f, 0.52f), addCol: true);
        CreateBox("TvStand", tv.transform, matDarkWood, new Vector3(0f, 0.62f, 0f), Quaternion.identity, new Vector3(0.45f, 0.12f, 0.24f));
        CreateBox("TvFrame", tv.transform, matScreen, new Vector3(0f, 1.15f, 0f), Quaternion.identity, new Vector3(1.48f, 0.88f, 0.08f));
    }

    private static void BuildSideboardCabinet(Transform parent, Vector3 pos, Quaternion rot,
        Material matWood, Material matBrass, Material matLamp, Material matWhite)
    {
        GameObject cab = new GameObject("RetroSideboard");
        cab.transform.SetParent(parent, false);
        cab.transform.localPosition = pos;
        cab.transform.localRotation = rot;

        CreateBox("Body", cab.transform, matWood, new Vector3(0f, 0.46f, 0f), Quaternion.identity, new Vector3(1.85f, 0.92f, 0.54f), addCol: true);
        CreateSphere("Handle_L", cab.transform, matBrass, new Vector3(-0.42f, 0.62f, 0.29f), Vector3.one * 0.07f);
        CreateSphere("Handle_R", cab.transform, matBrass, new Vector3(0.42f, 0.62f, 0.29f), Vector3.one * 0.07f);
        // 復古桌燈＋老夫妻相框
        CreateCyl("TableLampBase", cab.transform, matBrass, new Vector3(-0.55f, 1.04f, 0f), Quaternion.identity, new Vector3(0.18f, 0.12f, 0.18f));
        CreateCyl("TableLampShade", cab.transform, matLamp, new Vector3(-0.55f, 1.28f, 0f), Quaternion.identity, new Vector3(0.36f, 0.16f, 0.36f));
        CreateBox("CouplePhotoFrame", cab.transform, matWood, new Vector3(0.42f, 1.08f, 0.04f), Quaternion.Euler(-12f, -15f, 0f), new Vector3(0.34f, 0.28f, 0.04f));
        CreateBox("CouplePhotoInner", cab.transform, matWhite, new Vector3(0.42f, 1.08f, 0.06f), Quaternion.Euler(-12f, -15f, 0f), new Vector3(0.26f, 0.20f, 0.01f));
    }

    private static void BuildBookshelf(Transform parent, string name, Vector3 pos, Quaternion rot,
        Material matWood, Material b1, Material b2, Material b3, Material matWhite)
    {
        GameObject bs = new GameObject(name);
        bs.transform.SetParent(parent, false);
        bs.transform.localPosition = pos;
        bs.transform.localRotation = rot;

        CreateBox("Back", bs.transform, matWood, new Vector3(0f, 1.05f, -0.18f), Quaternion.identity, new Vector3(1.25f, 2.10f, 0.05f), addCol: true);
        CreateBox("Side_L", bs.transform, matWood, new Vector3(-0.60f, 1.05f, 0f), Quaternion.identity, new Vector3(0.06f, 2.10f, 0.40f));
        CreateBox("Side_R", bs.transform, matWood, new Vector3(0.60f, 1.05f, 0f), Quaternion.identity, new Vector3(0.06f, 2.10f, 0.40f));

        Material[] books = { b1, b2, b3, matWhite };
        for (int row = 0; row < 4; row++)
        {
            float sy = 0.25f + row * 0.52f;
            CreateBox("Shelf_" + row, bs.transform, matWood, new Vector3(0f, sy, 0f), Quaternion.identity, new Vector3(1.18f, 0.05f, 0.38f));
            for (int k = 0; k < 5; k++)
            {
                float bx = -0.42f + k * 0.20f;
                CreateBox($"Book_{row}_{k}", bs.transform, books[(row + k) % books.Length],
                    new Vector3(bx, sy + 0.18f, 0.02f), Quaternion.identity, new Vector3(0.11f, 0.30f, 0.24f));
            }
        }
        CreateBox("TopCap", bs.transform, matWood, new Vector3(0f, 2.10f, 0f), Quaternion.identity, new Vector3(1.28f, 0.06f, 0.42f));
    }

    private static void BuildDiningSet(Transform parent, Vector3 pos, Material matWood, Material matDark, Material matWhite)
    {
        GameObject d = new GameObject("DiningNook");
        d.transform.SetParent(parent, false);
        d.transform.localPosition = pos;

        CreateBox("DiningTop", d.transform, matWood, new Vector3(0f, 0.76f, 0f), Quaternion.identity, new Vector3(1.45f, 0.07f, 1.05f), addCol: true);
        CreateBox("DLeg1", d.transform, matDark, new Vector3(-0.62f, 0.37f, 0.42f), Quaternion.identity, new Vector3(0.08f, 0.74f, 0.08f));
        CreateBox("DLeg2", d.transform, matDark, new Vector3(0.62f, 0.37f, 0.42f), Quaternion.identity, new Vector3(0.08f, 0.74f, 0.08f));
        CreateBox("DLeg3", d.transform, matDark, new Vector3(-0.62f, 0.37f, -0.42f), Quaternion.identity, new Vector3(0.08f, 0.74f, 0.08f));
        CreateBox("DLeg4", d.transform, matDark, new Vector3(0.62f, 0.37f, -0.42f), Quaternion.identity, new Vector3(0.08f, 0.74f, 0.08f));
        // 餐盤與花瓶裝飾
        CreateCyl("CenterPlate", d.transform, matWhite, new Vector3(0f, 0.81f, 0f), Quaternion.identity, new Vector3(0.32f, 0.02f, 0.32f));

        // 4 張小餐椅
        BuildChair(d.transform, "Chair_1", new Vector3(-0.38f, 0f, 0.72f), Quaternion.Euler(0f, 180f, 0f), matWood, matDark);
        BuildChair(d.transform, "Chair_2", new Vector3(0.38f, 0f, 0.72f), Quaternion.Euler(0f, 180f, 0f), matWood, matDark);
        BuildChair(d.transform, "Chair_3", new Vector3(-0.38f, 0f, -0.72f), Quaternion.identity, matWood, matDark);
        BuildChair(d.transform, "Chair_4", new Vector3(0.38f, 0f, -0.72f), Quaternion.identity, matWood, matDark);
    }

    private static void BuildChair(Transform parent, string name, Vector3 pos, Quaternion rot, Material matSeat, Material matLeg)
    {
        GameObject c = new GameObject(name);
        c.transform.SetParent(parent, false);
        c.transform.localPosition = pos;
        c.transform.localRotation = rot;
        CreateBox("Seat", c.transform, matSeat, new Vector3(0f, 0.44f, 0f), Quaternion.identity, new Vector3(0.46f, 0.06f, 0.46f));
        CreateBox("Back", c.transform, matLeg, new Vector3(0f, 0.72f, -0.20f), Quaternion.identity, new Vector3(0.46f, 0.50f, 0.06f));
        CreateBox("Base", c.transform, matLeg, new Vector3(0f, 0.22f, 0f), Quaternion.identity, new Vector3(0.38f, 0.44f, 0.38f));
    }

    private static void BuildFloorLamp(Transform parent, string name, Vector3 pos, Material matPole, Material matShade, float intensity)
    {
        GameObject l = new GameObject(name);
        l.transform.SetParent(parent, false);
        l.transform.localPosition = pos;
        CreateCyl("Base", l.transform, matPole, new Vector3(0f, 0.03f, 0f), Quaternion.identity, new Vector3(0.38f, 0.03f, 0.38f));
        CreateCyl("Pole", l.transform, matPole, new Vector3(0f, 0.85f, 0f), Quaternion.identity, new Vector3(0.05f, 0.85f, 0.05f));
        CreateCyl("Shade", l.transform, matShade, new Vector3(0f, 1.72f, 0f), Quaternion.identity, new Vector3(0.42f, 0.18f, 0.42f));
        AddRoomWarmLight(l.transform, new Vector3(0f, 1.65f, 0f), new Color(1f, 0.88f, 0.65f), intensity, 8f);
    }

    private static void BuildRetroFan(Transform parent, Vector3 pos, Material matMetal, Material matDark)
    {
        GameObject f = new GameObject("RetroStandingFan");
        f.transform.SetParent(parent, false);
        f.transform.localPosition = pos;
        f.transform.localRotation = Quaternion.Euler(0f, 125f, 0f);
        CreateCyl("Base", f.transform, matDark, new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(0.40f, 0.04f, 0.40f));
        CreateCyl("Stand", f.transform, matMetal, new Vector3(0f, 0.62f, 0f), Quaternion.identity, new Vector3(0.06f, 0.58f, 0.06f));
        CreateCyl("Cage", f.transform, matMetal, new Vector3(0f, 1.24f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.46f, 0.08f, 0.46f));
        CreateCyl("Motor", f.transform, matDark, new Vector3(0f, 1.24f, -0.06f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.16f, 0.12f, 0.16f));
    }

    private static void BuildIndoorPlant(Transform parent, string name, Vector3 pos, Material matPot, Material matLeaf, float scale)
    {
        GameObject p = new GameObject(name);
        p.transform.SetParent(parent, false);
        p.transform.localPosition = pos;
        p.transform.localScale = Vector3.one * scale;
        CreateCyl("Pot", p.transform, matPot, new Vector3(0f, 0.22f, 0f), Quaternion.identity, new Vector3(0.42f, 0.22f, 0.42f), addCol: true);
        CreateSphere("Foliage1", p.transform, matLeaf, new Vector3(0f, 0.62f, 0f), new Vector3(0.62f, 0.58f, 0.62f));
        CreateSphere("Foliage2", p.transform, matLeaf, new Vector3(0.14f, 0.84f, -0.06f), new Vector3(0.42f, 0.40f, 0.42f));
    }

    private static void AddRoomWarmLight(Transform parent, Vector3 localPos, Color color, float intensity, float range)
    {
        GameObject lg = new GameObject("WarmHomeLight");
        lg.transform.SetParent(parent, false);
        lg.transform.localPosition = localPos;
        Light lt = lg.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = color;
        lt.intensity = intensity;
        lt.range = range;
    }

    // ==================== 基礎幾何與材質工具 ====================

    private static GameObject CreateBox(string name, Transform parent, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, bool addCol = false)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (!addCol) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static GameObject CreateCyl(string name, Transform parent, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, bool addCol = false)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        if (!addCol) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static GameObject CreateSphere(string name, Transform parent, Material mat, Vector3 pos, Vector3 scale)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static Texture2D CreateWoodPlankTexture(string assetPath, Color plankA, Color plankB, Color seam)
    {
        const int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        int planks = 8;
        int plankH = size / planks;

        for (int y = 0; y < size; y++)
        {
            int row = y / plankH;
            bool isHorizSeam = (y % plankH) < 2;
            for (int x = 0; x < size; x++)
            {
                int offset = (row % 2 == 0) ? 0 : size / 2;
                int localX = (x + offset) % size;
                bool isVertSeam = localX < 2;
                if (isHorizSeam || isVertSeam)
                {
                    tex.SetPixel(x, y, seam);
                }
                else
                {
                    float grain = Mathf.PerlinNoise(x * 0.04f, y * 0.25f) * 0.14f;
                    Color baseCol = ((row + (localX / (size / 2))) % 2 == 0) ? plankA : plankB;
                    tex.SetPixel(x, y, Color.Lerp(baseCol, seam, grain));
                }
            }
        }
        tex.Apply();
        File.WriteAllBytes(assetPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    private static Material CreateOrUpdateMat(string path, Color color, float smoothness,
        Texture2D tex = null, Vector2? tiling = null, Color? emission = null)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (tex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (tiling.HasValue)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tiling.Value);
                if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", tiling.Value);
            }
        }
        if (emission.HasValue && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void RemoveChildIfExists(Transform parent, string childName)
    {
        Transform t = parent.Find(childName);
        if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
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

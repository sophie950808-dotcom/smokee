using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 第二批一鍵擺放工具（D13＋S06＋S07＋S08＋S09）：
/// 1. D13：建立「禁止吸菸 NO SMOKING」與「吸菸室方向 →」兩款 LowPoly 立牌 Prefab。
/// 2. S06（StoryLocation_1）：公園長椅、小木箱、暖光路燈、散落菸蒂。
/// 3. S07（StoryLocation_2）：戶外圓桌＋雙椅、飲料杯、垃圾桶、禁菸立牌。
/// 4. S08（StoryLocation_3）：騎樓木椅、小茶几、懷舊茶壺茶杯、盆栽。
/// 5. S09（BOSS 戰區域）：街道邊緣 4 盆低矮盆栽＋2 座禁菸立牌＋1 座吸菸室導引牌（不擋閃避路線）。
/// </summary>
public static class D13S0609ScenePropsSetup
{
    private const string Folder = "Assets/_Project/Models/SceneProps";
    private const string NoSmokingSignPath = Folder + "/Sign_NoSmoking_D13.prefab";
    private const string SmokingDirSignPath = Folder + "/Sign_SmokingRoomDir_D13.prefab";

    [MenuItem("Smokee/B - 場景佈置與音效/D13＋S06～S09：一鍵擺放禁菸標示牌與故事／BOSS 區美化道具")]
    public static void BuildAllSceneProps()
    {
        EnsureFolder(Folder);
        var report = new StringBuilder();

        // 共用 URP LowPoly 材質
        Material matPole = CreateOrUpdateMat(Folder + "/Mat_SP_Pole.mat", new Color(0.32f, 0.35f, 0.40f), 0.3f);
        Material matWhite = CreateOrUpdateMat(Folder + "/Mat_SP_White.mat", new Color(0.96f, 0.96f, 0.96f), 0.12f);
        Material matRed = CreateOrUpdateMat(Folder + "/Mat_SP_Red.mat", new Color(0.86f, 0.18f, 0.18f), 0.15f);
        Material matTeal = CreateOrUpdateMat(Folder + "/Mat_SP_Teal.mat", new Color(0.14f, 0.48f, 0.62f), 0.18f);
        Material matWood = CreateOrUpdateMat(Folder + "/Mat_SP_Wood.mat", new Color(0.68f, 0.45f, 0.25f), 0.15f);
        Material matDarkWood = CreateOrUpdateMat(Folder + "/Mat_SP_DarkWood.mat", new Color(0.38f, 0.25f, 0.16f), 0.15f);
        Material matMetal = CreateOrUpdateMat(Folder + "/Mat_SP_Metal.mat", new Color(0.58f, 0.62f, 0.66f), 0.45f);
        Material matPot = CreateOrUpdateMat(Folder + "/Mat_SP_Pot.mat", new Color(0.66f, 0.40f, 0.28f), 0.15f);
        Material matLeaf = CreateOrUpdateMat(Folder + "/Mat_SP_Leaf.mat", new Color(0.42f, 0.68f, 0.30f), 0.12f);
        Material matCup = CreateOrUpdateMat(Folder + "/Mat_SP_Cup.mat", new Color(0.95f, 0.72f, 0.30f), 0.2f);
        Material matLamp = CreateOrUpdateMat(Folder + "/Mat_SP_LampGlow.mat", new Color(1f, 0.94f, 0.76f), 0.1f, new Color(1f, 0.88f, 0.60f) * 1.8f);

        AssetDatabase.SaveAssets();
        TMP_FontAsset font = FindProjectChineseFont();

        // 1. D13：建立兩款標示牌 Prefab
        GameObject noSmokingPrefab = BuildSignPrefab(NoSmokingSignPath, "Sign_NoSmoking_D13",
            "禁止吸菸\n<size=52%>NO SMOKING</size>", matPole, matWhite, matRed, font, isNoSmoking: true);
        GameObject dirSignPrefab = BuildSignPrefab(SmokingDirSignPath, "Sign_SmokingRoomDir_D13",
            "請至吸菸室 →\n<size=50%>SMOKING ROOM</size>", matPole, matTeal, matWhite, font, isNoSmoking: false);
        report.AppendLine("✔ D13：已建立「禁止吸菸」與「吸菸室導引」兩款 LowPoly 立牌 Prefab");

        // 2. S06：故事一（小男孩與爸爸 — 公園角落）
        BuildStory1Props(matWood, matDarkWood, matPole, matLamp, report);

        // 3. S07：故事二（女孩與北友會 — 公共聚會空間）
        BuildStory2Props(matWood, matDarkWood, matMetal, matCup, noSmokingPrefab, report);

        // 4. S08：故事三（老奶奶與阿公 — 懷舊騎樓）
        BuildStory3Props(matWood, matDarkWood, matMetal, matPot, matLeaf, report);

        // 5. S09：BOSS 戰區域美化（街道邊緣盆栽＋禁菸／吸菸室導引牌）
        BuildBossAreaProps(matPot, matLeaf, noSmokingPrefab, dirSignPrefab, report);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        string summary = report + "\n（每個區域的道具都打包成獨立群組，隨時可整組微調位置！）\n記得按 Ctrl + S 儲存 GameScene 喔！";
        Debug.Log("[D13+S06-S09]\n" + summary);
        EditorUtility.DisplayDialog("D13＋S06～S09 場景美化完成", summary, "太棒了，我去按 Ctrl+S 存檔");
    }

    private static GameObject BuildSignPrefab(string path, string name, string labelText,
        Material matPole, Material matBoard, Material matAccent, TMP_FontAsset font, bool isNoSmoking)
    {
        GameObject root = new GameObject(name);
        try
        {
            CreateCyl("Base", root.transform, matPole, new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(0.42f, 0.04f, 0.42f));
            CreateCyl("Pole", root.transform, matPole, new Vector3(0f, 0.95f, 0f), Quaternion.identity, new Vector3(0.08f, 0.92f, 0.08f), addCol: true);
            CreateBox("Board", root.transform, matBoard, new Vector3(0f, 1.85f, 0f), Quaternion.identity, new Vector3(1.15f, 0.72f, 0.08f));
            CreateBox("TopAccentBar", root.transform, matAccent, new Vector3(0f, 2.22f, 0f), Quaternion.identity, new Vector3(1.18f, 0.09f, 0.09f));

            if (isNoSmoking)
            {
                // 紅色斜線標示
                CreateBox("RedSlash_F", root.transform, matAccent, new Vector3(0f, 1.85f, 0.046f), Quaternion.Euler(0f, 0f, -26f), new Vector3(0.85f, 0.045f, 0.01f));
                CreateBox("RedSlash_B", root.transform, matAccent, new Vector3(0f, 1.85f, -0.046f), Quaternion.Euler(0f, 0f, 26f), new Vector3(0.85f, 0.045f, 0.01f));
            }

            Color textCol = isNoSmoking ? new Color(0.75f, 0.10f, 0.10f) : Color.white;
            CreateSignText(root.transform, "Text_F", new Vector3(0f, 1.85f, 0.052f), Quaternion.Euler(0f, 180f, 0f), labelText, textCol, font);
            CreateSignText(root.transform, "Text_B", new Vector3(0f, 1.85f, -0.052f), Quaternion.identity, labelText, textCol, font);

            return PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void BuildStory1Props(Material matWood, Material matDark, Material matPole, Material matLamp, StringBuilder report)
    {
        GameObject loc = FindSceneObjectIncludingInactive("StoryLocation_1");
        if (loc == null) { report.AppendLine("• 找不到 StoryLocation_1，略過 S06"); return; }

        RemoveChildIfExists(loc.transform, "Story1_Props_S06");
        GameObject group = CreateGroundedGroup("Story1_Props_S06", loc.transform, new Vector3(0f, 0f, 0f));

        // 公園長椅（邊緣左側）
        BuildBench(group.transform, "ParkBench", new Vector3(-2.6f, 0f, 1.4f), Quaternion.Euler(0f, 65f, 0f), matWood, matDark);
        // 兩個堆疊小木箱（右後方）
        CreateBox("Crate_1", group.transform, matWood, new Vector3(2.4f, 0.32f, 1.8f), Quaternion.Euler(0f, 15f, 0f), new Vector3(0.64f, 0.64f, 0.64f), addCol: true);
        CreateBox("Crate_2", group.transform, matDark, new Vector3(2.5f, 0.86f, 1.85f), Quaternion.Euler(0f, -22f, 0f), new Vector3(0.46f, 0.46f, 0.46f));
        // 溫馨路燈（左後方）
        BuildStreetLamp(group.transform, "ParkLamp", new Vector3(-2.8f, 0f, 2.5f), matPole, matLamp);

        report.AppendLine("✔ S06（故事一）：已在 StoryLocation_1 擺好公園長椅、木箱與暖光路燈");
    }

    private static void BuildStory2Props(Material matWood, Material matDark, Material matMetal, Material matCup, GameObject noSmokingPrefab, StringBuilder report)
    {
        GameObject loc = FindSceneObjectIncludingInactive("StoryLocation_2");
        if (loc == null) { report.AppendLine("• 找不到 StoryLocation_2，略過 S07"); return; }

        RemoveChildIfExists(loc.transform, "Story2_Props_S07");
        GameObject group = CreateGroundedGroup("Story2_Props_S07", loc.transform, Vector3.zero);

        // 戶外咖啡圓桌＋兩張椅子＋飲料杯（靠右側邊緣）
        GameObject cafe = new GameObject("OutdoorCafeSet");
        cafe.transform.SetParent(group.transform, false);
        cafe.transform.localPosition = new Vector3(2.6f, 0f, 1.2f);
        CreateCyl("TableTop", cafe.transform, matWood, new Vector3(0f, 0.76f, 0f), Quaternion.identity, new Vector3(1.1f, 0.05f, 1.1f), addCol: true);
        CreateCyl("TablePole", cafe.transform, matDark, new Vector3(0f, 0.38f, 0f), Quaternion.identity, new Vector3(0.12f, 0.38f, 0.12f));
        CreateCyl("DrinkCup_1", cafe.transform, matCup, new Vector3(-0.2f, 0.87f, 0.12f), Quaternion.identity, new Vector3(0.11f, 0.09f, 0.11f));
        CreateCyl("DrinkCup_2", cafe.transform, matCup, new Vector3(0.18f, 0.87f, -0.10f), Quaternion.identity, new Vector3(0.11f, 0.09f, 0.11f));
        CreateBox("Stool_1", cafe.transform, matDark, new Vector3(-0.82f, 0.24f, 0f), Quaternion.identity, new Vector3(0.38f, 0.48f, 0.38f));
        CreateBox("Stool_2", cafe.transform, matDark, new Vector3(0.82f, 0.24f, 0f), Quaternion.identity, new Vector3(0.38f, 0.48f, 0.38f));

        // 路邊金屬垃圾桶
        CreateCyl("TrashBin", group.transform, matMetal, new Vector3(-2.6f, 0.42f, 1.6f), Quaternion.identity, new Vector3(0.48f, 0.42f, 0.48f), addCol: true);

        // 公共場所「禁止吸菸」立牌（D13）
        PlacePrefab(noSmokingPrefab, group.transform, "NoSmokingSign_Story2", new Vector3(-2.6f, 0f, -0.8f), Quaternion.Euler(0f, 35f, 0f));

        report.AppendLine("✔ S07（故事二）：已在 StoryLocation_2 擺好戶外咖啡桌椅、飲料杯、垃圾桶與禁菸立牌");
    }

    private static void BuildStory3Props(Material matWood, Material matDark, Material matMetal, Material matPot, Material matLeaf, StringBuilder report)
    {
        GameObject loc = FindSceneObjectIncludingInactive("StoryLocation_3");
        if (loc == null) { report.AppendLine("• 找不到 StoryLocation_3，略過 S08"); return; }

        RemoveChildIfExists(loc.transform, "Story3_Props_S08");
        GameObject group = CreateGroundedGroup("Story3_Props_S08", loc.transform, Vector3.zero);

        // 懷舊騎樓木椅＋小茶几＋茶壺
        BuildBench(group.transform, "GrandpaChair", new Vector3(-2.5f, 0f, 1.6f), Quaternion.Euler(0f, 40f, 0f), matWood, matDark);
        GameObject teaTable = new GameObject("TeaTable");
        teaTable.transform.SetParent(group.transform, false);
        teaTable.transform.localPosition = new Vector3(-1.3f, 0f, 2.2f);
        CreateBox("Top", teaTable.transform, matWood, new Vector3(0f, 0.52f, 0f), Quaternion.identity, new Vector3(0.75f, 0.05f, 0.55f), addCol: true);
        CreateBox("Base", teaTable.transform, matDark, new Vector3(0f, 0.25f, 0f), Quaternion.identity, new Vector3(0.55f, 0.50f, 0.40f));
        CreateCyl("Teapot", teaTable.transform, matMetal, new Vector3(0f, 0.64f, 0f), Quaternion.identity, new Vector3(0.20f, 0.11f, 0.20f));

        // 騎樓兩盆綠色盆栽
        BuildSimplePot(group.transform, "PorchPlant_1", new Vector3(2.4f, 0f, 1.8f), matPot, matLeaf);
        BuildSimplePot(group.transform, "PorchPlant_2", new Vector3(2.6f, 0f, -0.6f), matPot, matLeaf);

        report.AppendLine("✔ S08（故事三）：已在 StoryLocation_3 擺好騎樓木椅、小茶几、茶壺與雙盆栽");
    }

    private static void BuildBossAreaProps(Material matPot, Material matLeaf, GameObject noSmokingPrefab, GameObject dirSignPrefab, StringBuilder report)
    {
        GameObject old = FindSceneObjectIncludingInactive("BossArea_Props_S09");
        if (old != null) Undo.DestroyObjectImmediate(old);

        GameObject smokingRoom = FindSceneObjectIncludingInactive("SmokingRoom");
        Vector3 anchor = smokingRoom != null ? smokingRoom.transform.position : new Vector3(45f, 0.5f, 0f);
        if (Physics.Raycast(anchor + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore))
            anchor.y = hit.point.y;

        GameObject group = new GameObject("BossArea_Props_S09");
        group.transform.position = anchor;
        Undo.RegisterCreatedObjectUndo(group, "S09 Boss Area Props");

        // 貼邊擺放，保留中央寬敞走位空間
        PlacePrefab(dirSignPrefab, group.transform, "DirSign_ToSmokingRoom", new Vector3(-5.2f, 0f, 3.8f), Quaternion.Euler(0f, 25f, 0f));
        PlacePrefab(noSmokingPrefab, group.transform, "NoSmokingSign_Street1", new Vector3(-12f, 0f, 6.5f), Quaternion.Euler(0f, 0f, 0f));
        PlacePrefab(noSmokingPrefab, group.transform, "NoSmokingSign_Street2", new Vector3(-12f, 0f, -6.5f), Quaternion.Euler(0f, 180f, 0f));

        BuildSimplePot(group.transform, "StreetPlanter_1", new Vector3(-6.2f, 0f, 6.2f), matPot, matLeaf);
        BuildSimplePot(group.transform, "StreetPlanter_2", new Vector3(-6.2f, 0f, -6.2f), matPot, matLeaf);
        BuildSimplePot(group.transform, "StreetPlanter_3", new Vector3(5.5f, 0f, 5.5f), matPot, matLeaf);
        BuildSimplePot(group.transform, "StreetPlanter_4", new Vector3(5.5f, 0f, -5.5f), matPot, matLeaf);

        report.AppendLine("✔ S09（BOSS 戰區域）：已在街道邊緣擺好 4 盆低矮盆栽、2 座禁菸立牌與 1 座吸菸室導引牌");
    }

    private static GameObject CreateGroundedGroup(string name, Transform parent, Vector3 localOffset)
    {
        GameObject group = new GameObject(name);
        group.transform.SetParent(parent, false);
        group.transform.localPosition = localOffset;
        Vector3 world = group.transform.position;
        if (Physics.Raycast(world + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore))
        {
            group.transform.position = new Vector3(world.x, hit.point.y, world.z);
        }
        Undo.RegisterCreatedObjectUndo(group, "Create " + name);
        return group;
    }

    private static void BuildBench(Transform parent, string name, Vector3 pos, Quaternion rot, Material matWood, Material matDark)
    {
        GameObject b = new GameObject(name);
        b.transform.SetParent(parent, false);
        b.transform.localPosition = pos;
        b.transform.localRotation = rot;
        CreateBox("Seat", b.transform, matWood, new Vector3(0f, 0.46f, 0f), Quaternion.identity, new Vector3(1.65f, 0.08f, 0.50f), addCol: true);
        CreateBox("Backrest", b.transform, matWood, new Vector3(0f, 0.80f, -0.22f), Quaternion.Euler(-10f, 0f, 0f), new Vector3(1.65f, 0.36f, 0.07f));
        CreateBox("Leg_L", b.transform, matDark, new Vector3(-0.68f, 0.23f, 0f), Quaternion.identity, new Vector3(0.08f, 0.46f, 0.42f));
        CreateBox("Leg_R", b.transform, matDark, new Vector3(0.68f, 0.23f, 0f), Quaternion.identity, new Vector3(0.08f, 0.46f, 0.42f));
    }

    private static void BuildStreetLamp(Transform parent, string name, Vector3 pos, Material matPole, Material matLamp)
    {
        GameObject l = new GameObject(name);
        l.transform.SetParent(parent, false);
        l.transform.localPosition = pos;
        CreateCyl("Pole", l.transform, matPole, new Vector3(0f, 1.7f, 0f), Quaternion.identity, new Vector3(0.12f, 1.7f, 0.12f), addCol: true);
        CreateBox("LampHead", l.transform, matLamp, new Vector3(0f, 3.45f, 0f), Quaternion.identity, new Vector3(0.42f, 0.32f, 0.42f));
        GameObject lightGo = new GameObject("WarmLight");
        lightGo.transform.SetParent(l.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 3.1f, 0f);
        Light pt = lightGo.AddComponent<Light>();
        pt.type = LightType.Point;
        pt.color = new Color(1f, 0.90f, 0.68f);
        pt.intensity = 4.5f;
        pt.range = 9f;
    }

    private static void BuildSimplePot(Transform parent, string name, Vector3 pos, Material matPot, Material matLeaf)
    {
        GameObject p = new GameObject(name);
        p.transform.SetParent(parent, false);
        p.transform.localPosition = pos;
        CreateCyl("Pot", p.transform, matPot, new Vector3(0f, 0.22f, 0f), Quaternion.identity, new Vector3(0.50f, 0.22f, 0.50f), addCol: true);
        GameObject bush = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bush.name = "Bush";
        Object.DestroyImmediate(bush.GetComponent<Collider>());
        bush.transform.SetParent(p.transform, false);
        bush.transform.localPosition = new Vector3(0f, 0.62f, 0f);
        bush.transform.localScale = new Vector3(0.72f, 0.62f, 0.72f);
        bush.GetComponent<Renderer>().sharedMaterial = matLeaf;
    }

    private static void PlacePrefab(GameObject prefab, Transform parent, string name, Vector3 pos, Quaternion rot)
    {
        if (prefab == null) return;
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        inst.name = name;
        inst.transform.localPosition = pos;
        inst.transform.localRotation = rot;
    }

    private static void CreateSignText(Transform parent, string name, Vector3 pos, Quaternion rot, string text, Color color, TMP_FontAsset font)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = 2.2f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.rectTransform.sizeDelta = new Vector2(1.08f, 0.65f);
    }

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

    private static Material CreateOrUpdateMat(string path, Color color, float smoothness, Color? emission = null)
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
        Transform existing = parent.Find(childName);
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
    }

    private static TMP_FontAsset FindProjectChineseFont()
    {
        string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets/_Project/UI/Fonts" });
        if (guids != null && guids.Length > 0)
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
        return null;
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

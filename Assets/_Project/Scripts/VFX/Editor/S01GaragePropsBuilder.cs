using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// S01 死巷與車庫生活道具一鍵擺放工具（企畫書 3.0 §3.1）：
/// 在車庫內（SmokingNPC 旁左側牆邊，不擋路）擺放 4 大故事道具與暖光吊燈：
/// 1. 舊木桌
/// 2. 滿滿菸蒂的菸灰缸（7 根低多邊形菸蒂）
/// 3. 散落的面試通知紙（最上面印著「面試結果：再通知」）
/// 4. 國中好友合照相框（立在桌上）
/// 5. 舊吉他（優先自動載入專案內的 NOT_Lonely/AcousticGuitar，靠在桌旁）
/// </summary>
public static class S01GaragePropsBuilder
{
    private const string FolderPath = "Assets/_Project/Models/GarageProps";

    [MenuItem("Smokee/B - 場景佈置與音效/S01：一鍵擺放車庫生活道具（桌＋菸灰缸＋面試通知＋合照＋吉他）")]
    public static void BuildGarageProps()
    {
        EnsureFolder(FolderPath);

        // 建立 URP 材質
        Material matWood = CreateOrUpdateMat(FolderPath + "/Mat_GP_Wood.mat", new Color(0.54f, 0.36f, 0.22f), 0.15f);
        Material matWoodDark = CreateOrUpdateMat(FolderPath + "/Mat_GP_WoodDark.mat", new Color(0.36f, 0.24f, 0.15f), 0.15f);
        Material matCeramic = CreateOrUpdateMat(FolderPath + "/Mat_GP_Ashtray.mat", new Color(0.24f, 0.26f, 0.30f), 0.35f);
        Material matAsh = CreateOrUpdateMat(FolderPath + "/Mat_GP_Ash.mat", new Color(0.45f, 0.46f, 0.48f), 0.08f);
        Material matPaper = CreateOrUpdateMat(FolderPath + "/Mat_GP_Paper.mat", new Color(0.96f, 0.95f, 0.91f), 0.10f);
        Material matFilter = CreateOrUpdateMat(FolderPath + "/Mat_GP_Filter.mat", new Color(0.84f, 0.56f, 0.28f), 0.12f);
        Material matPhotoBg = CreateOrUpdateMat(FolderPath + "/Mat_GP_PhotoSky.mat", new Color(0.75f, 0.88f, 0.96f), 0.25f);
        Material matFriend1 = CreateOrUpdateMat(FolderPath + "/Mat_GP_PhotoBlue.mat", new Color(0.28f, 0.52f, 0.85f), 0.15f);
        Material matFriend2 = CreateOrUpdateMat(FolderPath + "/Mat_GP_PhotoWarm.mat", new Color(0.88f, 0.55f, 0.30f), 0.15f);

        AssetDatabase.SaveAssets();

        // 移除舊的避免重複
        GameObject old = FindSceneObjectIncludingInactive("GarageStoryProps_S01");
        if (old != null) Undo.DestroyObjectImmediate(old);

        // 以 SmokingNPC 位置作為基準，擺在車庫左側牆邊（完全不擋玩家走出去）
        GameObject npc = FindSceneObjectIncludingInactive("SmokingNPC");
        Vector3 basePos = npc != null
            ? npc.transform.position + new Vector3(-1.35f, 0f, -0.35f)
            : new Vector3(23.8f, 0.2f, -15.0f);

        if (Physics.Raycast(basePos + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
        {
            basePos.y = hit.point.y;
        }
        else if (npc != null)
        {
            basePos.y = npc.transform.position.y - 1.0f;
        }

        GameObject root = new GameObject("GarageStoryProps_S01");
        root.transform.position = basePos;
        root.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // 面向車庫中央
        Undo.RegisterCreatedObjectUndo(root, "S01 Create Garage Story Props");

        // 1. 舊木桌（桌面高 0.74m）
        GameObject table = new GameObject("OldWoodTable");
        table.transform.SetParent(root.transform, false);
        CreateBox("TableTop", table.transform, matWood, new Vector3(0f, 0.72f, 0f), Quaternion.identity, new Vector3(1.35f, 0.06f, 0.68f), addCol: true);
        CreateBox("Leg_FL", table.transform, matWoodDark, new Vector3(-0.58f, 0.35f, 0.26f), Quaternion.identity, new Vector3(0.07f, 0.70f, 0.07f));
        CreateBox("Leg_FR", table.transform, matWoodDark, new Vector3(0.58f, 0.35f, 0.26f), Quaternion.identity, new Vector3(0.07f, 0.70f, 0.07f));
        CreateBox("Leg_BL", table.transform, matWoodDark, new Vector3(-0.58f, 0.35f, -0.26f), Quaternion.identity, new Vector3(0.07f, 0.70f, 0.07f));
        CreateBox("Leg_BR", table.transform, matWoodDark, new Vector3(0.58f, 0.35f, -0.26f), Quaternion.identity, new Vector3(0.07f, 0.70f, 0.07f));

        const float surfaceY = 0.75f;

        // 2. 滿滿菸蒂的菸灰缸（桌右側）
        BuildOverflowingAshtray(root.transform, new Vector3(0.36f, surfaceY, 0.08f), matCeramic, matAsh, matPaper, matFilter);

        // 3. 散落的面試通知紙（桌中央偏左，最上方印有「面試結果：再通知」）
        TMP_FontAsset font = FindProjectChineseFont();
        BuildInterviewNotices(root.transform, new Vector3(-0.08f, surfaceY, 0.05f), matPaper, font);

        // 4. 國中老友合照相框（桌左後方，立起面向車庫中央）
        BuildPhotoFrame(root.transform, new Vector3(-0.44f, surfaceY, -0.14f), matWoodDark, matPhotoBg, matFriend1, matFriend2);

        // 5. 舊吉他（優先載入專案裡的 NOT_Lonely/AcousticGuitar，靠在桌子右側旁）
        PlaceAcousticGuitar(root.transform, new Vector3(0.86f, 0f, -0.08f), matWood, matWoodDark);

        // 6. 車庫暖色微光（讓第一幕車庫更有溫馨懷舊感）
        GameObject lampGo = new GameObject("GarageWarmLight");
        lampGo.transform.SetParent(root.transform, false);
        lampGo.transform.localPosition = new Vector3(0.6f, 2.2f, 0.6f);
        Light lamp = lampGo.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, 0.88f, 0.68f);
        lamp.intensity = 3.5f;
        lamp.range = 7.5f;

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        string msg =
            "✔ 已在車庫內擺放 S01 全套故事道具（GarageStoryProps_S01）：\n" +
            "  • 舊木桌＋滿滿菸蒂的菸灰缸\n" +
            "  • 散落的「面試結果：再通知」紙張\n" +
            "  • 國中好友合照立式相框\n" +
            "  • 舊吉他＋暖黃車庫燈光\n\n" +
            "可以在 Scene 視窗選 GarageStoryProps_S01 微調位置，確認後按 Ctrl + S 儲存 GameScene！";

        Debug.Log("[S01] " + msg);
        EditorUtility.DisplayDialog("S01 車庫生活道具擺放完成", msg, "太棒了");
    }

    private static void BuildOverflowingAshtray(Transform parent, Vector3 pos,
        Material matDish, Material matAsh, Material matPaper, Material matFilter)
    {
        GameObject tray = new GameObject("OverflowingAshtray");
        tray.transform.SetParent(parent, false);
        tray.transform.localPosition = pos;

        CreateCyl("DishBase", tray.transform, matDish, new Vector3(0f, 0.025f, 0f), Quaternion.identity, new Vector3(0.24f, 0.025f, 0.24f));
        CreateCyl("AshPile", tray.transform, matAsh, new Vector3(0f, 0.045f, 0f), Quaternion.identity, new Vector3(0.19f, 0.015f, 0.19f));

        // 7 根散亂堆疊的小菸蒂
        Vector3[] offsets =
        {
            new Vector3(-0.04f, 0.06f,  0.02f),
            new Vector3( 0.03f, 0.06f, -0.03f),
            new Vector3( 0.00f, 0.07f,  0.04f),
            new Vector3(-0.05f, 0.07f, -0.02f),
            new Vector3( 0.05f, 0.065f, 0.02f),
            new Vector3(-0.01f, 0.08f, -0.01f),
            new Vector3( 0.09f, 0.055f, 0.05f)
        };
        float[] yaws = { 18f, 75f, 132f, -40f, 105f, 22f, -68f };

        for (int i = 0; i < offsets.Length; i++)
        {
            GameObject butt = new GameObject("CigButt_" + i);
            butt.transform.SetParent(tray.transform, false);
            butt.transform.localPosition = offsets[i];
            butt.transform.localRotation = Quaternion.Euler(Random.Range(-14f, 14f), yaws[i], 90f);

            CreateCyl("Filter", butt.transform, matFilter, new Vector3(0f, -0.018f, 0f), Quaternion.identity, new Vector3(0.014f, 0.018f, 0.014f));
            CreateCyl("Paper", butt.transform, matPaper, new Vector3(0f, 0.010f, 0f), Quaternion.identity, new Vector3(0.014f, 0.014f, 0.014f));
            CreateCyl("TipAsh", butt.transform, matAsh, new Vector3(0f, 0.024f, 0f), Quaternion.identity, new Vector3(0.013f, 0.005f, 0.013f));
        }
    }

    private static void BuildInterviewNotices(Transform parent, Vector3 pos, Material matPaper, TMP_FontAsset font)
    {
        GameObject notices = new GameObject("InterviewNotices");
        notices.transform.SetParent(parent, false);
        notices.transform.localPosition = pos;

        CreateBox("Sheet_1", notices.transform, matPaper, new Vector3(-0.05f, 0.003f, -0.03f), Quaternion.Euler(0f, -14f, 0f), new Vector3(0.24f, 0.004f, 0.32f));
        CreateBox("Sheet_2", notices.transform, matPaper, new Vector3(0.04f, 0.007f, 0.02f), Quaternion.Euler(0f, 19f, 0f), new Vector3(0.24f, 0.004f, 0.32f));
        GameObject topSheet = CreateBox("Sheet_Top", notices.transform, matPaper, new Vector3(0f, 0.012f, 0f), Quaternion.Euler(0f, -5f, 0f), new Vector3(0.24f, 0.004f, 0.32f));

        // 紙面印上「面試通知：感謝函／再通知」
        GameObject txtGo = new GameObject("NoticeText");
        txtGo.transform.SetParent(topSheet.transform, false);
        txtGo.transform.localPosition = new Vector3(0f, 0.65f, 0f);
        txtGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        txtGo.transform.localScale = new Vector3(1f / 0.24f, 1f / 0.32f, 1f);

        TextMeshPro tmp = txtGo.AddComponent<TextMeshPro>();
        if (font != null) tmp.font = font;
        tmp.text = "面試通知\n<color=#C83232><b>【再通知】</b></color>";
        tmp.fontSize = 0.42f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.18f, 0.18f, 0.20f, 1f);
        tmp.rectTransform.sizeDelta = new Vector2(0.22f, 0.28f);
    }

    private static void BuildPhotoFrame(Transform parent, Vector3 pos,
        Material matFrame, Material matSky, Material matFriend1, Material matFriend2)
    {
        GameObject frame = new GameObject("OldFriendsPhotoFrame");
        frame.transform.SetParent(parent, false);
        frame.transform.localPosition = pos;
        frame.transform.localRotation = Quaternion.Euler(-14f, 22f, 0f);

        CreateBox("FrameOuter", frame.transform, matFrame, new Vector3(0f, 0.14f, 0f), Quaternion.identity, new Vector3(0.28f, 0.24f, 0.025f));
        CreateBox("PhotoCanvas", frame.transform, matSky, new Vector3(0f, 0.14f, 0.012f), Quaternion.identity, new Vector3(0.23f, 0.19f, 0.008f));
        // 兩個可愛小人剪影合照
        CreateBox("Buddy_1", frame.transform, matFriend1, new Vector3(-0.045f, 0.115f, 0.018f), Quaternion.identity, new Vector3(0.055f, 0.10f, 0.008f));
        CreateBox("Buddy_2", frame.transform, matFriend2, new Vector3(0.045f, 0.12f, 0.018f), Quaternion.identity, new Vector3(0.055f, 0.11f, 0.008f));
        CreateBox("StandLeg", frame.transform, matFrame, new Vector3(0f, 0.08f, -0.05f), Quaternion.Euler(28f, 0f, 0f), new Vector3(0.05f, 0.16f, 0.015f));
    }

    private static void PlaceAcousticGuitar(Transform parent, Vector3 pos, Material matWood, Material matDark)
    {
        // 優先找專案裡現有的 NOT_Lonely/AcousticGuitar Prefab
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/NOT_Lonely/AcousticGuitar" });
        if (guids != null && guids.Length > 0)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guids[0]));
            if (prefab != null)
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                inst.name = "OldAcousticGuitar";
                inst.transform.localPosition = pos;
                inst.transform.localRotation = Quaternion.Euler(-12f, -25f, 6f);
                return;
            }
        }

        // 備援：簡約 LowPoly 吉他
        GameObject g = new GameObject("OldAcousticGuitar");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(-14f, -20f, 8f);
        CreateCyl("BodyLower", g.transform, matWood, new Vector3(0f, 0.22f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.36f, 0.06f, 0.36f));
        CreateCyl("BodyUpper", g.transform, matWood, new Vector3(0f, 0.42f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.28f, 0.06f, 0.28f));
        CreateBox("Neck", g.transform, matDark, new Vector3(0f, 0.72f, 0f), Quaternion.identity, new Vector3(0.07f, 0.48f, 0.035f));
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

    private static GameObject CreateCyl(string name, Transform parent, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static Material CreateOrUpdateMat(string path, Color color, float smoothness)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(s);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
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
            {
                if (t.name == objectName) return t.gameObject;
            }
        }
        return null;
    }
}

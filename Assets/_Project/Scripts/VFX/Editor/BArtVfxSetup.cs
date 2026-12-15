using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// B 美術與特效一鍵掛載工具：
/// 1. V01＋V02：自動幫場景中所有吸菸 NPC（開場 SmokingNPC、4 位第三階段 SmokerNPC、故事吸菸者）掛上 CigaretteAndExhaleVfx。
/// 2. B14：自動幫 BossVisual.prefab 掛上 BossVisualAnimator（地面呼吸／天上飛行／落地壓縮／表情雙眼）。
/// 3. S05：在吸菸室上方建立會發亮的 3D 招牌「吸菸室 SMOKING ROOM」與暖色標示燈光。
/// </summary>
public static class BArtVfxSetup
{
    private const string BossVisualPrefabPath = "Assets/_Project/Prefabs/Boss/BossVisual.prefab";

    [MenuItem("Smokee/B 美術：一鍵掛載特效（V01＋V02＋B14 動畫＋S05 吸菸室招牌）")]
    public static void SetupBArtAndVfx()
    {
        var report = new StringBuilder();
        var warnings = new StringBuilder();

        // 1. 掛載 V01＋V02 到所有吸菸 NPC
        int vfxCount = 0;
        SmokerNPC[] smokers = Object.FindObjectsByType<SmokerNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < smokers.Length; i++)
        {
            if (EnsureCigaretteVfx(smokers[i].gameObject)) vfxCount++;
        }

        string[] extraSmokerNames = { "SmokingNPC", "NPC_Father", "NPC_Friend a", "NPC_Friend b", "NPC_Grandpa" };
        for (int i = 0; i < extraSmokerNames.Length; i++)
        {
            GameObject go = FindSceneObjectIncludingInactive(extraSmokerNames[i]);
            if (go != null && EnsureCigaretteVfx(go)) vfxCount++;
        }
        report.AppendLine($"✔ V01＋V02（香菸燃燒／熄滅＋吐煙特效）：已確認並掛載至 {vfxCount} 位吸菸 NPC");

        // 2. 掛載 B14 BossVisualAnimator 到 BossVisual.prefab
        AttachBossVisualAnimator(report, warnings);

        // 3. 建立 S05 發光吸菸室招牌與燈光
        CreateOrUpdateSmokingRoomSign(report, warnings);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        string summary = report.ToString();
        if (warnings.Length > 0) summary += "\n⚠ 注意：\n" + warnings;
        summary += "\n（V03 小菸怪霧氣擴大與 V06 受傷閃紅已自動生效！）\n記得按 Ctrl + S 儲存 GameScene 喔！";

        Debug.Log("[B 美術一鍵設定]\n" + summary);
        EditorUtility.DisplayDialog("B 美術與特效掛載完成", summary, "太棒了");
    }

    private static bool EnsureCigaretteVfx(GameObject go)
    {
        if (go == null) return false;
        if (go.GetComponent<CigaretteAndExhaleVfx>() == null)
        {
            Undo.AddComponent<CigaretteAndExhaleVfx>(go);
            EditorUtility.SetDirty(go);
        }
        return true;
    }

    private static void AttachBossVisualAnimator(StringBuilder report, StringBuilder warnings)
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(BossVisualPrefabPath);
        if (prefabRoot == null)
        {
            warnings.AppendLine($"• 找不到 {BossVisualPrefabPath}，略過掛載 BossVisualAnimator。");
            return;
        }

        try
        {
            if (prefabRoot.GetComponent<BossVisualAnimator>() == null)
            {
                prefabRoot.AddComponent<BossVisualAnimator>();
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, BossVisualPrefabPath);
                report.AppendLine("✔ B14：已將 BossVisualAnimator（飛行／降落／呼吸／發光雙眼）掛上 BossVisual.prefab");
            }
            else
            {
                report.AppendLine("✔ B14：BossVisual.prefab 已有 BossVisualAnimator");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void CreateOrUpdateSmokingRoomSign(StringBuilder report, StringBuilder warnings)
    {
        GameObject existingSign = FindSceneObjectIncludingInactive("SmokingRoomSign_S05");
        if (existingSign != null)
        {
            report.AppendLine("✔ S05：吸菸室發光招牌（SmokingRoomSign_S05）已存在於場景中");
            return;
        }

        // 尋找場景裡的吸菸室位置
        Transform anchor = FindSmokingRoomAnchor();
        Vector3 signPos = anchor != null ? anchor.position + new Vector3(0f, 3.8f, 0f) : new Vector3(0f, 3.8f, 0f);

        GameObject signRoot = new GameObject("SmokingRoomSign_S05");
        if (anchor != null) signRoot.transform.SetParent(anchor, true);
        signRoot.transform.position = signPos;
        Undo.RegisterCreatedObjectUndo(signRoot, "S05 Create Smoking Room Sign");

        // 招牌底板（深藍灰微發光框）
        GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
        board.name = "SignBoard";
        Object.DestroyImmediate(board.GetComponent<Collider>());
        board.transform.SetParent(signRoot.transform, false);
        board.transform.localScale = new Vector3(3.4f, 1.05f, 0.16f);

        const string matPath = "Assets/_Project/Materials/SmokingRoomSignMat.mat";
        Material boardMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (boardMat == null)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            boardMat = new Material(urpLit) { name = "SmokingRoomSignMat" };
            if (boardMat.HasProperty("_BaseColor")) boardMat.SetColor("_BaseColor", new Color(0.10f, 0.14f, 0.20f, 1f));
            if (boardMat.HasProperty("_EmissionColor"))
            {
                boardMat.EnableKeyword("_EMISSION");
                boardMat.SetColor("_EmissionColor", new Color(0.25f, 0.65f, 0.85f, 1f) * 1.4f);
            }
            AssetDatabase.CreateAsset(boardMat, matPath);
        }
        board.GetComponent<Renderer>().sharedMaterial = boardMat;

        // 雙面 3D 文字（正反面都看得到「吸菸室 SMOKING ROOM」）
        TMP_FontAsset font = FindProjectChineseFont();
        CreateSignTextSide(signRoot.transform, "FrontText", new Vector3(0f, 0f, -0.10f), Quaternion.identity, font);
        CreateSignTextSide(signRoot.transform, "BackText", new Vector3(0f, 0f, 0.10f), Quaternion.Euler(0f, 180f, 0f), font);

        // 暖藍白色標示燈光（讓玩家遠遠就認得出吸菸室）
        GameObject lightGo = new GameObject("SignGlowLight");
        lightGo.transform.SetParent(signRoot.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, -0.35f, -0.6f);
        Light pointLight = lightGo.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = new Color(0.65f, 0.92f, 1f, 1f);
        pointLight.intensity = 6f;
        pointLight.range = 10f;

        if (anchor != null)
        {
            report.AppendLine($"✔ S05：已在「{anchor.name}」上方建立發光 3D 吸菸室招牌（SmokingRoomSign_S05）＋燈光");
        }
        else
        {
            warnings.AppendLine("• 場景中沒找到名為「吸菸室 / SmokingRoom」的物件，招牌先建在 (0, 3.8, 0)，請在 Scene 裡拖到吸菸室上方！");
        }
    }

    private static void CreateSignTextSide(Transform parent, string name, Vector3 localPos, Quaternion localRot, TMP_FontAsset font)
    {
        GameObject textGo = new GameObject(name);
        textGo.transform.SetParent(parent, false);
        textGo.transform.localPosition = localPos;
        textGo.transform.localRotation = localRot;

        TextMeshPro tmp = textGo.AddComponent<TextMeshPro>();
        if (font != null) tmp.font = font;
        tmp.text = "吸菸室\n<size=55%>SMOKING ROOM</size>";
        tmp.fontSize = 4.2f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.95f, 0.98f, 1f, 1f);
        tmp.rectTransform.sizeDelta = new Vector2(3.2f, 0.95f);
    }

    private static Transform FindSmokingRoomAnchor()
    {
        string[] candidates = { "吸菸室", "SmokingRoom", "SmokingRoomPoint", "SmokingRoom_Location" };
        for (int i = 0; i < candidates.Length; i++)
        {
            GameObject go = FindSceneObjectIncludingInactive(candidates[i]);
            if (go != null) return go.transform;
        }

        // 備援：模糊比對名稱包含「吸菸室」或「SmokingRoom」
        var activeScene = EditorSceneManager.GetActiveScene();
        foreach (GameObject root in activeScene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("吸菸室") || t.name.IndexOf("SmokingRoom", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return t;
                }
            }
        }
        return null;
    }

    private static TMP_FontAsset FindProjectChineseFont()
    {
        string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets/_Project/UI/Fonts" });
        if (guids != null && guids.Length > 0)
        {
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }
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

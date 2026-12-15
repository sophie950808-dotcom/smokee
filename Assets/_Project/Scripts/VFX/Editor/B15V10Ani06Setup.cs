using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 第一批一鍵設定工具（B15＋V10＋ANI06）：
/// 1. B15：將 SmokeRingVisual.prefab 換成立體旋轉濃煙環＋拖尾煙霧；將 SmokeZoneVisual.prefab 換成翻湧毒煙區＋地面警示圈。
/// 2. V10：BOSS 回血吸煙與登場濃煙已內建於 BossVisualAnimator（自動生效）。
/// 3. ANI06：自動幫 NPC_Boy、NPC_Girl、NPC_Grandma 掛上 StoryNpcGestureAnimator（求救／對話／交道具動作）。
/// </summary>
public static class B15V10Ani06Setup
{
    private const string VfxFolder = "Assets/_Project/Models/BossVfx";
    private const string SmokeRingVisualPath = "Assets/_Project/Prefabs/Boss/SmokeRingVisual.prefab";
    private const string SmokeZoneVisualPath = "Assets/_Project/Prefabs/Boss/SmokeZoneVisual.prefab";

    [MenuItem("Smokee/B - 模型與特效/B15＋V10＋ANI06：套用 BOSS 菸圈煙霧區特效與 NPC 動作")]
    public static void ApplyBatch1()
    {
        EnsureFolder(VfxFolder);
        var report = new StringBuilder();

        // 1. 建立低多邊形菸圈與警示環網格與材質
        Mesh torusMesh = CreateOrReplaceAsset(BuildFacetedTorus(14, 6, 0.52f, 0.16f), VfxFolder + "/Mesh_B15_SmokeRing.asset");
        Mesh flatRingMesh = CreateOrReplaceAsset(BuildFlatWarningRing(24, 1.55f, 1.95f), VfxFolder + "/Mesh_B15_ZoneRing.asset");

        Material matRing = CreateOrUpdateMat(VfxFolder + "/Mat_B15_SmokeRing.mat",
            new Color(0.36f, 0.35f, 0.40f, 1f), emission: new Color(0.95f, 0.38f, 0.12f) * 0.55f);
        Material matZone = CreateOrUpdateTransparentMat(VfxFolder + "/Mat_B15_ZoneRing.mat",
            new Color(0.42f, 0.24f, 0.32f, 0.52f));

        AssetDatabase.SaveAssets();

        // 2. 升級 SmokeRingVisual.prefab
        UpgradeSmokeRingPrefab(torusMesh, matRing, report);

        // 3. 升級 SmokeZoneVisual.prefab
        UpgradeSmokeZonePrefab(flatRingMesh, matZone, report);

        // 4. 幫三位故事 NPC 掛上 ANI06 StoryNpcGestureAnimator
        string[] npcs = { "NPC_Boy", "NPC_Girl", "NPC_Grandma" };
        int npcCount = 0;
        for (int i = 0; i < npcs.Length; i++)
        {
            GameObject go = FindSceneObjectIncludingInactive(npcs[i]);
            if (go != null)
            {
                if (go.GetComponent<StoryNpcGestureAnimator>() == null)
                {
                    Undo.AddComponent<StoryNpcGestureAnimator>(go);
                    EditorUtility.SetDirty(go);
                }
                npcCount++;
            }
        }
        report.AppendLine($"✔ ANI06：已為 {npcCount} 位故事 NPC 掛上求救／對話／交道具動作腳本");
        report.AppendLine("✔ V10：BOSS 登場濃煙與回血吸煙粒子已整合進 BossVisualAnimator（自動生效）");

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        string summary = report + "\n記得按 Ctrl + S 儲存 GameScene 喔！";
        Debug.Log("[B15+V10+ANI06]\n" + summary);
        EditorUtility.DisplayDialog("B15＋V10＋ANI06 套用完成", summary, "太棒了");
    }

    private static void UpgradeSmokeRingPrefab(Mesh torusMesh, Material matRing, StringBuilder report)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(SmokeRingVisualPath);
        if (root == null) { report.AppendLine("• 找不到 SmokeRingVisual.prefab"); return; }

        try
        {
            for (int i = root.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

            GameObject ring = new GameObject("SmokeRing_LowPoly");
            ring.transform.SetParent(root.transform, false);
            ring.AddComponent<MeshFilter>().sharedMesh = torusMesh;
            ring.AddComponent<MeshRenderer>().sharedMaterial = matRing;

            if (root.GetComponent<SmokeRingVfxAnimator>() == null)
                root.AddComponent<SmokeRingVfxAnimator>();

            PrefabUtility.SaveAsPrefabAsset(root, SmokeRingVisualPath);
            report.AppendLine("✔ B15：已將 SmokeRingVisual.prefab 升級為旋轉 LowPoly 濃煙環＋拖尾煙霧");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpgradeSmokeZonePrefab(Mesh flatRingMesh, Material matZone, StringBuilder report)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(SmokeZoneVisualPath);
        if (root == null) { report.AppendLine("• 找不到 SmokeZoneVisual.prefab"); return; }

        try
        {
            for (int i = root.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

            GameObject disc = new GameObject("SmokeZoneWarningRing");
            disc.transform.SetParent(root.transform, false);
            disc.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            disc.AddComponent<MeshFilter>().sharedMesh = flatRingMesh;
            disc.AddComponent<MeshRenderer>().sharedMaterial = matZone;

            if (root.GetComponent<SmokeZoneVfxAnimator>() == null)
                root.AddComponent<SmokeZoneVfxAnimator>();

            PrefabUtility.SaveAsPrefabAsset(root, SmokeZoneVisualPath);
            report.AppendLine("✔ B15：已將 SmokeZoneVisual.prefab 升級為翻湧深灰煙霧區＋地面脈動警示環");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Mesh BuildFacetedTorus(int majorSegs, int minorSegs, float majorR, float minorR)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        Vector3 Pt(int i, int j)
        {
            float u = (float)i / majorSegs * Mathf.PI * 2f;
            float v = (float)j / minorSegs * Mathf.PI * 2f;
            float r = majorR + minorR * Mathf.Cos(v);
            return new Vector3(Mathf.Cos(u) * r, Mathf.Sin(u) * r, minorR * Mathf.Sin(v));
        }

        for (int i = 0; i < majorSegs; i++)
        {
            for (int j = 0; j < minorSegs; j++)
            {
                int idx = verts.Count;
                verts.Add(Pt(i, j)); verts.Add(Pt(i, j + 1)); verts.Add(Pt(i + 1, j + 1)); verts.Add(Pt(i + 1, j));
                uvs.Add(Vector2.zero); uvs.Add(Vector2.up); uvs.Add(Vector2.one); uvs.Add(Vector2.right);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
            }
        }

        Mesh m = new Mesh { name = "LP_B15_SmokeRing", hideFlags = HideFlags.None };
        m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildFlatWarningRing(int segs, float innerR, float outerR)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        for (int i = 0; i < segs; i++)
        {
            float a0 = (float)i / segs * Mathf.PI * 2f;
            float a1 = (float)(i + 1) / segs * Mathf.PI * 2f;
            Vector3 in0 = new Vector3(Mathf.Cos(a0) * innerR, 0f, Mathf.Sin(a0) * innerR);
            Vector3 in1 = new Vector3(Mathf.Cos(a1) * innerR, 0f, Mathf.Sin(a1) * innerR);
            Vector3 out0 = new Vector3(Mathf.Cos(a0) * outerR, 0f, Mathf.Sin(a0) * outerR);
            Vector3 out1 = new Vector3(Mathf.Cos(a1) * outerR, 0f, Mathf.Sin(a1) * outerR);

            int idx = verts.Count;
            verts.Add(in0); verts.Add(out0); verts.Add(out1); verts.Add(in1);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.up); uvs.Add(Vector2.one); uvs.Add(Vector2.right);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        Mesh m = new Mesh { name = "LP_B15_ZoneRing", hideFlags = HideFlags.None };
        m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static Material CreateOrUpdateMat(string path, Color color, Color? emission = null)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
        if (emission.HasValue && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrUpdateTransparentMat(string path, Color color)
    {
        Material mat = CreateOrUpdateMat(path, color);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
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
        if (AssetDatabase.LoadAssetAtPath<T>(path) != null) AssetDatabase.DeleteAsset(path);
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

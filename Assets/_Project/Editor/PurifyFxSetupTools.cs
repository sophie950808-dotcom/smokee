using UnityEditor;
using UnityEngine;

/// <summary>
/// 把淨化特效接上遊戲（A）。選單「Tools/Smokee/A - V 淨化特效：掛到 Player 與教學標記」：
/// 1. Prefabs/Player.prefab（A）：加上 PurifyFxSpawner（V05、V11、V12、V13、V14）與 HealEdgeGlow（V12 畫面邊緣綠光），並填好特效 Prefab。
///    V13、V14 的 Prefab 還沒建立時那兩格留空（不會失敗），建立後再執行一次就會填上。
/// 2. Prefabs/Tutorial/TutorialMarker.prefab（A）：關掉裡面 B 的黃色圓柱 TutorialMarkerVisual（只是在 A 的 Prefab 裡關掉，
///    沒有改 B 的檔案），加上 FX_TutorialGlow 與 TutorialGlow（V07）。
/// 不修改 GameScene、MainMenu，也不修改 B、C 的檔案。可以重複執行（已經加過的不會重複加）。
/// 請先執行「V 淨化特效：建立全部」與「建立 V13 V14」產生特效 Prefab。
/// </summary>
public static class PurifyFxSetupTools
{
    private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
    private const string MarkerPrefabPath = "Assets/_Project/Prefabs/Tutorial/TutorialMarker.prefab";
    private const string MarkerVisualName = "TutorialMarkerVisual";
    private const string GlowChildName = "FX_TutorialGlow";

    [MenuItem("Tools/Smokee/A - V 淨化特效：掛到 Player 與教學標記")]
    public static void SetupAll()
    {
        PurifyFx hit = LoadFx(PurifyFxBuilder.HitPrefabPath);
        PurifyFx spray = LoadFx(PurifyFxBuilder.SprayPrefabPath);
        PurifyFx patch = LoadFx(PurifyFxBuilder.PatchPrefabPath);
        PurifyFx tutorial = LoadFx(PurifyFxBuilder.TutorialPrefabPath);
        PurifyFx gumRing = LoadFx(PurifyFxBuilder.GumRingPrefabPath);
        PurifyFx gumPuff = LoadFx(PurifyFxBuilder.GumPuffPrefabPath);
        PurifyFx snuff = LoadFx(PurifyFxBuilder.SnuffPrefabPath);
        PurifyFxPalette palette = AssetDatabase.LoadAssetAtPath<PurifyFxPalette>(PurifyFxBuilder.PalettePath);
        if (hit == null || spray == null || patch == null || tutorial == null)
        {
            EditorUtility.DisplayDialog("淨化特效", "找不到特效 Prefab。請先執行「Tools/Smokee/A - V 淨化特效：建立全部」。", "知道了");
            return;
        }

        bool playerOk = SetupPlayer(hit, spray, patch, gumRing, gumPuff, snuff, palette);
        bool markerOk = SetupMarker(tutorial);
        AssetDatabase.SaveAssets();

        bool v1314 = gumRing != null && gumPuff != null && snuff != null;
        string msg = (playerOk ? "✔ Player：已加上 PurifyFxSpawner、HealEdgeGlow\n" : "✘ Player：設定失敗，請看 Console\n")
            + (v1314 ? "✔ V13 口嚼錠、V14 捏熄：已填好\n" : "△ V13、V14：找不到 Prefab（請先執行「建立 V13 V14」再執行一次）\n")
            + (markerOk ? "✔ TutorialMarker：已關掉黃色圓柱、加上教學發光" : "✘ TutorialMarker：設定失敗，請看 Console");
        Debug.Log("[PurifyFxSetupTools] " + msg.Replace("\n", "；"));
        EditorUtility.DisplayDialog("淨化特效", msg, "好");
    }

    private static PurifyFx LoadFx(string path)
    {
        GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        return go != null ? go.GetComponent<PurifyFx>() : null;
    }

    private static bool SetupPlayer(PurifyFx hit, PurifyFx spray, PurifyFx patch,
        PurifyFx gumRing, PurifyFx gumPuff, PurifyFx snuff, PurifyFxPalette palette)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        if (root == null)
        {
            Debug.LogError("[PurifyFxSetupTools] 找不到 " + PlayerPrefabPath);
            return false;
        }

        try
        {
            PlayerEffects effects = root.GetComponentInChildren<PlayerEffects>(true);
            if (effects == null)
            {
                Debug.LogError("[PurifyFxSetupTools] Player.prefab 裡找不到 PlayerEffects。");
                return false;
            }
            GameObject host = effects.gameObject;

            HealEdgeGlow edge = host.GetComponent<HealEdgeGlow>();
            if (edge == null)
            {
                edge = host.AddComponent<HealEdgeGlow>();
            }
            SerializedObject edgeSo = new SerializedObject(edge);
            edgeSo.FindProperty("_palette").objectReferenceValue = palette;
            edgeSo.ApplyModifiedPropertiesWithoutUndo();

            PurifyFxSpawner spawner = host.GetComponent<PurifyFxSpawner>();
            if (spawner == null)
            {
                spawner = host.AddComponent<PurifyFxSpawner>();
            }
            SerializedObject so = new SerializedObject(spawner);
            so.FindProperty("_hitPrefab").objectReferenceValue = hit;
            so.FindProperty("_sprayPrefab").objectReferenceValue = spray;
            so.FindProperty("_patchPrefab").objectReferenceValue = patch;
            so.FindProperty("_healEdgeGlow").objectReferenceValue = edge;
            so.FindProperty("_gumRingPrefab").objectReferenceValue = gumRing;
            so.FindProperty("_gumPuffPrefab").objectReferenceValue = gumPuff;
            so.FindProperty("_snuffPrefab").objectReferenceValue = snuff;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static bool SetupMarker(PurifyFx tutorialFx)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(MarkerPrefabPath);
        if (root == null)
        {
            Debug.LogError("[PurifyFxSetupTools] 找不到 " + MarkerPrefabPath);
            return false;
        }

        try
        {
            Transform visual = root.transform.Find(MarkerVisualName);
            if (visual != null)
            {
                visual.gameObject.SetActive(false);
            }
            else
            {
                Debug.LogWarning("[PurifyFxSetupTools] TutorialMarker 底下找不到 " + MarkerVisualName + "（可能已經被改名），黃色圓柱沒有關掉。");
            }

            Transform glowChild = root.transform.Find(GlowChildName);
            if (glowChild == null)
            {
                GameObject glow = (GameObject)PrefabUtility.InstantiatePrefab(tutorialFx.gameObject, root.transform);
                glow.name = GlowChildName;
                glow.transform.localPosition = Vector3.zero;
                glow.transform.localRotation = Quaternion.identity;
                glowChild = glow.transform;
            }

            TutorialGlow tg = root.GetComponent<TutorialGlow>();
            if (tg == null)
            {
                tg = root.AddComponent<TutorialGlow>();
            }
            SerializedObject so = new SerializedObject(tg);
            so.FindProperty("_glow").objectReferenceValue = glowChild.GetComponent<PurifyFx>();
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, MarkerPrefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}

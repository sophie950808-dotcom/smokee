using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一鍵將 B16（BOSS 登場動畫＋關卡介紹）與 B17＋S15（BOSS 遺言＋綠色無煙城市結局）掛載到 GameScene。
/// </summary>
public static class B16B17CutsceneSetup
{
    [MenuItem("Smokee/B - 模型與特效/B16＋B17＋S15：一鍵掛載 BOSS 登場動畫與綠色無煙城市結局")]
    public static void SetupCutsceneDirectors()
    {
        GameObject host = FindSceneObjectIncludingInactive("GameManager");
        if (host == null)
        {
            host = FindSceneObjectIncludingInactive("CutsceneDirectors_B16B17");
            if (host == null)
            {
                host = new GameObject("CutsceneDirectors_B16B17");
                Undo.RegisterCreatedObjectUndo(host, "Create CutsceneDirectors_B16B17");
            }
        }

        BossIntroDirector intro = host.GetComponent<BossIntroDirector>();
        if (intro == null) intro = Undo.AddComponent<BossIntroDirector>(host);

        EndingCutsceneDirector ending = host.GetComponent<EndingCutsceneDirector>();
        if (ending == null) ending = Undo.AddComponent<EndingCutsceneDirector>(host);

        // 自動綁定 SmokingRoom 與 PrologueCameraPoint
        GameObject sr = FindSceneObjectIncludingInactive("SmokingRoom");
        if (sr != null)
        {
            SerializedObject soIntro = new SerializedObject(intro);
            soIntro.FindProperty("_smokingRoom").objectReferenceValue = sr.transform;
            soIntro.ApplyModifiedProperties();
        }

        GameObject camPt = FindSceneObjectIncludingInactive("PrologueCameraPoint");
        if (camPt != null)
        {
            SerializedObject soEnd = new SerializedObject(ending);
            soEnd.FindProperty("_aerialOverviewPoint").objectReferenceValue = camPt.transform;
            soEnd.ApplyModifiedProperties();
        }

        EditorUtility.SetDirty(host);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        string msg =
            $"✔ 已在 {host.name} 掛載完成：\n" +
            "• B16 BossIntroDirector：吸菸室爆煙 → BOSS 衝出騰空 → 4 位吸菸者四散 → 切回玩家跳出關卡介紹與「開始挑戰」按鈕（重新挑戰支援左鍵跳過）。\n" +
            "• B17＋S15 EndingCutsceneDirector：BOSS 遺言「可惡……只要還有人二手菸，我就會再回來的……」→ 淨化光芒消散 → 鏡頭拉高至序章同角度全景 → 霧散天晴綠色無煙城市 → 結局旁白 → 勝利結算！\n\n" +
            "記得按 Ctrl + S 儲存 GameScene 喔！";

        Debug.Log("[B16B17Setup]\n" + msg);
        EditorUtility.DisplayDialog("B16＋B17＋S15 掛載完成", msg, "太棒了");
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

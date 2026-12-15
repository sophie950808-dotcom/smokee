using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 【除錯用，A，2026-12-15】開場對話沒出現時，在 Play 中執行「Tools/Smokee/A - 診斷：開場對話狀態」。
/// 只讀取狀態、不改任何東西：把序章、旁白、選項、對話視窗的狀態印到 Console，並複製到剪貼簿（可以直接貼給 Claude）。
/// 問題查完後可以刪掉這個檔案。
/// </summary>
public static class OpeningDiagnosticTools
{
    /// <summary>印出開場相關元件的目前狀態（只在 Play 中有用）。</summary>
    [MenuItem("Tools/Smokee/A - 診斷：開場對話狀態")]
    public static void Diagnose()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("開場診斷", "請先按 Play，等 3 秒後再執行這個選單。", "好");
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine("[開場診斷] frame " + Time.frameCount + "、timeScale " + Time.timeScale);
        sb.AppendLine("RouteManager.Instance：" + (RouteManager.Instance != null ? "有" : "沒有") +
                      "、HasSeenPrologue " + RouteManager.HasSeenPrologue +
                      "、Phase3 重新挑戰中 " + Phase3Checkpoint.IsRetryPending);
        sb.AppendLine("GameManager：" + (GameManager.Instance != null ? GameManager.Instance.State.ToString() : "沒有"));

        foreach (PrologueSequence p in Object.FindObjectsByType<PrologueSequence>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            sb.AppendLine("PrologueSequence " + PathOf(p.transform) + "：enabled " + p.enabled + "、執行中 " + p.isActiveAndEnabled);

        sb.AppendLine("NarrationUI.Instance = " + (NarrationUI.Instance != null ? PathOf(NarrationUI.Instance.transform) : "null"));
        foreach (NarrationUI n in Object.FindObjectsByType<NarrationUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            sb.AppendLine("  NarrationUI " + PathOf(n.transform) + "：enabled " + n.enabled + "、執行中 " + n.isActiveAndEnabled + "、IsShowing " + n.IsShowing);

        sb.AppendLine("ChoiceUI.Instance = " + (ChoiceUI.Instance != null ? PathOf(ChoiceUI.Instance.transform) : "null"));
        foreach (ChoiceUI c in Object.FindObjectsByType<ChoiceUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            sb.AppendLine("  ChoiceUI " + PathOf(c.transform) + "：enabled " + c.enabled + "、執行中 " + c.isActiveAndEnabled + "、IsShowing " + c.IsShowing);

        sb.AppendLine("DialogueUI.Instance = " + (DialogueUI.Instance != null ? PathOf(DialogueUI.Instance.transform) + "、IsShowing " + DialogueUI.Instance.IsShowing : "null"));

        Camera cam = Camera.main;
        sb.AppendLine("Main Camera：" + (cam != null ? PathOf(cam.transform) + " @ " + cam.transform.position : "沒有"));

        string text = sb.ToString();
        Debug.Log(text);
        EditorGUIUtility.systemCopyBuffer = text;
        EditorUtility.DisplayDialog("開場診斷", "已印到 Console，也已複製到剪貼簿。\n請直接在對話框貼上（Ctrl + V）給 Claude。", "好");
    }

    private static string PathOf(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }
}

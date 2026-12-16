#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
/// <summary>重新執行本輪編輯模式檢查，保留錯誤紀錄並回報本輪錯誤數。</summary>
public static class UArtResumeValidation
{
    [MenuItem("Smokee/U 美術/7 驗證本輪修改")]
    public static void Run()
    {
        var errors=new List<string>();
        void Record(string message,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)errors.Add(message+"\n"+trace);}
        // 舊預覽錯誤已保留在 Editor log，清除 Console 後專門觀察本輪。
        var logEntries=typeof(EditorWindow).Assembly.GetType("UnityEditor.LogEntries");logEntries?.GetMethod("Clear",BindingFlags.Static|BindingFlags.Public)?.Invoke(null,null);
        Application.logMessageReceived+=Record;
        try{UArtOverlayAudit.Run();UArtActualViewAudit.Run();UArtSetup.Validate();}
        catch(Exception error){errors.Add(error.ToString());Debug.LogException(error);}
        finally{Application.logMessageReceived-=Record;}
        const string output="/Users/shary/Documents/ChatGPT/Unity/U_All_Art_v1/本輪檢查結果.txt";
        File.WriteAllText(output,"本輪編輯模式檢查錯誤數："+errors.Count+"\n未進入 Play，遊戲完整流程仍需使用者測試。\n"+string.Join("\n",errors));
        if(errors.Count>0)Debug.LogError("U_ART_RESUME_VALIDATION: "+errors.Count+" 個錯誤，詳見 "+output);else Debug.Log("U_ART_RESUME_VALIDATION: 0 errors; edit-mode only.");
    }
}
#endif

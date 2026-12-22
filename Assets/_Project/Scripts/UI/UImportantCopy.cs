/// <summary>只標示既有操作與戰況重點，不改遊戲規則。</summary>
public static class UImportantCopy
{
    /// <summary>使用紅色粗體突顯需要採取的行動。</summary>
    public static string Mark(string text)
    {string result=(text??"").Replace("連按 [E] 熄菸","按「E」熄菸").Replace("[E] 連打熄菸","按「E」熄菸");foreach(string word in new[]{"先找吸菸者熄菸","靠近吸菸者按 E","依序按出字母","阻止大煙怪回血","按「E」熄菸","靠近後按滑鼠左鍵揮拳","移動閃避","滑鼠滾輪切到口嚼錠","滑鼠滾輪切到貼片","按右鍵","集中攻擊大煙怪","滑鼠右鍵","滑鼠滾輪"})result=result.Replace(word,"<b><color=#EE6C61>"+word+"</color></b>");return result;}
}

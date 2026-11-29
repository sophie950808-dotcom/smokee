using UnityEngine;

/// <summary>
/// 故事 NPC 圓柱體互動與對話元件 (企畫書 6.3 節)：
/// 跑來後等待按 E 提示 → 按 E 後講第一句 → 逐句按 E → 結束傳送
/// </summary>
public class SimpleStoryNPC : MonoBehaviour
{
    [Header("NPC 資料 (企畫書 6.4 節小男孩台詞)")]
    public string npcName = "小男孩";
    [TextArea(2, 4)]
    public string[] dialogueLines = new string[]
    {
        "「我的爸爸一直在抽菸！好臭！我的身上都是這個味道……」",
        "「你可以幫幫我嗎？求求你救救我爸爸！」",
        "「太好了！請跟我來！」"
    };

    private bool isWaitingForFirstE = false; // 是否在等待玩家按第一次 E
    private bool isTalking = false;          // 是否正在對話中
    private int currentDialogueIndex = 0;

    private void Update()
    {
        // 1. 等待玩家按下第一次 E 開始對話
        if (isWaitingForFirstE)
        {
            if (Input.GetKeyDown(KeyCode.E))
            {
                isWaitingForFirstE = false;
                isTalking = true;
                currentDialogueIndex = 0; // 講第一句
                Debug.Log($"[{npcName}] 開始說第一句台詞！");
            }
        }
        // 2. 已經在對話中，按 E 推進下一句
        else if (isTalking)
        {
            if (Input.GetKeyDown(KeyCode.E))
            {
                currentDialogueIndex++;
                if (currentDialogueIndex >= dialogueLines.Length)
                {
                    EndDialogue();
                }
            }
        }
    }

    /// <summary>
    /// 小男孩跑到身邊時呼叫：開啟「按 E 對話」提示
    /// </summary>
    public void ReadyToTalk()
    {
        isWaitingForFirstE = true;
        isTalking = false;
        currentDialogueIndex = 0;
    }

    private void EndDialogue()
    {
        isTalking = false;
        isWaitingForFirstE = false;
        Debug.Log($"[{npcName}] 對話結束！");

        // 通知 Director 傳送到故事地點
        if (StoryEventDirector.Instance != null)
        {
            StoryEventDirector.Instance.OnDialogueFinishedProceedToLocation();
        }
    }

    private void OnGUI()
    {
        // 1. 等待按 E 提示（玩家被定住時，中央顯示大提示）
        if (isWaitingForFirstE)
        {
            GUIStyle promptStyle = new GUIStyle(GUI.skin.box);
            promptStyle.fontSize = 22;
            promptStyle.fontStyle = FontStyle.Bold;
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.normal.textColor = Color.yellow;

            float w = 320;
            float h = 55;
            float x = (Screen.width - w) / 2f;
            float y = Screen.height - 200;

            GUI.Box(new Rect(x, y, w, h), $"按 [ E ] 與 {npcName} 對話", promptStyle);
        }

        // 2. 展開對話框（講第一句、第二句、第三句）
        if (isTalking && currentDialogueIndex < dialogueLines.Length)
        {
            int boxWidth = 750;
            int boxHeight = 140;
            float bx = (Screen.width - boxWidth) / 2f;
            float by = Screen.height - 170;

            GUI.Box(new Rect(bx, by, boxWidth, boxHeight), "");

            // 名字
            GUIStyle nameStyle = new GUIStyle(GUI.skin.label);
            nameStyle.fontSize = 20;
            nameStyle.fontStyle = FontStyle.Bold;
            nameStyle.normal.textColor = Color.yellow;
            GUI.Label(new Rect(bx + 25, by + 12, 200, 30), npcName, nameStyle);

            // 台詞
            GUIStyle textStyle = new GUIStyle(GUI.skin.label);
            textStyle.fontSize = 18;
            textStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(bx + 25, by + 45, boxWidth - 50, 60), dialogueLines[currentDialogueIndex], textStyle);

            // 操作提示
            GUIStyle hintStyle = new GUIStyle(GUI.skin.label);
            hintStyle.fontSize = 14;
            hintStyle.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
            GUI.Label(new Rect(bx + boxWidth - 170, by + boxHeight - 30, 160, 25), "按 [ E ] 繼續 ▶", hintStyle);
        }
    }
}
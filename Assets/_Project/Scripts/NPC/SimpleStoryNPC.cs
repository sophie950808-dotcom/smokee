using UnityEngine;

/// <summary>
/// 求助 NPC 對話：
/// 事件一：兩句對話後強制出發
/// 事件二、三：對話後出現【幫忙/拒絕】按鈕，拒絕後回頭按 E 可重新接任務
/// </summary>
public class SimpleStoryNPC : MonoBehaviour
{
    public int storyIndex = 1;
    public string npcName = "小男孩";

    private string[] lines;
    private bool isWaitingForFirstE = false;
    private bool isTalking = false;
    private bool isChoosing = false;
    private bool isRefusedState = false;
    private int lineIndex = 0;
    private Transform player;
    private CursorLockMode savedLock;
    private bool savedVisible;

    public void InitNPC(int index)
    {
        storyIndex = index;
        if (index == 1)
        {
            npcName = "小男孩";
            lines = new string[]
            {
                "「我的爸爸一直在抽菸！好臭！我的身上都是這個味道……」",
                "「你可以幫幫我嗎？求求你救救我爸爸！」"
            };
        }
        else if (index == 2)
        {
            npcName = "女孩";
            lines = new string[]
            {
                "「我的朋友們自從加入北友會後就一直在抽菸，我聞到二手菸就狂咳，氣喘快發作了……」",
                "「你可以幫我去勸勸他們嗎？」"
            };
        }
        else
        {
            npcName = "老奶奶";
            lines = new string[]
            {
                "「年輕人啊……我家老伴抽了一輩子的菸，整天咪咪冒冒，我的身體快受不了了……」",
                "「你願意幫我去勸勸那個老頭子嗎？」"
            };
        }
    }

    public void ReadyToTalk()
    {
        if (player == null)
        {
            player = GameObject.FindGameObjectWithTag("Player")?.transform;
            if (player == null) player = FindFirstObjectByType<PlayerController>()?.transform;
        }
        isWaitingForFirstE = true;
        isTalking = false;
        isChoosing = false;
        isRefusedState = false;
        lineIndex = 0;
    }

    private void Update()
    {
        if (isWaitingForFirstE && Input.GetKeyDown(KeyCode.E))
        {
            isWaitingForFirstE = false;
            isTalking = true;
            lineIndex = 0;
        }
        else if (isTalking && Input.GetKeyDown(KeyCode.E))
        {
            lineIndex++;
            if (lineIndex >= lines.Length)
            {
                isTalking = false;
                if (storyIndex == 1)
                {
                    StoryEventDirector.Instance?.AcceptHelpAndProceed();
                }
                else
                {
                    lineIndex = lines.Length - 1; // 選擇視窗仍顯示最後一句
                    BeginChoosing();
                }
            }
        }
        else if (isRefusedState && player != null)
        {
            float d = Vector3.Distance(transform.position, player.position);
            if (d <= 3.5f && Input.GetKeyDown(KeyCode.E))
            {
                isRefusedState = false;
                StoryEventDirector.Instance?.AcceptHelpAndProceed();
            }
        }
    }

    private void BeginChoosing()
    {
        isChoosing = true;
        savedLock = Cursor.lockState;
        savedVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void EndChoosing()
    {
        isChoosing = false;
        Cursor.lockState = savedLock;
        Cursor.visible = savedVisible;
    }

    private void DrawDialogueBox(string text, float height)
    {
        float bw = Mathf.Min(800, Screen.width - 40);
        float bx = (Screen.width - bw) / 2f;
        float by = Screen.height - height - 90;

        GUI.Box(new Rect(bx, by, bw, height), "");

        GUIStyle nameStyle = new GUIStyle(GUI.skin.label);
        nameStyle.fontSize = 22;
        nameStyle.fontStyle = FontStyle.Bold;
        nameStyle.normal.textColor = Color.yellow;
        GUI.Label(new Rect(bx + 30, by + 12, 300, 30), npcName, nameStyle);

        GUIStyle textStyle = new GUIStyle(GUI.skin.label);
        textStyle.fontSize = 19;
        textStyle.wordWrap = true;
        textStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(bx + 30, by + 48, bw - 60, 70), text, textStyle);
    }

    private void OnGUI()
    {
        if (isWaitingForFirstE)
        {
            GUIStyle s = new GUIStyle(GUI.skin.box);
            s.fontSize = 22;
            s.fontStyle = FontStyle.Bold;
            s.alignment = TextAnchor.MiddleCenter;
            s.normal.textColor = Color.yellow;
            GUI.Box(new Rect((Screen.width - 360) / 2f, Screen.height - 240, 360, 55), $"按 [ E ] 與 {npcName} 對話", s);
        }

        if (isTalking && lines != null && lineIndex < lines.Length)
        {
            DrawDialogueBox(lines[lineIndex], 150);
            GUIStyle h = new GUIStyle(GUI.skin.label);
            h.fontSize = 14;
            h.normal.textColor = Color.gray;
            float bw = Mathf.Min(800, Screen.width - 40);
            float bx = (Screen.width - bw) / 2f;
            GUI.Label(new Rect(bx + bw - 180, Screen.height - 90 - 28, 170, 24), "按 [ E ] 繼續 ▶", h);
        }

        if (isChoosing)
        {
            DrawDialogueBox(lines[lineIndex], 190);
            float bw = Mathf.Min(800, Screen.width - 40);
            float bx = (Screen.width - bw) / 2f;
            float by = Screen.height - 190 - 90;

            if (GUI.Button(new Rect(bx + 50, by + 125, (bw - 130) / 2f, 46), "✔ 願意幫忙（前往現場）"))
            {
                EndChoosing();
                StoryEventDirector.Instance?.AcceptHelpAndProceed();
            }
            if (GUI.Button(new Rect(bx + 80 + (bw - 130) / 2f, by + 125, (bw - 130) / 2f, 46), "✖ 暫時拒絕（我不去）"))
            {
                EndChoosing();
                isRefusedState = true;
                StoryEventDirector.Instance?.RefuseHelpPunishment();
            }
        }

        if (isRefusedState && player != null && Vector3.Distance(transform.position, player.position) <= 3.5f)
        {
            GUIStyle s = new GUIStyle(GUI.skin.box);
            s.fontSize = 20;
            s.fontStyle = FontStyle.Bold;
            s.alignment = TextAnchor.MiddleCenter;
            s.normal.textColor = Color.green;
            GUI.Box(new Rect((Screen.width - 420) / 2f, Screen.height - 240, 420, 52), $"按 [ E ] 接下 {npcName} 的任務", s);
        }
    }
}
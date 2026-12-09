using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 求助 NPC 互動元件（B20：改為實作 IInteractable，由 PlayerInteractor 統一處理 E 鍵，不再自行讀 Input.GetKeyDown(E)）。
/// - 支援新版 StoryEventData 步驟序列（透過 SetCustomInteract 回呼給 StoryEventDirector）。
/// - 也保留相容舊版簡易對話與選擇流程（在 B21～B23 尚未填入 StoryEventData 前仍可正常遊玩）。
/// </summary>
public class SimpleStoryNPC : MonoBehaviour, IInteractable
{
    public int storyIndex = 1;
    public string npcName = "小男孩";

    [Tooltip("I3：對話框左上角的大頭貼。留空 = 顯示灰色方塊")]
    public Sprite portrait;

    [Header("提示位置（舊版 OnGUI 備援用）")]
    [Range(0f, 1f)] public float talkPromptY = 0.78f;
    [Range(0f, 1f)] public float acceptPromptY = 0.78f;

    private string[] lines;
    private bool isWaitingForFirstE = false;
    private bool isChoosing = false;
    private bool isRefusedState = false;
    private int lineIndex = 0;
    private Transform player;
    private CursorLockMode savedLock;
    private bool savedVisible;

    // B20 步驟序列自訂 E 互動（有設定時優先走回呼）
    private bool _customInteractArmed = false;
    private string _customPrompt = "";
    private Action _customCallback = null;

    public string InteractPrompt
    {
        get
        {
            if (_customInteractArmed) return _customPrompt;
            if (isRefusedState) return $"按 E 接下 {npcName} 的任務";
            return $"按 E 與 {npcName} 對話";
        }
    }

    public bool CanInteract => isActiveAndEnabled && (_customInteractArmed || isWaitingForFirstE || isRefusedState);
    public Transform InteractPoint => transform;

    public void InitNPC(int index)
    {
        storyIndex = index;
        _customInteractArmed = false;
        _customCallback = null;

        if (index == 1)
        {
            npcName = "小男孩";
            lines = new string[]
            {
                "我的爸爸一直在抽菸！好臭！我的身上都是這個味道……",
                "你可以幫幫我嗎？求求你救救我爸爸！"
            };
        }
        else if (index == 2)
        {
            npcName = "女孩";
            lines = new string[]
            {
                "我的朋友們自從加入北友會後就一直在抽菸，我聞到二手菸就狂咳，氣喘快發作了……",
                "你可以幫我去勸勸他們嗎？"
            };
        }
        else
        {
            npcName = "老奶奶";
            lines = new string[]
            {
                "年輕人啊……我家老伴抽了一輩子的菸，整天咪咪冒冒，我的身體快受不了了……",
                "你願意幫我去勸勸那個老頭子嗎？"
            };
        }
    }

    public void ReadyToTalk()
    {
        EnsurePlayer();
        isWaitingForFirstE = true;
        isChoosing = false;
        isRefusedState = false;
        lineIndex = 0;
    }

    /// <summary>B20：由 StoryEventDirector 開啟自訂按 E 互動（例如拒絕後按 E 重新問一次）。</summary>
    public void ArmCustomInteract(string prompt, Action onInteracted)
    {
        EnsurePlayer();
        isWaitingForFirstE = false;
        isRefusedState = false;
        _customPrompt = string.IsNullOrEmpty(prompt) ? $"按 E 與 {npcName} 對話" : prompt;
        _customCallback = onInteracted;
        _customInteractArmed = true;
    }

    public void DisarmCustomInteract()
    {
        _customInteractArmed = false;
        _customCallback = null;
    }

    private void EnsurePlayer()
    {
        if (player == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            player = pObj != null ? pObj.transform : FindFirstObjectByType<PlayerController>()?.transform;
        }
    }

    /// <summary>由 PlayerInteractor 在玩家按 E 時呼叫。</summary>
    public void Interact()
    {
        if (_customInteractArmed)
        {
            _customInteractArmed = false;
            Action cb = _customCallback;
            _customCallback = null;
            cb?.Invoke();
            return;
        }

        if (isWaitingForFirstE)
        {
            isWaitingForFirstE = false;
            lineIndex = 0;

            DialogueUI dialogue = DialogueUI.Instance;
            if (dialogue != null && dialogue.isActiveAndEnabled && !dialogue.IsShowing)
            {
                List<DialogueLine> dialogueLines = new List<DialogueLine>();
                foreach (string line in lines)
                    dialogueLines.Add(new DialogueLine { Speaker = npcName, Text = line, Portrait = portrait });
                dialogue.Show(dialogueLines, FinishTalking);
            }
            else
            {
                FinishTalking();
            }
        }
        else if (isRefusedState)
        {
            isRefusedState = false;
            StoryEventDirector.Instance?.AcceptHelpAndProceed();
        }
    }

    private void FinishTalking()
    {
        if (storyIndex == 1)
        {
            StoryEventDirector.Instance?.AcceptHelpAndProceed();
        }
        else
        {
            lineIndex = lines != null && lines.Length > 0 ? lines.Length - 1 : 0;
            BeginChoosing();
        }
    }

    private void BeginChoosing()
    {
        isChoosing = true;
        savedLock = Cursor.lockState;
        savedVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SetChoiceLock(true);
    }

    private void EndChoosing()
    {
        isChoosing = false;
        Cursor.lockState = savedLock;
        Cursor.visible = savedVisible;
        SetChoiceLock(false);
    }

    private void SetChoiceLock(bool locked)
    {
        PlayerController pc = player != null ? player.GetComponent<PlayerController>() : FindFirstObjectByType<PlayerController>();
        if (pc != null) pc.SetControlLock("StoryChoice", locked);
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
        if (isChoosing && lines != null && lineIndex < lines.Length)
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
    }
}

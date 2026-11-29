using System.Collections;
using UnityEngine;

/// <summary>
/// 故事事件流程導演 (完整三事件版)：
/// 支援 事件一(按 7 測小男孩)、事件二(按 8 測女孩)、事件三(按 9 測老奶奶)
/// </summary>
public class StoryEventDirector : MonoBehaviour
{
    public static StoryEventDirector Instance { get; private set; }

    [Header("角色與地點參考")]
    public Transform player;
    public Transform streetReturnPoint;

    [Header("三個故事地點的傳送錨點")]
    public Transform storyPoint1;
    public Transform storyPoint2;
    public Transform storyPoint3;

    [Header("求救 NPC 移動速度")]
    public float npcRunSpeed = 4.0f;

    private bool isEventActive = false;
    private int currentStoryIndex = 1;
    private GameObject currentActiveNPC;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void Start()
    {
        if (player == null)
        {
            player = GameObject.FindGameObjectWithTag("Player")?.transform;
            if (player == null) player = FindFirstObjectByType<PlayerController>()?.transform;
        }
    }

    /// <summary>
    /// 觸發指定事件 (index: 1=小男孩, 2=女孩, 3=老奶奶)
    /// </summary>
    public void TriggerStoryEvent(int index)
    {
        if (isEventActive) return;
        currentStoryIndex = index;
        isEventActive = true;
        StartCoroutine(NPCRunToPlayerRoutine(index));
    }

    private IEnumerator NPCRunToPlayerRoutine(int index)
    {
        string npcName = "小男孩";
        Color npcColor = Color.yellow;
        string[] dialogues = new string[3];

        if (index == 1)
        {
            npcName = "小男孩";
            npcColor = Color.yellow;
            dialogues = new string[]
            {
                "「我的爸爸一直在抽菸！好臭！我的身上都是這個味道……」",
                "「你可以幫幫我嗎？求求你救救我爸爸！」",
                "「太好了！請跟我來！」"
            };
        }
        else if (index == 2)
        {
            npcName = "女孩";
            npcColor = new Color(1f, 0.4f, 0.7f); // 粉紅色
            dialogues = new string[]
            {
                "「我的朋友們自從加入北友會後，就一直在抽菸……」",
                "「我聞到二手菸都會狂咳，氣喘快發作了，你可以幫我勸勸他們嗎？」",
                "「謝謝你！我們快走吧！」"
            };
        }
        else if (index == 3)
        {
            npcName = "老奶奶";
            npcColor = Color.magenta; // 紫灰色
            dialogues = new string[]
            {
                "「年輕人啊……老伴抽了一輩子菸，整天咪咪冒冒，我身體快不行了……」",
                "「你願意幫我去勸勸那個老頭子嗎？」",
                "「多謝你啊年輕人，請跟我來！」"
            };
        }

        Debug.Log($"[故事事件 {index}] {npcName} 出現並跑向玩家！");

        // 自動生成一位代表這位求救者的膠囊體 NPC
        if (currentActiveNPC != null) Destroy(currentActiveNPC);
        currentActiveNPC = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        currentActiveNPC.name = $"HelperNPC_{npcName}";
        currentActiveNPC.GetComponent<Collider>().isTrigger = true;
        currentActiveNPC.GetComponent<Renderer>().material.color = npcColor;
        currentActiveNPC.transform.localScale = (index == 1) ? new Vector3(0.7f, 0.6f, 0.7f) : new Vector3(0.9f, 0.9f, 0.9f);

        // 掛上對話腳本
        SimpleStoryNPC script = currentActiveNPC.AddComponent<SimpleStoryNPC>();
        script.npcName = npcName;
        script.dialogueLines = dialogues;

        // 放在玩家前方 7 公尺跑過來
        Vector3 spawnPos = player.position + player.forward * 7.0f;
        spawnPos.y = player.position.y;
        currentActiveNPC.transform.position = spawnPos;

        while (Vector3.Distance(currentActiveNPC.transform.position, player.position) > 2.0f)
        {
            currentActiveNPC.transform.position = Vector3.MoveTowards(
                currentActiveNPC.transform.position,
                player.position,
                npcRunSpeed * Time.deltaTime
            );
            currentActiveNPC.transform.LookAt(new Vector3(player.position.x, currentActiveNPC.transform.position.y, player.position.z));
            yield return null;
        }

        // 抵達玩家面前：鎖定玩家控制，等待按 E
        SetPlayerControl(false);
        Debug.Log($"[故事事件 {index}] {npcName} 抵達，鎖定玩家，等待按下 [ E ] 對話！");
        script.ReadyToTalk();
    }

    /// <summary>
    /// 對話講完後被呼叫：淡出傳送到對應地點
    /// </summary>
    public void OnDialogueFinishedProceedToLocation()
    {
        Debug.Log($"[故事事件 {currentStoryIndex}] 對話完畢，出發前往地點 {currentStoryIndex}！");

        Transform targetLoc = storyPoint1;
        if (currentStoryIndex == 2) targetLoc = storyPoint2;
        else if (currentStoryIndex == 3) targetLoc = storyPoint3;

        Transform npcToBring = currentActiveNPC != null ? currentActiveNPC.transform : null;

        StoryTeleporter.Instance.Teleport(player, targetLoc, npcToBring, () =>
        {
            Debug.Log($"[故事事件 {currentStoryIndex}] 抵達地點！生成 3 隻菸怪，解鎖移動！");
            SetPlayerControl(true);

            if (SmokeMonsterSpawner.Instance != null)
            {
                SmokeMonsterSpawner.Instance.SpawnStoryMonsters(currentStoryIndex);
            }

            if (targetLoc != null)
            {
                StoryLocationController slc = targetLoc.GetComponent<StoryLocationController>();
                if (slc != null)
                {
                    slc.StartStoryMonitoring();
                }
            }
        });
    }

    public void ReturnToStreet()
    {
        StoryTeleporter.Instance.Teleport(player, streetReturnPoint, null, () =>
        {
            Debug.Log("[故事事件] 安全返回主要街道！");
            SetPlayerControl(true);
            isEventActive = false;
            if (currentActiveNPC != null)
            {
                Destroy(currentActiveNPC);
            }
        });
    }

    private void SetPlayerControl(bool enabled)
    {
        if (player == null) return;
        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc != null) pc.SetControlEnabled(enabled);
    }

    private void Update()
    {
        // 快捷鍵單獨測試三個支線
        if (Input.GetKeyDown(KeyCode.Alpha7))
        {
            TriggerStoryEvent(1); // 測試事件一 (小男孩與爸爸)
        }
        else if (Input.GetKeyDown(KeyCode.Alpha8))
        {
            TriggerStoryEvent(2); // 測試事件二 (女孩與北友會)
        }
        else if (Input.GetKeyDown(KeyCode.Alpha9))
        {
            TriggerStoryEvent(3); // 測試事件三 (老奶奶與阿公)
        }
    }
}
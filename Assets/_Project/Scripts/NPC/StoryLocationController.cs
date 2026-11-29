using System.Collections;
using UnityEngine;

/// <summary>
/// 故事地點控制器 (任務 B11 完整三事件通用版)：
/// 支援 事件一(爸爸/貼片)、事件二(北友會/口嚼錠)、事件三(阿公/藏寶圖)
/// </summary>
public class StoryLocationController : MonoBehaviour
{
    public enum StoryType
    {
        Story1_Father, // 事件一：小男孩與爸爸 (尼古丁貼片)
        Story2_Friends,// 事件二：女孩與北友會 (尼古丁口嚼錠)
        Story3_Grandpa // 事件三：老奶奶與阿公 (家傳藏寶圖)
    }

    [Header("事件設定 (在 Inspector 切換事件)")]
    public StoryType storyType = StoryType.Story1_Father;
    public Transform smokerNPC;        // 主要吸菸者 (爸爸 / 朋友代表 / 阿公)
    public Transform helperNPC;        // 求救者 (小男孩 / 女孩 / 奶奶)
    public ParticleSystem smokerSmoke; // 煙霧粒子

    [Header("邊界與互動限制")]
    public float maxAllowedRadius = 15.0f;
    public float interactDistance = 3.0f;

    private Transform player;
    private Camera mainCamera;
    private Vector3 originalCamPos;
    private Quaternion originalCamRot;
    private Vector3 centerPoint;

    // 狀態機
    private bool isMonitoring = false;
    private bool monstersCleared = false;
    private bool canInteractWithSmoker = false;
    private bool isCinematicPlaying = false;

    // UI 動畫狀態
    private bool showVictoryBanner = false;
    private float victoryAlpha = 0f;
    private bool showItemAcquiredBanner = false;
    private string narrativeSubtitle = "";
    private string acquiredItemName = "";

    private void Start()
    {
        mainCamera = Camera.main;
        player = GameObject.FindGameObjectWithTag("Player")?.transform;
        if (player == null) player = FindFirstObjectByType<PlayerController>()?.transform;
        centerPoint = transform.position;
    }

    public void StartStoryMonitoring()
    {
        centerPoint = transform.position;
        isMonitoring = true;
        monstersCleared = false;
        canInteractWithSmoker = false;
        StartCoroutine(CheckMonstersClearedRoutine());
    }

    private IEnumerator CheckMonstersClearedRoutine()
    {
        yield return new WaitForSeconds(1.0f);

        while (isMonitoring)
        {
            int count = 0;
            foreach (var m in SmokeMonster.All)
            {
                if (m != null && !m.IsDefeated && Vector3.Distance(transform.position, m.transform.position) < 25f)
                {
                    count++;
                }
            }

            if (count == 0)
            {
                monstersCleared = true;
                break;
            }
            yield return new WaitForSeconds(0.4f);
        }

        yield return StartCoroutine(ShowVictoryAndUnlockRoutine());
    }

    private IEnumerator ShowVictoryAndUnlockRoutine()
    {
        SetPlayerControl(false);
        showVictoryBanner = true;

        float t = 0;
        while (t < 0.4f)
        {
            t += Time.deltaTime;
            victoryAlpha = Mathf.Clamp01(t / 0.4f);
            yield return null;
        }
        yield return new WaitForSeconds(2.0f);
        while (t > 0)
        {
            t -= Time.deltaTime;
            victoryAlpha = Mathf.Clamp01(t / 0.4f);
            yield return null;
        }
        showVictoryBanner = false;

        SetPlayerControl(true);
        canInteractWithSmoker = true;
    }

    private void Update()
    {
        if (!canInteractWithSmoker || isCinematicPlaying || player == null || smokerNPC == null) return;

        // 邊界防護
        float distFromCenter = Vector3.Distance(new Vector3(player.position.x, 0, player.position.z),
                                                new Vector3(centerPoint.x, 0, centerPoint.z));
        if (distFromCenter > maxAllowedRadius)
        {
            Vector3 pushBackDir = (centerPoint - player.position).normalized;
            pushBackDir.y = 0;
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.Move(pushBackDir * 4.0f * Time.deltaTime);
            else player.position = Vector3.MoveTowards(player.position, centerPoint, 4.0f * Time.deltaTime);
        }

        // 靠近按 E 觸發
        float distToSmoker = Vector3.Distance(player.position, smokerNPC.position);
        if (distToSmoker <= interactDistance && Input.GetKeyDown(KeyCode.E))
        {
            StartCoroutine(PlayCinematicSequenceRoutine());
        }
    }

    private IEnumerator PlayCinematicSequenceRoutine()
    {
        isCinematicPlaying = true;
        canInteractWithSmoker = false;
        SetPlayerControl(false);

        // 鏡頭運鏡特寫
        if (mainCamera != null && smokerNPC != null)
        {
            originalCamPos = mainCamera.transform.position;
            originalCamRot = mainCamera.transform.rotation;

            Vector3 camTargetPos = smokerNPC.position + smokerNPC.forward * 2.8f + Vector3.up * 1.4f;
            Quaternion camTargetRot = Quaternion.LookRotation((smokerNPC.position + Vector3.up * 1.0f) - camTargetPos);

            float blend = 0f;
            while (blend < 1f)
            {
                blend += Time.deltaTime * 2.5f;
                mainCamera.transform.position = Vector3.Lerp(originalCamPos, camTargetPos, Mathf.SmoothStep(0, 1, blend));
                mainCamera.transform.rotation = Quaternion.Slerp(originalCamRot, camTargetRot, Mathf.SmoothStep(0, 1, blend));
                yield return null;
            }
        }

        // 依照不同事件播放對白與行為
        if (storyType == StoryType.Story1_Father)
        {
            acquiredItemName = "尼古丁貼片";
            narrativeSubtitle = "爸爸看著兒子畫的溫馨全家福合照，眼眶泛紅……\n「好……為了兒子的健康，我不會再讓你在家吸二手菸了。」";
            yield return new WaitForSeconds(3.5f);
            if (smokerSmoke != null) smokerSmoke.Stop();
            narrativeSubtitle = "（爸爸走向吸菸區。）";
        }
        else if (storyType == StoryType.Story2_Friends)
        {
            acquiredItemName = "尼古丁口嚼錠";
            narrativeSubtitle = "女孩拿出厚厚一疊氣喘就診紀錄……\n「真正的友誼不該建立在傷害彼此身體之上。」";
            yield return new WaitForSeconds(3.5f);
            if (smokerSmoke != null) smokerSmoke.Stop();
            narrativeSubtitle = "朋友們低頭反省：「好啦好啦，不然我們去那邊的吸菸區抽……」";
        }
        else if (storyType == StoryType.Story3_Grandpa)
        {
            acquiredItemName = "家傳藏寶圖";
            narrativeSubtitle = "玩家拿出手機給阿公看白話解說的 AI 幹片！\n阿公愣了一下：「厚啦厚啦！阿捏對奶奶身體不好喔……我換地方抽就是了。」";
            yield return new WaitForSeconds(3.5f);
            if (smokerSmoke != null) smokerSmoke.Stop();
            narrativeSubtitle = "老奶奶感動地遞出傳家寶物……";
        }

        // 吸菸者轉身走向吸菸區
        if (smokerNPC != null)
        {
            Quaternion startRot = smokerNPC.rotation;
            Quaternion endRot = startRot * Quaternion.Euler(0, 180, 0);
            for (float r = 0; r < 0.8f; r += Time.deltaTime)
            {
                smokerNPC.rotation = Quaternion.Slerp(startRot, endRot, r / 0.8f);
                yield return null;
            }
        }
        yield return new WaitForSeconds(1.0f);

        // 道具飛向玩家動畫
        narrativeSubtitle = $"獲得對應獎勵：【{acquiredItemName}】！";

        GameObject flyingItem = GameObject.CreatePrimitive(PrimitiveType.Cube);
        flyingItem.transform.localScale = Vector3.one * 0.25f;
        flyingItem.GetComponent<Collider>().enabled = false;
        Renderer rend = flyingItem.GetComponent<Renderer>();
        if (rend != null) rend.material.color = Color.cyan;

        Vector3 startItemPos = (helperNPC != null ? helperNPC.position : smokerNPC.position) + Vector3.up * 1.5f;
        Vector3 targetItemPos = player.position + Vector3.up * 1.2f;
        flyingItem.transform.position = startItemPos;

        float flyTime = 0f;
        while (flyTime < 1.2f)
        {
            flyTime += Time.deltaTime;
            float p = flyTime / 1.2f;
            Vector3 current = Vector3.Lerp(startItemPos, targetItemPos, p);
            current.y += Mathf.Sin(p * Mathf.PI) * 1.2f;
            flyingItem.transform.position = current;
            flyingItem.transform.Rotate(Vector3.up, 360f * Time.deltaTime * 2f);
            yield return null;
        }
        Destroy(flyingItem);

        showItemAcquiredBanner = true;
        yield return new WaitForSeconds(2.0f);
        showItemAcquiredBanner = false;
        narrativeSubtitle = "";

        // 鏡頭復原
        if (mainCamera != null)
        {
            mainCamera.transform.position = originalCamPos;
            mainCamera.transform.rotation = originalCamRot;
        }

        // 傳送回街道
        Debug.Log($"[{storyType} 完成] 傳送回主要街道！");
        if (StoryEventDirector.Instance != null)
        {
            StoryEventDirector.Instance.ReturnToStreet();
        }

        isCinematicPlaying = false;
    }

    private void SetPlayerControl(bool enabled)
    {
        if (player == null) return;
        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc != null) pc.SetControlEnabled(enabled);
    }

    private void OnGUI()
    {
        if (showVictoryBanner)
        {
            GUIStyle vStyle = new GUIStyle(GUI.skin.label);
            vStyle.fontSize = 42;
            vStyle.fontStyle = FontStyle.Bold;
            vStyle.alignment = TextAnchor.MiddleCenter;
            vStyle.normal.textColor = new Color(1f, 0.85f, 0.2f, victoryAlpha);
            GUI.Label(new Rect(0, Screen.height * 0.35f, Screen.width, 80), "★ 區域淨化成功！ ★", vStyle);
        }

        if (canInteractWithSmoker && !isCinematicPlaying && player != null && smokerNPC != null)
        {
            float dist = Vector3.Distance(player.position, smokerNPC.position);
            string actionText = storyType == StoryType.Story1_Father ? "爸爸" :
                               (storyType == StoryType.Story2_Friends ? "朋友" : "阿公");

            if (dist <= interactDistance)
            {
                GUIStyle promptStyle = new GUIStyle(GUI.skin.box);
                promptStyle.fontSize = 20;
                promptStyle.fontStyle = FontStyle.Bold;
                promptStyle.alignment = TextAnchor.MiddleCenter;
                promptStyle.normal.textColor = Color.yellow;

                float pw = 360;
                float ph = 48;
                GUI.Box(new Rect((Screen.width - pw) / 2f, Screen.height - 180, pw, ph), $"按 [ E ] 勸阻{actionText}（捏熄菸蒂）", promptStyle);
            }
            else
            {
                GUIStyle taskStyle = new GUIStyle(GUI.skin.box);
                taskStyle.fontSize = 16;
                taskStyle.alignment = TextAnchor.MiddleCenter;
                taskStyle.normal.textColor = Color.white;
                GUI.Box(new Rect((Screen.width - 320) / 2f, 130, 320, 38), $"目標：請前往與{actionText}對話", taskStyle);
            }
        }

        if (isCinematicPlaying && !string.IsNullOrEmpty(narrativeSubtitle))
        {
            int bw = 850;
            int bh = 90;
            float bx = (Screen.width - bw) / 2f;
            float by = Screen.height - 130;

            GUI.Box(new Rect(bx, by, bw, bh), "");
            GUIStyle subStyle = new GUIStyle(GUI.skin.label);
            subStyle.fontSize = 20;
            subStyle.alignment = TextAnchor.MiddleCenter;
            subStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(bx + 20, by + 10, bw - 40, bh - 20), narrativeSubtitle, subStyle);
        }

        if (showItemAcquiredBanner)
        {
            GUIStyle itemStyle = new GUIStyle(GUI.skin.box);
            itemStyle.fontSize = 26;
            itemStyle.fontStyle = FontStyle.Bold;
            itemStyle.alignment = TextAnchor.MiddleCenter;
            itemStyle.normal.textColor = Color.cyan;

            int iw = 450;
            int ih = 65;
            GUI.Box(new Rect((Screen.width - iw) / 2f, Screen.height * 0.4f, iw, ih), $"✦ 獲得【{acquiredItemName}】x1 ✦", itemStyle);
        }
    }
}
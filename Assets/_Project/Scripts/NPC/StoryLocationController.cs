using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 故事地點控制器（事件一~三通用）
/// 清掉本地點 3 隻怪 → 鎖定顯示淨化成功 → 解鎖(限制範圍) → 走近吸菸者按 E → 演出 → 求助 NPC 給道具 → 回街道
/// </summary>
public class StoryLocationController : MonoBehaviour
{
    [Header("事件設定")]
    [Tooltip("1=爸爸  2=朋友  3=阿公")]
    public int storyIndex = 1;
    public Transform smokerNPC;
    public Transform helperNPC;        // 由 Director 傳送時自動指定
    public ParticleSystem smokerSmoke;

    [Header("互動與範圍")]
    public float interactDistance = 3.0f;
    public float maxAllowedRadius = 15.0f;

    private Transform player;
    private Camera mainCamera;
    private Vector3 originalCamPos;
    private Quaternion originalCamRot;
    private Vector3 centerPoint;

    private bool isMonitoring = false;
    private bool canInteract = false;
    private bool isCinematicPlaying = false;

    private bool showVictory = false;
    private float victoryAlpha = 0f;
    private bool showItemBanner = false;
    private string subtitle = "";

    private string SmokerLabel => storyIndex == 1 ? "爸爸" : (storyIndex == 2 ? "朋友" : "阿公");
    private string HelperLabel => storyIndex == 1 ? "小男孩" : (storyIndex == 2 ? "女孩" : "老奶奶");
    private string ItemName => storyIndex == 1 ? "尼古丁貼片" : (storyIndex == 2 ? "尼古丁口嚼錠" : "家傳藏寶圖");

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
        canInteract = false;
        StartCoroutine(WatchMonstersRoutine());
    }

    private IEnumerator WatchMonstersRoutine()
    {
        yield return new WaitForSeconds(0.5f);

        // 只認本地點生成的怪 (名字含 Story{n}_)
        List<SmokeMonster> targets = new List<SmokeMonster>();
        foreach (var m in SmokeMonster.All)
            if (m != null && m.name.Contains($"Story{storyIndex}_")) targets.Add(m);

        while (isMonitoring)
        {
            int remaining = 0;
            foreach (var m in targets)
                if (m != null && !m.IsDefeated) remaining++;
            if (remaining == 0) break;
            yield return new WaitForSeconds(0.3f);
        }

        // 勝利字樣：鎖定玩家
        SetPlayerControl(false);
        showVictory = true;
        float t = 0;
        while (t < 0.4f) { t += Time.deltaTime; victoryAlpha = Mathf.Clamp01(t / 0.4f); yield return null; }
        yield return new WaitForSeconds(1.8f);
        while (t > 0) { t -= Time.deltaTime; victoryAlpha = Mathf.Clamp01(t / 0.4f); yield return null; }
        showVictory = false;

        SetPlayerControl(true);
        canInteract = true;
    }

    private void Update()
    {
        if (!canInteract || isCinematicPlaying || player == null || smokerNPC == null) return;

        // 範圍限制：不能離開本事件區域
        Vector3 flat = player.position - centerPoint;
        flat.y = 0f;
        if (flat.magnitude > maxAllowedRadius)
        {
            Vector3 back = -flat.normalized * 4f * Time.deltaTime;
            CharacterController pcc = player.GetComponent<CharacterController>();
            if (pcc != null && pcc.enabled) pcc.Move(back);
            else player.position += back;
        }

        if (Vector3.Distance(player.position, smokerNPC.position) <= interactDistance && Input.GetKeyDown(KeyCode.E))
            StartCoroutine(CinematicRoutine());
    }

    private IEnumerator CinematicRoutine()
    {
        isCinematicPlaying = true;
        canInteract = false;
        SetPlayerControl(false);

        // 運鏡
        if (mainCamera != null && smokerNPC != null)
        {
            originalCamPos = mainCamera.transform.position;
            originalCamRot = mainCamera.transform.rotation;
            Vector3 toPlayer = player.position - smokerNPC.position;
            toPlayer.y = 0f;
            Vector3 camPos = smokerNPC.position + toPlayer.normalized * 3f + Vector3.up * 1.5f;
            Quaternion camRot = Quaternion.LookRotation((smokerNPC.position + Vector3.up * 1.0f) - camPos);

            float b = 0f;
            while (b < 1f)
            {
                b += Time.deltaTime * 2.5f;
                float s = Mathf.SmoothStep(0, 1, b);
                mainCamera.transform.position = Vector3.Lerp(originalCamPos, camPos, s);
                mainCamera.transform.rotation = Quaternion.Slerp(originalCamRot, camRot, s);
                yield return null;
            }
        }

        // 吸菸者劇情
        string first, second, helperLine;
        if (storyIndex == 1)
        {
            first = "爸爸看著兒子畫的溫馨全家福，眼眶泛紅……\n「好……為了兒子的健康，我不會再讓你在家吸二手菸了。」";
            second = "（爸爸親手捏熄了菸蒂，走向吸菸室。）";
            helperLine = "小男孩：「謝謝你拯救我爸爸！這個【尼古丁貼片】送給你！」";
        }
        else if (storyIndex == 2)
        {
            first = "女孩拿出厚厚一疊氣喘就診紀錄……\n「真正的友誼不會傷害彼此的身體。」";
            second = "朋友們低頭反省：「好啦好啦，不然我們去那邊的吸菸區抽……」";
            helperLine = "女孩：「謝謝你！這個【尼古丁口嚼錠】送給你！」";
        }
        else
        {
            first = "你拿出手機，給阿公看 AI 生成的衛教短影音……\n阿公愣了一下：「厚啦厚啦！我換個地方抽就是了。」";
            second = "（阿公熄掉菸，慢慢走向吸菸區。）";
            helperLine = "老奶奶：「謝謝你！這是家裡傳下來的【家傳藏寶圖】，送給你！」";
        }

        subtitle = first;
        yield return new WaitForSeconds(3.5f);
        if (smokerSmoke != null) smokerSmoke.Stop();
        subtitle = second;

        if (smokerNPC != null)
        {
            Quaternion s0 = smokerNPC.rotation;
            Quaternion e0 = s0 * Quaternion.Euler(0, 180, 0);
            for (float r = 0; r < 0.8f; r += Time.deltaTime)
            {
                smokerNPC.rotation = Quaternion.Slerp(s0, e0, r / 0.8f);
                yield return null;
            }
        }
        yield return new WaitForSeconds(1.2f);

        // 求助 NPC 給道具
        subtitle = helperLine;
        GameObject item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.transform.localScale = Vector3.one * 0.25f;
        Destroy(item.GetComponent<Collider>());
        item.GetComponent<Renderer>().material.color = Color.cyan;

        Transform src = helperNPC != null ? helperNPC : smokerNPC;
        Vector3 from = src.position + Vector3.up * 1.2f;
        Vector3 to = player.position + Vector3.up * 1.2f;
        item.transform.position = from;

        for (float f = 0; f < 1.2f; f += Time.deltaTime)
        {
            float p = f / 1.2f;
            Vector3 cur = Vector3.Lerp(from, to, p);
            cur.y += Mathf.Sin(p * Mathf.PI) * 1.2f;
            item.transform.position = cur;
            item.transform.Rotate(Vector3.up, 720f * Time.deltaTime);
            yield return null;
        }
        Destroy(item);

        showItemBanner = true;
        yield return new WaitForSeconds(2.0f);
        showItemBanner = false;
        subtitle = "";

        if (mainCamera != null)
        {
            mainCamera.transform.position = originalCamPos;
            mainCamera.transform.rotation = originalCamRot;
        }

        isCinematicPlaying = false;
        if (StoryEventDirector.Instance != null) StoryEventDirector.Instance.ReturnToStreet();
    }

    private void SetPlayerControl(bool enabled)
    {
        if (player == null) return;
        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc != null) pc.SetControlEnabled(enabled);
    }

    private void OnGUI()
    {
        if (showVictory)
        {
            GUIStyle v = new GUIStyle(GUI.skin.label);
            v.fontSize = 42;
            v.fontStyle = FontStyle.Bold;
            v.alignment = TextAnchor.MiddleCenter;
            v.normal.textColor = new Color(1f, 0.85f, 0.2f, victoryAlpha);
            GUI.Label(new Rect(0, Screen.height * 0.35f, Screen.width, 80), "★ 區域淨化成功！ ★", v);
        }

        if (canInteract && !isCinematicPlaying && player != null && smokerNPC != null)
        {
            bool near = Vector3.Distance(player.position, smokerNPC.position) <= interactDistance;
            GUIStyle s = new GUIStyle(GUI.skin.box);
            s.fontSize = near ? 20 : 16;
            s.fontStyle = FontStyle.Bold;
            s.alignment = TextAnchor.MiddleCenter;
            s.normal.textColor = near ? Color.yellow : Color.white;
            if (near)
                GUI.Box(new Rect((Screen.width - 380) / 2f, Screen.height - 240, 380, 48), $"按 [ E ] 勸阻{SmokerLabel}", s);
            else
                GUI.Box(new Rect((Screen.width - 340) / 2f, 110, 340, 38), $"目標：請走到{SmokerLabel}身邊進行勸阻", s);
        }

        if (isCinematicPlaying && !string.IsNullOrEmpty(subtitle))
        {
            float bw = Mathf.Min(860, Screen.width - 40);
            float bh = 120;
            float bx = (Screen.width - bw) / 2f;
            float by = Screen.height - bh - 70;
            GUI.Box(new Rect(bx, by, bw, bh), "");
            GUIStyle st = new GUIStyle(GUI.skin.label);
            st.fontSize = 19;
            st.alignment = TextAnchor.MiddleCenter;
            st.wordWrap = true;
            st.normal.textColor = Color.white;
            GUI.Label(new Rect(bx + 20, by + 10, bw - 40, bh - 20), subtitle, st);
        }

        if (showItemBanner)
        {
            GUIStyle it = new GUIStyle(GUI.skin.box);
            it.fontSize = 26;
            it.fontStyle = FontStyle.Bold;
            it.alignment = TextAnchor.MiddleCenter;
            it.normal.textColor = Color.cyan;
            GUI.Box(new Rect((Screen.width - 480) / 2f, Screen.height * 0.35f, 480, 65), $"✦ 獲得【{ItemName}】x1 ✦", it);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, maxAllowedRadius);
    }
}
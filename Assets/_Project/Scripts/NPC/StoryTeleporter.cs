using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 故事事件傳送控制器（任務 B9、B20）：
/// 畫面淡出（黑屏）→ 傳送玩家與 NPC 到目標地點 → 畫面淡入（恢復）。
/// B20（對齊 INTERFACES.md 第 23 節）：傳送期間申請 GameManager 中斷狀態 "Teleport"，結束時自動解除。
/// </summary>
public class StoryTeleporter : MonoBehaviour
{
    public static StoryTeleporter Instance { get; private set; }

    private const string InterruptKey = "Teleport";

    [Header("淡入淡出設定")]
    [Tooltip("淡出／淡入時間（秒）")]
    public float fadeDuration = 0.8f;

    private float fadeAlpha = 0f;
    private bool isFading = false;
    private bool isInterrupting = false;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void OnDestroy()
    {
        SetTeleportInterrupt(false);
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// 傳送玩家與可選 NPC 到指定座標點
    /// </summary>
    public void Teleport(Transform player, Transform destination, Transform npc = null, Action onArrived = null)
    {
        if (isFading) return;
        StartCoroutine(TeleportRoutine(player, destination, npc, onArrived));
    }

    private void SetTeleportInterrupt(bool interrupted)
    {
        if (isInterrupting == interrupted) return;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetInterrupted(InterruptKey, interrupted);
            isInterrupting = interrupted;
        }
    }

    private IEnumerator TeleportRoutine(Transform player, Transform destination, Transform npc, Action onArrived)
    {
        isFading = true;
        SetTeleportInterrupt(true);

        // 1. 畫面淡出至全黑
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            fadeAlpha = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, fadeDuration));
            yield return null;
        }
        fadeAlpha = 1f;

        // 2. 傳送玩家（優先使用 PlayerController.TeleportTo 以正確重置視角與重力）
        if (player != null && destination != null)
        {
            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.TeleportTo(destination.position, destination.rotation);
            }
            else
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.SetPositionAndRotation(destination.position, destination.rotation);
                if (cc != null) cc.enabled = true;
            }
        }

        // 傳送跟隨的 NPC
        if (npc != null && destination != null)
        {
            CharacterController npcCc = npc.GetComponent<CharacterController>();
            bool npcCcWasEnabled = npcCc != null && npcCc.enabled;
            if (npcCc != null) npcCc.enabled = false;
            npc.position = destination.position + destination.right * 1.5f;
            npc.rotation = destination.rotation;
            if (npcCc != null) npcCc.enabled = npcCcWasEnabled;
        }

        yield return new WaitForSeconds(0.2f);

        // 傳送完成通知
        onArrived?.Invoke();

        // 3. 畫面淡入恢復
        elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            fadeAlpha = Mathf.Clamp01(1f - (elapsed / Mathf.Max(0.05f, fadeDuration)));
            yield return null;
        }
        fadeAlpha = 0f;
        isFading = false;
        SetTeleportInterrupt(false);
    }

    private void OnGUI()
    {
        if (fadeAlpha > 0f)
        {
            Color oldColor = GUI.color;
            GUI.color = new Color(0, 0, 0, fadeAlpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = oldColor;
        }
    }
}

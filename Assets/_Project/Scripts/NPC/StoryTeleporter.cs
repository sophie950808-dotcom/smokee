using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 故事事件傳送控制器 (任務 B9)：
/// 畫面淡出(黑屏) → 傳送玩家與 NPC 到目標地點 → 畫面淡入(恢復)
/// 企畫書規格：6.3 節
/// </summary>
public class StoryTeleporter : MonoBehaviour
{
    public static StoryTeleporter Instance { get; private set; }

    [Header("淡入淡出設定")]
    [Tooltip("淡出/淡入時間 (秒)")]
    public float fadeDuration = 0.8f;

    private float fadeAlpha = 0f;
    private bool isFading = false;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    /// <summary>
    /// 傳送玩家與可選 NPC 到指定座標點
    /// </summary>
    public void Teleport(Transform player, Transform destination, Transform npc = null, Action onArrived = null)
    {
        if (isFading) return;
        StartCoroutine(TeleportRoutine(player, destination, npc, onArrived));
    }

    private IEnumerator TeleportRoutine(Transform player, Transform destination, Transform npc, Action onArrived)
    {
        isFading = true;

        // 1. 畫面淡出至全黑
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            fadeAlpha = Mathf.Clamp01(elapsed / fadeDuration);
            yield return null;
        }
        fadeAlpha = 1f;

        // 2. 暫時關閉 CharacterController 避免傳送被物理阻擋
        CharacterController cc = player != null ? player.GetComponent<CharacterController>() : null;
        if (cc != null) cc.enabled = false;

        // 傳送玩家
        if (player != null && destination != null)
        {
            player.position = destination.position;
            player.rotation = destination.rotation;
        }

        // 傳送跟隨的 NPC
        if (npc != null && destination != null)
        {
            npc.position = destination.position + destination.right * 1.5f; // 站在玩家身旁 1.5 公尺處
            npc.rotation = destination.rotation;
        }

        yield return new WaitForSeconds(0.2f);
        if (cc != null) cc.enabled = true;

        // 傳送完成通知（例如生怪、觸發對話）
        onArrived?.Invoke();

        // 3. 畫面淡入恢復
        elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            fadeAlpha = Mathf.Clamp01(1f - (elapsed / fadeDuration));
            yield return null;
        }
        fadeAlpha = 0f;
        isFading = false;
    }

    private void OnGUI()
    {
        // 繪製黑色淡入淡出遮罩
        if (fadeAlpha > 0f)
        {
            Color oldColor = GUI.color;
            GUI.color = new Color(0, 0, 0, fadeAlpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = oldColor;
        }
    }
}
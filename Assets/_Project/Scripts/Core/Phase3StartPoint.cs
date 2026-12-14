using UnityEngine;

/// <summary>
/// 第三階段起點標記（A19）：從第三階段重新挑戰、開發者一開場就跳到第三階段時，玩家會被放到這個物件的位置與方向。
/// 只有位置，沒有邏輯。B 在 GameScene 放一個空物件掛上它（建議放在吸菸室旁的寶箱附近）；場景裡只放一個。
/// 場景裡沒有這個標記時，玩家留在原本的出生點。
/// </summary>
public class Phase3StartPoint : MonoBehaviour
{
    private void OnDrawGizmos()
    {
        // 在 Scene 視窗畫出位置與面向，方便擺放
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.9f, 0.5f);
        Gizmos.DrawLine(transform.position + Vector3.up * 0.9f, transform.position + Vector3.up * 0.9f + transform.forward * 1.5f);
    }
}

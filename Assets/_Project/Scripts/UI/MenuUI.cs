
using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuUI : MonoBehaviour
{
    [Header("主選單面板")]
    [SerializeField] private GameObject settingsPanel;

    [SerializeField, Tooltip("C28 製作團隊與素材來源頁。")] private CreditUI creditUI;

    /// <summary>開啟 Credit，關閉後回到主選單。</summary>
    public void OpenCredits() { if (creditUI) creditUI.Show(); }

    [SerializeField, Tooltip("C29 設定視圖。")] private SettingsUI settingsUI;

    private void Start()
    {
        // 預設隱藏設定面板
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }
    }

    // 開始遊戲
    public void StartGame()
    {
        SceneManager.LoadScene("GameScene");
    }

    // 開啟設定
    public void OpenSettings()
    {
        if (settingsUI) { settingsUI.Show(); return; }
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(true);
        }
    }

    // 返回主選單
    public void CloseSettings()
    {
        if (settingsUI) settingsUI.Close();
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }
    }
}

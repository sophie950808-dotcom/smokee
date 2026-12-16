using System.Collections;
using UnityEngine;

/// <summary>
/// 道具使用視覺特效（B）：
/// 1. 尼古丁戒菸噴霧：第三階段自動顯示畫面中央準星方便瞄準。
///    （2026-12-16 A 經 A 同意代改：噴霧光束與命中光球已刪除，噴霧特效改由 A 的 V11 PurifyFxSpawner 播放）
/// 2. 尼古丁口嚼錠：只顯示提示文字。
///    （2026-12-16 A 經 A 同意代改：擴散波環已刪除，口嚼錠特效改由 A 的 V13 PurifyFxSpawner 播放）
/// 3. 尼古丁貼片：只顯示提示文字。
///    （2026-12-16 A 經 A 同意代改：回血綠球已刪除，貼片特效改由 A 的 V12 PurifyFxSpawner 播放）
/// </summary>
public class ItemVfxFeedback : MonoBehaviour
{
    private PlayerEffects _effects;
    private Material _unlitMat;
    private Texture2D _crosshairTex;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        _effects = GetComponent<PlayerEffects>();
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Standard");
        _unlitMat = new Material(shader);
    }

    private void OnEnable()
    {
        if (_effects != null)
        {
            _effects.OnGumUsed += HandleGumUsed;
            _effects.OnItemUsed += HandleItemUsed;
        }
    }

    private void OnDisable()
    {
        if (_effects != null)
        {
            _effects.OnGumUsed -= HandleGumUsed;
            _effects.OnItemUsed -= HandleItemUsed;
        }
    }

    private void OnDestroy()
    {
        if (_unlitMat != null) Destroy(_unlitMat);
        if (_crosshairTex != null) Destroy(_crosshairTex);
    }

    private void HandleGumUsed(Vector3 center, float radius, int clearedCount)
    {
        string msg = clearedCount > 0
            ? $"使用尼古丁口嚼錠！清除了 {clearedCount} 個煙霧區"
            : "使用尼古丁口嚼錠！淨化了周圍空氣";
        TaskHint.ShowToast(msg, 2.5f);
    }

    private void HandleItemUsed(ItemType item)
    {
        if (item == ItemType.NicotinePatch)
        {
            TaskHint.ShowToast("使用尼古丁貼片！HP 回復 +30", 2.5f);
        }
    }

    private void OnGUI()
    {
        // 第三階段戰鬥時在畫面正中央顯示簡易準星，讓玩家知道噴霧會射向哪裡
        BossController boss = BossController.Instance;
        if (boss == null) return;
        BossState s = boss.State;
        if (s != BossState.Ground && s != BossState.Sky && s != BossState.Final) return;
        if (GameManager.Instance != null && (GameManager.Instance.State != GameState.Playing || GameManager.Instance.IsTimerPaused)) return;

        if (_crosshairTex == null)
        {
            _crosshairTex = new Texture2D(1, 1);
            _crosshairTex.SetPixel(0, 0, Color.white);
            _crosshairTex.Apply();
        }

        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;
        GUI.color = new Color(0.4f, 0.95f, 1f, 0.9f);
        GUI.DrawTexture(new Rect(cx - 2f, cy - 10f, 4f, 7f), _crosshairTex);
        GUI.DrawTexture(new Rect(cx - 2f, cy + 3f, 4f, 7f), _crosshairTex);
        GUI.DrawTexture(new Rect(cx - 10f, cy - 2f, 7f, 4f), _crosshairTex);
        GUI.DrawTexture(new Rect(cx + 3f, cy - 2f, 7f, 4f), _crosshairTex);
        GUI.color = Color.white;
    }

    private static void SetMatColor(Material mat, Color c)
    {
        if (mat == null) return;
        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, c);
        if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, c);
    }
}

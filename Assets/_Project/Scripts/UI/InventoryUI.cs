using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 三格背包快捷欄（畫面下方正中間）；圖示、字型與背景均可於 Inspector 替換。
/// 沒拿到的道具是空格；拿到才顯示圖示（沒有 Sprite 時用代替色方塊）；滾輪選到時在上方顯示名稱，2 秒後淡出。
/// （I3：A 依組長決定改成快捷欄樣式，背包邏輯在 Inventory.cs 未改。）
/// </summary>
public sealed class InventoryUI : MonoBehaviour
{
    [Serializable]
    private sealed class Slot
    {
        [Tooltip("這一格的道具資料。")]
        public HealthItemData Data;
        [Tooltip("名稱文字（舊版每格的名稱；快捷欄樣式留空）。")]
        public TMP_Text Name;
        [Tooltip("數量文字（格子右下角；噴霧不顯示）。")]
        public TMP_Text Count;
        [Tooltip("道具圖示；沒拿到時隱藏，資料沒有 Sprite 時顯示代替色方塊。")]
        public Image Icon;
        [Tooltip("選取框背景。")]
        public Image Background;
        [Tooltip("資料沒有 Sprite 時圖示的代替顏色。")]
        public Color PlaceholderColor = Color.white;
    }
    [Header("背包與 UI")]
    [Tooltip("本 UI 顯示的唯一背包。")]
    [SerializeField] private Inventory _inventory;
    [Tooltip("固定三格；不要依 ItemType 數值作為陣列位置。")]
    [SerializeField] private Slot[] _slots;
    [Tooltip("目前選取道具的說明（快捷欄樣式留空）。")]
    [SerializeField] private TMP_Text _description;
    [Tooltip("噴霧冷卻剩餘時間（快捷欄樣式留空）。")]
    [SerializeField] private TMP_Text _cooldownText;
    [Tooltip("噴霧冷卻覆蓋圖，使用 Filled 類型。")]
    [SerializeField] private Image _cooldownFill;

    [Header("選取名稱")]
    [Tooltip("滾輪選到道具時，在快捷欄上方顯示名稱的文字。")]
    [SerializeField] private TMP_Text _selectedName;
    [Tooltip("名稱完整顯示幾秒。")]
    [SerializeField] private float _nameShowSeconds = 2f;
    [Tooltip("名稱淡出要幾秒。")]
    [SerializeField] private float _nameFadeSeconds = 0.5f;

    [Header("格子顏色")]
    [Tooltip("選取中的格子背景色。")]
    [SerializeField] private Color _selectedColor = new Color(0.30f, 0.60f, 0.80f, 0.95f);
    [Tooltip("一般格子背景色。")]
    [SerializeField] private Color _normalColor = new Color(0.12f, 0.16f, 0.22f, 0.80f);

    private ItemType? _lastSelected;
    private float _nameTimer;

    private void OnEnable()
    {
        if (_inventory) _inventory.OnInventoryChanged += Refresh;
        Refresh();
    }
    private void OnDisable()
    {
        if (_inventory) _inventory.OnInventoryChanged -= Refresh;
    }
    private void Update()
    {
        Refresh();
        UpdateSelectedName();
    }

    private void Refresh()
    {
        if (!_inventory || _slots == null) return;
        PlayerEffects effects = _inventory.Effects;
        HealthItemData selected = null;
        foreach (Slot slot in _slots)
        {
            if (slot == null || !slot.Data) continue;
            int count = _inventory.GetCount(slot.Data.Type);
            bool owned = count > 0;
            bool chosen = _inventory.SelectedItem == slot.Data.Type;
            bool available = owned && effects && (slot.Data.Type == ItemType.NicotineSpray || effects.IsPhase3ItemAvailable);
            if (slot.Name) slot.Name.text = slot.Data.DisplayName;
            if (slot.Count) slot.Count.text = owned && slot.Data.Type != ItemType.NicotineSpray ? count.ToString() : "";
            if (slot.Icon)
            {
                slot.Icon.enabled = owned;
                slot.Icon.sprite = slot.Data.Icon;
                Color baseColor = slot.Data.Icon ? Color.white : slot.PlaceholderColor;
                slot.Icon.color = available ? baseColor : new Color(baseColor.r * 0.4f, baseColor.g * 0.4f, baseColor.b * 0.4f, baseColor.a);
            }
            if (slot.Background) slot.Background.color = chosen ? _selectedColor : _normalColor;
            if (chosen) selected = slot.Data;
        }
        if (_description) _description.text = selected ? selected.InfoText : "背包目前沒有道具";
        bool hasSpray = _inventory.GetCount(ItemType.NicotineSpray) > 0;
        float remaining = effects ? effects.SprayCooldownRemaining : 0;
        if (_cooldownFill) _cooldownFill.fillAmount = hasSpray && effects && effects.SprayCooldown > 0 ? Mathf.Clamp01(remaining / effects.SprayCooldown) : 0;
        if (_cooldownText) _cooldownText.text = !hasSpray ? "尚未取得噴霧" : remaining > 0 ? "冷卻 " + remaining.ToString("F1") + " 秒" : "噴霧已就緒";
    }

    /// <summary>選取的道具改變時顯示名稱，之後淡出（用 unscaledDeltaTime，暫停時也照常淡出）。</summary>
    private void UpdateSelectedName()
    {
        if (!_selectedName || !_inventory) return;
        ItemType? current = _inventory.SelectedItem;
        if (current != _lastSelected)
        {
            _lastSelected = current;
            HealthItemData data = FindData(current);
            _selectedName.text = data ? data.DisplayName : "";
            _nameTimer = data ? _nameShowSeconds + _nameFadeSeconds : 0f;
        }
        _nameTimer = Mathf.Max(0f, _nameTimer - Time.unscaledDeltaTime);
        float alpha = _nameFadeSeconds > 0 ? Mathf.Clamp01(_nameTimer / _nameFadeSeconds) : (_nameTimer > 0 ? 1f : 0f);
        Color color = _selectedName.color;
        color.a = alpha;
        _selectedName.color = color;
    }

    private HealthItemData FindData(ItemType? type)
    {
        if (type == null || _slots == null) return null;
        foreach (Slot slot in _slots)
            if (slot != null && slot.Data && slot.Data.Type == type.Value) return slot.Data;
        return null;
    }
}

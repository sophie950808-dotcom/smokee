using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>僅供 TestScene_C 比較 Cubic 字型；涵蓋 Play 時新出現的對話與氣泡。</summary>
[DisallowMultipleComponent]
public sealed class CubicFontPreview : MonoBehaviour
{
    [Header("C 測試場景專用字型")]
    [Tooltip("只在 TestScene_C 生效，不會修改來源 Prefab。")]
    [SerializeField] private TMP_FontAsset _previewFont;
    [Tooltip("舊版 UI Text 使用的 Cubic 原始字型。")]
    [SerializeField] private Font _legacyFont;
    private readonly List<TMP_Text> _tmpLabels = new List<TMP_Text>();
    private readonly List<Text> _legacyLabels = new List<Text>();
    private readonly List<TMP_Text> _bubbleTexts = new List<TMP_Text>();
    private float _nextScan;
    [SerializeField, Tooltip("C 測試場景的大字與版面調整。")] private bool _readableLayout;

    /// <summary>啟用 C 測試場景的大字版面。</summary>
    public void EnableReadableLayout() { _readableLayout = true; }

    /// <summary>指定測試字型；由 C 的編輯器工具設定。</summary>
    public void Configure(TMP_FontAsset previewFont, Font legacyFont)
    {
        _previewFont = previewFont;
        _legacyFont = legacyFont;
    }

    private void OnEnable() { ApplyToScene(); }

    private void LateUpdate()
    {
        if (_readableLayout)
            foreach (TMP_Text bubble in _bubbleTexts)
                if (bubble) CubicTestTypography.Apply(bubble);
        // 測試用途：補上晚建立／啟用的 UI；不必改動正式 UI 的建立程式。
        if (Time.unscaledTime < _nextScan) return;
        _nextScan = Time.unscaledTime + .25f;
        ApplyToScene();
    }

    private void ApplyToScene()
    {
        var scene = gameObject.scene;
        if (scene.path != "Assets/_Project/Scenes/TestScene_C.unity" || !_previewFont) return;
        _bubbleTexts.Clear();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (_readableLayout) CubicTestTypography.Containers(root);
            root.GetComponentsInChildren(true, _tmpLabels);
            foreach (TMP_Text label in _tmpLabels)
            {
                if (!label) continue;
                if (label.font != _previewFont)
                {
                    label.font = _previewFont;
                    label.fontSharedMaterial = _previewFont.material;
                }
                if (_readableLayout) CubicTestTypography.Apply(label);
                if (label.GetComponentInParent<AmbientDialogueBubble>()) _bubbleTexts.Add(label);
            }
            if (!_legacyFont) continue;
            root.GetComponentsInChildren(true, _legacyLabels);
            foreach (Text label in _legacyLabels)
                if (label && label.font != _legacyFont) label.font = _legacyFont;
        }
    }
}

/// <summary>C 測試場景專用的可讀字級與文字框配置；不修改正式 Prefab。</summary>
public static class CubicTestTypography
{
    /// <summary>配置測試場景的容器；重複呼叫不會累積放大。</summary>
    public static void Containers(GameObject root)
    {
        foreach (RectTransform r in root.GetComponentsInChildren<RectTransform>(true))
        {
            string p = PathOf(r);
            if (p == "HUD/Status") Place(r, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -24), new Vector2(896, 140));
            else if (p == "HUD/Status/Health" || p == "HUD/Status/Timer" || p == "HUD/Status/Purification")
            {
                int i = r.name == "Health" ? 0 : r.name == "Timer" ? 1 : 2;
                Place(r, new Vector2(0, 1), new Vector2(0, 1), new Vector2(i * 304, 0), new Vector2(288, 140));
            }
            else if (p.EndsWith("DialoguePanel/Background")) Stretch(r, new Vector2(.06f, .04f), new Vector2(.94f, .40f));
            else if (p.EndsWith("BossHealthBar/Panel")) Place(r, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -185), new Vector2(1000, 170));
            else if (p.EndsWith("QteBarUI/Panel")) Place(r, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 220), new Vector2(940, 310));
            else if (p.EndsWith("ResultCanvas/ResultPanel")) Place(r, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1640, 900));
            else if (p.EndsWith("MiniMap/Panel/MapArea")) Stretch(r, new Vector2(.05f, .34f), new Vector2(.95f, .87f));
            else if (p.Contains("/MapArea/") && (r.name == "PlayerMarker" || r.name == "MarkerTemplate" || r.name == "NorthMarker")) r.sizeDelta = new Vector2(40, 44);
            else if (p.Contains("/Choice/Option") && r.GetComponent<Button>())
            {
                int index = r.name.EndsWith("0") ? 0 : r.name.EndsWith("1") ? 1 : 2;
                r.sizeDelta = new Vector2(1280, 116); r.anchoredPosition = new Vector2(0, 10 - index * 145);
            }
            else if (p.EndsWith("MedicalRecord/Close")) { r.sizeDelta = new Vector2(680, 96); r.anchoredPosition = new Vector2(0, -390); }
            else if (p.EndsWith("ItemAcquired/Close")) { r.sizeDelta = new Vector2(480, 96); r.anchoredPosition = new Vector2(0, -400); }
            else if (p.EndsWith("BossGuideBanner")) { r.sizeDelta = new Vector2(1480, 140); r.anchoredPosition = new Vector2(0, 110); }
        }
    }

    /// <summary>依文字用途設定可讀字級、間距與換行。</summary>
    public static void Apply(TMP_Text t)
    {
        string p = PathOf(t.transform);
        RectTransform r = t.rectTransform;
        float size = Mathf.Max(34, t.fontSize);
        bool wrap = true;
        Align(t);
        t.enableAutoSizing = false;
        t.maxVisibleLines = 99999;
        t.overflowMode = TextOverflowModes.Overflow;
        t.characterSpacing = 0;
        t.lineSpacing = 4;
        t.paragraphSpacing = 8;
        if (p.Contains("HUD/Status/"))
        {
            wrap = false;
            if (t.name == "Label") { size = 32; Place(r, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -10), new Vector2(256, 48)); }
            else { size = 44; Place(r, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 12), new Vector2(256, 62)); }
        }
        else if (p == "HUD/ExposureWarningText")
        {
            size = 44; wrap = false;
            t.alignment = TextAlignmentOptions.Center;
            t.margin = Vector4.zero;
            Place(r, new Vector2(.5f, .62f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1480, 90));
        }
        else if (p == "HUD/InteractPrompt") { size = 40; wrap = false; Place(r, new Vector2(.5f, 0), new Vector2(.5f, .5f), new Vector2(0, 205), new Vector2(1120, 84)); }
        else if (p == "HUD/TaskHint") { size = 38; Stretch(r, new Vector2(.12f, .25f), new Vector2(.88f, .36f)); }
        else if (p == "HUD/ToastHint") { size = 38; Stretch(r, new Vector2(.12f, .72f), new Vector2(.88f, .82f)); }
        else if (p.EndsWith("InventoryUI/SelectedName")) { size = 34; wrap = false; r.sizeDelta = new Vector2(650, 64); }
        else if (p.Contains("InventoryUI/Hotbar/") && t.name == "Count") { size = 32; wrap = false; }
        else if (p.Contains("DialoguePanel/Background/"))
        {
            if (t.name == "Speaker") { size = 40; wrap = false; Stretch(r, new Vector2(.035f, .77f), new Vector2(.965f, .96f)); }
            else if (t.name == "ClickHint") { size = 32; wrap = false; Stretch(r, new Vector2(.035f, .025f), new Vector2(.965f, .17f)); }
            else { size = 44; Stretch(r, new Vector2(.035f, .20f), new Vector2(.965f, .76f)); t.alignment = TextAlignmentOptions.TopLeft; }
        }
        else if (p.Contains("BossHealthBar/Panel/")) { size = t.name == "Title" ? 40 : 32; wrap = false; }
        else if (p.Contains("QteBarUI/Panel/")) { size = t.name == "Title" ? 44 : 36; wrap = false; }
        else if (p.Contains("ResultCanvas/ResultPanel/") && !t.GetComponentInParent<Button>())
        {
            if (t.name == "ResultTitle") { size = 56; r.sizeDelta = new Vector2(1440, 100); r.anchoredPosition = new Vector2(0, 345); }
            else if (t.name == "ResultStats") { size = 42; r.sizeDelta = new Vector2(760, 240); r.anchoredPosition = new Vector2(230, 130); }
            else if (t.name == "Grade") { size = 150; r.sizeDelta = new Vector2(360, 240); r.anchoredPosition = new Vector2(-500, 130); }
            else if (t.name == "RankTitle") { size = 54; r.sizeDelta = new Vector2(1440, 90); r.anchoredPosition = new Vector2(0, -85); }
            else if (t.name == "HealthMessage") { size = 32; r.sizeDelta = new Vector2(1440, 110); r.anchoredPosition = new Vector2(0, -220); }
        }
        else if (p.Contains("MiniMap/"))
        {
            if (t.name == "Legend")
            {
                size = 24;
                t.text = "▲ 玩家　M 菸怪\nS 吸菸室　T 寶箱\nN 灰：未開始／橘：抽菸\nn 綠：熄菸　Tab：放大";
                Stretch(r, new Vector2(.04f, .025f), new Vector2(.96f, .32f));
            }
            else if (t.name == "Title") { size = 32; wrap = false; }
            else { size = t.name == "Arrow" ? 30 : 24; wrap = false; t.margin = Vector4.zero; }
        }
        else if (p.Contains("BubbleCanvas/") && t.name == "Text")
        {
            size = 34; t.fontSize = size; t.margin = Vector4.zero;
            float width = Mathf.Clamp(t.GetPreferredValues(t.text, Mathf.Infinity, Mathf.Infinity).x + 48, 220, 640);
            float height = Mathf.Max(88, t.GetPreferredValues(t.text, width - 48, Mathf.Infinity).y + 40);
            var panel = r.parent as RectTransform;
            if (panel) panel.sizeDelta = new Vector2(width, height);
            r.offsetMin = new Vector2(24, 20); r.offsetMax = new Vector2(-24, -20);
        }
        else if (p.Contains("/Choice/Prompt")) { size = 48; r.sizeDelta = new Vector2(1440, 200); r.anchoredPosition = new Vector2(0, 230); }
        else if (p.EndsWith("MedicalRecord/Title") || p.EndsWith("ItemAcquired/Title")) { size = 48; r.sizeDelta = new Vector2(1440, 110); r.anchoredPosition = new Vector2(0, 380); }
        else if (p.EndsWith("MedicalRecord/Records")) { size = 36; r.sizeDelta = new Vector2(1320, 560); r.anchoredPosition = new Vector2(0, 25); t.alignment = TextAlignmentOptions.TopLeft; }
        else if (p.EndsWith("ItemAcquired/Education")) { size = 36; r.sizeDelta = new Vector2(1460, 400); r.anchoredPosition = new Vector2(0, -100); t.alignment = TextAlignmentOptions.TopLeft; }
        else if (p.EndsWith("Narration/Lines")) { size = 48; r.sizeDelta = new Vector2(1500, 240); }
        else if (p.EndsWith("BossGuideText")) { size = 34; r.sizeDelta = new Vector2(1420, 128); }
        else if (p.EndsWith("/ControlTip")) { size = 30; wrap = false; r.sizeDelta = new Vector2(900, 50); r.anchoredPosition = new Vector2(0, -84); }
        else if (p.Contains("/HotbarCanvas/") && t.name == "Label") { size = 30; wrap = false; }
        else if (p.Contains("/HotbarCanvas/") && t.name == "Count") { size = 34; wrap = false; r.sizeDelta = new Vector2(80, 52); }
        else if (p.EndsWith("SelectedBadge")) { size = 26; wrap = false; }
        else if (p.Contains("/HintCanvas/")) { size = t.name == "Hint" ? 44 : 34; if (t.name == "Hint") r.anchoredPosition = new Vector2(0, -60); }
        else if (p.EndsWith("/Memory") || p.EndsWith("/Hint")) { size = 36; r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(r.rect.height, 145)); }
        else if (p.EndsWith("/Progress") || p.EndsWith("/Message")) { size = 40; r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(r.rect.height, 100)); }
        else if (t.name == "Title") size = 48;
        else if (t.name == "Word" || t.name == "Index") { size = 36; wrap = false; }
        else if (t.name == "Caption") size = 34;
        else if (t.name == "Label" && t.GetComponentInParent<Button>())
        {
            size = 36;
            if (r.parent.GetComponent<Button>())
            {
                var pr = (RectTransform)r.parent;
                // 既有固定矩形按鈕，文字跟隨按鈕內距；不擴大拖曳字卡的碰撞區。
                Stretch(r, Vector2.zero, Vector2.one);
                r.offsetMin = new Vector2(20, 12); r.offsetMax = new Vector2(-20, -12);
            }
        }
        t.fontSize = size;
        t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
    }

    /// <summary>文字對齊與按鈕對稱內距；可用於已存在及執行時新建的 UI。</summary>
    public static void Align(TMP_Text t)
    {
        t.alignment = ExpectedAlignment(t);
        if (t.alignment == TextAlignmentOptions.Center) t.margin = Vector4.zero;
        var rect = t.rectTransform;
        if (rect.parent && rect.parent.GetComponent<Button>())
        {
            Stretch(rect, Vector2.zero, Vector2.one);
            rect.offsetMin = new Vector2(20, 12);
            rect.offsetMax = new Vector2(-20, -12);
        }
    }

    /// <summary>短標籤置中；長內文與道具數量保留其閱讀用途的對齊。</summary>
    public static TextAlignmentOptions ExpectedAlignment(TMP_Text t)
    {
        string path = PathOf(t.transform);
        if (path.Contains("DialoguePanel/Background/") && t.name == "Speaker") return TextAlignmentOptions.MidlineLeft;
        if (path.Contains("DialoguePanel/Background/") && t.name == "DialogueText") return TextAlignmentOptions.TopLeft;
        if ((path.Contains("/CreditCanvas/") || path.Contains("/HealthInfoCanvas/")) && t.name == "Body") return TextAlignmentOptions.TopLeft;
        if (path.EndsWith("MedicalRecord/Records") || path.EndsWith("ItemAcquired/Education")) return TextAlignmentOptions.TopLeft;
        if (path.Contains("InventoryUI/Hotbar/") && t.name == "Count") return TextAlignmentOptions.BottomRight;
        return TextAlignmentOptions.Center;
    }

    /// <summary>取得完整階層名稱，供測試工具判斷文字用途。</summary>
    public static string PathOf(Transform t) { return t.parent ? PathOf(t.parent) + "/" + t.name : t.name; }

    private static void Stretch(RectTransform r, Vector2 min, Vector2 max)
    {
        r.anchorMin = min; r.anchorMax = max; r.pivot = new Vector2(.5f, .5f);
        r.offsetMin = r.offsetMax = Vector2.zero;
    }
    private static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.sizeDelta = size; r.anchoredPosition = position;
    }
}

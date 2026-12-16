using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>醫院病歷表風格的虛構就診紀錄視窗（#9 美化版）。</summary>
public sealed class MedicalRecordUI : CModalUI
{
    private TMP_Text _body;
    private Action _closed;

    /// <summary>場景唯一就診紀錄視窗。</summary>
    public static MedicalRecordUI Instance { get; private set; }

    private void Awake()
    {
        if (Instance && Instance != this) { enabled = false; return; }
        Instance = this;
        BuildPanel("MedicalRecord");

        // 醫院病歷夾底板（象牙白紙張＋深青藍夾板外框）
        Image clipBoard = CUIBuilder.Image(_panel, "ClipboardBg", new Vector2(1060, 790), new Vector2(0, 15), new Color(0.11f, 0.24f, 0.30f, 0.98f));
        Image paper = CUIBuilder.Image(clipBoard.transform, "PaperSheet", new Vector2(1010, 730), new Vector2(0, -8), new Color(0.97f, 0.96f, 0.92f, 1f));
        Outline paperOut = paper.gameObject.AddComponent<Outline>();
        paperOut.effectColor = new Color(0.75f, 0.78f, 0.76f, 1f);
        paperOut.effectDistance = new Vector2(2f, -2f);

        // 頂部醫院橫幅與紅十字標章
        Image header = CUIBuilder.Image(paper.transform, "HospitalHeader", new Vector2(1010, 108), new Vector2(0, 311), new Color(0.12f, 0.42f, 0.50f, 1f));
        Image badge = CUIBuilder.Image(header.transform, "CrossBadge", new Vector2(64, 64), new Vector2(-435, 0), Color.white);
        TMP_Text cross = CUIBuilder.Text(badge.transform, "Cross", new Vector2(64, 64), Vector2.zero, "✚", 42, _font);
        cross.color = new Color(0.84f, 0.22f, 0.22f, 1f);

        TMP_Text title = CUIBuilder.Text(header.transform, "Title", new Vector2(820, 52), new Vector2(30, 16), "胸腔內科　門診就診紀錄", 34, _font);
        title.color = Color.white;
        title.alignment = TextAlignmentOptions.Left;

        TMP_Text sub = CUIBuilder.Text(header.transform, "SubTitle", new Vector2(820, 34), new Vector2(30, -24), "病患：北友會女同學　｜　院所：市立醫院（虛構劇情資料）", 21, _font);
        sub.color = new Color(0.84f, 0.95f, 0.96f, 1f);
        sub.alignment = TextAlignmentOptions.Left;

        // 分隔線
        CUIBuilder.Image(paper.transform, "Divider", new Vector2(930, 3), new Vector2(0, 232), new Color(0.75f, 0.80f, 0.80f, 1f));

        // 病歷內文區（深灰墨水字，左對齊好閱讀）
        _body = CUIBuilder.Text(paper.transform, "Records", new Vector2(920, 445), new Vector2(0, -10), "", 26, _font);
        _body.color = new Color(0.16f, 0.19f, 0.22f, 1f);
        _body.alignment = TextAlignmentOptions.TopLeft;

        // 底部按鈕
        Button closeBtn = CUIBuilder.Button(paper.transform, "Close", new Vector2(380, 68), new Vector2(0, -305), "收起病歷，繼續對話", _font);
        closeBtn.image.color = new Color(0.15f, 0.50f, 0.54f, 1f);
        closeBtn.onClick.AddListener(Close);
    }

    /// <summary>顯示虛構紀錄；資料未指定時顯示待補資料，不捏造內容。</summary>
    public void Show(MedicalRecordData data, Action onClosed)
    {
        Open("MedicalRecord");
        _closed = onClosed;
        var b = new StringBuilder();
        if (data != null && data.Entries != null)
        {
            foreach (var e in data.Entries)
            {
                b.Append("<color=#1B6578><b>■ ").Append(e.Date).Append("</b></color>\n");
                b.Append("<b>主訴症狀：</b>").Append(e.Symptoms).Append("\n");
                b.Append("<color=#B83B3B><b>醫師建議：</b></color>").Append(e.Advice).Append("\n\n");
            }
        }
        _body.text = b.Length == 0 ? "紀錄內容尚待提供。" : b.ToString();
    }

    /// <summary>關閉並讓故事繼續。</summary>
    public void Close() { if (!CanClick) return; Finish(); }
    private void Finish() { Action cb = _closed; _closed = null; ClosePanel(); cb?.Invoke(); }
    protected override void OnDisable() { if (IsShowing) Finish(); base.OnDisable(); }
    private void OnDestroy() { if (Instance == this) Instance = null; }
}

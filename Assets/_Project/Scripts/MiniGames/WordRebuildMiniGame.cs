using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>三回合文字重組：支援拖曳與點擊填入、答對格亮綠鎖定、答錯彈回與提示按鈕。</summary>
public sealed class WordRebuildMiniGame : MiniGameView
{
    private static readonly Color SlotNormalColor = UArtTheme.Paper;
    private static readonly Color SlotLockedColor = UArtTheme.Olive;
    private static readonly Color SlotWrongColor = UArtTheme.Orange;
    private static readonly Color TokenNormalColor = UArtTheme.Paper;
    private static readonly Color TokenLockedColor = UArtTheme.Olive;

    private RectTransform _layer;
    private TMP_Text _hint;
    private readonly List<CDragToken> _tokens = new List<CDragToken>();
    private readonly List<Image> _tokenImages = new List<Image>();
    private readonly List<RectTransform> _slots = new List<RectTransform>();
    private readonly List<Image> _slotImages = new List<Image>();
    private int[] _placed, _from;
    private bool[] _lockedSlots;
    private Vector2[] _homes;
    private bool _broken, _checking;
    private int _wrongCount;
    private Button _hintButton;
    private int _hintsUsed;
    private const int MaxHintsTotal = 2;

    /// <summary>目前回合，從零開始。</summary>
    public int RoundIndex { get; private set; }
    /// <summary>目前是否已敲碎話語。</summary>
    public bool IsBroken => _broken;

    protected override void StartGame()
    {
        // 三次重組總共共用 2 次提示機會，只在整場小遊戲開始時歸零
        _hintsUsed = 0;
        ShowRound();
    }

    private void ShowRound()
    {
        if (_layer) { _layer.gameObject.SetActive(false); Destroy(_layer.gameObject); }
        _layer = CUIBuilder.Rect(Panel, "Round" + RoundIndex, new Vector2(1920, 1080), Vector2.zero);
        var dimBg = CUIBuilder.Image(_layer, "UArtWordBackground", new Vector2(1920, 1080), Vector2.zero, new Color(0.05f, 0.06f, 0.05f, 0.46f));
        dimBg.raycastTarget = false;
        // 統一跟遊戲一、遊戲三一致的米白色紙張底板
        var paper = CUIBuilder.Image(_layer, "UArtWordPaperCard", new Vector2(1680, 920), Vector2.zero, new Color32(248, 245, 232, 255));
        paper.sprite = UArtTheme.Art("flat-panel");
        paper.type = Image.Type.Sliced;
        paper.raycastTarget = false;

        var r = Settings.Rounds[RoundIndex];
        _broken = false;
        _checking = false;
        _wrongCount = 0;
        _tokens.Clear();
        _tokenImages.Clear();
        _slots.Clear();
        _slotImages.Clear();

        var title = CUIBuilder.Text(_layer, "Title", new Vector2(1500, 76), new Vector2(0, 392),
            "把想說的話拼回來　" + (RoundIndex + 1) + " / " + Settings.Rounds.Count, 34, Font);
        title.color = UArtTheme.Ink;
        Button block = CUIBuilder.Button(_layer, "BreakWords", new Vector2(1480, 240), new Vector2(0, 45),
            r.Challenge, Font);
        var blockTxt = block.GetComponentInChildren<TMP_Text>();
        if (blockTxt) blockTxt.color = UArtTheme.Ink;
        block.onClick.AddListener(() =>
        {
            if (CanOperate && !_broken)
            {
                BreakWords();
            }
        });
        _hint = CUIBuilder.Text(_layer, "Hint", new Vector2(1240, 100), new Vector2(-120, -370), "點擊上方句子，把傷人的話擊碎，再找回小梅真正想說的話。", 25, Font);
        _hint.color = UArtTheme.Ink;
    }

    /// <summary>點擊話語後拆成可拖曳與可點擊的詞組。</summary>
    public void BreakWords()
    {
        if (!CanOperate || _broken) return;
        _broken = true;
        if(Application.isPlaying)StartCoroutine(Shatter());else BuildPieces();
    }

    private IEnumerator Shatter()
    {
        _checking=true;var fragments=new List<RectTransform>();string challenge=Settings.Rounds[RoundIndex].Challenge;
        var block=_layer.Find("BreakWords");if(block)block.gameObject.SetActive(false);
        for(int i=0;i<challenge.Length;i+=2){var fragment=CUIBuilder.Text(_layer,"UArtWordFragment",new Vector2(130,80),new Vector2((i-(challenge.Length-1)*.5f)*32,45),challenge.Substring(i,Mathf.Min(2,challenge.Length-i)),38,Font);fragment.color=UArtTheme.Ink;fragments.Add(fragment.rectTransform);}
        float t=0;while(t<.65f){if(CanOperate){t+=Time.unscaledDeltaTime;for(int i=0;i<fragments.Count;i++){var rect=fragments[i];rect.anchoredPosition+=new Vector2(Mathf.Sin(i*3.7f)*180,80-500*t)*Time.unscaledDeltaTime;rect.localRotation=Quaternion.Euler(0,0,Mathf.Sin(i*2.3f)*t*90);var text=rect.GetComponent<TMP_Text>();var ink=UArtTheme.Ink;text.color=new Color(ink.r,ink.g,ink.b,1-t/.65f);}}yield return null;}
        foreach(var fragment in fragments)Destroy(fragment.gameObject);_checking=false;BuildPieces();
    }
    private void BuildPieces()
    {
        var r = Settings.Rounds[RoundIndex];
        var block = _layer.Find("BreakWords");
        if (block) block.gameObject.SetActive(false);

        var chalText = CUIBuilder.Text(_layer, "Challenge", new Vector2(1420, 96), new Vector2(0, 285), "朋友原本說：" + r.Challenge, 28, Font);
        chalText.color = UArtTheme.Ink;
        var instText = CUIBuilder.Text(_layer, "AnswerInstruction", new Vector2(1400, 54), new Vector2(0, 175), "把真正想說的詞，依序放進空格", 26, Font);
        instText.color = UArtTheme.Ink;
        _placed = new int[r.Answer.Length];
        _lockedSlots = new bool[r.Answer.Length];
        for (int i = 0; i < _placed.Length; i++)
        {
            _placed[i] = -1;
            _lockedSlots[i] = false;
            var slotImg = CUIBuilder.Image(_layer, "Slot" + i, new Vector2(224,92),
                new Vector2((i - (_placed.Length - 1) / 2f) * 250,72), SlotNormalColor);
            slotImg.sprite=UArtTheme.Art("word-card");slotImg.type=Image.Type.Sliced;
            _slotImages.Add(slotImg);
            _slots.Add(slotImg.rectTransform);
            CUIBuilder.Text(slotImg.rectTransform, "Index", new Vector2(204,76), Vector2.zero, (i + 1).ToString(), 26, Font);
        }

        _homes = new Vector2[r.Tokens.Length];
        _from = new int[r.Tokens.Length];
        for (int i = 0; i < r.Tokens.Length; i++)
        {
            _from[i] = -1;
            _homes[i] = new Vector2((i%5-(Mathf.Min(5,r.Tokens.Length-i/5*5)-1)*.5f)*260+Mathf.Sin(i*4.1f)*14,-95-i/5*112+Mathf.Cos(i*2.7f)*6);
            var img = CUIBuilder.Image(_layer, "Token" + i, new Vector2(224,92), _homes[i], TokenNormalColor);
            img.sprite=UArtTheme.Art("jigsaw-card");img.type=Image.Type.Simple;img.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Sin(i*1.9f)*2.5f);
            _tokenImages.Add(img);
            CUIBuilder.Text(img.transform, "Word", new Vector2(204,76), Vector2.zero, r.Tokens[i],30,Font);

            int tokenIdx = i;
            var token = img.gameObject.AddComponent<CDragToken>();
            token.Index = tokenIdx;
            token.RestPosition = _homes[tokenIdx];
            token.CanDrag = () => CanOperate && !_checking && !IsTokenLocked(tokenIdx);
            token.Picked = Pick;
            token.Dropped = Drop;
            _tokens.Add(token);

            // 支援直接點擊字卡自動填入下一空格（或點已放入但未鎖定的字卡退回）
            var clicker = img.gameObject.AddComponent<WordTokenClickHelper>();
            clicker.OnClicked = () => OnTokenClicked(tokenIdx);
        }

        // 右下角「提示一下」按鈕：三回合總共共用 2 次機會，每次自動放好一塊正確詞片並鎖成綠色
        int remainAtStart = Mathf.Max(0, MaxHintsTotal - _hintsUsed);
        string initBtnText = remainAtStart > 0 ? $"提示一下（剩 {remainAtStart} 次）" : "提示已用完";
        Button hintBtn = CUIBuilder.Button(_layer, "HintButton", new Vector2(270, 76), new Vector2(650, -370), initBtnText, Font);
        _hintButton = hintBtn;
        _hintButton.interactable = remainAtStart > 0;
        hintBtn.onClick.AddListener(ApplyOneHint);

        _hint.text = $"找回小梅真正想說的話。\n點擊或拖曳詞片；三題共可使用 {MaxHintsTotal} 次提示（剩餘 {remainAtStart} 次）。";
        _hint.color = UArtTheme.Ink;
    }

    private bool IsTokenLocked(int tokenIndex)
    {
        if (_placed == null || _lockedSlots == null) return false;
        for (int i = 0; i < _placed.Length; i++)
        {
            if (_lockedSlots[i] && _placed[i] == tokenIndex) return true;
        }
        return false;
    }

    private void OnTokenClicked(int tokenIndex)
    {
        if (!CanOperate || !_broken || _checking || IsTokenLocked(tokenIndex)) return;

        // 若已在某個未鎖定格子內，點一下退回原位
        for (int i = 0; i < _placed.Length; i++)
        {
            if (_placed[i] == tokenIndex)
            {
                _placed[i] = -1;
                _tokens[tokenIndex].RestPosition = _homes[tokenIndex];
                return;
            }
        }

        // 否則自動填入第一個空格
        for (int i = 0; i < _placed.Length; i++)
        {
            if (_placed[i] < 0)
            {
                Place(tokenIndex, i);
                return;
            }
        }
    }

    private void ApplyOneHint()
    {
        if (!CanOperate || !_broken || _checking) return;
        if (_hintsUsed >= MaxHintsTotal) return;

        if (!PlaceOneCorrectPiece())
        {
            // 若已沒有未鎖定的格子，主動補檢查一次避免卡住
            CheckIfAllFilled();
            return;
        }

        _hintsUsed++;
        int remain = Mathf.Max(0, MaxHintsTotal - _hintsUsed);
        if (_hintButton)
        {
            TMP_Text btnLabel = _hintButton.GetComponentInChildren<TMP_Text>();
            if (remain > 0)
            {
                if (btnLabel) btnLabel.text = $"提示一下（剩 {remain} 次）";
            }
            else
            {
                _hintButton.interactable = false;
                if (btnLabel) btnLabel.text = "提示已用完";
            }
        }

        string extraHint = Settings.Rounds[RoundIndex].Hint;
        _hint.text = string.IsNullOrWhiteSpace(extraHint)
            ? $"已幫你放好一塊正確詞片（綠色）。（剩餘總提示：{remain} 次）"
            : $"已幫你放好一塊正確詞片（綠色）。（剩餘 {remain} 次）\n想一想：{extraHint}";

        // 關鍵修正：自動放入詞片後必須立刻檢查是否已填滿全部格子，避免最後一格被提示補滿後永遠不結算而卡死！
        CheckIfAllFilled();
    }

    /// <summary>取得目前回合目前最符合玩家擺法的目標答案（第 3 題同時接受「不抽菸 也能 當朋友」與「當朋友 也能 不抽菸」）。</summary>
    private string[] ResolveTargetAnswer(MiniGameSettings.WordRound r)
    {
        if (r == null || r.Answer == null) return Array.Empty<string>();

        // 故事二第 3 題（原答案：不抽菸 / 也能 / 當朋友）同時接受「當朋友 / 也能 / 不抽菸」
        if (r.Answer.Length == 3
            && string.Equals(r.Answer[0], "不抽菸", StringComparison.Ordinal)
            && string.Equals(r.Answer[1], "也能", StringComparison.Ordinal)
            && string.Equals(r.Answer[2], "當朋友", StringComparison.Ordinal))
        {
            string[] alt = { "當朋友", "也能", "不抽菸" };
            int primaryScore = CountMatchingSlots(r, r.Answer);
            int altScore = CountMatchingSlots(r, alt);
            if (altScore > primaryScore) return alt;
        }

        return r.Answer;
    }

    private int CountMatchingSlots(MiniGameSettings.WordRound r, string[] candidateAnswer)
    {
        if (_placed == null || candidateAnswer == null) return 0;
        int score = 0;
        int len = Mathf.Min(_placed.Length, candidateAnswer.Length);
        for (int i = 0; i < len; i++)
        {
            int tok = _placed[i];
            if (tok >= 0 && tok < r.Tokens.Length && string.Equals(r.Tokens[tok], candidateAnswer[i], StringComparison.Ordinal))
            {
                score++;
            }
        }
        return score;
    }

    /// <summary>找一個還沒鎖住的空格（優先挑空白或放錯字的格），把對的詞片放進去並鎖成綠色。</summary>
    private bool PlaceOneCorrectPiece()
    {
        var r = Settings.Rounds[RoundIndex];
        string[] targetAnswer = ResolveTargetAnswer(r);

        // 第一輪先找「空的」或「放錯字」的未鎖定格；若全都有放對但還沒鎖定，第二輪再補鎖
        for (int pass = 0; pass < 2; pass++)
        {
            for (int slot = 0; slot < _placed.Length; slot++)
            {
                if (_lockedSlots[slot]) continue;
                bool alreadyRight = _placed[slot] >= 0
                    && _placed[slot] < r.Tokens.Length
                    && string.Equals(r.Tokens[_placed[slot]], targetAnswer[slot], StringComparison.Ordinal);
                if (pass == 0 && alreadyRight) continue;

                // 優先挑「還沒放在別格」或「沒鎖定」的正確詞片
                int chosenToken = -1;
                for (int token = 0; token < r.Tokens.Length; token++)
                {
                    if (IsTokenLocked(token)) continue;
                    if (!string.Equals(r.Tokens[token], targetAnswer[slot], StringComparison.Ordinal)) continue;
                    chosenToken = token;
                    if (!IsTokenPlacedInAnySlot(token) || _placed[slot] == token) break;
                }

                if (chosenToken >= 0)
                {
                    LockSlotWithToken(slot, chosenToken);
                    return true;
                }
            }
        }
        return false;
    }

    private bool IsTokenPlacedInAnySlot(int tokenIndex)
    {
        if (_placed == null) return false;
        for (int i = 0; i < _placed.Length; i++)
        {
            if (_placed[i] == tokenIndex) return true;
        }
        return false;
    }

    private void LockSlotWithToken(int slotIndex, int tokenIndex)
    {
        // 若這張卡原本放在別格，先清掉
        for (int i = 0; i < _placed.Length; i++)
        {
            if (_placed[i] == tokenIndex) _placed[i] = -1;
        }
        if (_from != null && tokenIndex >= 0 && tokenIndex < _from.Length)
        {
            _from[tokenIndex] = -1;
        }

        // 若目標格原本有別張卡，把它退回下方並清除舊來源
        int displaced = _placed[slotIndex];
        if (displaced >= 0 && displaced != tokenIndex)
        {
            _tokens[displaced].RestPosition = _homes[displaced];
            if (_from != null && displaced < _from.Length) _from[displaced] = -1;
        }

        _placed[slotIndex] = tokenIndex;
        _lockedSlots[slotIndex] = true;
        _tokens[tokenIndex].RestPosition = _slots[slotIndex].anchoredPosition;
        _tokens[tokenIndex].transform.SetAsLastSibling();
        if (slotIndex < _slotImages.Count) _slotImages[slotIndex].color = SlotLockedColor;
        if (tokenIndex < _tokenImages.Count) _tokenImages[tokenIndex].color = TokenLockedColor;
    }

    private void Pick(CDragToken token)
    {
        if (IsTokenLocked(token.Index)) return;
        _from[token.Index] = -1;
        for (int i = 0; i < _placed.Length; i++)
        {
            if (_placed[i] == token.Index)
            {
                _from[token.Index] = i;
                _placed[i] = -1;
            }
        }
    }

    private void Drop(CDragToken token, Vector2 screen)
    {
        if (!CanOperate || _checking || IsTokenLocked(token.Index))
        {
            token.RestPosition = _homes[token.Index];
            return;
        }

        for (int i = 0; i < _slots.Count; i++)
        {
            if (!_lockedSlots[i] && RectTransformUtility.RectangleContainsScreenPoint(_slots[i], screen))
            {
                Place(token.Index, i);
                return;
            }
        }
        token.RestPosition = _homes[token.Index];
    }

    /// <summary>將指定詞組放到欄位，滑鼠放開與測試使用同一入口。</summary>
    public void Place(int tokenIndex, int slotIndex)
    {
        if (!CanOperate || !_broken || _checking || tokenIndex < 0 || tokenIndex >= _tokens.Count || slotIndex < 0 || slotIndex >= _placed.Length) return;
        if (_lockedSlots[slotIndex] || IsTokenLocked(tokenIndex)) return;

        int old = -1;
        for (int i = 0; i < _placed.Length; i++)
        {
            if (_placed[i] == tokenIndex) { old = i; _placed[i] = -1; }
        }
        if (old < 0) old = _from[tokenIndex];
        _from[tokenIndex] = -1;

        int displaced = _placed[slotIndex];
        if (displaced >= 0 && displaced != tokenIndex)
        {
            if (old >= 0 && old != slotIndex && !_lockedSlots[old])
            {
                _placed[old] = displaced;
                _tokens[displaced].RestPosition = _slots[old].anchoredPosition;
            }
            else
            {
                _tokens[displaced].RestPosition = _homes[displaced];
            }
        }

        _placed[slotIndex] = tokenIndex;
        _tokens[tokenIndex].RestPosition = _slots[slotIndex].anchoredPosition;
        CheckIfAllFilled();
    }

    private void CheckIfAllFilled()
    {
        foreach (int index in _placed)
        {
            if (index < 0) return;
        }
        StartCoroutine(Check());
    }

    /// <summary>讀取目前放入的詞組內容。</summary>
    public string[] PlacedWords()
    {
        var result = new string[_placed.Length];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = _placed[i] < 0 ? null : Settings.Rounds[RoundIndex].Tokens[_placed[i]];
        }
        return result;
    }

    private IEnumerator Check()
    {
        _checking = true;
        var r = Settings.Rounds[RoundIndex];
        string[] targetAnswer = ResolveTargetAnswer(r);
        bool allCorrect = true;
        int rightCount = 0;
        var wrongSlots = new List<int>();

        for (int i = 0; i < _placed.Length; i++)
        {
            bool match = string.Equals(r.Tokens[_placed[i]], targetAnswer[i], StringComparison.Ordinal);
            if (match)
            {
                rightCount++;
                _lockedSlots[i] = true;
                if (i < _slotImages.Count) _slotImages[i].color = SlotLockedColor;
                if (_placed[i] < _tokenImages.Count) _tokenImages[_placed[i]].color = TokenLockedColor;
            }
            else
            {
                allCorrect = false;
                wrongSlots.Add(i);
                if (i < _slotImages.Count) _slotImages[i].color = SlotWrongColor;
            }
        }

        if (!allCorrect)
        {
            _wrongCount++;
            _hint.text=rightCount>0?$"已拼對 {rightCount} 塊，綠色詞片已保留。\n想想小梅想表達的感受，再調整其他詞片。":Settings.WrongAnswerHint;

            float t = 0f;
            while (t < .35f)
            {
                if (CanOperate)
                {
                    t += Time.unscaledDeltaTime;
                    for (int k = 0; k < wrongSlots.Count; k++)
                    {
                        int s = wrongSlots[k];
                        _slots[s].anchoredPosition = new Vector2((s - (_placed.Length - 1) / 2f) * 250, 72 + Mathf.Sin(t * 90) * 7);
                    }
                }
                yield return null;
            }

            // 把錯誤的格子復原並將錯誤詞卡彈回下方
            for (int k = 0; k < wrongSlots.Count; k++)
            {
                int s = wrongSlots[k];
                _slots[s].anchoredPosition = new Vector2((s - (_placed.Length - 1) / 2f) * 250,72);
                if (s < _slotImages.Count) _slotImages[s].color = SlotNormalColor;
                int wrongToken = _placed[s];
                _placed[s] = -1;
                if (wrongToken >= 0 && wrongToken < _tokens.Count)
                {
                    _tokens[wrongToken].RestPosition = _homes[wrongToken];
                }
            }

            _checking = false;

            yield break;
        }

        _hint.text = r.Spoken;
        if (DialogueUI.Instance)
        {
            bool done = false;
            DialogueUI.Instance.Show(new[] { new DialogueLine { Speaker = "女孩", Text = r.Spoken } }, () => done = true);
            while (!done) yield return null;
        }
        else
        {
            float t = 0f;
            while (t < 1.5f) { if (CanOperate) t += Time.unscaledDeltaTime; yield return null; }
        }

        RoundIndex++;
        if (RoundIndex < Settings.Rounds.Count) ShowRound();
        else Complete();
    }

    private sealed class WordTokenClickHelper : MonoBehaviour, IPointerClickHandler
    {
        public Action OnClicked;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.dragging) return;
            OnClicked?.Invoke();
        }
    }
}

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

    /// <summary>目前回合，從零開始。</summary>
    public int RoundIndex { get; private set; }
    /// <summary>目前是否已敲碎話語。</summary>
    public bool IsBroken => _broken;

    protected override void StartGame() { ShowRound(); }

    private void ShowRound()
    {
        if (_layer) { _layer.gameObject.SetActive(false); Destroy(_layer.gameObject); }
        _layer = CUIBuilder.Rect(Panel, "Round" + RoundIndex, new Vector2(1920, 1080), Vector2.zero);
        CUIBuilder.Image(_layer, "UArtWordBackground", new Vector2(1920,1080),Vector2.zero,UArtTheme.Paper);
        var r = Settings.Rounds[RoundIndex];
        _broken = false;
        _checking = false;
        _wrongCount = 0;
        _tokens.Clear();
        _tokenImages.Clear();
        _slots.Clear();
        _slotImages.Clear();

        CUIBuilder.Text(_layer, "Title", new Vector2(1500,80),new Vector2(0,438),
            "把想說的話拼回來　" + (RoundIndex + 1) + " / " + Settings.Rounds.Count, 34, Font);
        Button block = CUIBuilder.Button(_layer, "BreakWords", new Vector2(1400,148),new Vector2(0,245),
            r.Challenge + "\n點擊這句話，開始重組", Font);
        block.onClick.AddListener(() =>
        {
            if (CanOperate && !_broken)
            {
                block.gameObject.SetActive(false);
                BreakWords();
            }
        });
        _hint = CUIBuilder.Text(_layer, "Hint", new Vector2(1160,110),new Vector2(-150,-419),r.Hint,26, Font);
    }

    /// <summary>點擊話語後拆成可拖曳與可點擊的詞組。</summary>
    public void BreakWords()
    {
        if (!CanOperate || _broken) return;
        _broken = true;
        var r = Settings.Rounds[RoundIndex];
        var block = _layer.Find("BreakWords");
        if (block) block.gameObject.SetActive(false);

        CUIBuilder.Text(_layer,"Challenge",new Vector2(1420,100),new Vector2(0,295),"朋友原本說："+r.Challenge,30,Font);
        CUIBuilder.Text(_layer,"AnswerInstruction",new Vector2(1400,60),new Vector2(0,177),"把真正想說的詞，依序放進空格",26,Font);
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
            _homes[i] = new Vector2((i%5-(Mathf.Min(5,r.Tokens.Length-i/5*5)-1)*.5f)*250,-100-i/5*102);
            var img = CUIBuilder.Image(_layer, "Token" + i, new Vector2(224,92), _homes[i], TokenNormalColor);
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

        // 右下角「提示一下」按鈕：自動幫填一個還沒對的格子並鎖成綠色
        Button hintBtn = CUIBuilder.Button(_layer, "HintButton", new Vector2(240,80),new Vector2(730,-420), "提示一下", Font);
        hintBtn.onClick.AddListener(ApplyOneHint);

        _hint.text=r.Hint+"\n點擊或拖曳詞卡；需要幫忙時按「提示一下」。";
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
        var r = Settings.Rounds[RoundIndex];

        for (int slot = 0; slot < r.Answer.Length; slot++)
        {
            if (_lockedSlots[slot]) continue;

            // 找一張尚未被鎖定、文字吻合正解的詞卡
            int matchToken = -1;
            for (int t = 0; t < r.Tokens.Length; t++)
            {
                if (IsTokenLocked(t)) continue;
                if (string.Equals(r.Tokens[t], r.Answer[slot], StringComparison.Ordinal))
                {
                    matchToken = t;
                    break;
                }
            }

            if (matchToken >= 0)
            {
                LockSlotWithToken(slot, matchToken);
                _hint.text = $"提示：第 {slot + 1} 格已幫你放好「{r.Answer[slot]}」！";
                CheckIfAllFilled();
                return;
            }
        }
    }

    private void LockSlotWithToken(int slotIndex, int tokenIndex)
    {
        // 若這張卡原本放在別格，先清掉
        for (int i = 0; i < _placed.Length; i++)
        {
            if (_placed[i] == tokenIndex) _placed[i] = -1;
        }

        // 若目標格原本有別張卡，把它退回下方
        int displaced = _placed[slotIndex];
        if (displaced >= 0 && displaced != tokenIndex)
        {
            _tokens[displaced].RestPosition = _homes[displaced];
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
        bool allCorrect = true;
        int rightCount = 0;
        var wrongSlots = new List<int>();

        for (int i = 0; i < _placed.Length; i++)
        {
            bool match = string.Equals(r.Tokens[_placed[i]], r.Answer[i], StringComparison.Ordinal);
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
            string firstWord = r.Answer.Length > 0 ? r.Answer[0] : "";
            string lastWord = r.Answer.Length > 1 ? r.Answer[r.Answer.Length - 1] : "";
            string clue = _wrongCount >= 1 && !string.IsNullOrEmpty(firstWord)
                ? $"（提示：開頭是「{firstWord}」、結尾是「{lastWord}」）"
                : "";
            _hint.text = rightCount > 0
                ? $"已經答對 {rightCount} 格囉（綠色已鎖定）！紅色的格子再換個詞試試 {clue}"
                : $"{Settings.WrongAnswerHint} {clue}";

            float t = 0f;
            while (t < .35f)
            {
                if (CanOperate)
                {
                    t += Time.unscaledDeltaTime;
                    for (int k = 0; k < wrongSlots.Count; k++)
                    {
                        int s = wrongSlots[k];
                        _slots[s].anchoredPosition = new Vector2((s - (_placed.Length - 1) / 2f) * 255, 110 + Mathf.Sin(t * 90) * 7);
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

            // 連錯 2 次時自動幫填一格當輔助，避免卡關
            if (_wrongCount >= 2)
            {
                ApplyOneHint();
            }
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

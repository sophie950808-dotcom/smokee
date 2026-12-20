# Babble Voice：角色說話音效系統

讓遊戲角色在對話時發出「嘰哩咕嚕」的說話聲，就像《動物森友會》、《Undertale》那樣。文字每打出幾個字，就播放一個很短的合成音（blip），每次的音高都稍微不同，聽起來像在說一種外星語。

- **不需要任何音效檔：** 聲音是程式即時合成的，一個角色的聲音就是一個小小的設定檔。
- **支援中文：** 中日韓文字一個字算一個字母，標點後會自動停頓。
- **三種用法：** 搭配內建的 TextMeshPro 打字機、接到你自己的對話系統，或只播聲音不顯示文字。
- **附 9 種預設聲音**和範例場景，在 Inspector 裡可以直接試聽、邊調邊聽。

---

## 目錄

1. [安裝](#1-安裝)
2. [五分鐘上手](#2-五分鐘上手)
3. [三種使用方式](#3-三種使用方式)
4. [編輯聲音（BabbleVoice）](#4-編輯聲音babblevoice)
5. [預設聲音](#5-預設聲音)
6. [說話者元件（BabbleSpeaker）](#6-說話者元件babblespeaker)
7. [打字機元件（BabbleTypewriter）](#7-打字機元件babbletypewriter)
8. [常見做法](#8-常見做法)
9. [程式 API 一覽](#9-程式-api-一覽)
10. [疑難排解](#10-疑難排解)
11. [檔案結構](#11-檔案結構)

---

## 1. 安裝

**需求**
- Unity 2022.3 以上，已在 2022.3 和 Unity 6（6000.3）測試過。
- TextMeshPro 是**選用**的：
  - 聲音、說話者元件、編輯工具都不需要 TMP。
  - 內建打字機（BabbleTypewriter）和範例場景需要 TMP；專案裡有 TMP 時會自動啟用，沒有時自動略過，不會出現編譯錯誤。
  - 一般用 2D／3D 範本建立的專案都已經有 TMP。如果專案還沒用過 TMP，第一次開範例場景時 Unity 會跳出視窗，請按 **Import TMP Essentials**。
- 2D、3D、URP、內建管線都可以用。

**步驟**
1. 在 Unity 上方選單點 **Assets → Import Package → Custom Package...**，選 `BabbleVoice.unitypackage`。
2. 全部勾選，按 **Import**。
3. 專案裡會多出 `Assets/BabbleVoice/` 資料夾。

---

## 2. 五分鐘上手

**先聽聽看**
1. 打開 `Assets/BabbleVoice/Samples/BabbleDemo.unity`，按 Play。
2. 畫面下方會出現對話框，8 句台詞各用不同的聲音說話。

**放進自己的場景**
1. 在 Hierarchy 建一個 **UI → Text - TextMeshPro**。
2. 在這個文字物件上加元件 **Babble Voice → Babble Typewriter (TMP)**。
3. 在同一個物件，或角色身上，加元件 **Babble Voice → Babble Speaker**。
4. 把 Babble Speaker 的 **Voice** 欄位指定為 `Assets/BabbleVoice/Presets/` 裡任一個聲音，例如 `BV_Knight`。
5. 把 Babble Speaker 拖進 Babble Typewriter 的 **Speaker** 欄位。
6. 在你的程式裡呼叫：

```csharp
using Babble;

public BabbleTypewriter typewriter;

void Start()
{
    typewriter.Play("你好，旅行者！今天天氣真好。");
}
```

按 Play，文字就會一個字一個字出現，同時發出說話聲。

---

## 3. 三種使用方式

### A. 用內建打字機（最簡單）
適合：還沒有對話系統、使用 TextMeshPro。

```csharp
typewriter.Play("這是第一句。");               // 用目前的 speaker
typewriter.Play("換人說話！", otherSpeaker);    // 這一句換另一個角色
if (typewriter.IsTyping) typewriter.Skip();     // 玩家按鍵：直接顯示整句
```

打完一句時會觸發 `onFinished` 事件，可以在 Inspector 接「顯示下一句提示」之類的動作。

### B. 接到你自己的對話系統
適合：已經有自己的打字機，或使用 Yarn Spinner、Ink、Fungus、Dialogue System 等插件。

只要在你的打字機**每顯示一個字**時呼叫 `Letter(字)`，在**每句開頭**呼叫 `ResetLetters()`：

```csharp
speaker.ResetLetters();          // 新的一句開始

// 你的打字機每顯示一個字：
speaker.Letter(c);               // 空白、標點不出聲；每 N 個字自動出一次聲
```

`Letter()` 會自己判斷這個字要不要出聲，你不需要處理節奏。如果想完全自己控制，可以直接呼叫 `speaker.Blip()`。

### C. 只播聲音，不顯示文字
適合：NPC 路過時的碎念、人群背景聲、電話、對講機。

```csharp
speaker.Speak("Hey, did you hear about the dragon?");
speaker.StopSpeaking();
```

速度和停頓用 Babble Speaker 的 **Speak() timing** 區塊設定。

---

## 4. 編輯聲音（BabbleVoice）

**建立聲音**
- 在 Project 視窗按右鍵，**Create → Babble Voice → Voice**。
- 或者複製 `Presets/` 裡的現成聲音（Ctrl+D）再修改。

**試聽**
選取聲音檔，Inspector 最上方有試聽工具：
- **Sample Text**：試聽用的句子，可以改成你遊戲裡的台詞。
- **▶ Preview**：用這個聲音念出 Sample Text。
- **Blip**：只播一個音。
- **Blip on change**：勾選後，每調一個參數就會自動播一個音，可以邊聽邊調。
- **Start from a preset**：一鍵套用預設聲音的數值，再從那裡微調。可以用 Ctrl+Z 復原。

### 參數說明

| 參數 | 意思 | 怎麼調 |
|---|---|---|
| **Wave** | 波形，決定音色 | Square：經典遊戲機；Pulse：細、帶鼻音；Triangle：柔和；Saw：粗、有顆粒；Sine：純淨、像鈴聲；Noise：沙沙聲、火焰、耳語 |
| **Pitch** | 基本音高（Hz） | 100–250：巨人、老人、大型怪物；300–500：一般大人；600–900：年輕、小個子；1000 以上：小動物、精靈、道具 |
| **Glide** | 每個音內的滑音（半音） | 負值：往下掉，最像說話（建議 -2 到 -4）；正值：往上揚，像疑問或神秘感 |
| **Length** | 每個音的長度（秒） | 0.03–0.05 最像說話；更長會變得「嗯嗯嗯」，更短會變成「滴滴滴」 |
| **Noise** | 混入雜訊的比例 | 0：乾淨；0.3–0.5：沙啞、氣音、壞掉的機器 |
| **Vibrato / Vibrato Rate** | 顫音深度 / 速度 | 老人、魔法生物、緊張發抖。深度 0.5–1.5 就很明顯 |
| **Muffle** | 悶的程度（低通濾波） | 0：明亮刺耳；0.5 以上：悶悶的，像戴面具、在水裡、隔著門 |
| **Pitch Mode** | 音高變化方式 | Random：每個音隨機，最自然；PerLetter：同一個字永遠同一個音高，同一句話每次聽起來都一樣 |
| **Pitch Variation** | 隨機音高範圍（± 半音） | 0：單調、機器人；2–3：一般；4 以上：很激動、很活潑 |
| **Letters Per Blip** | 每幾個字出一次聲 | 1：話很多、很急；2：一般；3 以上：慢吞吞、穩重 |
| **Volume** | 音量 | 不同角色之間的音量平衡 |
| **Clips**（選填） | 自訂音效檔 | 放入你自己錄的短音效，就不會用合成音。仍然會套用隨機音高，多個檔案會輪流播放 |

**調聲音的小訣竅**
- 先決定**體型**：用 Pitch 和 Letters Per Blip 調。體型越大，音越低、出聲越少。
- 再決定**個性**：用 Wave 和 Muffle 調。Square 和 Saw 偏活潑或粗獷，Triangle 和 Sine 偏溫和或可愛。
- 最後用 **Pitch Variation** 決定情緒起伏。

---

## 5. 預設聲音

`Assets/BabbleVoice/Presets/` 裡有 9 個現成聲音：

| 檔案 | 特色 | 適合 |
|---|---|---|
| `BV_Knight` | 低沉方波，平穩 | 主角、守衛、大人 |
| `BV_Mage` | 柔和三角波，尾音上揚、微顫音 | 智者、神秘角色 |
| `BV_Archer` | 細的脈衝波，快而明亮 | 年輕、靈活的角色 |
| `BV_Rogue` | 低的鋸齒波加氣音，悶 | 可疑人物、說悄悄話 |
| `BV_Tiny` | 高而短的正弦波，每個字都出聲 | 小動物、小道具、小孩 |
| `BV_Sparkle` | 非常高、快速顫音，同字同音 | 精靈、寶箱、魔法道具 |
| `BV_Crackle` | 雜訊、往下掉 | 火焰、收音機、幽靈 |
| `BV_Giant` | 非常低、長、悶，出聲很少 | 巨人、樹、石像 |
| `BV_Robot` | 平板方波，沒有音高變化 | 機器人、電腦、廣播 |

不小心改壞了，或預設聲音被刪掉時，點選單 **Tools → Babble Voice → Create Preset Voices** 就會重新產生。

---

## 6. 說話者元件（BabbleSpeaker）

掛在會說話的物件上，一個角色一個。

| 參數 | 說明 |
|---|---|
| **Voice** | 這個角色用哪個聲音 |
| **Volume** | 這個角色額外的音量倍率 |
| **Pitch Shift** | 整體音高偏移（半音）。+3：興奮、年輕；-3：難過、低落。可以每句話用程式改，用來表現情緒 |
| **Variation Scale** | 隨機音高範圍的倍率。0 = 完全單調，2 = 非常起伏 |
| **Spatial Blend** | 0 = 2D 聲音，對話框用；1 = 3D 聲音，離攝影機越遠越小聲，適合場景中的 NPC |
| **Polyphony** | 同時可以重疊幾個音。一般 4 就夠 |
| **Output** | 指定 Audio Mixer Group，可以接到遊戲的「語音音量」設定 |
| **Speak() timing** | 只有 `Speak()` 會用到：每秒幾個字、逗號和句號後的停頓 |
| **Use Unscaled Time** | 勾選後，遊戲暫停（timeScale = 0）時仍會繼續說話 |
| **On Blip** | 每發一個音時觸發的事件，可以接嘴巴動畫、角色彈跳、燈光閃爍 |

**Inspector 按鈕**
- **▶ Preview Voice**：在編輯模式下試聽。
- **Speak (Play mode)**：在 Play 模式下呼叫 `Speak()`，實際經過這個物件的 AudioSource 播放。

---

## 7. 打字機元件（BabbleTypewriter）

掛在 TextMeshPro 文字物件上（UI 或 3D 文字都可以）。

| 參數 | 說明 |
|---|---|
| **Speaker** | 誰在說話。`Play(text, speaker)` 可以每句換人 |
| **Letters Per Second** | 打字速度，30 左右適中 |
| **Comma Pause / Sentence Pause** | 逗號、句號後停頓幾個字的時間 |
| **Use Unscaled Time** | 遊戲暫停時仍繼續打字 |
| **On Finished** | 整句顯示完時觸發，打完或被 Skip 都算 |

TextMeshPro 的 rich text 標籤，例如 `<b>`、`<color=red>`、`<size=120%>`，都可以照常使用，標籤本身不會被打出來，也不會出聲。

---

## 8. 常見做法

### 嘴巴動畫
在 Babble Speaker 的 **On Blip** 事件接一個方法，把頭像換成張嘴的圖，過一下子再換回來：

```csharp
public Image portrait;
public Sprite mouthClosed, mouthOpen;

public void OnBlip() { StopAllCoroutines(); StartCoroutine(Mouth()); }

IEnumerator Mouth()
{
    portrait.sprite = mouthOpen;
    yield return new WaitForSecondsRealtime(0.08f);
    portrait.sprite = mouthClosed;
}
```

### 用情緒改變語氣
```csharp
speaker.pitchShift = 4f;      speaker.variationScale = 1.8f;  // 興奮
speaker.pitchShift = -4f;     speaker.variationScale = 0.5f;  // 難過
speaker.pitchShift = 0f;      speaker.variationScale = 1f;    // 平常
typewriter.Play(line);
```

### 場景中的 3D NPC
把 Babble Speaker 掛在 NPC 身上，**Spatial Blend 設成 1**。玩家離越遠聲音越小，搭配 `Speak()` 很適合路人碎念。

### 多個角色輪流說話
每個角色各自掛一個 Babble Speaker，然後共用同一個打字機：

```csharp
typewriter.Play("你是誰？", heroSpeaker);
typewriter.Play("我只是一個路過的罐子。", potSpeaker);
```

實際寫的時候要等上一句打完，可以檢查 `IsTyping`，或用 `onFinished` 事件，再播下一句。

### 預先輸出成音效檔（過場動畫、Timeline）
```csharp
AudioClip clip = BabbleSynth.Babble(voice, "整句台詞", 30f);
```

會產生整句的音效，可以直接用 AudioSource 播放。

---

## 9. 程式 API 一覽

所有類別都在 `namespace Babble` 裡。

**BabbleSpeaker**
| 成員 | 說明 |
|---|---|
| `bool Letter(char c)` | 告訴它顯示了一個字；它會判斷要不要出聲，有出聲就回傳 true |
| `void ResetLetters()` | 新的一句開始時呼叫，確保第一個字會出聲 |
| `void Blip(char letter = 'a')` | 立刻發一個音 |
| `void Speak(string text)` / `void StopSpeaking()` | 只播聲音、不顯示文字 |
| `bool IsSpeaking` | `Speak()` 是否還在進行中 |
| `UnityEvent onBlip` | 每次發音時觸發 |

**BabbleTypewriter**
| 成員 | 說明 |
|---|---|
| `void Play(string text, BabbleSpeaker who = null)` | 開始打一句 |
| `void Skip()` | 直接顯示整句 |
| `bool IsTyping` | 是否還在打字 |
| `UnityEvent onFinished` | 整句顯示完時觸發 |

**BabbleVoice**（聲音設定檔）
| 成員 | 說明 |
|---|---|
| `AudioClip GetClip()` | 取得單一音效（會快取，改參數時自動重建） |
| `float PitchFor(char c, float extraSemitones = 0, float variationScale = 1)` | 計算這個字的播放音高倍率 |
| `void CopyFrom(BabbleVoice other)` | 複製另一個聲音的所有參數 |

**BabbleSynth / BabbleText**（工具）
| 成員 | 說明 |
|---|---|
| `BabbleSynth.Babble(voice, text, lettersPerSecond, pitchShift)` | 把整句輸出成一個 AudioClip |
| `BabbleSynth.Render(voice, pitchMul)` | 取得單一音的原始取樣資料 |
| `BabbleText.Speaks(c)` | 這個字會不會出聲（空白、標點不會） |
| `BabbleText.Weight(c)` | 這個字的打字時間權重（標點會停頓） |
| `BabbleText.StripTags(text)` | 移除 rich text 標籤 |

---

## 10. 疑難排解

| 狀況 | 原因與解法 |
|---|---|
| 完全沒有聲音 | ① Babble Speaker 的 Voice 沒指定；② 場景裡沒有 **Audio Listener**，一般在 Main Camera 上；③ Game 視窗的 **Mute Audio** 被按下；④ 有指定 Output Mixer，但那個 Mixer 的音量被調到最低 |
| 編輯模式按 ▶ Preview 沒聲音 | 檢查 Game 視窗上方的 **Mute Audio** 有沒有被按下，以及 Windows 的輸出裝置 |
| 中文顯示成方塊 | TextMeshPro 預設字型沒有中文字，需要另外建立中文字型的 Font Asset（Window → TextMeshPro → Font Asset Creator）。聲音本身不受影響 |
| 第一次開範例場景跳出 TMP Importer 視窗 | 按 **Import TMP Essentials**，關掉視窗後再按一次 Play |
| 聲音太吵、太密 | 調高 Voice 的 **Letters Per Blip**，或降低 **Volume** |
| 聲音聽起來都一樣、很機械 | 調高 **Pitch Variation**，或確認 Pitch Mode 是 Random |
| 遊戲暫停時對話卡住 | 確認 Typewriter 和 Speaker 的 **Use Unscaled Time** 有勾 |
| 找不到 Babble Typewriter 元件、範例場景顯示 Missing Script | 專案沒有 TextMeshPro，所以打字機和範例被自動略過。到 Package Manager 安裝 **TextMeshPro**（Unity 2022）或 **Unity UI**（Unity 6）後就會出現。不用打字機的話可以忽略，聲音功能照常運作 |

---

## 11. 檔案結構

```
Assets/BabbleVoice/
├─ README.md                 這份說明
├─ Runtime/                  遊戲執行時用的程式（Babble.Runtime 組件，不需要 TMP）
│  ├─ BabbleVoice.cs         聲音設定檔
│  ├─ BabbleSynth.cs         聲音合成器 + 文字工具（BabbleText）
│  ├─ BabbleSpeaker.cs       說話者元件
│  └─ TMP/                   有 TextMeshPro 時才會編譯（Babble.TMP 組件）
│     └─ BabbleTypewriter.cs TextMeshPro 打字機
├─ Editor/                   只在編輯器用的工具（Babble.Editor 組件）
│  ├─ BabbleEditorTools.cs   試聽播放、預設聲音、Tools 選單
│  └─ BabbleInspectors.cs    聲音與說話者的 Inspector
├─ Presets/                  9 個預設聲音（BV_*.asset）
└─ Samples/                  範例，有 TMP 時才會編譯（可以整個刪掉）
   ├─ BabbleDemo.cs
   └─ BabbleDemo.unity
```

- **只需要聲音、不需要範例：** 可以刪掉 `Samples/`。
- **不使用 TextMeshPro：** 不用做任何事，`Runtime/TMP/` 和 `Samples/` 會自動略過；想讓資料夾乾淨一點也可以直接刪掉。

---

來源：由 NYCU GDC 在 Global Game Chain 2026 Winter 的《Pulse Core》專案中開發的對話語音系統，獨立整理成可重複使用的套件。

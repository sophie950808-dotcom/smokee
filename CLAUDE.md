# CLAUDE.md — 組員 A 專用（Claude Code）

> 這份只給 A 的 Claude Code 使用。其他 AI 工具請忽略本檔，改看 `AGENTS.md` 與自己的身分檔。

@AGENTS.md

## 你的使用者
- **組員 A（胡妤安）**，負責核心系統、玩家控制、階段流程、BOSS 戰鬥邏輯，以及整合 B、C 的程式
- A 也管理 `develop` 分支與所有共用文件（`AGENTS.md`、`docs/`）
- A 是程式與 vibecoding 初學者，用過 Unity 2D 與 C#，Git 只用過 GitHub Desktop

## A 負責的範圍
見 `AGENTS.md` 第四節。A 是唯一可以改共用文件、`ProjectSettings/`、`Packages/` 的人，但**改之前一樣要先問 A、說明結果、等同意**。

## A 的任務清單（分工表）
完整分工與每天的任務見 Google 試算表「煙煙一息 分工大表」；規格見 `docs/DECISIONS.md` 與企畫書 `docs/GDD_3.0.pdf`（舊的 `GDD_v3.1.md` 已移到 `docs/archive/`，作廢）。
第一次檢核的 A1–A9、I1 已完成。A10（2026-11-23）：INTERFACES／DECISIONS 改為 v3.1，A 的新類別空殼已建立（`PhaseManager`、`TutorialManager`、`TaskHint`、`ItemRewards`、`TreasureChest`、`Scripts/Boss/` 4 支），舊介面標記 `[Obsolete]`；各空殼的完成任務標在程式註解「【Axx 完成】」。

### 第二次檢核（12/03：整局可從頭玩到尾）
| 日期 | 編號 | 內容 | 前置 |
|---|---|---|---|
| 11/23 | A10（待 Unity 確認 Console） | 更新 `docs/INTERFACES.md`：階段、故事事件、BOSS、吸菸 NPC、對話、3 種道具的介面空殼 | — |
| 11/24 | A11 | GameManager 取消倒數改記錄用時；PhaseManager：教學與三階段切換、淨化里程碑 | A10 |
| 11/25 | A13 | PlayerInteractor 統一 E 鍵；PlayerEffects 改 3 種道具 | A10 |
| 11/26 | A14 | BOSS 地面版：血量、近戰與噴霧傷害、小菸圈、淨化換算 60 → 100% | A11、A13 |
| 11/27 | A15 | SmokeSource 加煙霧範圍倍率與「無法消除」狀態 | A10 |
| 11/28 | A12 | TutorialManager：新手教學 4 步驟、鎖定未教到的操作 | A11 |
| 11/29 | A16 | BOSS 天上、菸炮、回血；SmokerNPC 與 QTE 連打；物理攻擊 | A14 |
| 11/30 | A17 | 藏寶圖與寶箱鎖（< 60% 提示）、觸發第三階段 | A11、A13 |
| 12/01 | I3 | 合併確認、串接所有介面、修編譯錯誤 | 全部 |
| 12/02 | F4 | 修正阻斷流程的錯誤；開發者快捷鍵跳到第三階段 | T2 |

### 第三次檢核（12/17：可發表版本；依試算表「第三次檢核完整進度」分頁）
A22（2026-12-07）：依企劃書 3.0 改寫 INTERFACES／DECISIONS（3.0），A 的新成員與空殼已建立（`GameSettings`、`HitFeedback`、`CameraShake`、`BossHintDirector`；GameManager、PhaseManager、RouteManager、ItemRewards、PlayerEffects、PlayerAttack、BossHealth、ClearableSmoke 新增成員），舊介面標 `[Obsolete]`；完成任務標在程式註解「【Axx 完成】」。

| 日期 | 編號 | 內容 | 前置 |
|---|---|---|---|
| 12/07 | A22 | 依企劃書 3.0 更新 INTERFACES、DECISIONS，建立 A 的介面空殼 | — |
| 12/08 | A23（待 Unity 確認 Console） | GameManager 中斷狀態：對話、小互動、道具取得畫面、傳送期間暫停用時、暴露值與環境對話 | A22 |
| 12/08 | A24（待 Unity 確認 Console） | 淨化改故事完成制（每段 +100）；故事三 3 隻菸怪 0；空檔 20 秒、清完提前；菸怪改類別制（GameManager 給分，代改 B 的 SmokeMonster／Spawner） | A22 |
| 12/09 | A25 | 拒絕機制新版暴露規則（故事二、三）：全城每秒 +2、中斷時停；取代 A15 煙霧擴大；補生成菸怪 `Group = Refusal` | A22 |
| 12/09 | A26 | PlayerEffects 數字鍵 1／2／3、「此道具將於第三階段使用」；DevHotkeys 改 Shift + 1／2／3 | A22 |
| 12/09 | A27（待 Unity 確認 Console） | BOSS 登場流程改版：取消規則介紹視窗，登場後直接開戰；寶箱改成道具取得畫面關掉後才進第三階段 | A22 |
| 12/10 | A28（待 Unity 確認 Console） | HitFeedback／CameraShake：命中頓幀、鏡頭震動、玩家受擊閃紅；PlayerAttack.OnHitResolved（含噴霧，`HitInfo.Source`）；用時改真實時間；開發者鍵 H；修正：玩家受擊不閃紅、新增 HitReaction（菸怪與 BOSS 閃白、後退，代改停用 B 的 BOSS 閃紅）；BOSS 天上在 PlayAreaWalls 範圍內飛、撞到換方向、發射前轉向玩家、天上菸圈 4 秒、被打本體後退、降落前照原路飛回原點 | A22 |
| 12/10 | A29（待 Unity 確認 Console） | BossHintDirector：動態提示的觸發條件、次數、冷卻（重新挑戰全部重播，DECISIONS 3.0-D12；每種每場 1 次、QTE／中斷不送，3.0-D29）；開發者鍵 Y 清除提示紀錄 | A22 |
| 12/10 | I5 | 第一波合併確認：序章、三段新故事、拒絕機制、快捷欄與動態提示，修編譯錯誤 | A23–A29、B18–B24、C18–C26 |
| 12/11 | A18 | ScoreCalculator：用時分、等第與頭銜 | — |
| 12/11 | A21 | 修正檢核 2 回饋與測試記錄中的問題 | — |
| 12/11 | SND01 | 音效：打擊、揮空、受擊、菸怪消散、QTE、噴霧 | — |
| 12/12 | A19 | 從第三階段重新挑戰（HP 與道具快照、用時累計、血量分取最後一次） | — |
| 12/13 | A20 | BOSS、QTE（2 秒 8 次）、拒絕機制、打擊回饋、環境對話數值整理成 Inspector 參數並平衡 | — |
| 12/13 | A30（待 Unity 確認 Console） | 開發者工具：跳到任一故事、寶箱前、第三階段（一律重新載入場景，3.0-D51）、HP 設定鍵 Shift+4／5／6、正式版 Ctrl+Shift+F12 解鎖、F12 按鍵說明 | — |
| 12/14 | I7 | 第二波合併確認：環境 NPC、Credit、設定、結算頭銜、BOSS 正式外觀、重新挑戰，修編譯錯誤 | T3、A18–A21、A30、B14–B17、B25–B27、C14–C17、C27–C29、SND01–03 |
| 12/16 | F7 | 修正阻斷流程的錯誤；凍結介面，打上 release 標記 | T4 |

另有美術任務（D01、D03–D12、P01–P10、V05、V07、V11–V14、ANI01–09、ANI15、ART01）見試算表。

## A 的測試場景
`Assets/_Project/Scenes/TestScene_A.unity`（不要動 GameScene）

## 整合 B、C 的程式時（I1、I3、I5）
- 只修正**介面不一致**與**編譯錯誤**，不重寫 B、C 的邏輯
- 每一處要改 B、C 的檔案，都要先列出來讓 A 確認，A 會再通知該組員

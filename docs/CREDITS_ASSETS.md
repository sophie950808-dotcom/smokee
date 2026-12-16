# CREDITS_ASSETS.md — 素材授權清單

> 擁有者：A（`docs/` 只有 A 能改）。C 做 Credit 頁（C28）時以這份為準。
> 每次匯入新的外部素材（模型、特效、音效、字型、圖片），**匯入的人要告訴 A，由 A 補進這份清單**。
> 「待確認」的欄位不要猜：請到素材的來源頁面查清楚再填。
> 最後更新：2026-12-16（ANI07–09 開場路人動手動畫：Mixamo）；2026-12-15（ANI01–04 玩家動畫：Mixamo、Hodaart 附的動畫）；2026-12-15（P01–P10 人物模型、衣架、P10 一般路人換色）

## 一、自製素材（不需要標註）

| 素材 | 路徑 | 作者 | 說明 |
|---|---|---|---|
| 香菸、菸蒂、尼古丁貼片、尼古丁口嚼錠、尼古丁戒菸噴霧 | `Assets/_Project/Prefabs/Items/`（Mesh 在 `Models/Items/`，材質在 `Materials/Items/`） | 本組（A，用 Editor 選單 `Tools/Smokee/A - D01-D05 建立道具模型` 以程式產生） | 低多邊形自製模型，沒有使用任何真實品牌的文字或標誌；噴霧只參考一般戒菸噴霧瓶的形狀 |
| 老奶奶拐杖（D06）、小朋友棒棒糖（D07） | `Assets/_Project/Prefabs/Items/Item_Cane.prefab`、`Item_Lollipop.prefab`（Mesh 在 `Models/Items/`，材質在 `Materials/Items/`） | 本組（A，用 Editor 選單 `Tools/Smokee/A - D06-D07 建立 NPC 道具` 以程式產生） | 低多邊形自製模型，沒有使用任何真實品牌的文字或標誌；棒棒糖只參考一般彩虹螺旋棒棒糖的形狀 |
| 衣架（開場媽媽的道具，ANI09） | `Assets/_Project/Prefabs/Items/Item_Hanger.prefab`（Mesh 在 `Models/Items/`，材質在 `Materials/Items/`） | 本組（A，用 Editor 選單 `Tools/Smokee/A - 衣架 建立 NPC 道具` 以程式產生） | 低多邊形自製模型，只參考一般塑膠三角衣架的形狀 |
| 手機（D10 女孩、D11 阿公）、手機螢幕圖、阿公看的 AI 短劇 3 張畫面、藏寶圖暫代圖 | `Assets/_Project/Prefabs/Items/Item_Phone_Girl.prefab`、`Item_Phone_Grandpa.prefab`；圖片在 `Materials/Items/Textures/` | 本組（A，用 Editor 選單 `Tools/Smokee/A - D10-D11 建立手機`、`A - D11 產生短劇畫面並設定阿公手機`、`A - D12 藏寶圖圖片設定到故事三` 以程式產生） | 沒有真實品牌、醫院或標誌；短劇劇情與台詞是本組原創，畫面中的角色是 Hodaart「Low Poly Character Collection 3」的路人外觀（見第二節，EULA 允許用在作品中） |

## 二、外部素材

| 素材名稱 | 作者／發行者 | 來源 | 授權 | 是否需要標註 | 專案內路徑 | 匯入者 |
|---|---|---|---|---|---|---|
| Low Poly City FREE | 待確認（說明文件沒有寫發行者名稱） | Unity Asset Store（網址待確認） | Standard Unity Asset Store EULA（待到來源頁面確認） | EULA 不強制；建議在 Credit 頁列出 | `Assets/LowPolyCityFree/` | 待確認 |
| Acoustic Guitar | 待確認（資料夾名稱是 `NOT_Lonely`，可能是發行者名稱） | Unity Asset Store（`.meta` 標示 `licenseType: Store`；網址待確認） | Standard Unity Asset Store EULA（待確認） | EULA 不強制；建議在 Credit 頁列出 | `Assets/NOT_Lonely/AcousticGuitar/` | B（2026-12-09 提交） |
| Low Poly Character Collection 3（P01–P10 人物模型；縮放與 Prefab 由 A 用 `Tools/Smokee/A - P01…`／`P02-P10…` 選單製作，原始檔未修改；沒有經過 Mixamo 處理。🆕P10 一般路人 9 個 `Prefabs/Characters/Passersby/`：由 A 用 `Tools/Smokee/A - 路人外觀` 選單**複製色票貼圖換色**而來（`Materials/Characters/Passersby/`），屬於修改後的衍生素材，同樣適用本 EULA。🆕ANI01：玩家的待機、走、跑動畫使用本包附的 `Idle`、`Walking`、`Running`，未修改） | Hodaart | Unity Asset Store：https://assetstore.unity.com/packages/3d/characters/humanoids/low-poly-character-collection-3-388758 | Standard Unity Asset Store EULA（免費，商品頁標示） | EULA 不強制；建議在 Credit 頁列出 | `Assets/Hodaart/HodaartLowPolyCharacterCollection3/` | A（2026-12-15） |
| Mixamo 動畫（ANI01–04 玩家動畫 13 個：倒退走／側走、倒退跑／側跑、跳、揮拳、吸菸、咳嗽、暈倒、噴霧、捏熄；`Anim_Player_WalkBack` 下載時附帶 Mixamo 角色 Y Bot，只用來建立 Avatar，遊戲畫面不出現） | Adobe | Mixamo：https://www.mixamo.com/ | Mixamo 使用條款（待確認：請到 Mixamo 的 FAQ 確認原文後補上） | 待確認 | `Assets/_Project/Models/Animations/Player/` | A（2026-12-15） |
| Mixamo 動畫（ANI07–09 開場路人動手 3 個：老奶奶揮拐杖 `Anim_NPC_SwingCane`、小朋友丟棒棒糖 `Anim_NPC_ThrowLollipop`、媽媽揮衣架 `Anim_NPC_SwingHanger`；Without Skin，套在 Hodaart 角色上，未修改動作本身，只在 Unity 調整播放速度） | Adobe | Mixamo：https://www.mixamo.com/ | Mixamo 使用條款（待確認：請到 Mixamo 的 FAQ 確認原文後補上） | 待確認 | `Assets/_Project/Models/Animations/NPC/` | A（2026-12-16） |
| Noto Sans TC（思源黑體 繁中） | Google | Google Fonts | SIL Open Font License 1.1 | OFL 不強制在畫面上標註，但**散布遊戲時要附上授權條款**（建議 Credit 頁標註字型名稱與 OFL） | `Assets/_Project/UI/Fonts/` | C |

## 三、注意事項
- **Standard Unity Asset Store EULA**：可以用在作品裡、可以修改，但**不能把原始素材檔公開散布**。GitHub repo 必須維持 Private（私人），發表時只公開打包好的遊戲。
- Unity 本身的套件（URP、TextMesh Pro、Input System）不需要列在這裡。
- 已評估但**沒有使用**的素材（不需要標註）：Smiley's Low Poly Tabletop Items、Free Stylized Smoke Effects Pack、Polygonal's Low-Poly Particle Pack（2026-12-12／12-14 決定先不用）；Sketchfab「Crutches」（Mouch，CC BY 4.0，腋下拐杖、形狀不符）、Sketchfab「Lollipops」（Karolina Renkiewicz，付費、含真實品牌形狀）（2026-12-14 D06、D07 改為自製）。

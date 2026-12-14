# P01–P10 人物模型交接（給 ANI 系列與 ART01）

> 擁有者：A。建立日期：2026-12-15。規格見 `docs/DECISIONS.md` 3.0-D39、3.0-D40。
> 這次**只準備模型**，還沒有換進遊戲（換進遊戲是 ART01 的工作）。

## 一、模型來源與工具
- 素材包：Hodaart「Low Poly Character Collection 3」（`Assets/Hodaart/HodaartLowPolyCharacterCollection3/`，**原始檔不要改**）
- 建立工具（A，`Assets/_Project/Editor/CharacterModelTools.cs`）：
  - `Tools/Smokee/A - P01 建立玩家外觀`
  - `Tools/Smokee/A - P02-P10 建立 NPC 外觀`
  - `Tools/Smokee/A - 建立角色測試場景`（暫時的 `Scenes/TestScene_A_Characters.unity`）
- 每個 Prefab 都是「純外觀」：根物件沒有任何元件（腳底 = 原點、正面朝 +Z）→ 子物件 `Model`（素材包 Prefab 的巢狀 Prefab，等比例縮放到目標身高、腳底對齊 Y = 0）。只有模型、材質、Animator，**沒有腳本、碰撞體、CharacterController**
- Animator：Humanoid、**Root Motion 關閉**；動畫控制器暫時用素材包的 `Character Animator Controller`（預設待機），ANI01–05 完成後換掉

## 二、交接表

| 角色 | Prefab 路徑（`Assets/_Project/Prefabs/Characters/`） | 來源 | 身高 | 骨架 | 手部骨頭 | 已知問題 | ART01 替換時注意 |
|---|---|---|---|---|---|---|---|
| P01 玩家（中性） | `P01_Player/CharacterVisual_P01_Player.prefab` | Character 01 | 1.70 m（縮放 0.840） | Humanoid ✓ | `mixamorig:RightHand`／`LeftHand` | — | 見第四節 |
| P02 開場朋友 | `P02_Friend/CharacterVisual_P02_Friend.prefab` | Character 06 | 1.70 m | Humanoid ✓ | 同上 | 禿頭眼鏡造型看起來比玩家年長（A 已確認照用） | 車庫 `SmokingNPC` 的 `HeldCigarette` 移到新模型手上 |
| P03 小男孩 | `P03_Boy/CharacterVisual_P03_Boy.prefab` | Character 02 | 1.20 m | Humanoid ✓ | 同上 | — | 也當開場路人「小朋友」（拿棒棒糖，ANI08） |
| P04 爸爸 | `P04_Dad/CharacterVisual_P04_Dad.prefab` | Character 03 | 1.70 m | Humanoid ✓ | 同上 | — | `SmokerNPCVisual_Dad`、GameScene `NPC_Father`：`HeldCigarette` 移到新模型手上 |
| P05 女孩 | `P05_Girl/CharacterVisual_P05_Girl.prefab` | Character 04 | 1.60 m | Humanoid ✓ | 同上 | — | — |
| P06 北友會朋友 A（女） | `P06_ClubFriendA/CharacterVisual_P06_ClubFriendA.prefab` | Character 05 | 1.62 m | Humanoid ✓ | 同上 | — | `SmokerNPCVisual_FriendA`、`NPC_Friend a`：`HeldCigarette` |
| P07 北友會朋友 B（男） | `P07_ClubFriendB/CharacterVisual_P07_ClubFriendB.prefab` | Character 10 | 1.65 m | Humanoid ✓ | 同上 | — | `SmokerNPCVisual_FriendB`、`NPC_Friend b`：`HeldCigarette` |
| P08 老奶奶 | `P08_Grandma/CharacterVisual_P08_Grandma.prefab` | Character 09 | 1.50 m | Humanoid ✓ | 同上 | — | 也當開場路人「曬衣奶奶」（拿拐杖，ANI07） |
| P09 阿公 | `P09_Grandpa/CharacterVisual_P09_Grandpa.prefab` | Character 08 | 1.60 m | Humanoid ✓ | 同上 | — | `SmokerNPCVisual_Grandpa`、`NPC_Grandpa`：`HeldCigarette` |
| P10 開場媽媽 | `P10_Mom/CharacterVisual_P10_Mom.prefab` | Character 07 | 1.62 m | Humanoid ✓ | 同上 | — | 開場路人「下班的媽媽」（拿衣架，ANI09；DECISIONS 3.0-D39） |

> 身高是工具量模型頂點（含頭髮、眼鏡）後縮放的結果；P02–P10 的實測值以選單「A - P02-P10 建立 NPC 外觀」的報告為準。

## 三、手持道具要綁在哪根骨頭
- 一律綁在**右手**：程式請用 `animator.GetBoneTransform(HumanBodyBones.RightHand)` 取得（不要寫死骨頭名稱）；骨頭名稱是 `mixamorig:RightHand`
- 建議做法：在右手骨頭底下建一個空物件 `PropSocket_R`，把道具 Prefab 放在它底下，再調 `PropSocket_R` 的位置與旋轉，讓道具剛好在手掌裡（大約往手指方向 5–8 cm）。**角度要在 Unity 裡實際看著調**，素材包手骨的軸向沒有文件說明
- 這套模型的手只有**拇指與食指**的骨頭（不是五指），握東西的動作會比較簡單

| 道具 | Prefab | 角色 | 動畫 | 道具的握持點（Prefab 根物件） | 參考點 |
|---|---|---|---|---|---|
| 拐杖 | `Prefabs/Items/Item_Cane.prefab` | P08 老奶奶 | ANI07 | 握把（杖身頂端），杖身朝 −Y、彎勾朝 +Z | `TipPoint` = 杖尖 |
| 棒棒糖 | `Prefabs/Items/Item_Lollipop.prefab` | P03 小男孩 | ANI08 | 棍子被握住的位置，棍子朝 +Y | `CandyCenter` = 糖中心 |
| 衣架 | `Prefabs/Items/Item_Hanger.prefab` | P10 媽媽 | ANI09 | 脖子（掛勾和衣架身體交接處），三角形朝 +Y、掛勾朝 −Y | `HitPoint` = 橫桿中央 |
| 香菸 | `Prefabs/Items/Item_Cigarette.prefab`（物件名 `HeldCigarette`） | P02、P04、P06、P07、P09 | — | 見 INTERFACES（點燃端朝 +Z） | — |

## 四、P01 玩家：ART01 要調整的參數（這次都沒改）
現有 `Player.prefab`：CharacterController 高 2、半徑 0.4、中心 Y = 1；`CameraPivot` Y = 1.6；第三人稱距離 4、高度偏移 0.3。

| 項目 | 現在 | 建議 | 原因 |
|---|---|---|---|
| 模型擺法 | 灰色膠囊 `Body`＋`Nose` | 刪掉膠囊和鼻子，把 `CharacterVisual_P01_Player` 放在 Player 根物件底下（位置 0、旋轉 0） | CharacterController 與所有腳本留在根物件 |
| `PlayerController._bodyRenderers` | 膠囊 | **模型的所有 Renderer**：身體（SkinnedMeshRenderer）、頭部零件、眼睛、眉毛 | 第一人稱時要全部隱藏，不然鏡頭在頭裡面會看到眼睛、眉毛 |
| CharacterController 高度 | 2 | 約 1.75 | 模型 1.70 m，頭頂上方多 0.3 m，會比看起來更早撞到矮門、天花板 |
| CharacterController 中心 Y | 1 | 高度的一半（約 0.875） | 腳底要在地面 |
| CharacterController 半徑 | 0.4 | 可以維持 0.4，或縮到 0.3–0.35 | 模型前後厚度一半約 0.25 m，0.4 不會讓模型穿出去；太大會卡在窄路 |
| `CameraPivot` Y | 1.6 | 約等於模型眼睛高度（P01 報告的數字） | 第一人稱的視線高度 |
| 第三人稱距離／高度偏移 | 4／0.3 | 先維持，實際看過再調 | — |
| Animator | 無 | 需要 A 的小腳本依移動速度切換待機／走路／跑步（ANI01–05） | Root Motion 已關閉，移動仍由 PlayerController 控制 |

## 五、其他注意
- 10 個角色**共用一個材質、一張色票貼圖**（`Characters Material.mat`）：改顏色會影響所有角色。要個別換色，請複製材質再指定
- 素材包只有 10 個角色，故事角色都用掉了：**環境 NPC 只能重複使用這些臉**，或另外找同作者的其他包
- NPC 的碰撞體（例如 `SmokerNPC_Dad` 的膠囊高 1.8）要配合新身高調整
- 暫時的測試場景 `Scenes/TestScene_A_Characters.unity` **沒有 commit**，要保留或刪除由 A 決定

#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一鍵建立 B22 故事二（女孩與北友會《我們不是朋友嗎？》）StoryEventData 資產並自動綁定到目前場景的 StoryEventDirector。
/// 來源：企劃書 3.0 §6.5、INTERFACES.md §25d、DECISIONS 3.0-R1／R3／D3。
/// </summary>
public static class B22Story2Setup
{
    private const string FolderPath = "Assets/_Project/ScriptableObjects";
    private const string AssetPath = FolderPath + "/Story2_GirlAndFriends.asset";

    [MenuItem("Smokee/B - 故事與整合/B22：建立故事二資料並接上 Director")]
    public static void CreateAndBindStory2()
    {
        if (!AssetDatabase.IsValidFolder(FolderPath))
        {
            AssetDatabase.CreateFolder("Assets/_Project", "ScriptableObjects");
        }

        StoryEventData asset = AssetDatabase.LoadAssetAtPath<StoryEventData>(AssetPath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<StoryEventData>();
            AssetDatabase.CreateAsset(asset, AssetPath);
        }

        asset.EventIndex = 1;
        asset.Title = "故事二：《我們不是朋友嗎？》";
        asset.Steps = BuildStory2Steps();

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();

        StoryEventDirector director = Object.FindFirstObjectByType<StoryEventDirector>();
        if (director != null)
        {
            Undo.RecordObject(director, "Bind B22 Story 2 Data");
            StoryEventData[] arr = director.storyEventDatas;
            if (arr == null || arr.Length < 3)
            {
                StoryEventData[] resized = new StoryEventData[3];
                if (arr != null)
                {
                    for (int i = 0; i < arr.Length && i < 3; i++) resized[i] = arr[i];
                }
                arr = resized;
            }
            arr[1] = asset;
            director.storyEventDatas = arr;
            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            Selection.activeObject = director;
            Debug.Log("[B22] 已建立 Story2_GirlAndFriends.asset 並自動綁定到 StoryEventDirector（記得按 Ctrl+S 存檔場景）！");
        }
        else
        {
            Selection.activeObject = asset;
            Debug.LogWarning("[B22] 已建立 Story2_GirlAndFriends.asset，但目前場景找不到 StoryEventDirector。請打開 GameScene 後再點一次選單。");
        }
    }

    private static List<StoryStep> BuildStory2Steps()
    {
        return new List<StoryStep>
        {
            // 1. 第一段：女孩求救（頭上求救圖示＋按 E 對話）
            new StoryStep
            {
                Type = StoryStepType.RewardTalk,
                TaskHint = "附近似乎有人需要幫助。",
                TargetId = "Story2_Girl",
                InteractPrompt = "按 E 與女孩對話",
                IconState = NpcIconState.NeedsHelp
            },

            // 2. 第一段：女孩求救對話（7 句）
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("女孩", "不好意思……可以請你幫我一個忙嗎？"),
                    Line("女孩", "我的朋友們加入北友會之後，就常常聚在一起抽菸，但我每次聞到菸味都會一直咳嗽……"),
                    Line("你", "妳沒有跟他們說過嗎？"),
                    Line("女孩", "有啊，但他們都說一下就好，叫我站遠一點，有時候還會叫我一起抽。"),
                    Line("女孩", "可是每次他們出去抽菸，都會聊好多有趣的事情。如果我不跟過去，下次聚會就會聽不懂他們在聊什麼……"),
                    Line("女孩", "我好不容易才交到這些朋友，不想因為這樣就被大家疏遠。"),
                    Line("女孩", "你可以陪我去找他們嗎？")
                }
            },

            // 3. 第一段：玩家選項（接受 vs 拒絕 → 拒絕會觸發 3.0 新版拒絕懲罰與女孩跟隨）
            new StoryStep
            {
                Type = StoryStepType.Choice,
                Prompt = "要陪女孩一起去找她的朋友們嗎？",
                Options = new List<StoryChoiceOption>
                {
                    new StoryChoiceOption
                    {
                        Text = "沒問題，我陪妳去找他們。",
                        Outcome = StoryChoiceOutcome.Accept,
                        InlineResponse = new List<DialogueLine>
                        {
                            Line("女孩", "謝謝你！有你在我比較敢開口……")
                        }
                    },
                    new StoryChoiceOption
                    {
                        Text = "這是妳和朋友之間的事，我不太方便插手吧……",
                        Outcome = StoryChoiceOutcome.Refuse,
                        InlineResponse = new List<DialogueLine>
                        {
                            Line("女孩", "再這樣下去，整個城市都要被二手菸淹沒了啦……")
                        }
                    }
                }
            },

            // 4. 淡入淡出傳送到故事二地點（無菸怪）
            new StoryStep
            {
                Type = StoryStepType.Teleport,
                TaskHint = "走向女孩的朋友們。",
                TargetId = "Story2_Location"
            },

            // 5. 第二段：靠近朋友們按 E 對話
            new StoryStep
            {
                Type = StoryStepType.Interact,
                TaskHint = "走向女孩的朋友們。",
                TargetId = "Story2_Friends",
                InteractPrompt = "按 E 與女孩的朋友們對話"
            },

            // 6. 第二段：朋友的慫恿（6 句）
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("朋友 A", "欸！妳終於來了，我們剛剛還在聊下次要去哪裡玩！"),
                    Line("朋友 B", "妳也來抽一根啊，每次都只有妳不抽。"),
                    Line("女孩", "不用啦……其實，你們可以不要在這裡抽菸嗎？"),
                    Line("朋友 A", "幹嘛那麼認真？我又沒有菸癮，只是抽社交菸而已。"),
                    Line("朋友 B", "而且我喜歡的學長也會抽，不然平常哪有機會跟他聊天啊？"),
                    Line("朋友 A", "來啦！妳也試試看，大家都是朋友嘛！")
                }
            },

            // 7. 第三段：小互動「打破話語的束縛」（文字重組，三回合，接 C21）
            new StoryStep
            {
                Type = StoryStepType.MiniGame,
                TaskHint = "打破話語的束縛，幫女孩說出心裡的話",
                MiniGame = MiniGameType.WordRebuild
            },

            // 8. 第四段：女孩的坦白（前 4 句）
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("朋友 A", "幹嘛突然那麼認真？我們又沒有逼妳抽。"),
                    Line("女孩", "可是你們每次都這樣……你們還記得上次聚會，我突然提早回家嗎？"),
                    Line("朋友 B", "記得啊，妳不是說妳累了？"),
                    Line("女孩", "其實是因為我一直咳嗽，真的很不舒服。")
                }
            },

            // 9. 第四段：按 E 查看女孩的就診紀錄
            new StoryStep
            {
                Type = StoryStepType.Interact,
                TaskHint = "靠近女孩，查看她的就診紀錄。",
                TargetId = "Story2_Girl",
                InteractPrompt = "按 E 查看女孩的就診紀錄"
            },

            // 10. 第四段：顯示就診紀錄畫面（接 C19，滑鼠點擊關閉）
            new StoryStep
            {
                Type = StoryStepType.MedicalRecord,
                Record = AssetDatabase.LoadAssetAtPath<ScriptableObject>(
                    "Assets/_Project/ScriptableObjects/C1826/MedicalRecord_Fictional.asset")
            },

            // 11. 第四段：看完就診紀錄後的對話（5 句）
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("女孩", "我已經看了好幾次醫生了，醫生也一直提醒我要避免接觸二手菸。"),
                    Line("朋友 A", "真的假的……妳怎麼都沒跟我們說？"),
                    Line("女孩", "我有說過啊，只是你們每次都覺得沒什麼。我也試過不跟你們出去抽菸，可是後來你們聊的事情，我都不知道……"),
                    Line("女孩", "我不是想阻止你們抽菸，我只是希望，我不用每次都在『跟朋友出去』跟『讓自己不舒服』之間選一個。"),
                    Line("女孩", "我們不是朋友嗎？")
                }
            },

            // 12. 第五段：另一個人的勇氣（9 句）
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("朋友 B", "其實……我也沒有真的很喜歡抽菸。"),
                    Line("朋友 A", "蛤？可是妳不是每次都跟我們一起抽嗎？"),
                    Line("朋友 B", "第一次抽的時候，我也被嗆得很不舒服啊。只是看到大家都在抽，學長也在抽，我就覺得如果只有我拒絕，好像很不合群。"),
                    Line("朋友 B", "後來習慣了，就一直跟著你們抽……但剛剛聽到妳說的那些話，我才發現，好像真的沒有必要勉強自己。"),
                    Line("朋友 A", "原來妳們都是這樣想的喔……"),
                    Line("你", "如果是因為喜歡跟彼此相處才成為朋友，那為什麼一定要抽菸，才能證明自己是其中的一員？"),
                    Line("朋友 A", "也是啦……我們本來就不是因為抽菸才認識的。"),
                    Line("女孩", "而且這裡還有很多其他人會經過，他們也沒有辦法選擇要不要吸到你們的二手菸。"),
                    Line("朋友 A", "對不起，我之前真的沒有想過這些……")
                }
            },

            // 13. 第六段：真正的友誼（7 句）
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("朋友 A", "不然以後想抽菸的人，就自己去那邊的吸菸室吧，抽完再回來找大家。"),
                    Line("朋友 B", "那我今天就不抽了，我留下來陪妳。"),
                    Line("女孩", "真的嗎？你們不會覺得我很掃興嗎？"),
                    Line("朋友 A", "拜託，我們是找妳出來玩的，又不是找妳出來抽菸的！"),
                    Line("朋友 B", "對啊，不抽菸又不會少一個朋友。"),
                    Line("朋友 A", "那我先去吸菸室，等一下回來一起吃飯！"),
                    Line("女孩", "好！我們等你！")
                }
            },

            // 14. 第六段：朋友 A 熄菸走向吸菸室淡出；朋友 B 熄菸留下來
            new StoryStep
            {
                Type = StoryStepType.SceneAction,
                TargetId = "Story2_Friends",
                ActionId = "FriendAWalkToSmokingRoom"
            },

            // 15. 第七段：女孩頭上出現獎勵圖示 → 按 E 對話交付
            new StoryStep
            {
                Type = StoryStepType.RewardTalk,
                TaskHint = "女孩似乎有東西想交給你。",
                TargetId = "Story2_Girl",
                InteractPrompt = "按 E 與女孩對話",
                IconState = NpcIconState.HasReward,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("女孩", "謝謝你願意陪我來，如果沒有你，我可能到現在都還不敢跟他們說這些話。"),
                    Line("朋友 B", "也謝謝妳，讓我知道原來不需要靠抽菸，也能跟大家當朋友。"),
                    Line("女孩", "對了，我之前去看醫生的時候，也有了解一些戒菸的方法。原本是想找機會跟朋友們分享的，或許你接下來也能幫助其他有戒菸需要的人！")
                }
            },

            // 16. 第七段：交付尼古丁口嚼錠（道具取得畫面）
            new StoryStep
            {
                Type = StoryStepType.GiveItem,
                RewardItem = ItemType.NicotineGum
            },

            // 17. 傳送回街道並回報 PhaseManager.ReportEventCompleted(1)（淨化 +10%）
            new StoryStep
            {
                Type = StoryStepType.ReturnToStreet
            }
        };
    }

    private static DialogueLine Line(string speaker, string text)
    {
        return new DialogueLine { Speaker = speaker, Text = text };
    }
}
#endif

#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一鍵建立 B21 故事一（小男孩與爸爸）StoryEventData 資產並自動綁定到目前場景的 StoryEventDirector。
/// 來源：企劃書 3.0 §6.4、INTERFACES.md §25d、DECISIONS 3.0-R2。
/// </summary>
public static class B21Story1Setup
{
    private const string FolderPath = "Assets/_Project/ScriptableObjects";
    private const string AssetPath = FolderPath + "/Story1_BoyAndDad.asset";

    [MenuItem("Smokee/B - 故事與整合/B21：建立故事一資料並接上 Director")]
    public static void CreateAndBindStory1()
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

        asset.EventIndex = 0;
        asset.Title = "故事一：小男孩與爸爸";
        asset.Steps = BuildStory1Steps();

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();

        // 自動綁定到目前場景的 StoryEventDirector
        StoryEventDirector director = Object.FindFirstObjectByType<StoryEventDirector>();
        if (director != null)
        {
            Undo.RecordObject(director, "Bind B21 Story 1 Data");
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
            arr[0] = asset;
            director.storyEventDatas = arr;
            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            Selection.activeObject = director;
            Debug.Log("[B21] 已建立 Story1_BoyAndDad.asset 並自動綁定到 StoryEventDirector（記得按 Ctrl+S 存檔場景）！");
        }
        else
        {
            Selection.activeObject = asset;
            Debug.LogWarning("[B21] 已建立 Story1_BoyAndDad.asset，但目前場景找不到 StoryEventDirector。請打開 GameScene 後再點一次選單。");
        }
    }

    private static List<StoryStep> BuildStory1Steps()
    {
        return new List<StoryStep>
        {
            // 1. 小男孩求救（頭上求救圖示＋按 E 對話）
            new StoryStep
            {
                Type = StoryStepType.RewardTalk,
                TaskHint = "附近似乎有人需要幫助。",
                TargetId = "Story1_Boy",
                InteractPrompt = "按 E 與小男孩對話",
                IconState = NpcIconState.NeedsHelp
            },

            // 2. 第一幕：小男孩求助台詞
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("小男孩", "大哥哥，請等一下！你可以幫幫我嗎？"),
                    Line("小男孩", "明天學校要分組，可是同學都說我身上有大人的臭味，沒有人想坐我旁邊……"),
                    Line("小男孩", "我知道那是爸爸的味道。這陣子他每天都躲起來抽菸嘆氣，我本來畫了一張畫想安慰他，可是那裡煙霧好濃，我一靠近就一直咳嗽，連呼吸都好難受……"),
                    Line("小男孩", "你可以陪我一起過去找爸爸嗎？")
                }
            },

            // 3. 玩家選項 1：A 與 B 皆為 Accept（DECISIONS 3.0-R2：故事一選項 B 只改台詞、不觸發拒絕機制）
            new StoryStep
            {
                Type = StoryStepType.Choice,
                Prompt = "要陪小男孩一起去找爸爸嗎？",
                Options = new List<StoryChoiceOption>
                {
                    new StoryChoiceOption
                    {
                        Text = "沒問題，我陪你一起去。",
                        Outcome = StoryChoiceOutcome.Accept,
                        InlineResponse = new List<DialogueLine>
                        {
                            Line("小男孩", "真的嗎？太好了，有你在我就放心了！")
                        }
                    },
                    new StoryChoiceOption
                    {
                        Text = "這是你們家的事，我不太方便插手吧？",
                        Outcome = StoryChoiceOutcome.Accept,
                        InlineResponse = new List<DialogueLine>
                        {
                            Line("小男孩", "拜託你啦……我一個人真的走不進去，你陪我過去一下下就好了！"),
                            Line("你", "好吧...真拿你沒辦法")
                        }
                    }
                }
            },

            // 4. 淡入淡出傳送到故事一地點（傳送完成後自動清掉提示）
            new StoryStep
            {
                Type = StoryStepType.Teleport,
                TargetId = "Story1_Location"
            },

            // 5. 第二幕：全家福塗色前對話
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("小男孩", "對了！這是我剛剛畫到一半的全家福，原本想送給爸爸，但剛剛一緊張，還沒來得及塗上顏色……"),
                    Line("小男孩", "大哥哥，你可以陪我一起幫這張畫塗上溫暖的顏色嗎？我想讓爸爸看到我們開心的樣子！")
                }
            },

            // 6. 小互動：全家福塗色（接 C20 MiniGameHost；完成後自動清掉提示）
            new StoryStep
            {
                Type = StoryStepType.MiniGame,
                MiniGame = MiniGameType.Coloring
            },

            // 7. 塗色完成後對話
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("小男孩", "太好看了！塗上顏色之後，爸爸看起來好開心，整張畫都變得好溫暖！"),
                    Line("小男孩", "我現在有勇氣了！走吧，我們一起去找爸爸，把這張畫送給他！")
                }
            },

            // 8. 玩家自由移動（不可離開故事空間），小男孩跟隨玩家；靠近爸爸時跳出按 E 提示，按下 E 才觸發爸爸對話
            new StoryStep
            {
                Type = StoryStepType.Interact,
                TaskHint = "和小男孩一起將塗好的全家福交給爸爸。",
                TargetId = "Story1_Dad",
                InteractPrompt = "按 E 將塗好的全家福交給爸爸"
            },

            // 9. 第三＋四幕：按下 E 後觸發爸爸獨白與遞畫對話
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("爸爸", "小宇，不是叫你回房間寫功課嗎？這裡煙味重，快進去。"),
                    Line("爸爸", "唉……十幾年了，每天加班、看老闆臉色，結果一紙通知就說資遣……"),
                    Line("爸爸", "房貸、學費、生活費，哪一樣能等？連你媽都受不了這種日子走了……"),
                    Line("爸爸", "我現在連在孩子面前嘆口氣的資格都沒有，也只有抽菸這幾分鐘，能讓我覺得自己還能喘口氣……"),
                    Line("小男孩", "爸爸！這張畫……是我跟大哥哥一起塗好顏色要送給你的！"),
                    Line("爸爸", "小宇？你怎麼在這裡……這張畫是……"),
                    Line("小男孩", "畫裡是爸爸牽著我的手去公園玩！爸爸，你沒工作沒關係，我不買新玩具了，你不要再在這裡抽菸了好不好？"),
                    Line("小男孩", "同學都說我身上臭臭的，而且我不想看你一直咳嗽……我想要你陪我長大。")
                }
            },

            // 11. 玩家選項 3（兩者皆為 Continue）
            new StoryStep
            {
                Type = StoryStepType.Choice,
                Prompt = "你想對爸爸說什麼？",
                Options = new List<StoryChoiceOption>
                {
                    new StoryChoiceOption
                    {
                        Text = "煙霧散不掉的話，小宇明天去學校還是會很難為情。",
                        Outcome = StoryChoiceOutcome.Continue,
                        InlineResponse = new List<DialogueLine>
                        {
                            Line("爸爸", "確實，大人的煩惱不該變成孩子在學校的負擔。")
                        }
                    },
                    new StoryChoiceOption
                    {
                        Text = "這是你們父子之間的事，該怎麼做，你自己決定吧。",
                        Outcome = StoryChoiceOutcome.Continue,
                        InlineResponse = new List<DialogueLine>
                        {
                            Line("爸爸", "……是啊，我不能再這樣逃避下去了。")
                        }
                    }
                }
            },

            // 12. 爸爸答應改變
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("爸爸", "對不起……爸爸連自己都顧不好，還讓你跟著吸二手菸、在學校受委屈。"),
                    Line("爸爸", "這張畫爸爸會好好收著的。為了你的健康和幸福，爸爸答應你，以後絕對不在你面前抽了。要抽，我也會去專門的吸菸室。")
                }
            },

            // 13. 第五幕：爸爸走向吸菸室
            new StoryStep
            {
                Type = StoryStepType.SceneAction,
                TargetId = "Story1_Dad",
                ActionId = "WalkToSmokingRoom"
            },

            // 14. 小男孩頭上出現獎勵圖示 → 按 E 對話交付
            new StoryStep
            {
                Type = StoryStepType.RewardTalk,
                TaskHint = "小男孩似乎有東西想交給你。",
                TargetId = "Story1_Boy",
                InteractPrompt = "按 E 與小男孩對話",
                IconState = NpcIconState.HasReward,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("小男孩", "謝謝你願意幫我，如果沒有你，我可能到現在都還不敢把這張畫拿給爸爸看。"),
                    Line("小男孩", "對了，這是爸爸剛剛從口袋拿出來的，他說希望這個可以幫你去協助其他像爸爸一樣需要幫助的人！")
                }
            },

            // 15. 交付尼古丁貼片（呼叫 ItemRewards.Grant → 道具取得畫面）
            new StoryStep
            {
                Type = StoryStepType.GiveItem,
                RewardItem = ItemType.NicotinePatch
            },

            // 16. 傳送回街道並回報 PhaseManager.ReportEventCompleted(0)（淨化 +10%）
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

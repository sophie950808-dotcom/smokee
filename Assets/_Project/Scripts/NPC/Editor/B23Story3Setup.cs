#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一鍵建立 B23 故事三（老奶奶與阿公）StoryEventData 資產並自動綁定到目前場景的 StoryEventDirector。
/// 來源：企劃書 3.0 §6.6、INTERFACES.md §25d、DECISIONS 3.0-D3／D4 及組員 B 確認之細節：
/// - 方案 A：接受後直接傳送至故事三地點整理相簿並找阿公。
/// - 選項 1 B 與選項 2 B 皆觸發完整拒絕懲罰（補生 3 隻菸怪、灰霧漸濃、老奶奶跟隨、回頭按 E 重選）。
/// - 不生成故事菸怪，直接靠近阿公按 E 轉小手機音量。
/// - 結局先講穿外套對話，再由阿公正常走路離開視野。
/// - 交付藏寶圖時跳出「獲得家傳藏寶圖」提示視窗，確認後回街道並解鎖寶箱。
/// </summary>
public static class B23Story3Setup
{
    private const string FolderPath = "Assets/_Project/ScriptableObjects";
    private const string AssetPath = FolderPath + "/Story3_GrandmaAndGrandpa.asset";

    [MenuItem("Smokee/一鍵同步更新三個故事（B21＋B22＋B23）")]
    public static void SyncAllThreeStories()
    {
        B21Story1Setup.CreateAndBindStory1();
        B22Story2Setup.CreateAndBindStory2();
        CreateAndBindStory3();
        Debug.Log("[Smokee] 已一次同步更新故事一、二、三資料檔並綁定到 StoryEventDirector（記得按 Ctrl+S 存檔場景）！");
    }

    [MenuItem("Smokee/B23：建立故事三資料並接上 Director")]
    public static void CreateAndBindStory3()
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

        asset.EventIndex = 2;
        asset.Title = "故事三：老奶奶與阿公";
        asset.Steps = BuildStory3Steps();

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();

        StoryEventDirector director = Object.FindFirstObjectByType<StoryEventDirector>();
        if (director != null)
        {
            Undo.RecordObject(director, "Bind B23 Story 3 Data");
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
            arr[2] = asset;
            director.storyEventDatas = arr;
            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            Selection.activeObject = director;
            Debug.Log("[B23] 已建立 Story3_GrandmaAndGrandpa.asset 並自動綁定到 StoryEventDirector（記得按 Ctrl+S 存檔場景）！");
        }
        else
        {
            Selection.activeObject = asset;
            Debug.LogWarning("[B23] 已建立 Story3_GrandmaAndGrandpa.asset，但目前場景找不到 StoryEventDirector。請打開 GameScene 後再點一次選單。");
        }
    }

    private static List<StoryStep> BuildStory3Steps()
    {
        return new List<StoryStep>
        {
            // 1. 第一幕：老奶奶求助（頭上求救圖示＋按 E 對話）
            new StoryStep
            {
                Type = StoryStepType.RewardTalk,
                TaskHint = "附近似乎有人需要幫助。",
                TargetId = "Story3_Grandma",
                InteractPrompt = "按 E 與老奶奶對話",
                IconState = NpcIconState.NeedsHelp
            },

            // 2. 第一幕：老奶奶求助對話（5 句）
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("老奶奶", "少年仔，歹勢，可以耽誤你一下嗎？"),
                    Line("老奶奶", "阮老伴抽菸抽五十年了。冬天我也開著窗，棉被曬再久，都是那個味道。"),
                    Line("老奶奶", "半暝咳到睡不著，又不敢咳太大聲，怕吵醒他。"),
                    Line("老奶奶", "我不是要他戒啦，他戒不掉的。只是……今年是我們結婚五十年，我想跟他好好拍一張照片。可是他一直在外面抽，我一靠近就咳……"),
                    Line("老奶奶", "你可以陪我去跟他講講看嗎？")
                }
            },

            // 3. 第一幕：玩家選項 1（A = Accept 接下任務；B = Refuse 觸發完整拒絕機制）
            new StoryStep
            {
                Type = StoryStepType.Choice,
                Prompt = "要陪老奶奶去找阿公講講看嗎？",
                Options = new List<StoryChoiceOption>
                {
                    new StoryChoiceOption
                    {
                        Text = "好啊，奶奶，我陪你去。",
                        Outcome = StoryChoiceOutcome.Accept,
                        InlineResponse = new List<DialogueLine>
                        {
                            Line("老奶奶", "多謝你喔，少年仔，真乖。")
                        }
                    },
                    new StoryChoiceOption
                    {
                        Text = "這是你們夫妻的事，我去說好像不太好……",
                        Outcome = StoryChoiceOutcome.Refuse,
                        InlineResponse = new List<DialogueLine>
                        {
                            Line("老奶奶", "我知道啦……可是我講了五十年，他都當耳邊風。少年人講說不定他會聽……"),
                            Line("老奶奶", "少年仔你再考慮看看啦……再這樣下去，整個城市都要被二手菸淹沒了啦……")
                        }
                    }
                }
            },

            // 4. 方案 A：淡入淡出直接傳送到故事三地點（阿公的騎樓）
            new StoryStep
            {
                Type = StoryStepType.Teleport,
                TargetId = "Story3_Location"
            },

            // 5. 第二幕：整理金婚相簿前對話（2 句）
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("老奶奶", "你看，這是我們的相簿。我本來想在金婚那天拿給他看，可是照片都散掉了，我眼睛不好，排不回去……"),
                    Line("老奶奶", "少年仔，你可以幫我把照片放回去嗎？")
                }
            },

            // 6. 第二幕：玩家選項 2（不管選哪一個，最後都會幫阿嬤整理相簿，不觸發拒絕）
            new StoryStep
            {
                Type = StoryStepType.Choice,
                Prompt = "要幫老奶奶把金婚相簿的照片放回去嗎？",
                Options = new List<StoryChoiceOption>
                {
                    new StoryChoiceOption
                    {
                        Text = "好，我們一起整理！",
                        Outcome = StoryChoiceOutcome.Continue,
                        InlineResponse = new List<DialogueLine>
                        {
                            Line("老奶奶", "謝謝你少年仔，上面有寫年份，照著放就好。放錯了就再換就好。")
                        }
                    },
                    new StoryChoiceOption
                    {
                        Text = "我不太擅長整理相簿耶……",
                        Outcome = StoryChoiceOutcome.Continue,
                        InlineResponse = new List<DialogueLine>
                        {
                            Line("老奶奶", "沒關係啦，上面都有寫年份，慢慢放就好，拜託你幫奶奶看一下！"),
                            Line("你", "好吧，我陪奶奶一起整理！")
                        }
                    }
                }
            },

            // 7. 第二幕：小互動「整理金婚相簿」（接 C22，未合併前顯示暫代視窗）
            new StoryStep
            {
                Type = StoryStepType.MiniGame,
                MiniGame = MiniGameType.PhotoAlbum
            },

            // 8. 第二幕完成後對話（2 句）
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("老奶奶", "這一格，是今年的。我想等他回家，一起拍。"),
                    Line("老奶奶", "走吧，我們去找他。")
                }
            },

            // 9. 玩家自由移動去找阿公（老奶奶跟隨玩家），靠近阿公後自動觸發阿公對話
            new StoryStep
            {
                Type = StoryStepType.ApproachTarget,
                TaskHint = "帶著整理好的相簿一起去勸勸阿公吧",
                TargetId = "Story3_Grandpa",
                ApproachDistance = 3.5f
            },

            // 10. 第三幕：找到阿公（字幕）
            new StoryStep
            {
                Type = StoryStepType.Narration,
                InlineNarrationLines = new List<string>
                {
                    "阿公正坐在騎樓一邊抽菸，一邊看 AI 短劇。"
                }
            },

            // 11. 第三幕：阿公對話（5 句）
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("你", "阿公——"),
                    Line("阿公", "我在看這個，賣囃我啦。"),
                    Line("你", "奶奶說她晚上都咳到睡不著。"),
                    Line("阿公", "她喔，從少年就愛操煩。"),
                    Line("阿公", "我當兵就在抽了。退休以後，朋友一個一個走了……現在剩這支菸跟這支手機，還會陪我坐一下。")
                }
            },

            // 12. 第四幕：靠近阿公按 E 開始調小阿公手機音量
            new StoryStep
            {
                Type = StoryStepType.Interact,
                TaskHint = "靠近阿公，把阿公手機的音量轉小。",
                TargetId = "Story3_Grandpa",
                InteractPrompt = "按 E 把阿公手機的音量轉小"
            },

            // 13. 第四幕：抓時機按空白鍵小遊戲（方案 B，按中綠色安靜區 2 次調到靜音）
            new StoryStep
            {
                Type = StoryStepType.VolumeMiniGame
            },

            // 12. 第四幕：音量轉小後對話（5 句，含老奶奶哼歌與咳嗽）
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("老奶奶", "♪～（咳咳……）～♪"),
                    Line("阿公", "……這首歌，是我們結婚那天放的。"),
                    Line("阿公", "她晚上……都這樣咳喔？"),
                    Line("你", "她說怕吵醒你，都不敢咳大聲。"),
                    Line("你", "阿公，你說只剩菸陪你。可是，奶奶一直都在陪你啊。")
                }
            },

            // 13. 第四幕：相簿翻頁動畫（DECISIONS 3.0-D4：MiniGameType.AlbumFlip，未合併前顯示暫代視窗）
            new StoryStep
            {
                Type = StoryStepType.MiniGame,
                MiniGame = MiniGameType.AlbumFlip
            },

            // 14. 第四幕：相簿對話＋阿公答應改變＋先講穿外套對話（共 8 句）
            new StoryStep
            {
                Type = StoryStepType.Dialogue,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("老奶奶", "老伴，你看，我跟少年仔把相簿整理好了。"),
                    Line("阿公", "……我說過要活到看孫子結婚，對不對。"),
                    Line("阿公", "這一格……是空的。"),
                    Line("老奶奶", "嗯，等你一起拍。"),
                    Line("阿公", "憨人……咳成這樣，也不跟我講。"),
                    Line("阿公", "厚啦厚啦，以後我去巷口那邊抽，不要在家裡啦。下禮拜，我們去照相館拍金婚照。"),
                    Line("老奶奶", "老伴！出去愛穿外套啦，外面風卡大！"),
                    Line("阿公", "知啦知啦……")
                }
            },

            // 15. 第四幕：講完穿外套後，阿公正常走路離開玩家視野（不掉地底、不穿牆、不模糊淡出）
            new StoryStep
            {
                Type = StoryStepType.SceneAction,
                TargetId = "Story3_Grandpa",
                ActionId = "GrandpaWalkToAlley"
            },

            // 16. 第五幕：老奶奶頭上出現獎勵圖示 → 按 E 對話交付藏寶圖（DECISIONS 3.0-D3）
            new StoryStep
            {
                Type = StoryStepType.RewardTalk,
                TaskHint = "老奶奶似乎有東西想交給你。",
                TargetId = "Story3_Grandma",
                InteractPrompt = "按 E 與老奶奶對話",
                IconState = NpcIconState.HasReward,
                InlineDialogue = new List<DialogueLine>
                {
                    Line("老奶奶", "少年仔，多謝你。這張是他年輕時畫給我的藏寶圖，夾在相簿裡五十年了，他自己早就忘記了。"),
                    Line("老奶奶", "我已經找到我的寶貝了。這張，給你比較有用。")
                }
            },

            // 17. 第五幕：跳出「獲得家傳藏寶圖」提示視窗
            new StoryStep
            {
                Type = StoryStepType.Notice,
                Prompt = "✦ 獲得【家傳藏寶圖】✦",
                InteractPrompt = "小地圖已標示寶箱位置！\n請返回街道後前往吸菸室旁開啟寶箱（需淨化進度達 60%）。"
            },

            // 18. 傳送回街道並回報 PhaseManager.ReportEventCompleted(2)（淨化 +10% 並解鎖寶箱）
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

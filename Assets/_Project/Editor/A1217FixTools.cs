using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 2026-12-17 修正清單的一鍵設定（Unity 上方選單 Tools/Smokee）。和 NpcAnimationTools 是同一個類別（partial），共用匯入工具。
/// 1. 匯入 Talking1、Talking2、OldManWalk（Humanoid、原地播放、循環）
/// 2. GameScene：開場朋友、故事 NPC 填說話者名稱與講話動畫；老奶奶換成老人走路、靠近玩家走慢、手拿拐杖
/// 3. 故事二台詞縮短（女孩求救、朋友慫恿、朋友 B 坦白、吸菸室約定、交付道具）
/// 不會自動存檔：檢查後請按 Ctrl + S（GameScene、故事二資料是 B 的檔案，完成後請通知 B、C）。
/// </summary>
public static partial class NpcAnimationTools
{
    private const string Talk1Path = NpcFolder + "/Talking1.fbx";
    private const string Talk2Path = NpcFolder + "/Talking2.fbx";
    private const string OldWalkPath = NpcFolder + "/OldManWalk.fbx";
    private const string Talk1Clip = "NPC_Talking1";
    private const string Talk2Clip = "NPC_Talking2";
    private const string OldWalkClip = "NPC_OldManWalk";
    private const string Story2Path = "Assets/_Project/ScriptableObjects/Story2_GirlAndFriends.asset";
    private const float GrandmaNearSpeed = 1.2f;

    // GameScene 物件名稱 → 對話裡的說話者名稱
    private static readonly (string objectName, string speaker)[] SpeakerNpcs =
    {
        ("SmokingNPC", "朋友"),
        ("NPC_Boy", "小男孩"),
        ("NPC_Father", "爸爸"),
        ("NPC_Girl", "女孩"),
        ("NPC_Friend a", "朋友 A"),
        ("NPC_Friend b", "朋友 B"),
        ("NPC_Grandma", "老奶奶"),
        ("NPC_Grandpa", "阿公"),
    };

    [MenuItem("Tools/Smokee/A - 12-17 第二批：故事三台詞拿掉「騎樓」")]
    private static void RemoveArcadeWord()
    {
        const string path = "Assets/_Project/ScriptableObjects/Story3_GrandmaAndGrandpa.asset";
        ScriptableObject data = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
        if (data == null)
        {
            Debug.LogError("[12-17] 找不到 " + path);
            return;
        }
        SerializedObject so = new SerializedObject(data);
        int changed = 0;
        SerializedProperty it = so.GetIterator();
        while (it.Next(true))
        {
            if (it.propertyType == SerializedPropertyType.String && it.stringValue.Contains("騎樓"))
            {
                // 「坐在騎樓一邊…」→「坐著一邊…」；其他地方直接拿掉兩個字
                it.stringValue = it.stringValue.Replace("坐在騎樓", "坐著").Replace("騎樓", "");
                changed++;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        Debug.Log("[12-17] 故事三拿掉「騎樓」：改了 " + changed + " 句。");
    }

    [MenuItem("Tools/Smokee/A - 12-17 一鍵設定（講話動畫、老奶奶走路、故事二縮短）")]
    public static void Run1217Setup()
    {
        if (!EditorUtility.DisplayDialog("12/17 一鍵設定",
                "會做這三件事：\n" +
                "1. 匯入 Talking1、Talking2、OldManWalk 動畫\n" +
                "2. 打開 GameScene，幫開場朋友與故事 NPC 加上講話動畫；老奶奶換成老人走路、拿拐杖、靠近玩家走慢\n" +
                "3. 縮短故事二台詞\n\n" +
                "不會自動存檔，完成後請按 Ctrl + S，並到 Project 視窗確認故事二資料已儲存（File → Save Project）。",
                "開始", "取消"))
        {
            return;
        }

        StringBuilder report = new StringBuilder("【12/17 一鍵設定】\n");
        Avatar avatar = AssetDatabase.LoadAllAssetRepresentationsAtPath(AvatarSourcePath).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isHuman)
        {
            Fail("找不到玩家動畫的 Humanoid Avatar（" + AvatarSourcePath + "）。");
            return;
        }

        AnimationClip talk1 = ImportLoopClip(Talk1Path, Talk1Clip, avatar, report);
        AnimationClip talk2 = ImportLoopClip(Talk2Path, Talk2Clip, avatar, report);
        AnimationClip oldWalk = ImportLoopClip(OldWalkPath, OldWalkClip, avatar, report);

        ShortenStory2(report);

        if (EditorSceneManager.GetActiveScene().path != GameScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                report.AppendLine("⚠ 沒有打開 GameScene（取消了存檔詢問），NPC 設定沒有做。");
                Finish(report);
                return;
            }
            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        }
        SetupSceneNpcs(talk1, talk2, oldWalk, report);
        Finish(report);
    }

    private static void Finish(StringBuilder report)
    {
        AssetDatabase.SaveAssets();
        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("12/17 一鍵設定完成", report.ToString(), "好");
    }

    private static AnimationClip ImportLoopClip(string path, string clipName, Avatar avatar, StringBuilder report)
    {
        if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
        {
            report.AppendLine("⚠ 找不到 " + path + "（檔名要完全一樣）");
            return null;
        }
        ConfigureRig(importer, avatar);
        importer.clipAnimations = new[] { MakeClip(GetTake(importer), clipName, WholeFirst(importer), WholeLast(importer), true, false) };
        importer.SaveAndReimport();
        AnimationClip clip = LoadClip(path, clipName);
        report.AppendLine(clip != null ? "匯入完成：" + clipName : "⚠ " + path + " 匯入後讀不到片段 " + clipName);
        return clip;
    }

    private static void SetupSceneNpcs(AnimationClip talk1, AnimationClip talk2, AnimationClip oldWalk, StringBuilder report)
    {
        var scene = EditorSceneManager.GetActiveScene();
        Dictionary<string, Transform> byName = new Dictionary<string, Transform>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!byName.ContainsKey(t.name)) byName.Add(t.name, t);
            }
        }

        AnimationClip[] talkClips = new[] { talk1, talk2 }.Where(c => c != null).ToArray();
        foreach (var npc in SpeakerNpcs)
        {
            if (!byName.TryGetValue(npc.objectName, out Transform target))
            {
                report.AppendLine("⚠ GameScene 找不到：" + npc.objectName);
                continue;
            }
            NpcAnimationDriver driver = target.GetComponent<NpcAnimationDriver>();
            if (driver == null)
            {
                report.AppendLine("⚠ " + npc.objectName + " 沒有 NpcAnimationDriver（請先執行 ANI05 選單 4、5），略過");
                continue;
            }
            SerializedObject so = new SerializedObject(driver);
            so.FindProperty("_speakerName").stringValue = npc.speaker;
            SerializedProperty clips = so.FindProperty("_talkClips");
            clips.arraySize = talkClips.Length;
            for (int i = 0; i < talkClips.Length; i++)
            {
                clips.GetArrayElementAtIndex(i).objectReferenceValue = talkClips[i];
            }

            string extra = "";
            if (npc.objectName == "NPC_Grandma")
            {
                so.FindProperty("_walkClipOverride").objectReferenceValue = oldWalk;
                so.FindProperty("_nearFollowSpeed").floatValue = GrandmaNearSpeed;
                so.FindProperty("_attackPropVisibleOnStart").boolValue = true;
                so.FindProperty("_attackPropLeftHand").boolValue = true; // 右手拿藏寶圖，拐杖拿左手
                extra = "，老人走路" + (oldWalk != null ? "" : "（⚠ 沒有 OldManWalk）") + "、靠近玩家 " + GrandmaNearSpeed + " 公尺／秒" + AddCane(target, scene);
            }
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(driver);
            report.AppendLine("完成：" + npc.objectName + "（說話者「" + npc.speaker + "」" + extra + "）");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        report.AppendLine("GameScene 還沒存檔：檢查後請按 Ctrl + S。");
    }

    /// <summary>老奶奶身上沒有 AttackProp_ 道具時，放一支拐杖（執行時 NpcAnimationDriver 會綁到右手）。</summary>
    private static string AddCane(Transform grandma, UnityEngine.SceneManagement.Scene scene)
    {
        foreach (Transform child in grandma.GetComponentsInChildren<Transform>(true))
        {
            if (child != grandma && child.name.StartsWith("AttackProp_"))
            {
                child.gameObject.SetActive(true);
                return "、已經有拐杖";
            }
        }
        GameObject cane = AssetDatabase.LoadAssetAtPath<GameObject>(ItemFolder + "/Item_Cane.prefab");
        if (cane == null)
        {
            return "、⚠ 找不到 Item_Cane.prefab";
        }
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(cane, scene);
        Undo.RegisterCreatedObjectUndo(go, "Add cane");
        go.name = "AttackProp_Item_Cane";
        go.transform.SetParent(grandma, false);
        go.transform.localPosition = new Vector3(0.3f, 0.82f, 0.15f);
        go.transform.localRotation = Quaternion.identity;
        return "、拿拐杖";
    }

    // ───────────────────────────── 故事二縮短 ─────────────────────────────

    private static readonly (string firstLine, (string speaker, string text)[] lines)[] Story2NewLines =
    {
        // 女孩求救（7 → 4）
        ("不好意思……可以請你幫我一個忙嗎？", new[]
        {
            ("女孩", "不好意思……可以請你幫我一個忙嗎？"),
            ("女孩", "我的朋友們加入北友會之後常常聚在一起抽菸。我說過我聞到菸味會一直咳嗽，但他們都說一下就好，有時候還叫我一起抽。"),
            ("女孩", "可是如果我不跟過去，就聽不懂大家在聊什麼……我好不容易才交到這些朋友，不想被疏遠。"),
            ("女孩", "你可以陪我去找他們嗎？"),
        }),
        // 朋友慫恿（6 → 4）
        ("欸！妳終於來了，我們剛剛還在聊下次要去哪裡玩！", new[]
        {
            ("朋友 A", "欸！妳終於來了！妳也來抽一根啊，每次都只有妳不抽。"),
            ("女孩", "不用啦……其實，你們可以不要在這裡抽菸嗎？"),
            ("朋友 A", "幹嘛那麼認真？我又沒有菸癮，只是抽社交菸而已。"),
            ("朋友 B", "而且我喜歡的學長也會抽啊！妳也試試看嘛，大家都是朋友！"),
        }),
        // 朋友 B 坦白（9 → 6）
        ("其實……我也沒有真的很喜歡抽菸。", new[]
        {
            ("朋友 B", "其實……我也沒有真的很喜歡抽菸。"),
            ("朋友 B", "第一次抽的時候我也被嗆得很不舒服，只是看到大家和學長都在抽，覺得只有我拒絕好像很不合群。"),
            ("朋友 B", "剛剛聽到妳說的那些話，我才發現好像真的沒有必要勉強自己。"),
            ("你", "如果是因為喜歡跟彼此相處才成為朋友，那為什麼一定要抽菸，才能證明自己是其中的一員？"),
            ("女孩", "而且這裡還有很多其他人會經過，他們也沒有辦法選擇要不要吸到你們的二手菸。"),
            ("朋友 A", "對不起，我之前真的沒有想過這些……"),
        }),
        // 吸菸室約定（7 → 4）
        ("不然以後想抽菸的人，就自己去那邊的吸菸室吧，抽完再回來找大家。", new[]
        {
            ("朋友 A", "不然以後想抽菸的人，就自己去那邊的吸菸室吧，抽完再回來找大家。"),
            ("朋友 B", "那我今天就不抽了，我留下來陪妳。不抽菸又不會少一個朋友！"),
            ("女孩", "真的嗎？……謝謝你們！"),
            ("朋友 A", "那我先去吸菸室，等一下回來一起吃飯！"),
        }),
        // 交付道具（3 → 2）
        ("謝謝你願意陪我來，如果沒有你，我可能到現在都還不敢跟他們說這些話。", new[]
        {
            ("女孩", "謝謝你願意陪我來，如果沒有你，我可能到現在都還不敢跟他們說這些話。"),
            ("女孩", "我之前去看醫生的時候，了解了一些戒菸的方法。或許你接下來也能幫助其他有戒菸需要的人！"),
        }),
    };

    private static void ShortenStory2(StringBuilder report)
    {
        ScriptableObject data = AssetDatabase.LoadAssetAtPath<ScriptableObject>(Story2Path);
        if (data == null)
        {
            report.AppendLine("⚠ 找不到故事二資料 " + Story2Path);
            return;
        }
        SerializedObject so = new SerializedObject(data);
        SerializedProperty steps = so.FindProperty("Steps");
        if (steps == null || !steps.isArray)
        {
            report.AppendLine("⚠ 故事二資料沒有 Steps");
            return;
        }

        int changed = 0;
        foreach (var section in Story2NewLines)
        {
            bool found = false;
            for (int i = 0; i < steps.arraySize && !found; i++)
            {
                SerializedProperty lines = steps.GetArrayElementAtIndex(i).FindPropertyRelative("InlineDialogue");
                if (lines == null || lines.arraySize == 0)
                {
                    continue;
                }
                string first = lines.GetArrayElementAtIndex(0).FindPropertyRelative("Text").stringValue;
                bool alreadyNew = first == section.lines[0].text && lines.arraySize == section.lines.Length;
                if (first != section.firstLine && !alreadyNew)
                {
                    continue;
                }
                found = true;
                if (alreadyNew && lines.GetArrayElementAtIndex(lines.arraySize - 1).FindPropertyRelative("Text").stringValue
                    == section.lines[section.lines.Length - 1].text)
                {
                    report.AppendLine("故事二：「" + Short(section.firstLine) + "」已經縮短過，略過");
                    break;
                }
                lines.arraySize = section.lines.Length;
                for (int k = 0; k < section.lines.Length; k++)
                {
                    SerializedProperty line = lines.GetArrayElementAtIndex(k);
                    line.FindPropertyRelative("Speaker").stringValue = section.lines[k].speaker;
                    line.FindPropertyRelative("Text").stringValue = section.lines[k].text;
                    SerializedProperty portrait = line.FindPropertyRelative("Portrait");
                    if (portrait != null) portrait.objectReferenceValue = null;
                }
                changed++;
                report.AppendLine("故事二：「" + Short(section.firstLine) + "」改成 " + section.lines.Length + " 句");
            }
            if (!found)
            {
                report.AppendLine("⚠ 故事二找不到這段（可能台詞被改過）：「" + Short(section.firstLine) + "」");
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);
        report.AppendLine("故事二共改 " + changed + " 段。");
    }

    private static string Short(string text) => text.Length > 14 ? text.Substring(0, 14) + "…" : text;
}

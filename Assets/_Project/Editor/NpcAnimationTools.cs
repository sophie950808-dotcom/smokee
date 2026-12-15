using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ANI05 NPC 共用動畫的 Editor 選單工具（Unity 上方選單 Tools/Smokee）。
/// 1. 設定 NPC 動畫匯入：遞菸（Anim_NPC_Offer.fbx）改成 Humanoid；把玩家的吸菸 FBX 複製一份成 Anim_NPC_Smoke.fbx（玩家那份不動），
///    分析手的位置，自動切出「拿著菸」「吸一口」「遞出」「收回」4 段，並在 Console 印出報告。
/// 2. 建立 NPC Animator Controller：NpcAnimator.controller（全身層：待機／走／跑；上半身層：吸菸、遞菸、ANI06 通用欄位）。
/// 3. 建立 NPC 動畫測試場景：TestScene_A_NpcAnim.unity（不加進 Build Settings）。
/// 只修改 Assets/_Project/Models/Animations/NPC/ 與測試場景；不碰 GameScene、B 的 Prefab、素材包原檔、玩家動畫。
/// 可以重複執行：Controller、遮罩會在原地重建（GUID 不變）。
/// （ANI07–09）揮拐杖、丟棒棒糖、揮衣架的狀態也在選單 2 一起建立；匯入與測試場景見 NpcAttackAnimationTools.cs。
/// </summary>
public static partial class NpcAnimationTools
{
    private const string NpcFolder = "Assets/_Project/Models/Animations/NPC";
    private const string OfferPath = NpcFolder + "/Anim_NPC_Offer.fbx";
    private const string SmokePath = NpcFolder + "/Anim_NPC_Smoke.fbx";
    private const string PlayerSmokePath = "Assets/_Project/Models/Animations/Player/Anim_Player_Smoke.fbx";
    private const string AvatarSourcePath = "Assets/_Project/Models/Animations/Player/Anim_Player_WalkBack.fbx";
    private const string ControllerPath = NpcFolder + "/NpcAnimator.controller";
    private const string UpperMaskPath = NpcFolder + "/NpcMask_UpperBody.mask";
    private const string PlaceholderOncePath = NpcFolder + "/NpcAction_Once.anim";
    private const string PlaceholderLoopPath = NpcFolder + "/NpcAction_Loop.anim";
    private const string HodaartAnimFolder = "Assets/Hodaart/HodaartLowPolyCharacterCollection3/Animations";
    private const string CharacterFolder = "Assets/_Project/Prefabs/Characters";
    private const string AnalyzeModelPath = CharacterFolder + "/P02_Friend/CharacterVisual_P02_Friend.prefab";
    private const string CigarettePrefabPath = "Assets/_Project/Prefabs/Items/Item_Cigarette.prefab";
    private const string TestScenePath = "Assets/_Project/Scenes/TestScene_A_NpcAnim.unity";

    private const string ClipHold = "NPC_SmokeHold";
    private const string ClipPuff = "NPC_SmokePuff";
    private const string ClipOffer = "NPC_Offer";
    private const string ClipOfferBack = "NPC_OfferBack";

    // ── 裁切時間（秒，從原始動畫開頭算）。-1 = 自動判斷；看過測試場景不滿意時，照 Console 報告填數字再執行選單 1 ──
    private const float HoldStartOverride = -1f;
    private const float HoldEndOverride = -1f;
    private const float PuffStartOverride = -1f;
    private const float PuffEndOverride = -1f;
    private const float OfferReachOverride = -1f; // 手伸最遠的時間：遞出 = 0～這裡，收回 = 這裡～結尾

    // 自動判斷用
    private const float SampleStep = 1f / 30f;
    private const float PuffNearExtra = 0.08f;   // 手到頭的距離 ≤ 最近距離 + 這個值 → 算「拿到嘴邊」
    private const float PuffLeadSeconds = 0.9f;   // 吸一口：手到嘴邊前多留幾秒（抬手）
    private const float PuffTailSeconds = 1.0f;   // 吸一口：手離開嘴邊後多留幾秒（放手）
    private const float HoldMinSeconds = 1.5f;
    private const float HoldMaxSeconds = 3f;

    // 走、跑的速度門檻（公尺／秒），NPC 實際移動速度對應
    private const float WalkSpeed = 1.3f;
    private const float RunSpeed = 4f;

    // 動畫參數（和 NpcAnimationDriver 相同）
    private const string ParamSpeed = "Speed";
    private const string ParamSmoking = "Smoking";
    private const string ParamPuff = "Puff";
    private const string ParamOffering = "Offering";
    private const string ParamSmokeSpeed = "SmokeSpeed";
    private const string ParamActionOnce = "ActionOnce";
    private const string ParamActionLoop = "ActionLoop";

    // ───────────────────────────── 選單 1：設定 NPC 動畫匯入 ─────────────────────────────

    /// <summary>設定遞菸與吸菸 FBX 的匯入（Humanoid、裁切 4 段），並在 Console 印出分析報告。</summary>
    [MenuItem("Tools/Smokee/A - ANI05 1. 設定 NPC 動畫匯入")]
    public static void SetupImports()
    {
        StringBuilder report = new StringBuilder("【ANI05 1. 設定 NPC 動畫匯入】\n");

        if (!(AssetImporter.GetAtPath(OfferPath) is ModelImporter offerImporter))
        {
            Fail("找不到 " + OfferPath + "（檔名要完全一樣）。");
            return;
        }
        Avatar avatar = AssetDatabase.LoadAllAssetRepresentationsAtPath(AvatarSourcePath).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isHuman)
        {
            Fail("找不到玩家動畫的 Humanoid Avatar（" + AvatarSourcePath + "）。請先確認 ANI01–04 的選單 1 執行過。");
            return;
        }
        GameObject analyzeModel = AssetDatabase.LoadAssetAtPath<GameObject>(AnalyzeModelPath);
        if (analyzeModel == null)
        {
            Fail("找不到分析用的角色 " + AnalyzeModelPath + "。");
            return;
        }

        // 吸菸：複製玩家那份（第一次才複製；玩家的 FBX 與設定都不會被改）
        if (!File.Exists(SmokePath))
        {
            if (!AssetDatabase.CopyAsset(PlayerSmokePath, SmokePath))
            {
                Fail("無法複製 " + PlayerSmokePath + " → " + SmokePath + "。");
                return;
            }
            report.AppendLine("已複製玩家吸菸動畫 → " + SmokePath);
        }
        ModelImporter smokeImporter = (ModelImporter)AssetImporter.GetAtPath(SmokePath);

        // 第一輪：整段、Humanoid、不翻轉，用來分析
        ConfigureRig(offerImporter, avatar);
        offerImporter.clipAnimations = new[] { MakeClip(GetTake(offerImporter), "Whole", WholeFirst(offerImporter), WholeLast(offerImporter), false, false) };
        offerImporter.SaveAndReimport();
        ConfigureRig(smokeImporter, avatar);
        smokeImporter.clipAnimations = new[] { MakeClip(GetTake(smokeImporter), "Whole", WholeFirst(smokeImporter), WholeLast(smokeImporter), false, false) };
        smokeImporter.SaveAndReimport();

        AnimationClip smokeWhole = LoadClip(SmokePath, "Whole");
        AnimationClip offerWhole = LoadClip(OfferPath, "Whole");
        if (smokeWhole == null || offerWhole == null)
        {
            Fail("匯入後讀不到動畫片段，請把 Console 的訊息貼給 Claude。");
            return;
        }

        List<Sample> smokeSamples = SampleClip(smokeWhole, analyzeModel);
        List<Sample> offerSamples = SampleClip(offerWhole, analyzeModel);
        if (smokeSamples.Count == 0 || offerSamples.Count == 0)
        {
            Fail("分析動作失敗（讀不到骨頭位置），請把 Console 的訊息貼給 Claude。");
            return;
        }
        // 安全檢查：手的位置完全沒變 = 分析沒有成功，不要套用（避免切出 0 格的片段）
        if (smokeSamples.Max(s => s.RightToHead) - smokeSamples.Min(s => s.RightToHead) < 0.05f
            && smokeSamples.Max(s => s.LeftToHead) - smokeSamples.Min(s => s.LeftToHead) < 0.05f)
        {
            Fail("分析結果手的位置完全沒有變化（分析沒有成功），這次不套用裁切。請把 Console 的訊息貼給 Claude。");
            return;
        }

        // ── 吸菸：哪隻手拿到嘴邊、什麼時候 ──
        float minRight = smokeSamples.Min(s => s.RightToHead);
        float minLeft = smokeSamples.Min(s => s.LeftToHead);
        bool smokeMirror = minLeft < minRight; // 左手拿菸 → 左右翻轉，讓香菸在右手
        report.AppendLine($"\n■ 吸菸（{SmokePath}，全長 {smokeWhole.length:0.00} 秒）");
        report.AppendLine($"  手到頭最近：右手 {minRight:0.00} m、左手 {minLeft:0.00} m → {(smokeMirror ? "左手拿菸，左右翻轉成右手" : "右手拿菸")}");

        float nearMin = smokeMirror ? minLeft : minRight;
        float nearLimit = nearMin + PuffNearExtra;
        List<(float start, float end)> nearRanges = FindRanges(smokeSamples, s => (smokeMirror ? s.LeftToHead : s.RightToHead) <= nearLimit);
        report.AppendLine($"  手在嘴邊（距離 ≤ {nearLimit:0.00} m）的時段：" +
                          (nearRanges.Count == 0 ? "沒有找到" : string.Join("、", nearRanges.Select(r => $"{r.start:0.00}–{r.end:0.00}"))));
        report.AppendLine("  手到頭的距離（每 0.5 秒）：" + string.Join(" ", smokeSamples.Where((s, i) => i % 15 == 0)
                                                                     .Select(s => $"{s.Time:0.0}s={(smokeMirror ? s.LeftToHead : s.RightToHead):0.00}")));

        float length = smokeWhole.length;
        float puffStart, puffEnd, holdStart, holdEnd;
        if (nearRanges.Count > 0)
        {
            // 用最長的一次「拿到嘴邊」當作吸一口
            (float start, float end) puff = nearRanges.OrderByDescending(r => r.end - r.start).First();
            puffStart = Mathf.Max(0f, puff.start - PuffLeadSeconds);
            puffEnd = Mathf.Min(length, puff.end + PuffTailSeconds);
        }
        else
        {
            puffStart = 0f;
            puffEnd = Mathf.Min(length, 2.5f);
        }

        // 拿著菸：手離嘴邊最遠、最久的一段（不和吸一口重疊）
        float farLimit = nearLimit + 0.15f;
        List<(float start, float end)> farRanges = FindRanges(smokeSamples, s => (smokeMirror ? s.LeftToHead : s.RightToHead) >= farLimit)
            .Where(r => r.end - r.start >= HoldMinSeconds).ToList();
        if (farRanges.Count > 0)
        {
            (float start, float end) far = farRanges.OrderByDescending(r => r.end - r.start).First();
            float mid = (far.start + far.end) * 0.5f;
            float half = Mathf.Min(HoldMaxSeconds, far.end - far.start) * 0.5f;
            holdStart = mid - half;
            holdEnd = mid + half;
        }
        else
        {
            holdStart = puffEnd;
            holdEnd = Mathf.Min(length, puffEnd + HoldMinSeconds);
            report.AppendLine("  ⚠ 沒找到手離嘴邊夠久的段落，「拿著菸」先用吸一口之後的 " + HoldMinSeconds + " 秒");
        }

        holdStart = Pick(HoldStartOverride, holdStart);
        holdEnd = Pick(HoldEndOverride, holdEnd);
        puffStart = Pick(PuffStartOverride, puffStart);
        puffEnd = Pick(PuffEndOverride, puffEnd);
        // 每段至少 0.5 秒（避免 0 格的空動畫）
        holdStart = Mathf.Clamp(holdStart, 0f, Mathf.Max(0f, length - 0.5f));
        holdEnd = Mathf.Clamp(Mathf.Max(holdEnd, holdStart + 0.5f), 0f, length);
        puffStart = Mathf.Clamp(puffStart, 0f, Mathf.Max(0f, length - 0.5f));
        puffEnd = Mathf.Clamp(Mathf.Max(puffEnd, puffStart + 0.5f), 0f, length);
        report.AppendLine($"  → 拿著菸（循環）：{holdStart:0.00}–{holdEnd:0.00} 秒{Tag(HoldStartOverride)}");
        report.AppendLine($"  → 吸一口：{puffStart:0.00}–{puffEnd:0.00} 秒{Tag(PuffStartOverride)}（播完的那一刻吐煙）");

        // ── 遞菸：手伸最遠的時間 ──
        float reachRight = offerSamples.Max(s => s.RightReach);
        float reachLeft = offerSamples.Max(s => s.LeftReach);
        bool offerMirror = reachLeft > reachRight;
        Sample peak = offerMirror ? offerSamples.OrderByDescending(s => s.LeftReach).First()
                                  : offerSamples.OrderByDescending(s => s.RightReach).First();
        float reach = Mathf.Clamp(Pick(OfferReachOverride, peak.Time), 0.3f, Mathf.Max(0.3f, offerWhole.length - 0.3f));
        report.AppendLine($"\n■ 遞菸（{OfferPath}，全長 {offerWhole.length:0.00} 秒）");
        report.AppendLine($"  手往前伸最遠：右手 {reachRight:0.00} m、左手 {reachLeft:0.00} m → {(offerMirror ? "左手伸出，左右翻轉成右手" : "右手伸出")}");
        report.AppendLine("  右手往前的距離（每 0.25 秒）：" + string.Join(" ", offerSamples.Where((s, i) => i % 8 == 0)
                                                                   .Select(s => $"{s.Time:0.00}s={(offerMirror ? s.LeftReach : s.RightReach):0.00}")));
        report.AppendLine($"  → 遞出：0.00–{reach:0.00} 秒（停在最後一格）{Tag(OfferReachOverride)}；收回：{reach:0.00}–{offerWhole.length:0.00} 秒");

        // 第二輪：切成正式片段
        float smokeFps = smokeWhole.frameRate;
        float smokeFirst = WholeFirst(smokeImporter);
        smokeImporter.clipAnimations = new[]
        {
            MakeClip(GetTake(smokeImporter), ClipHold, smokeFirst + holdStart * smokeFps, smokeFirst + holdEnd * smokeFps, true, smokeMirror),
            MakeClip(GetTake(smokeImporter), ClipPuff, smokeFirst + puffStart * smokeFps, smokeFirst + puffEnd * smokeFps, false, smokeMirror),
        };
        smokeImporter.SaveAndReimport();

        float offerFps = offerWhole.frameRate;
        float offerFirst = WholeFirst(offerImporter);
        float offerLast = WholeLast(offerImporter);
        offerImporter.clipAnimations = new[]
        {
            MakeClip(GetTake(offerImporter), ClipOffer, offerFirst, offerFirst + reach * offerFps, false, offerMirror),
            MakeClip(GetTake(offerImporter), ClipOfferBack, offerFirst + reach * offerFps, offerLast, false, offerMirror),
        };
        offerImporter.SaveAndReimport();

        report.AppendLine("\n要調整裁切時間：改 NpcAnimationTools.cs 上方的 …Override 數字，再執行一次選單 1。");
        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("ANI05 1 完成", "NPC 動畫匯入設定完成。分析報告在 Console（請複製貼給 Claude）。\n下一步：Tools/Smokee/A - ANI05 2. 建立 NPC Animator Controller", "好");
    }

    private struct Sample
    {
        public float Time;
        public float RightToHead;
        public float LeftToHead;
        public float RightReach; // 右手在胸口前方多遠（公尺，角色正面方向）
        public float LeftReach;
    }

    /// <summary>
    /// 把動畫套在分析用角色上，每 1/30 秒記錄一次手到頭的距離、手往前伸的距離。
    /// 直接讀動畫裡的肌肉曲線、用 HumanPoseHandler 擺姿勢（編輯模式下 Animator 不會自己更新骨頭，2026-12-15 第一版因此讀到的全是同一個姿勢）。
    /// 身體的位置與朝向固定（面向 +Z），所以「往前」就是角色正面方向。
    /// </summary>
    private static List<Sample> SampleClip(AnimationClip clip, GameObject modelPrefab)
    {
        List<Sample> samples = new List<Sample>();
        GameObject go = Object.Instantiate(modelPrefab);
        go.hideFlags = HideFlags.HideAndDontSave;
        HumanPoseHandler handler = null;
        try
        {
            Animator animator = go.GetComponentInChildren<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                Debug.LogError("[NpcAnimationTools] 分析用角色沒有 Humanoid Animator：" + AnalyzeModelPath);
                return samples;
            }
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (chest == null)
            {
                chest = animator.GetBoneTransform(HumanBodyBones.Spine);
            }
            Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (head == null || chest == null || rightHand == null || leftHand == null)
            {
                Debug.LogError("[NpcAnimationTools] 分析用角色缺少頭、胸或手的骨頭");
                return samples;
            }

            // 動畫裡每條肌肉的曲線（名稱對不上的，例如手指，就維持 0）
            string[] muscleNames = HumanTrait.MuscleName;
            AnimationCurve[] muscleCurves = new AnimationCurve[muscleNames.Length];
            int found = 0;
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                int index = System.Array.IndexOf(muscleNames, binding.propertyName);
                if (index >= 0)
                {
                    muscleCurves[index] = AnimationUtility.GetEditorCurve(clip, binding);
                    found++;
                }
            }
            if (found == 0)
            {
                Debug.LogError("[NpcAnimationTools] 動畫 " + clip.name + " 裡讀不到 Humanoid 肌肉曲線");
                return samples;
            }

            handler = new HumanPoseHandler(animator.avatar, animator.transform);
            HumanPose pose = new HumanPose();
            handler.GetHumanPose(ref pose);
            Vector3 bodyPosition = pose.bodyPosition;
            Quaternion bodyRotation = Quaternion.identity;

            Transform root = animator.transform;
            for (float t = 0f; t <= clip.length + 0.0001f; t += SampleStep)
            {
                for (int i = 0; i < muscleCurves.Length; i++)
                {
                    pose.muscles[i] = muscleCurves[i] != null ? muscleCurves[i].Evaluate(t) : 0f;
                }
                pose.bodyPosition = bodyPosition;
                pose.bodyRotation = bodyRotation;
                handler.SetHumanPose(ref pose);
                Vector3 chestLocal = root.InverseTransformPoint(chest.position);
                samples.Add(new Sample
                {
                    Time = t,
                    RightToHead = Vector3.Distance(rightHand.position, head.position),
                    LeftToHead = Vector3.Distance(leftHand.position, head.position),
                    RightReach = root.InverseTransformPoint(rightHand.position).z - chestLocal.z,
                    LeftReach = root.InverseTransformPoint(leftHand.position).z - chestLocal.z,
                });
            }
        }
        finally
        {
            handler?.Dispose();
            Object.DestroyImmediate(go);
        }
        return samples;
    }

    /// <summary>找出符合條件的連續時段（開始、結束秒數）。</summary>
    private static List<(float start, float end)> FindRanges(List<Sample> samples, System.Func<Sample, bool> condition)
    {
        List<(float, float)> ranges = new List<(float, float)>();
        float start = -1f;
        for (int i = 0; i < samples.Count; i++)
        {
            bool ok = condition(samples[i]);
            if (ok && start < 0f)
            {
                start = samples[i].Time;
            }
            if (!ok && start >= 0f)
            {
                ranges.Add((start, samples[i - 1].Time));
                start = -1f;
            }
        }
        if (start >= 0f)
        {
            ranges.Add((start, samples[samples.Count - 1].Time));
        }
        return ranges;
    }

    private static float Pick(float overrideValue, float auto)
    {
        return overrideValue >= 0f ? overrideValue : auto;
    }

    private static string Tag(float overrideValue)
    {
        return overrideValue >= 0f ? "（手動指定）" : "（自動判斷）";
    }

    private static void Fail(string message)
    {
        Debug.LogError("[NpcAnimationTools] " + message);
        EditorUtility.DisplayDialog("ANI05", message, "好");
    }

    private static void ConfigureRig(ModelImporter importer, Avatar sourceAvatar)
    {
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
        importer.sourceAvatar = sourceAvatar;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importAnimation = true;
    }

    private static ModelImporterClipAnimation GetTake(ModelImporter importer)
    {
        ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
        return defaults != null && defaults.Length > 0 ? defaults[0] : null;
    }

    private static float WholeFirst(ModelImporter importer)
    {
        ModelImporterClipAnimation take = GetTake(importer);
        return take != null ? take.firstFrame : 0f;
    }

    private static float WholeLast(ModelImporter importer)
    {
        ModelImporterClipAnimation take = GetTake(importer);
        return take != null ? take.lastFrame : 30f;
    }

    /// <summary>建立裁切片段：根位移全部鎖進姿勢（NPC 的位置完全由程式決定，不會偏移、滑步）。</summary>
    private static ModelImporterClipAnimation MakeClip(ModelImporterClipAnimation take, string clipName,
        float firstFrame, float lastFrame, bool loop, bool mirror)
    {
        return new ModelImporterClipAnimation
        {
            takeName = take != null ? take.takeName : clipName,
            name = clipName,
            firstFrame = firstFrame,
            lastFrame = lastFrame,
            loopTime = loop,
            loopPose = loop,
            lockRootRotation = true,
            lockRootHeightY = true,
            lockRootPositionXZ = true,
            keepOriginalOrientation = true,
            keepOriginalPositionY = true,
            keepOriginalPositionXZ = true,
            mirror = mirror
        };
    }

    private static AnimationClip LoadClip(string path, string clipName)
    {
        return AssetDatabase.LoadAllAssetRepresentationsAtPath(path)
                            .OfType<AnimationClip>()
                            .FirstOrDefault(c => c.name == clipName);
    }

    // ───────────────────────────── 選單 2：建立 NPC Animator Controller ─────────────────────────────

    /// <summary>建立（或在原地重建）NpcAnimator.controller、上半身遮罩與 ANI06 通用欄位的空白片段。</summary>
    [MenuItem("Tools/Smokee/A - ANI05 2. 建立 NPC Animator Controller")]
    public static void BuildController()
    {
        StringBuilder report = new StringBuilder("【ANI05 2. 建立 NPC Animator Controller】\n");

        AvatarMask upperMask = SetupMask(UpperMaskPath, new[]
        {
            AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head,
            AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
            AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers,
            AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK
        });
        AnimationClip placeholderOnce = SetupPlaceholder(PlaceholderOncePath, false);
        AnimationClip placeholderLoop = SetupPlaceholder(PlaceholderLoopPath, true);

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        }
        ClearController(controller);

        controller.AddParameter(ParamSpeed, AnimatorControllerParameterType.Float);
        controller.AddParameter(ParamSmoking, AnimatorControllerParameterType.Bool);
        controller.AddParameter(ParamPuff, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamOffering, AnimatorControllerParameterType.Bool);
        controller.AddParameter(ParamSmokeSpeed, AnimatorControllerParameterType.Float);
        controller.AddParameter(ParamActionOnce, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamActionLoop, AnimatorControllerParameterType.Bool);
        controller.AddParameter(ParamAttack, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamAttackType, AnimatorControllerParameterType.Int);
        controller.AddParameter(ParamAttackSpeed, AnimatorControllerParameterType.Float);
        AnimatorControllerParameter[] parameters = controller.parameters;
        foreach (AnimatorControllerParameter parameter in parameters)
        {
            if (parameter.name == ParamSmokeSpeed || parameter.name == ParamAttackSpeed) parameter.defaultFloat = 1f;
        }
        controller.parameters = parameters;

        BuildBaseLayer(controller, report);
        BuildUpperLayer(controller, upperMask, placeholderOnce, placeholderLoop, report);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        report.AppendLine("完成：" + ControllerPath);
        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("ANI05 2 完成", "NPC Animator Controller 建立完成。報告在 Console。\n下一步：Tools/Smokee/A - ANI05 3. 建立 NPC 動畫測試場景", "好");
    }

    /// <summary>圖層 0：全身待機／走／跑（1D Blend Tree，依 Speed 公尺／秒）。</summary>
    private static void BuildBaseLayer(AnimatorController controller, StringBuilder report)
    {
        AnimatorStateMachine sm = AddLayer(controller, "Base", null);
        BlendTree tree = new BlendTree
        {
            name = "Locomotion",
            blendType = BlendTreeType.Simple1D,
            blendParameter = ParamSpeed,
            useAutomaticThresholds = false,
            hideFlags = HideFlags.HideInHierarchy
        };
        AssetDatabase.AddObjectToAsset(tree, controller);
        AddChild(tree, HodaartClip("Idle.anim"), 0f, "Idle（素材包）", report);
        AddChild(tree, HodaartClip("Walking.anim"), WalkSpeed, "Walking（素材包）", report);
        AddChild(tree, HodaartClip("Running.anim"), RunSpeed, "Running（素材包）", report);

        AnimatorState locomotion = AddState(sm, "Locomotion", tree, new Vector3(300f, 100f, 0f), null);
        sm.defaultState = locomotion;
    }

    private static void AddChild(BlendTree tree, Motion motion, float threshold, string label, StringBuilder report)
    {
        if (motion == null)
        {
            report.AppendLine("⚠ 找不到動畫：" + label);
            return;
        }
        tree.AddChild(motion, threshold);
    }

    /// <summary>圖層 1：上半身（吸菸、吸一口、遞菸、ANI06 通用欄位）。空狀態 = 顯示全身層。</summary>
    private static void BuildUpperLayer(AnimatorController controller, AvatarMask upperMask,
        AnimationClip placeholderOnce, AnimationClip placeholderLoop, StringBuilder report)
    {
        AnimatorStateMachine sm = AddLayer(controller, "UpperBody", upperMask);

        AnimatorState empty = AddState(sm, "Empty", null, new Vector3(300f, 0f, 0f), null);
        AnimatorState hold = AddState(sm, "SmokeHold", LoadClip(SmokePath, ClipHold), new Vector3(300f, 150f, 0f), report);
        AnimatorState puff = AddState(sm, "SmokePuff", LoadClip(SmokePath, ClipPuff), new Vector3(600f, 150f, 0f), report);
        AnimatorState offer = AddState(sm, "Offer", LoadClip(OfferPath, ClipOffer), new Vector3(0f, 250f, 0f), report);
        AnimatorState offerBack = AddState(sm, "OfferBack", LoadClip(OfferPath, ClipOfferBack), new Vector3(300f, 300f, 0f), report);
        AnimatorState actionOnce = AddState(sm, "ActionOnce", placeholderOnce, new Vector3(650f, 0f, 0f), report);
        AnimatorState actionLoop = AddState(sm, "ActionLoop", placeholderLoop, new Vector3(650f, 300f, 0f), report);
        sm.defaultState = empty;

        hold.speedParameterActive = true;
        hold.speedParameter = ParamSmokeSpeed;
        puff.speedParameterActive = true;
        puff.speedParameter = ParamSmokeSpeed;

        // 吸菸
        AddTransition(empty, hold, 0.3f).AddCondition(AnimatorConditionMode.If, 0f, ParamSmoking);
        AddTransition(hold, empty, 0.3f).AddCondition(AnimatorConditionMode.IfNot, 0f, ParamSmoking);
        AddTransition(hold, puff, 0.25f).AddCondition(AnimatorConditionMode.If, 0f, ParamPuff);
        AddTransition(puff, empty, 0.3f).AddCondition(AnimatorConditionMode.IfNot, 0f, ParamSmoking);
        AddTransition(puff, hold, 0.25f, 1f);

        // 遞菸：伸出去後停在最後一格，Offering = false 才收回
        AnimatorStateTransition toOffer = AddAnyTransition(sm, offer, 0.3f);
        toOffer.AddCondition(AnimatorConditionMode.If, 0f, ParamOffering);
        AddTransition(offer, offerBack, 0.15f).AddCondition(AnimatorConditionMode.IfNot, 0f, ParamOffering);
        AddTransition(offerBack, hold, 0.25f, 0.9f).AddCondition(AnimatorConditionMode.If, 0f, ParamSmoking);
        AddTransition(offerBack, empty, 0.25f, 0.9f).AddCondition(AnimatorConditionMode.IfNot, 0f, ParamSmoking);

        // ANI06 通用欄位（片段由 NpcAnimationDriver.PlayAction 在執行時換成 B 的動畫）
        AddAnyTransition(sm, actionOnce, 0.2f).AddCondition(AnimatorConditionMode.If, 0f, ParamActionOnce);
        AddTransition(actionOnce, hold, 0.2f, 0.9f).AddCondition(AnimatorConditionMode.If, 0f, ParamSmoking);
        AddTransition(actionOnce, empty, 0.2f, 0.9f).AddCondition(AnimatorConditionMode.IfNot, 0f, ParamSmoking);
        AddAnyTransition(sm, actionLoop, 0.2f).AddCondition(AnimatorConditionMode.If, 0f, ParamActionLoop);
        AnimatorStateTransition loopToHold = AddTransition(actionLoop, hold, 0.2f);
        loopToHold.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamActionLoop);
        loopToHold.AddCondition(AnimatorConditionMode.If, 0f, ParamSmoking);
        AnimatorStateTransition loopToEmpty = AddTransition(actionLoop, empty, 0.2f);
        loopToEmpty.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamActionLoop);
        loopToEmpty.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamSmoking);

        // ANI07–09 揮打（Attack 觸發 + AttackType 1 拐杖／2 棒棒糖／3 衣架；速度 AttackSpeed）
        BuildAttackStates(sm, hold, empty, report);
    }

    private static AnimationClip HodaartClip(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<AnimationClip>(HodaartAnimFolder + "/" + fileName);
    }

    private static AnimationClip SetupPlaceholder(string path, bool loop)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = new AnimationClip { frameRate = 30f };
            AssetDatabase.CreateAsset(clip, path);
        }
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        settings.stopTime = 1f;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static AvatarMask SetupMask(string path, AvatarMaskBodyPart[] activeParts)
    {
        AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
        bool create = mask == null;
        if (create)
        {
            mask = new AvatarMask();
        }
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
        {
            AvatarMaskBodyPart part = (AvatarMaskBodyPart)i;
            mask.SetHumanoidBodyPartActive(part, activeParts.Contains(part));
        }
        mask.transformCount = 0;
        if (create)
        {
            AssetDatabase.CreateAsset(mask, path);
        }
        else
        {
            EditorUtility.SetDirty(mask);
        }
        return mask;
    }

    /// <summary>清空 Controller 的參數、圖層與裡面的狀態（保留 Controller 本身，GUID 不變）。</summary>
    private static void ClearController(AnimatorController controller)
    {
        foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
        {
            if (sub == null || sub == controller)
            {
                continue;
            }
            if (sub is AnimatorStateMachine || sub is AnimatorState || sub is AnimatorTransitionBase
                || sub is BlendTree || sub is StateMachineBehaviour)
            {
                Object.DestroyImmediate(sub, true);
            }
        }
        controller.layers = new AnimatorControllerLayer[0];
        controller.parameters = new AnimatorControllerParameter[0];
    }

    private static AnimatorStateMachine AddLayer(AnimatorController controller, string layerName, AvatarMask mask)
    {
        AnimatorStateMachine stateMachine = new AnimatorStateMachine
        {
            name = layerName,
            hideFlags = HideFlags.HideInHierarchy
        };
        AssetDatabase.AddObjectToAsset(stateMachine, controller);
        controller.AddLayer(new AnimatorControllerLayer
        {
            name = layerName,
            stateMachine = stateMachine,
            avatarMask = mask,
            blendingMode = AnimatorLayerBlendingMode.Override,
            defaultWeight = 1f
        });
        return stateMachine;
    }

    private static AnimatorState AddState(AnimatorStateMachine stateMachine, string stateName, Motion motion, Vector3 position,
        StringBuilder report)
    {
        AnimatorState state = stateMachine.AddState(stateName, position);
        state.motion = motion;
        state.writeDefaultValues = false;
        if (motion == null && report != null)
        {
            report.AppendLine("⚠ 狀態「" + stateName + "」找不到動畫片段（請先執行選單 1）");
        }
        return state;
    }

    private static AnimatorStateTransition AddTransition(AnimatorState from, AnimatorState to, float duration, float exitTime = -1f)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.duration = duration;
        transition.hasExitTime = exitTime >= 0f;
        if (exitTime >= 0f) transition.exitTime = exitTime;
        return transition;
    }

    private static AnimatorStateTransition AddAnyTransition(AnimatorStateMachine stateMachine, AnimatorState to, float duration)
    {
        AnimatorStateTransition transition = stateMachine.AddAnyStateTransition(to);
        transition.duration = duration;
        transition.hasExitTime = false;
        transition.canTransitionToSelf = false;
        return transition;
    }

    // ───────────────────────────── 選單 3：建立 NPC 動畫測試場景 ─────────────────────────────

    private static readonly (string label, string prefab, Vector3 position, float yaw, bool smokeOnStart)[] TestNpcs =
    {
        ("P02 開場朋友", "P02_Friend/CharacterVisual_P02_Friend.prefab", new Vector3(0f, 0f, 0f), 0f, false),
        ("P04 爸爸", "P04_Dad/CharacterVisual_P04_Dad.prefab", new Vector3(-3f, 0f, -2f), 20f, true),
        ("P06 朋友A", "P06_ClubFriendA/CharacterVisual_P06_ClubFriendA.prefab", new Vector3(-1.2f, 0f, -3f), 0f, true),
        ("P07 朋友B", "P07_ClubFriendB/CharacterVisual_P07_ClubFriendB.prefab", new Vector3(1.2f, 0f, -3f), 0f, true),
        ("P09 阿公", "P09_Grandpa/CharacterVisual_P09_Grandpa.prefab", new Vector3(3f, 0f, -2f), -20f, true),
    };
    private const string TargetPrefab = "P01_Player/CharacterVisual_P01_Player.prefab";

    /// <summary>建立 TestScene_A_NpcAnim：5 位會吸菸的角色、1 位遞菸對象（P01），加上測試按鍵。</summary>
    [MenuItem("Tools/Smokee/A - ANI05 3. 建立 NPC 動畫測試場景")]
    public static void CreateTestScene()
    {
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        GameObject cigarette = AssetDatabase.LoadAssetAtPath<GameObject>(CigarettePrefabPath);
        GameObject targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFolder + "/" + TargetPrefab);
        if (controller == null || cigarette == null || targetPrefab == null)
        {
            Fail("找不到 NpcAnimator.controller、Item_Cigarette 或 P01 外觀 Prefab。\n請先執行選單 1、2。");
            return;
        }
        if (File.Exists(TestScenePath)
            && !EditorUtility.DisplayDialog("ANI05 3", "測試場景已經存在，要重新建立嗎？（場景裡手動調整過的東西會不見）", "重新建立", "取消"))
        {
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(4f, 1f, 4f);

        // 遞菸的對象（玩家外觀，不加任何腳本）
        GameObject target = new GameObject("OfferTarget_P01");
        target.transform.position = new Vector3(0f, 0f, 1.6f);
        target.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        ((GameObject)PrefabUtility.InstantiatePrefab(targetPrefab, scene)).transform.SetParent(target.transform, false);

        List<NpcAnimationDriver> drivers = new List<NpcAnimationDriver>();
        StringBuilder missing = new StringBuilder();
        foreach (var npc in TestNpcs)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFolder + "/" + npc.prefab);
            if (prefab == null)
            {
                missing.AppendLine(npc.prefab);
                continue;
            }
            GameObject root = new GameObject("NPC_" + npc.label);
            root.transform.position = npc.position;
            root.transform.rotation = Quaternion.Euler(0f, npc.yaw, 0f);
            ((GameObject)PrefabUtility.InstantiatePrefab(prefab, scene)).transform.SetParent(root.transform, false);

            NpcAnimationDriver driver = root.AddComponent<NpcAnimationDriver>();
            SerializedObject so = new SerializedObject(driver);
            so.FindProperty("_controller").objectReferenceValue = controller;
            so.FindProperty("_cigarettePrefab").objectReferenceValue = cigarette;
            so.FindProperty("_smokeOnStart").boolValue = npc.smokeOnStart;
            so.ApplyModifiedPropertiesWithoutUndo();
            drivers.Add(driver);
        }

        GameObject testRoot = new GameObject("NpcAnimTest");
        NpcAnimTestDriver testDriver = testRoot.AddComponent<NpcAnimTestDriver>();
        SerializedObject testSo = new SerializedObject(testDriver);
        SerializedProperty list = testSo.FindProperty("_npcs");
        list.arraySize = drivers.Count;
        for (int i = 0; i < drivers.Count; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = drivers[i];
        }
        testSo.FindProperty("_offerTarget").objectReferenceValue = target.transform;
        testSo.FindProperty("_testActionClip").objectReferenceValue = HodaartClip("Greeting.anim");
        testSo.ApplyModifiedPropertiesWithoutUndo();

        Camera camera = Object.FindFirstObjectByType<Camera>();
        if (camera != null)
        {
            camera.transform.position = new Vector3(2.5f, 2.2f, 4.5f);
            camera.transform.LookAt(new Vector3(0f, 1f, -1f));
        }

        EditorSceneManager.SaveScene(scene, TestScenePath);
        Selection.activeGameObject = testRoot;

        string message = "測試場景已建立：" + TestScenePath + "\n按 Play 後照畫面左上角的按鍵測試。"
                         + (missing.Length > 0 ? "\n\n⚠ 找不到這些角色：\n" + missing : "");
        Debug.Log("【ANI05 3】" + message);
        EditorUtility.DisplayDialog("ANI05 3 完成", message, "好");
    }

    // ───────────────────────────── 選單 4：GameScene 的 NPC 加上動畫 ─────────────────────────────

    private const string GameScenePath = "Assets/_Project/Scenes/GameScene.unity";

    /// <summary>GameScene 的 NPC 名稱、一開始要不要吸菸（開場朋友由開場程式控制，不自己吸）。</summary>
    private static readonly (string name, bool smokeOnStart)[] SceneNpcs =
    {
        ("NPC_Boy", true),
        ("NPC_Father", true),
        ("NPC_Girl", true),
        ("NPC_Friend a", true),
        ("NPC_Friend b", true),
        ("NPC_Grandma", true),
        ("NPC_Grandpa", true),
        ("SmokingNPC", false),
    };

    /// <summary>
    /// 在 GameScene 已經換成角色模型的 NPC 根物件加上 NpcAnimationDriver（填好 NpcAnimator.controller）。
    /// 還是膠囊的 NPC 略過；已經有元件的只補參照。不生成香菸（手上本來就有 HeldCigarette 的才會吸菸）。
    /// 不會自動存檔：請檢查後按 Ctrl + S。GameScene 是 B 的檔案（A 已授權），改完請通知 B。
    /// </summary>
    [MenuItem("Tools/Smokee/A - ANI05 4. GameScene 的 NPC 加上動畫")]
    public static void AddDriversToGameScene()
    {
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        if (controller == null)
        {
            Fail("找不到 NpcAnimator.controller，請先執行選單 1、2。");
            return;
        }
        if (!EditorUtility.DisplayDialog("ANI05 4",
                "會打開 GameScene，在已經換成角色模型的 NPC 加上 NPC 動畫元件：\n" +
                string.Join("、", SceneNpcs.Select(n => n.name)) + "\n\n" +
                "・還是膠囊的 NPC 會略過\n・不會自動存檔，請檢查後按 Ctrl + S\n・GameScene 是 B 的檔案，改完請通知 B",
                "開始", "取消"))
        {
            return;
        }

        if (EditorSceneManager.GetActiveScene().path != GameScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        }
        StringBuilder report = new StringBuilder("【ANI05 4. GameScene 的 NPC 加上動畫】\n");
        AddDriversInActiveScene(controller, report);
        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("ANI05 4 完成", report.ToString(), "好");
    }

    /// <summary>在目前開著的場景（GameScene）裡，已經有角色模型的 NPC 加上 NpcAnimationDriver。不存檔。</summary>
    private static void AddDriversInActiveScene(RuntimeAnimatorController controller, StringBuilder report)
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

        int added = 0;
        foreach (var npc in SceneNpcs)
        {
            if (!byName.TryGetValue(npc.name, out Transform target))
            {
                report.AppendLine("⚠ 找不到：" + npc.name);
                continue;
            }
            Animator animator = target.GetComponentInChildren<Animator>(true);
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                report.AppendLine("略過（還沒換成角色模型）：" + npc.name);
                continue;
            }

            NpcAnimationDriver driver = target.GetComponent<NpcAnimationDriver>();
            bool isNew = driver == null;
            if (isNew)
            {
                driver = Undo.AddComponent<NpcAnimationDriver>(target.gameObject);
            }
            SerializedObject so = new SerializedObject(driver);
            so.FindProperty("_animator").objectReferenceValue = animator;
            so.FindProperty("_controller").objectReferenceValue = controller;
            so.FindProperty("_smokeOnStart").boolValue = npc.smokeOnStart;
            so.ApplyModifiedProperties();
            animator.applyRootMotion = false;
            EditorUtility.SetDirty(animator);

            bool hasCigarette = target.GetComponentInChildren<HeldCigarette>(true) != null;
            report.AppendLine((isNew ? "完成：" : "已經有元件，補參照：") + npc.name
                              + (hasCigarette ? (npc.smokeOnStart ? "（手上有菸，一開始就吸菸）" : "（手上有菸，等開場程式控制）") : "（沒有菸，只有走跑）"));
            added++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        report.AppendLine("\n共處理 " + added + " 位。還沒存檔：檢查後請按 Ctrl + S。");
    }

    // ───────────────────────────── 選單 5：還是膠囊的 NPC 換成角色模型＋加上動畫 ─────────────────────────────

    private const string SmokerFolder = "Assets/_Project/Prefabs/Smokers";
    private const string ModelChildName = "Model";
    private const string GarageFriendModel = "P02_Friend/CharacterVisual_P02_Friend.prefab";

    /// <summary>第三階段 4 位吸菸者：B 的外觀 Prefab、A 的外層 Prefab、要換上的角色。</summary>
    private static readonly (string key, string character)[] PhaseThreeSmokers =
    {
        ("Dad", "P04_Dad/CharacterVisual_P04_Dad.prefab"),
        ("FriendA", "P06_ClubFriendA/CharacterVisual_P06_ClubFriendA.prefab"),
        ("FriendB", "P07_ClubFriendB/CharacterVisual_P07_ClubFriendB.prefab"),
        ("Grandpa", "P09_Grandpa/CharacterVisual_P09_Grandpa.prefab"),
    };

    /// <summary>
    /// 1. 第三階段 4 位吸菸者：B 的 SmokerNPCVisual_○○.prefab 關掉膠囊 Placeholder_Body、放入角色模型（子物件 Model，腳底在原點）；
    ///    A 的 SmokerNPC_○○.prefab 根物件加上 NpcAnimationDriver（BOSS 戰開始才吸菸，由 SmokerNPC 控制）。
    /// 2. GameScene 車庫朋友 SmokingNPC：關掉膠囊的外觀（MeshRenderer，碰撞體與煙霧不動），放入 P02 模型（子物件 Visual，腳底對齊膠囊底部、面向玩家），加上 NpcAnimationDriver。
    /// 3. 再跑一次選單 4 的內容（GameScene 已有模型的 NPC 都加上動畫）。
    /// Prefab 會直接存檔；GameScene 不會自動存檔（請檢查後按 Ctrl + S）。B 的 Prefab 與 GameScene 是 B 的檔案（A 已授權），改完請通知 B。
    /// </summary>
    [MenuItem("Tools/Smokee/A - ANI05 5. 還是膠囊的 NPC 換成角色模型並加上動畫")]
    public static void SwapCapsuleNpcs()
    {
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        if (controller == null)
        {
            Fail("找不到 NpcAnimator.controller，請先執行選單 1、2。");
            return;
        }
        if (!EditorUtility.DisplayDialog("ANI05 5",
                "會做這些事：\n" +
                "1. 第三階段 4 位吸菸者（爸爸、朋友 A、B、阿公）的外觀 Prefab：關掉膠囊、放入角色模型（Prefab 會直接存檔）\n" +
                "2. 4 個 SmokerNPC Prefab 加上 NPC 動畫元件\n" +
                "3. GameScene 車庫朋友 SmokingNPC：關掉膠囊外觀、放入 P02 模型、加上動畫\n" +
                "4. GameScene 其他已有模型的 NPC 也補上動畫\n\n" +
                "GameScene 不會自動存檔，請檢查後按 Ctrl + S。改完請通知 B。",
                "開始", "取消"))
        {
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        StringBuilder report = new StringBuilder("【ANI05 5. 膠囊 NPC 換成角色模型並加上動畫】\n");

        // 1、2. 第三階段吸菸者（Prefab）
        foreach (var smoker in PhaseThreeSmokers)
        {
            SwapSmokerVisual(smoker.key, smoker.character, report);
            AddDriverToSmokerPrefab(smoker.key, controller, report);
        }
        AssetDatabase.SaveAssets();

        // 3、4. GameScene
        if (EditorSceneManager.GetActiveScene().path != GameScenePath)
        {
            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        }
        SwapGarageFriend(report);
        report.AppendLine();
        AddDriversInActiveScene(controller, report);

        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("ANI05 5 完成", report.ToString(), "好");
    }

    /// <summary>B 的 SmokerNPCVisual_○○：關掉 Placeholder_Body，放入角色模型（已經放過就略過）。</summary>
    private static void SwapSmokerVisual(string key, string characterPath, StringBuilder report)
    {
        string path = SmokerFolder + "/SmokerNPCVisual_" + key + ".prefab";
        GameObject character = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFolder + "/" + characterPath);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null || character == null)
        {
            report.AppendLine("⚠ 找不到 " + path + " 或 " + characterPath);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            if (root.transform.Find(ModelChildName) != null)
            {
                report.AppendLine("略過（已經有模型）：" + path);
                return;
            }
            Transform placeholder = root.transform.Find("Placeholder_Body");
            if (placeholder != null)
            {
                placeholder.gameObject.SetActive(false);
            }
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(character, root.transform);
            model.name = ModelChildName;
            model.transform.localPosition = Vector3.zero; // 膠囊底部在原點，角色腳底也在原點
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            report.AppendLine("完成：" + path + " ← " + character.name + (placeholder != null ? "（膠囊已關掉）" : ""));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>A 的 SmokerNPC_○○：根物件加上 NpcAnimationDriver（不一開始吸菸，由 SmokerNPC.OnBeganSmoking 開始）。</summary>
    private static void AddDriverToSmokerPrefab(string key, RuntimeAnimatorController controller, StringBuilder report)
    {
        string path = SmokerFolder + "/SmokerNPC_" + key + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            report.AppendLine("⚠ 找不到 " + path);
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            NpcAnimationDriver driver = root.GetComponent<NpcAnimationDriver>();
            bool isNew = driver == null;
            if (isNew)
            {
                driver = root.AddComponent<NpcAnimationDriver>();
            }
            SerializedObject so = new SerializedObject(driver);
            so.FindProperty("_controller").objectReferenceValue = controller;
            so.FindProperty("_smokeOnStart").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            report.AppendLine((isNew ? "完成：" : "已經有元件，補參照：") + path + " 加上 NPC 動畫");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>GameScene 車庫朋友：關掉膠囊外觀，放入 P02 模型（子物件 Visual）。已經有 Visual 就略過。</summary>
    private static void SwapGarageFriend(StringBuilder report)
    {
        GameObject friend = null;
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "SmokingNPC") { friend = t.gameObject; break; }
            }
            if (friend != null) break;
        }
        GameObject character = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFolder + "/" + GarageFriendModel);
        if (friend == null || character == null)
        {
            report.AppendLine("⚠ GameScene 找不到 SmokingNPC 或 P02 模型");
            return;
        }
        if (friend.transform.Find("Visual") != null)
        {
            report.AppendLine("略過（車庫朋友已經有模型）：SmokingNPC");
            return;
        }

        // 膠囊：子物件裡有 MeshRenderer 的 Capsule（沒有就用根物件自己的）
        MeshRenderer capsuleRenderer = null;
        foreach (MeshRenderer r in friend.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (r.GetComponent<HeldCigarette>() == null && r.GetComponentInParent<HeldCigarette>() == null
                && r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null
                && r.GetComponent<MeshFilter>().sharedMesh.name == "Capsule")
            {
                capsuleRenderer = r;
                break;
            }
        }
        if (capsuleRenderer == null)
        {
            report.AppendLine("⚠ 車庫朋友 SmokingNPC 底下找不到膠囊外觀，沒有換模型");
            return;
        }

        Bounds bounds = capsuleRenderer.bounds;
        Vector3 bottom = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

        // 面向玩家（找不到玩家就照膠囊的正面）
        Vector3 forward = capsuleRenderer.transform.forward;
        PlayerController player = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
        if (player != null)
        {
            Vector3 toPlayer = player.transform.position - bottom;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.01f) forward = toPlayer.normalized;
        }
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;

        Undo.RecordObject(capsuleRenderer, "關掉車庫朋友膠囊外觀");
        capsuleRenderer.enabled = false; // 只關外觀；碰撞體、煙霧等元件不動

        GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(character, friend.scene);
        Undo.RegisterCreatedObjectUndo(visual, "建立 Visual");
        visual.name = "Visual";
        visual.transform.SetParent(friend.transform, false);
        visual.transform.SetPositionAndRotation(bottom, Quaternion.LookRotation(forward.normalized, Vector3.up));
        Vector3 s = friend.transform.lossyScale;
        visual.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, s.x), 1f / Mathf.Max(0.0001f, s.y), 1f / Mathf.Max(0.0001f, s.z));

        report.AppendLine("完成：GameScene SmokingNPC ← " + character.name + "（膠囊外觀已關掉，面向" + (player != null ? "玩家" : "原本的正面") + "）");
    }

    // ───────────────────────────── 選單 6：路人換成模型 ─────────────────────────────

    private const string PasserbyFolder = CharacterFolder + "/Passersby";
    private const string ItemFolder = "Assets/_Project/Prefabs/Items";

    /// <summary>開場三位路人：OpeningSequence 的路人名單名稱、新物件名稱、角色、手上道具、站在共用路人的哪一側（公尺，往共用路人的右邊）。</summary>
    private static readonly (string role, string objectName, string character, string prop, float side)[] OpeningPassersby =
    {
        ("老奶奶", "Passerby_Grandma", "P08_Grandma/CharacterVisual_P08_Grandma.prefab", "Item_Cane", 1.3f),
        ("小朋友", "Passerby_Kid", "P03_Boy/CharacterVisual_P03_Boy.prefab", "Item_Lollipop", 2.4f),
        ("媽媽", "Passerby_Mom", "P10_Mom/CharacterVisual_P10_Mom.prefab", "Item_Hanger", -1.3f),
    };

    /// <summary>
    /// GameScene（不自動存檔）：
    /// 1. AmbientPedestrians（路上走來走去的路人）：外觀名單放入 9 個路人 Prefab、人數改成 9（之後生成的就是模型，不再是膠囊）。
    /// 2. 共用路人 Passerby（車庫外）：關掉膠囊外觀，放入路人模型＋NPC 動畫。
    /// 3. 開場三位路人（老奶奶、小朋友、媽媽）：在共用路人旁邊建立角色模型＋手上道具（拐杖、棒棒糖、衣架）＋NPC 動畫，
    ///    填進 OpeningSequence 的路人名單（passerbyTransform、attackProp）與 PrologueSequence 的巷子路人（_alleyPassersby）。
    /// 已經做過的部分會略過。OpeningSequence、PrologueSequence、GameScene 是 B 的（A 已授權），改完請通知 B。
    /// </summary>
    [MenuItem("Tools/Smokee/A - ANI05 6. 路人換成角色模型並加上動畫")]
    public static void SwapPassersby()
    {
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        if (controller == null)
        {
            Fail("找不到 NpcAnimator.controller，請先執行選單 1、2。");
            return;
        }
        if (!EditorUtility.DisplayDialog("ANI05 6",
                "會在 GameScene 做這些事：\n" +
                "1. 路上走來走去的路人改用 9 個路人模型（人數 9）\n" +
                "2. 車庫外的共用路人換成路人模型\n" +
                "3. 建立開場三位路人（老奶奶拿拐杖、小朋友拿棒棒糖、媽媽拿衣架），填進開場與序章的路人名單\n\n" +
                "不會自動存檔，請檢查後按 Ctrl + S。改完請通知 B。",
                "開始", "取消"))
        {
            return;
        }
        if (EditorSceneManager.GetActiveScene().path != GameScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        }
        var scene = EditorSceneManager.GetActiveScene();
        StringBuilder report = new StringBuilder("【ANI05 6. 路人換成角色模型】\n");

        // 1. 路上的路人
        AmbientPedestrians pedestrians = Object.FindFirstObjectByType<AmbientPedestrians>(FindObjectsInactive.Include);
        if (pedestrians == null)
        {
            report.AppendLine("⚠ 找不到 AmbientPedestrians");
        }
        else
        {
            List<GameObject> prefabs = new List<GameObject>();
            for (int i = 1; i <= 9; i++)
            {
                GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>($"{PasserbyFolder}/CharacterVisual_Passerby{i:00}.prefab");
                if (p != null) prefabs.Add(p);
            }
            SerializedObject so = new SerializedObject(pedestrians);
            SerializedProperty list = so.FindProperty("_visualPrefabs");
            list.arraySize = prefabs.Count;
            for (int i = 0; i < prefabs.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
            }
            so.FindProperty("_count").intValue = Mathf.Max(prefabs.Count, so.FindProperty("_count").intValue);
            so.ApplyModifiedProperties();
            report.AppendLine($"完成：路上的路人改用 {prefabs.Count} 個路人模型，人數 {so.FindProperty("_count").intValue}");
        }

        // 2. 共用路人
        OpeningSequence opening = Object.FindFirstObjectByType<OpeningSequence>(FindObjectsInactive.Include);
        if (opening == null || opening.passerby == null)
        {
            report.AppendLine("⚠ 找不到 OpeningSequence 或它的共用路人 passerby，開場路人沒有處理");
            Finish(scene, report);
            return;
        }
        Transform shared = opening.passerby;
        GameObject sharedModel = AssetDatabase.LoadAssetAtPath<GameObject>(PasserbyFolder + "/CharacterVisual_Passerby01.prefab");
        Vector3 sharedFeet = shared.position;
        MeshRenderer sharedCapsule = FindCapsuleRenderer(shared);
        if (sharedCapsule != null)
        {
            sharedFeet = new Vector3(sharedCapsule.bounds.center.x, sharedCapsule.bounds.min.y, sharedCapsule.bounds.center.z);
        }
        if (shared.Find("Visual") != null)
        {
            report.AppendLine("略過（共用路人已經有模型）：" + shared.name);
        }
        else if (sharedCapsule == null || sharedModel == null)
        {
            report.AppendLine("⚠ 共用路人找不到膠囊外觀或路人模型，沒有換");
        }
        else
        {
            Undo.RecordObject(sharedCapsule, "關掉共用路人膠囊外觀");
            sharedCapsule.enabled = false;
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(sharedModel, scene);
            Undo.RegisterCreatedObjectUndo(visual, "共用路人模型");
            visual.name = "Visual";
            visual.transform.SetParent(shared, false);
            visual.transform.SetPositionAndRotation(sharedFeet, Quaternion.LookRotation(FlatForward(shared), Vector3.up));
            visual.transform.localScale = InverseLossy(shared);
            AddDriver(shared.gameObject, visual.GetComponentInChildren<Animator>(true), controller);
            report.AppendLine("完成：共用路人 " + shared.name + " ← " + sharedModel.name + "（膠囊外觀已關掉）");
        }

        // 3. 開場三位路人
        SerializedObject openingSo = new SerializedObject(opening);
        SerializedProperty profiles = openingSo.FindProperty("_passerbyProfiles");
        List<GameObject> alley = new List<GameObject>();
        Vector3 right = Vector3.Cross(Vector3.up, FlatForward(shared)).normalized;

        foreach (var info in OpeningPassersby)
        {
            int index = -1;
            for (int i = 0; i < profiles.arraySize; i++)
            {
                if (profiles.GetArrayElementAtIndex(i).FindPropertyRelative("roleName").stringValue == info.role) index = i;
            }
            if (index < 0)
            {
                report.AppendLine("⚠ 開場路人名單裡沒有「" + info.role + "」");
                continue;
            }
            SerializedProperty profile = profiles.GetArrayElementAtIndex(index);

            GameObject existing = GameObject.Find(info.objectName);
            if (existing != null)
            {
                alley.Add(existing);
                report.AppendLine("略過（已經建立）：" + info.objectName);
                continue;
            }
            GameObject character = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFolder + "/" + info.character);
            GameObject propPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ItemFolder + "/" + info.prop + ".prefab");
            if (character == null)
            {
                report.AppendLine("⚠ 找不到角色：" + info.character);
                continue;
            }

            GameObject root = new GameObject(info.objectName);
            Undo.RegisterCreatedObjectUndo(root, "建立開場路人");
            SceneManager_MoveToScene(root, scene);
            root.transform.SetPositionAndRotation(sharedFeet + right * info.side, Quaternion.LookRotation(FlatForward(shared), Vector3.up));

            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(character, scene);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform, false);
            Animator animator = visual.GetComponentInChildren<Animator>(true);
            AddDriver(root, animator, controller);

            // 道具放在根物件底下（不是手骨頭底下）：開場程式會移動它的 localPosition 做出「打過去」的動作
            Transform prop = null;
            if (propPrefab != null)
            {
                float height = ModelHeight(visual);
                GameObject propGo = (GameObject)PrefabUtility.InstantiatePrefab(propPrefab, scene);
                propGo.name = "AttackProp_" + info.prop;
                propGo.transform.SetParent(root.transform, false);
                float gripHeight = info.prop == "Item_Cane" ? Mathf.Max(0.82f, height * 0.5f) : height * 0.5f;
                propGo.transform.localPosition = new Vector3(0.3f, gripHeight, 0.15f);
                propGo.transform.localRotation = Quaternion.identity;
                prop = propGo.transform;
            }

            profile.FindPropertyRelative("passerbyTransform").objectReferenceValue = root.transform;
            profile.FindPropertyRelative("attackProp").objectReferenceValue = prop;
            alley.Add(root);
            report.AppendLine("完成：" + info.role + " → " + info.objectName + "（" + character.name + (prop != null ? "，拿 " + info.prop : "，⚠ 找不到道具 " + info.prop) + "）");
        }
        openingSo.ApplyModifiedProperties();

        // A 12/16：三位路人一開始藏起來、只有被選到的出現，所以不填進序章的巷子路人名單（序章一開始會把名單裡的全部打開）；隱藏請執行選單 7
        Finish(scene, report);
    }

    // ───────────────────────────── 選單 7：開場路人用完自動隱藏 ─────────────────────────────

    /// <summary>
    /// GameScene（不自動存檔）：開場三位路人加上 HideAfterOpening（序章、開場看得到，進入遊戲後藏起來）；
    /// 車庫外共用路人加上 HideAfterOpening 並勾「一開始就藏起來」（三位路人都有自己的物件，共用路人已經用不到）。
    /// </summary>
    [MenuItem("Tools/Smokee/A - ANI05 7. 開場路人用完自動隱藏")]
    public static void AddHideAfterOpening()
    {
        if (EditorSceneManager.GetActiveScene().path != GameScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        }
        var scene = EditorSceneManager.GetActiveScene();
        StringBuilder report = new StringBuilder("【ANI05 7. 開場路人用完自動隱藏】\n");

        List<(GameObject go, bool hideOnStart)> targets = new List<(GameObject, bool)>();
        foreach (var info in OpeningPassersby)
        {
            GameObject go = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == info.objectName) { go = root; break; }
            }
            if (go == null) report.AppendLine("⚠ 找不到 " + info.objectName + "（請先執行選單 6）");
            else targets.Add((go, true)); // A 12/16：一開始就藏，只有接受路線被隨機選到的那位由開場程式打開
        }

        // 序章一開始會把「巷子路人」全部打開：把這三位從名單拿掉，才不會被打開
        PrologueSequence prologue = Object.FindFirstObjectByType<PrologueSequence>(FindObjectsInactive.Include);
        if (prologue != null)
        {
            SerializedObject prologueSo = new SerializedObject(prologue);
            SerializedProperty alley = prologueSo.FindProperty("_alleyPassersby");
            int removed = 0;
            for (int i = alley.arraySize - 1; i >= 0; i--)
            {
                Object item = alley.GetArrayElementAtIndex(i).objectReferenceValue;
                if (item != null && targets.Any(t => t.go == item))
                {
                    alley.GetArrayElementAtIndex(i).objectReferenceValue = null;
                    alley.DeleteArrayElementAtIndex(i);
                    removed++;
                }
            }
            prologueSo.ApplyModifiedProperties();
            if (removed > 0) report.AppendLine("完成：序章的巷子路人名單拿掉 " + removed + " 位（序章不會再打開他們）");
        }
        OpeningSequence opening = Object.FindFirstObjectByType<OpeningSequence>(FindObjectsInactive.Include);
        if (opening != null && opening.passerby != null) targets.Add((opening.passerby.gameObject, true));
        else report.AppendLine("⚠ 找不到車庫外的共用路人");

        foreach (var target in targets)
        {
            if (!target.go.activeSelf)
            {
                Undo.RecordObject(target.go, "打開路人");
                target.go.SetActive(true); // 要保持開啟，元件才收得到開場結束的通知
            }
            HideAfterOpening hide = target.go.GetComponent<HideAfterOpening>();
            if (hide == null) hide = Undo.AddComponent<HideAfterOpening>(target.go);
            SerializedObject so = new SerializedObject(hide);
            so.FindProperty("_hideOnStart").boolValue = target.hideOnStart;
            so.ApplyModifiedProperties();
            report.AppendLine("完成：" + target.go.name + (target.hideOnStart ? "（一開始就藏起來，被開場程式打開時才出現）" : "（進入遊戲後藏起來）"));
        }

        EditorSceneManager.MarkSceneDirty(scene);
        report.AppendLine("\n還沒存檔：請按 Ctrl + S。");
        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("ANI05 7 完成", report.ToString(), "好");
    }

    private static void Finish(UnityEngine.SceneManagement.Scene scene, StringBuilder report)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        report.AppendLine("\n還沒存檔：檢查位置後請按 Ctrl + S。開場三位路人站在車庫外共用路人的旁邊，位置可以自己拖。");
        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("ANI05 6 完成", report.ToString(), "好");
    }

    private static void SceneManager_MoveToScene(GameObject go, UnityEngine.SceneManagement.Scene scene)
    {
        if (go.scene != scene) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
    }

    /// <summary>根物件加上 NpcAnimationDriver（不吸菸，只有待機、走、跑）。</summary>
    private static void AddDriver(GameObject root, Animator animator, RuntimeAnimatorController controller)
    {
        NpcAnimationDriver driver = root.GetComponent<NpcAnimationDriver>();
        if (driver == null) driver = Undo.AddComponent<NpcAnimationDriver>(root);
        SerializedObject so = new SerializedObject(driver);
        so.FindProperty("_animator").objectReferenceValue = animator;
        so.FindProperty("_controller").objectReferenceValue = controller;
        so.FindProperty("_smokeOnStart").boolValue = false;
        so.ApplyModifiedProperties();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            EditorUtility.SetDirty(animator);
        }
    }

    private static MeshRenderer FindCapsuleRenderer(Transform root)
    {
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "Capsule") return r;
        }
        return null;
    }

    private static Vector3 FlatForward(Transform t)
    {
        Vector3 f = t.forward;
        f.y = 0f;
        return f.sqrMagnitude < 0.001f ? Vector3.forward : f.normalized;
    }

    private static Vector3 InverseLossy(Transform t)
    {
        Vector3 s = t.lossyScale;
        return new Vector3(1f / Mathf.Max(0.0001f, s.x), 1f / Mathf.Max(0.0001f, s.y), 1f / Mathf.Max(0.0001f, s.z));
    }

    private static float ModelHeight(GameObject model)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return 1.7f;
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b.size.y;
    }
}

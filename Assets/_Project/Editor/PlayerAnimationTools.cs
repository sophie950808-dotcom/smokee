using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ANI01–ANI04 玩家動畫的 Editor 選單工具（Unity 上方選單 Tools/Smokee）。
/// 1. 設定動畫匯入：13 個 Mixamo FBX 改成 Humanoid、裁切跳躍、判斷左右手並視需要左右翻轉。
/// 2. 建立 Animator Controller：PlayerAnimator.controller（全身層、左手拿道具層、上半身層）與遮罩。
/// 3. 建立動畫測試場景：TestScene_A_PlayerAnim.unity（不加進 Build Settings）。
/// 只修改 Assets/_Project/Models/Animations/Player/ 與測試場景；不碰 Player.prefab、GameScene、素材包原檔。
/// 可以重複執行：已存在的 Controller、遮罩會在原地重建（GUID 不變，別的地方的參照不會斷）。
/// </summary>
public static class PlayerAnimationTools
{
    private const string AnimFolder = "Assets/_Project/Models/Animations/Player";
    private const string AvatarSourceFile = "Anim_Player_WalkBack.fbx";
    private const string ControllerPath = AnimFolder + "/PlayerAnimator.controller";
    private const string UpperMaskPath = AnimFolder + "/PlayerMask_UpperBody.mask";
    private const string LeftArmMaskPath = AnimFolder + "/PlayerMask_LeftArm.mask";
    private const string HoldPosePath = AnimFolder + "/Player_HoldLeft.anim";
    private const string TestScenePath = "Assets/_Project/Scenes/TestScene_A_PlayerAnim.unity";
    private const string HodaartAnimFolder = "Assets/Hodaart/HodaartLowPolyCharacterCollection3/Animations";
    private const string P01PrefabPath = "Assets/_Project/Prefabs/Characters/P01_Player/CharacterVisual_P01_Player.prefab";
    private const string ItemFolder = "Assets/_Project/Prefabs/Items";

    // ── 跳躍裁切（自動找起跳、落地時間點；不準時改這裡再執行一次選單 1） ──
    // 跳躍的上下位移是否留在動作裡。true = 身體會在動畫裡往上跳（可能和角色控制器的高度疊加，看起來跳太高）；
    // false = 只留手腳姿勢，高度完全交給角色控制器
    private const bool JumpBakeHeightIntoPose = true;
    private const float JumpTakeoffMaxSeconds = 0.15f; // 起跳段最多留幾秒（遊戲按下空白鍵就離地，不能蹲太久）
    private const float JumpLandMaxSeconds = 0.35f;    // 落地段最多留幾秒
    private const float JumpLeaveThreshold = 0.15f;    // 腰部高度超過「最高點的 15%」視為離地

    // ── 左手拿道具的姿勢（Humanoid 肌肉值，-1～1）；手的位置不對時改這裡再執行選單 2 ──
    private static readonly (string muscle, float value)[] HoldPoseMuscles =
    {
        ("Left Shoulder Down-Up", 0f),
        ("Left Shoulder Front-Back", 0f),
        ("Left Arm Down-Up", -0.4f),
        ("Left Arm Front-Back", 0.3f),
        ("Left Arm Twist In-Out", 0f),
        ("Left Forearm Stretch", -0.2f), // 2026-12-15：0.2 手幾乎垂直，改成多彎一點（像拿著東西放在腰前）
        ("Left Forearm Twist In-Out", 0.3f),
        ("Left Hand Down-Up", 0f),
        ("Left Hand In-Out", 0f),
    };

    // 動畫參數名稱（和 PlayerAnimTestDriver、之後的玩家動畫程式相同）
    private const string ParamMoveX = "MoveX";
    private const string ParamMoveZ = "MoveZ";
    private const string ParamGrounded = "Grounded";
    private const string ParamJump = "Jump";
    private const string ParamPunch = "Punch";
    private const string ParamCough = "Cough";
    private const string ParamSmoke = "Smoke";
    private const string ParamSpray = "Spray";
    private const string ParamSnuffing = "Snuffing";
    private const string ParamFaint = "Faint";
    private const string ParamRevive = "Revive";
    private const string ParamHoldingItem = "HoldingItem";

    /// <summary>這個動作應該用哪隻手（用來決定要不要左右翻轉）。</summary>
    private enum HandRule
    {
        Any,
        RightHand,
        LeftHand
    }

    private struct ClipSpec
    {
        public string Key;      // 檔名中間的部分：Anim_Player_<Key>.fbx
        public bool Loop;
        public HandRule Hand;
        public float TrimStart; // 只保留這一段（秒，原始動畫的時間）；-1 = 不裁切
        public float TrimEnd;

        public ClipSpec(string key, bool loop, HandRule hand, float trimStart = -1f, float trimEnd = -1f)
        {
            Key = key;
            Loop = loop;
            Hand = hand;
            TrimStart = trimStart;
            TrimEnd = trimEnd;
        }

        public bool HasTrim => TrimStart >= 0f && TrimEnd > TrimStart;
        public string FilePath => AnimFolder + "/Anim_Player_" + Key + ".fbx";
        public string ClipName => "Player_" + Key;
    }

    // 揮拳要在幾秒內播完（攻擊冷卻 0.5 秒，留一點空間）。動畫比這個長時會自動加速播放
    private const float PunchTargetSeconds = 0.45f;

    private static readonly ClipSpec[] Specs =
    {
        new ClipSpec("WalkBack", true, HandRule.Any),
        new ClipSpec("WalkLeft", true, HandRule.Any),
        new ClipSpec("WalkRight", true, HandRule.Any),
        new ClipSpec("RunBack", true, HandRule.Any),
        new ClipSpec("RunLeft", true, HandRule.Any),
        new ClipSpec("RunRight", true, HandRule.Any),
        new ClipSpec("Jump", false, HandRule.Any),       // 會切成 JumpStart／JumpAir／JumpLand
        new ClipSpec("Punch", false, HandRule.RightHand), // 右手揮拳（左手拿道具）
        // 裁切範圍是 A 在 Inspector 預覽看的（2026-12-15）：「秒:格」換算成秒，每秒 30 格
        new ClipSpec("Smoke", false, HandRule.Any, 5f + 11f / 30f, 12f),          // 吸一口 5:11–12:00；香菸在右手
        new ClipSpec("Cough", false, HandRule.Any),
        new ClipSpec("Faint", false, HandRule.Any),
        new ClipSpec("Spray", false, HandRule.LeftHand, 4f / 30f, 1f + 15f / 30f),   // 伸手按下去 00:04–01:15；噴霧拿在左手
        new ClipSpec("Snuff", true, HandRule.RightHand, 17f / 30f, 1f + 20f / 30f),  // 按一下 00:17–01:20；右手捏熄（QTE 連打時循環）
    };

    // ───────────────────────────── 選單 1：設定動畫匯入 ─────────────────────────────

    /// <summary>把 13 個 Mixamo 動畫設定成 Humanoid、裁切跳躍、判斷左右手，並在 Console 印出報告。</summary>
    [MenuItem("Tools/Smokee/A - ANI 1. 設定動畫匯入")]
    public static void SetupImports()
    {
        StringBuilder report = new StringBuilder("【ANI 1. 設定動畫匯入】\n");

        List<string> missing = Specs.Where(s => !(AssetImporter.GetAtPath(s.FilePath) is ModelImporter))
                                    .Select(s => s.FilePath).ToList();
        if (missing.Count > 0)
        {
            string message = "找不到這些動畫檔（檔名要完全一樣）：\n" + string.Join("\n", missing);
            Debug.LogError("[PlayerAnimationTools] " + message);
            EditorUtility.DisplayDialog("ANI 1", message, "好");
            return;
        }

        // 1. 先處理含模型的 WalkBack：由它建立 Avatar（其他 12 個照抄）
        string avatarPath = AnimFolder + "/" + AvatarSourceFile;
        ModelImporter avatarImporter = (ModelImporter)AssetImporter.GetAtPath(avatarPath);
        ConfigureRig(avatarImporter, null);
        avatarImporter.clipAnimations = new[] { MakeWholeClip(avatarImporter, SpecOf("WalkBack"), false) };
        avatarImporter.SaveAndReimport();

        Avatar avatar = AssetDatabase.LoadAllAssetRepresentationsAtPath(avatarPath).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
        {
            string message = AvatarSourceFile + " 沒有建立出有效的 Humanoid Avatar。\n"
                           + "請確認這個檔案下載時選了 With Skin（含模型），或把 Console 的訊息貼給 Claude。";
            Debug.LogError("[PlayerAnimationTools] " + message);
            EditorUtility.DisplayDialog("ANI 1", message, "好");
            return;
        }
        report.AppendLine("Avatar：使用 " + AvatarSourceFile + " 建立的 Avatar（" + avatar.name + "）");

        // 2. 第一輪：全部設定成 Humanoid、不翻轉、不裁切，方便分析原始動作
        foreach (ClipSpec spec in Specs)
        {
            if (spec.Key == "WalkBack")
            {
                continue;
            }

            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(spec.FilePath);
            ConfigureRig(importer, avatar);
            importer.clipAnimations = new[] { MakeWholeClip(importer, spec, false) };
            importer.SaveAndReimport();
        }

        // 3. 分析左右手、跳躍，第二輪套用翻轉與裁切
        foreach (ClipSpec spec in Specs)
        {
            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(spec.FilePath);
            AnimationClip clip = LoadClip(spec.FilePath, spec.ClipName);
            if (clip == null)
            {
                report.AppendLine($"⚠ {spec.Key}：讀不到動畫片段，略過分析");
                continue;
            }

            bool hasArmCurves = GetArmMotion(clip, out float left, out float right);
            string handText = hasArmCurves ? DescribeHand(left, right) : "（讀不到手臂曲線，無法判斷）";
            bool mirror = false;
            if (hasArmCurves && spec.Hand == HandRule.RightHand && left > right * 1.2f)
            {
                mirror = true;
            }
            else if (hasArmCurves && spec.Hand == HandRule.LeftHand && right > left * 1.2f)
            {
                mirror = true;
            }

            if (spec.Key == "Jump")
            {
                importer.clipAnimations = MakeJumpClips(importer, clip, report);
                importer.SaveAndReimport();
                continue;
            }

            float finalLength = clip.length;
            if (mirror || spec.HasTrim)
            {
                importer.clipAnimations = new[] { MakeSpecClip(importer, spec, mirror, clip.frameRate, clip.length, out finalLength) };
                importer.SaveAndReimport();
            }

            string line = $"{spec.Key}：{finalLength:0.00} 秒，{(spec.Loop ? "循環" : "不循環")}，主要動的是{handText}";
            if (spec.HasTrim)
            {
                line += $" → 只保留 {spec.TrimStart:0.00}–{Mathf.Min(spec.TrimEnd, clip.length):0.00} 秒（原長 {clip.length:0.00} 秒）";
            }
            if (mirror)
            {
                line += $" → 已左右翻轉，改成{(spec.Hand == HandRule.RightHand ? "右手" : "左手")}";
            }
            if (spec.Key == "Punch" && finalLength > PunchTargetSeconds)
            {
                line += $"（選單 2 會加速成 {finalLength / PunchTargetSeconds:0.0} 倍，{PunchTargetSeconds:0.00} 秒播完）";
            }
            report.AppendLine(line);
        }

        report.AppendLine("香菸要放在：" + (SmokeUsesRightHand(out _) ? "右手" : "左手") + "（選單 3 會自動設定）");
        AssetDatabase.SaveAssets();
        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("ANI 1 完成", "動畫匯入設定完成。詳細報告在 Console（請複製貼給 Claude）。\n下一步：Tools/Smokee/A - ANI 2. 建立 Animator Controller", "好");
    }

    private static ClipSpec SpecOf(string key)
    {
        return Specs.First(s => s.Key == key);
    }

    private static void ConfigureRig(ModelImporter importer, Avatar sourceAvatar)
    {
        importer.animationType = ModelImporterAnimationType.Human;
        if (sourceAvatar == null)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        }
        else
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = sourceAvatar;
        }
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

    private static ModelImporterClipAnimation MakeWholeClip(ModelImporter importer, ClipSpec spec, bool mirror)
    {
        ModelImporterClipAnimation take = GetTake(importer);
        float first = take != null ? take.firstFrame : 0f;
        float last = take != null ? take.lastFrame : 30f;
        return MakeClip(take, spec.ClipName, first, last, spec.Loop, mirror, true);
    }

    /// <summary>依 ClipSpec 建立片段：有裁切範圍時只保留那一段，並可左右翻轉。finalLength = 片段長度（秒）。</summary>
    private static ModelImporterClipAnimation MakeSpecClip(ModelImporter importer, ClipSpec spec, bool mirror,
        float frameRate, float sourceLength, out float finalLength)
    {
        if (!spec.HasTrim)
        {
            finalLength = sourceLength;
            return MakeWholeClip(importer, spec, mirror);
        }

        ModelImporterClipAnimation take = GetTake(importer);
        float firstFrame = take != null ? take.firstFrame : 0f;
        float fps = frameRate > 0f ? frameRate : 30f;
        float start = Mathf.Clamp(spec.TrimStart, 0f, sourceLength);
        float end = Mathf.Clamp(spec.TrimEnd, start + 2f / fps, sourceLength);
        finalLength = end - start;
        return MakeClip(take, spec.ClipName, firstFrame + start * fps, firstFrame + end * fps, spec.Loop, mirror, true);
    }

    /// <summary>
    /// 建立一個裁切片段。根位移（旋轉、上下、前後左右）全部鎖進姿勢裡：
    /// 角色的位置完全由 CharacterController 決定，動畫不會讓角色偏移或腳滑走。
    /// </summary>
    private static ModelImporterClipAnimation MakeClip(ModelImporterClipAnimation take, string clipName,
        float firstFrame, float lastFrame, bool loop, bool mirror, bool bakeHeight)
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
            lockRootHeightY = bakeHeight,
            lockRootPositionXZ = true,
            keepOriginalOrientation = true,
            keepOriginalPositionY = true,
            keepOriginalPositionXZ = true,
            mirror = mirror
        };
    }

    /// <summary>讀腰部高度（RootT.y），找出起跳與落地的時間點，切成 3 段。</summary>
    private static ModelImporterClipAnimation[] MakeJumpClips(ModelImporter importer, AnimationClip clip, StringBuilder report)
    {
        ModelImporterClipAnimation take = GetTake(importer);
        float firstFrame = take != null ? take.firstFrame : 0f;
        float frameRate = clip.frameRate > 0f ? clip.frameRate : 30f;
        float length = clip.length;

        float leave = length * 0.3f;
        float land = length * 0.7f;
        bool found = false;

        EditorCurveBinding binding = AnimationUtility.GetCurveBindings(clip).FirstOrDefault(b => b.propertyName == "RootT.y");
        AnimationCurve curve = binding.propertyName == "RootT.y" ? AnimationUtility.GetEditorCurve(clip, binding) : null;
        if (curve != null)
        {
            const int samples = 120;
            float[] heights = new float[samples + 1];
            int peakIndex = 0;
            for (int i = 0; i <= samples; i++)
            {
                heights[i] = curve.Evaluate(length * i / samples);
                if (heights[i] > heights[peakIndex])
                {
                    peakIndex = i;
                }
            }

            float baseHeight = heights[0];
            float rise = heights[peakIndex] - baseHeight;
            if (rise > 0.05f)
            {
                float threshold = baseHeight + rise * JumpLeaveThreshold;
                int leaveIndex = peakIndex;
                while (leaveIndex > 0 && heights[leaveIndex] > threshold)
                {
                    leaveIndex--;
                }
                int landIndex = peakIndex;
                while (landIndex < samples && heights[landIndex] > threshold)
                {
                    landIndex++;
                }

                leave = length * leaveIndex / samples;
                land = length * landIndex / samples;
                found = true;
                report.AppendLine($"Jump：全長 {length:0.00} 秒，腰部最高 +{rise:0.00} 公尺，離地 {leave:0.00} 秒、落地 {land:0.00} 秒");
            }
        }

        if (!found)
        {
            report.AppendLine($"⚠ Jump：讀不到腰部高度變化，改用比例切（30%／70%），請在測試場景確認");
        }

        float minLength = 2f / frameRate;
        float startT = Mathf.Max(0f, leave - JumpTakeoffMaxSeconds);
        if (leave - startT < minLength) startT = Mathf.Max(0f, leave - minLength);
        if (land - leave < minLength) land = Mathf.Min(length, leave + minLength);
        float endT = Mathf.Min(length, land + JumpLandMaxSeconds);
        if (endT - land < minLength) endT = Mathf.Min(length, land + minLength);

        report.AppendLine($"   起跳 {startT:0.00}–{leave:0.00} 秒、空中 {leave:0.00}–{land:0.00} 秒、落地 {land:0.00}–{endT:0.00} 秒"
                        + $"（遊戲實際離地約 {2f * Mathf.Sqrt(2f * 20f * 1.2f) / 20f:0.00} 秒）");

        return new[]
        {
            MakeClip(take, "Player_JumpStart", firstFrame + startT * frameRate, firstFrame + leave * frameRate, false, false, JumpBakeHeightIntoPose),
            MakeClip(take, "Player_JumpAir", firstFrame + leave * frameRate, firstFrame + land * frameRate, false, false, JumpBakeHeightIntoPose),
            MakeClip(take, "Player_JumpLand", firstFrame + land * frameRate, firstFrame + endT * frameRate, false, false, JumpBakeHeightIntoPose),
        };
    }

    /// <summary>左右手臂肌肉曲線的變化量總和（越大 = 那隻手動得越多）。讀不到曲線時回傳 false。</summary>
    private static bool GetArmMotion(AnimationClip clip, out float left, out float right)
    {
        left = 0f;
        right = 0f;
        bool any = false;
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
        {
            string name = binding.propertyName;
            bool isLeft = name.StartsWith("Left Arm ") || name.StartsWith("Left Forearm ") || name.StartsWith("Left Hand ");
            bool isRight = name.StartsWith("Right Arm ") || name.StartsWith("Right Forearm ") || name.StartsWith("Right Hand ");
            if (!isLeft && !isRight)
            {
                continue;
            }

            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
            if (curve == null || curve.length == 0)
            {
                continue;
            }

            float min = float.MaxValue;
            float max = float.MinValue;
            foreach (Keyframe key in curve.keys)
            {
                min = Mathf.Min(min, key.value);
                max = Mathf.Max(max, key.value);
            }

            any = true;
            if (isLeft) left += max - min;
            else right += max - min;
        }

        return any;
    }

    private static string DescribeHand(float left, float right)
    {
        if (left > right * 1.2f) return $"左手（左 {left:0.0}／右 {right:0.0}）";
        if (right > left * 1.2f) return $"右手（左 {left:0.0}／右 {right:0.0}）";
        return $"兩手差不多（左 {left:0.0}／右 {right:0.0}）";
    }

    /// <summary>吸菸動作是不是右手舉起（兩手差不多或讀不到時當作右手）。</summary>
    private static bool SmokeUsesRightHand(out bool known)
    {
        known = false;
        AnimationClip clip = LoadClip(SpecOf("Smoke").FilePath, SpecOf("Smoke").ClipName);
        if (clip == null || !GetArmMotion(clip, out float left, out float right))
        {
            return true;
        }

        known = true;
        return !(left > right * 1.2f);
    }

    private static AnimationClip LoadClip(string path, string clipName)
    {
        return AssetDatabase.LoadAllAssetRepresentationsAtPath(path)
                            .OfType<AnimationClip>()
                            .FirstOrDefault(c => c.name == clipName);
    }

    // ───────────────────────────── 選單 2：建立 Animator Controller ─────────────────────────────

    /// <summary>建立（或在原地重建）PlayerAnimator.controller、兩個遮罩與左手拿道具姿勢。</summary>
    [MenuItem("Tools/Smokee/A - ANI 2. 建立 Animator Controller")]
    public static void BuildController()
    {
        StringBuilder report = new StringBuilder("【ANI 2. 建立 Animator Controller】\n");

        AvatarMask upperMask = SetupMask(UpperMaskPath, new[]
        {
            AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head,
            AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
            AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers,
            AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK
        });
        AvatarMask leftArmMask = SetupMask(LeftArmMaskPath, new[]
        {
            AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.LeftHandIK
        });
        AnimationClip holdPose = SetupHoldPose(report);

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        }
        ClearController(controller);

        controller.AddParameter(ParamMoveX, AnimatorControllerParameterType.Float);
        controller.AddParameter(ParamMoveZ, AnimatorControllerParameterType.Float);
        controller.AddParameter(ParamGrounded, AnimatorControllerParameterType.Bool);
        controller.AddParameter(ParamJump, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamPunch, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamCough, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamSmoke, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamSpray, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamSnuffing, AnimatorControllerParameterType.Bool);
        controller.AddParameter(ParamFaint, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamRevive, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamHoldingItem, AnimatorControllerParameterType.Bool);

        // 剛建好時角色在地面上
        AnimatorControllerParameter[] parameters = controller.parameters;
        foreach (AnimatorControllerParameter parameter in parameters)
        {
            if (parameter.name == ParamGrounded) parameter.defaultBool = true;
        }
        controller.parameters = parameters;

        BuildBaseLayer(controller, report);
        BuildHoldLayer(controller, leftArmMask, holdPose);
        BuildUpperLayer(controller, upperMask, report);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        report.AppendLine("完成：" + ControllerPath);
        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("ANI 2 完成", "Animator Controller 建立完成。報告在 Console。\n下一步：Tools/Smokee/A - ANI 3. 建立動畫測試場景", "好");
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

    private static AnimationClip SetupHoldPose(StringBuilder report)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(HoldPosePath);
        if (clip == null)
        {
            clip = new AnimationClip { frameRate = 30f };
            AssetDatabase.CreateAsset(clip, HoldPosePath);
        }

        clip.ClearCurves();
        string[] muscleNames = HumanTrait.MuscleName;
        foreach ((string muscle, float value) in HoldPoseMuscles)
        {
            if (!muscleNames.Contains(muscle))
            {
                report.AppendLine("⚠ 左手姿勢：Unity 沒有這個肌肉名稱，略過：" + muscle);
                continue;
            }
            EditorCurveBinding binding = EditorCurveBinding.FloatCurve("", typeof(Animator), muscle);
            AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, 1f, value));
        }

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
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
        state.writeDefaultValues = false; // 沒有動作的狀態不覆蓋其他圖層（空狀態 = 讓下面的圖層顯示）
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

    private static AnimatorStateTransition AddAnyTransition(AnimatorStateMachine stateMachine, AnimatorState to, float duration,
        bool canTransitionToSelf)
    {
        AnimatorStateTransition transition = stateMachine.AddAnyStateTransition(to);
        transition.duration = duration;
        transition.hasExitTime = false;
        transition.canTransitionToSelf = canTransitionToSelf;
        return transition;
    }

    private static AnimationClip FbxClip(string key, string clipName = null)
    {
        ClipSpec spec = SpecOf(key);
        return LoadClip(spec.FilePath, clipName ?? spec.ClipName);
    }

    private static AnimationClip HodaartClip(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<AnimationClip>(HodaartAnimFolder + "/" + fileName);
    }

    /// <summary>圖層 0：全身（走跑跳、暈倒）。</summary>
    private static void BuildBaseLayer(AnimatorController controller, StringBuilder report)
    {
        AnimatorStateMachine sm = AddLayer(controller, "Base", null);

        // 走、跑：2D 方向 Blend Tree。走路 = 1、跑步 = 2（MoveX 左右、MoveZ 前後）
        BlendTree tree = new BlendTree
        {
            name = "Locomotion",
            blendType = BlendTreeType.FreeformDirectional2D,
            blendParameter = ParamMoveX,
            blendParameterY = ParamMoveZ,
            useAutomaticThresholds = false,
            hideFlags = HideFlags.HideInHierarchy
        };
        AssetDatabase.AddObjectToAsset(tree, controller);
        AddChild(tree, HodaartClip("Idle.anim"), new Vector2(0f, 0f), "Idle（素材包）", report);
        AddChild(tree, HodaartClip("Walking.anim"), new Vector2(0f, 1f), "Walking（素材包）", report);
        AddChild(tree, FbxClip("WalkBack"), new Vector2(0f, -1f), "WalkBack", report);
        AddChild(tree, FbxClip("WalkLeft"), new Vector2(-1f, 0f), "WalkLeft", report);
        AddChild(tree, FbxClip("WalkRight"), new Vector2(1f, 0f), "WalkRight", report);
        AddChild(tree, HodaartClip("Running.anim"), new Vector2(0f, 2f), "Running（素材包）", report);
        AddChild(tree, FbxClip("RunBack"), new Vector2(0f, -2f), "RunBack", report);
        AddChild(tree, FbxClip("RunLeft"), new Vector2(-2f, 0f), "RunLeft", report);
        AddChild(tree, FbxClip("RunRight"), new Vector2(2f, 0f), "RunRight", report);

        AnimatorState locomotion = AddState(sm, "Locomotion", tree, new Vector3(300f, 0f), null);
        AnimatorState jumpStart = AddState(sm, "JumpStart", FbxClip("Jump", "Player_JumpStart"), new Vector3(600f, -120f), report);
        AnimatorState jumpAir = AddState(sm, "JumpAir", FbxClip("Jump", "Player_JumpAir"), new Vector3(600f, 0f), report);
        AnimatorState jumpLand = AddState(sm, "JumpLand", FbxClip("Jump", "Player_JumpLand"), new Vector3(600f, 120f), report);
        AnimatorState faint = AddState(sm, "Faint", FbxClip("Faint"), new Vector3(300f, 240f), report);
        sm.defaultState = locomotion;

        // 起跳（按空白鍵）要排在「離開地面」前面：同一幀兩個條件都成立時先走起跳
        AddTransition(locomotion, jumpStart, 0.05f).AddCondition(AnimatorConditionMode.If, 0f, ParamJump);
        AddTransition(locomotion, jumpAir, 0.1f).AddCondition(AnimatorConditionMode.IfNot, 0f, ParamGrounded);
        AddTransition(jumpStart, jumpAir, 0.05f, 0.95f);
        AddTransition(jumpAir, jumpLand, 0.05f).AddCondition(AnimatorConditionMode.If, 0f, ParamGrounded);
        AddTransition(jumpLand, jumpStart, 0.05f).AddCondition(AnimatorConditionMode.If, 0f, ParamJump);
        AddTransition(jumpLand, locomotion, 0.15f, 0.8f);

        AddAnyTransition(sm, faint, 0.1f, false).AddCondition(AnimatorConditionMode.If, 0f, ParamFaint);
        AddTransition(faint, locomotion, 0.3f).AddCondition(AnimatorConditionMode.If, 0f, ParamRevive);
    }

    private static void AddChild(BlendTree tree, Motion motion, Vector2 position, string label, StringBuilder report)
    {
        if (motion == null)
        {
            report.AppendLine("⚠ Blend Tree 找不到動畫：" + label);
            return;
        }
        tree.AddChild(motion, position);
    }

    /// <summary>圖層 1：左手拿道具（只動左手臂）。</summary>
    private static void BuildHoldLayer(AnimatorController controller, AvatarMask leftArmMask, AnimationClip holdPose)
    {
        AnimatorStateMachine sm = AddLayer(controller, "LeftHandHold", leftArmMask);
        AnimatorState empty = AddState(sm, "Empty", null, new Vector3(300f, 0f), null);
        AnimatorState hold = AddState(sm, "Hold", holdPose, new Vector3(300f, 120f), null);
        sm.defaultState = empty;

        AddTransition(empty, hold, 0.2f).AddCondition(AnimatorConditionMode.If, 0f, ParamHoldingItem);
        AddTransition(hold, empty, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0f, ParamHoldingItem);
    }

    /// <summary>圖層 2：上半身動作（揮拳、咳嗽、吸菸、噴霧、捏熄），腳照樣走路。</summary>
    private static void BuildUpperLayer(AnimatorController controller, AvatarMask upperMask, StringBuilder report)
    {
        AnimatorStateMachine sm = AddLayer(controller, "UpperBody", upperMask);
        AnimatorState empty = AddState(sm, "Empty", null, new Vector3(300f, 0f), null);
        sm.defaultState = empty;

        AnimationClip punchClip = FbxClip("Punch");
        AnimatorState punch = AddOneShot(sm, empty, "Punch", punchClip, ParamPunch, 0.05f, true, new Vector3(600f, -180f), report);
        if (punchClip != null && punchClip.length > PunchTargetSeconds)
        {
            // 只加快外觀；攻擊判定仍在按下左鍵那一幀（PlayerAttack），時間不變
            punch.speed = punchClip.length / PunchTargetSeconds;
            report.AppendLine($"揮拳：{punchClip.length:0.00} 秒 → 播放速度 {punch.speed:0.00} 倍（{PunchTargetSeconds:0.00} 秒播完）");
        }
        AddOneShot(sm, empty, "Cough", FbxClip("Cough"), ParamCough, 0.15f, false, new Vector3(600f, -60f), report);
        AddOneShot(sm, empty, "Smoke", FbxClip("Smoke"), ParamSmoke, 0.2f, false, new Vector3(600f, 60f), report);
        AddOneShot(sm, empty, "Spray", FbxClip("Spray"), ParamSpray, 0.05f, true, new Vector3(600f, 180f), report);

        AnimatorState snuff = AddState(sm, "Snuff", FbxClip("Snuff"), new Vector3(300f, 240f), report);
        AddAnyTransition(sm, snuff, 0.1f, false).AddCondition(AnimatorConditionMode.If, 0f, ParamSnuffing);
        AddTransition(snuff, empty, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0f, ParamSnuffing);
    }

    private static AnimatorState AddOneShot(AnimatorStateMachine sm, AnimatorState empty, string stateName, AnimationClip clip,
        string trigger, float blendIn, bool canRestart, Vector3 position, StringBuilder report)
    {
        AnimatorState state = AddState(sm, stateName, clip, position, report);
        AddAnyTransition(sm, state, blendIn, canRestart).AddCondition(AnimatorConditionMode.If, 0f, trigger);
        AddTransition(state, empty, 0.15f, 0.85f);
        return state;
    }

    // ───────────────────────────── 選單 3：建立動畫測試場景 ─────────────────────────────

    /// <summary>建立暫時的測試場景：地板、鏡頭、P01（套用 PlayerAnimator）、手上道具與測試按鍵。</summary>
    [MenuItem("Tools/Smokee/A - ANI 3. 建立動畫測試場景")]
    public static void CreateTestScene()
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        GameObject p01Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(P01PrefabPath);
        if (controller == null || p01Prefab == null)
        {
            EditorUtility.DisplayDialog("ANI 3", "找不到 PlayerAnimator.controller 或 P01 外觀 Prefab。\n請先執行選單 1、2。", "好");
            return;
        }

        if (File.Exists(TestScenePath)
            && !EditorUtility.DisplayDialog("ANI 3", "測試場景已經存在，要重新建立嗎？（場景裡手動調整過的東西會不見）", "重新建立", "取消"))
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
        ground.transform.localScale = new Vector3(3f, 1f, 3f);

        GameObject root = new GameObject("PlayerAnimTest");
        GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(p01Prefab, scene);
        visual.transform.SetParent(root.transform, false);

        Animator animator = visual.GetComponentInChildren<Animator>();
        if (animator == null)
        {
            EditorUtility.DisplayDialog("ANI 3", "P01 外觀 Prefab 裡找不到 Animator。", "好");
            return;
        }
        animator.runtimeAnimatorController = controller; // 只改場景裡這一份，不改 P01 Prefab
        animator.applyRootMotion = false;

        bool cigaretteRight = SmokeUsesRightHand(out bool known);

        PlayerHandProps props = root.AddComponent<PlayerHandProps>();
        SerializedObject propsSo = new SerializedObject(props);
        propsSo.FindProperty("_animator").objectReferenceValue = animator;
        propsSo.FindProperty("_cigarettePrefab").objectReferenceValue = LoadItem("Item_Cigarette");
        propsSo.FindProperty("_patchPrefab").objectReferenceValue = LoadItem("Item_NicotinePatch");
        propsSo.FindProperty("_gumPrefab").objectReferenceValue = LoadItem("Item_NicotineGum");
        propsSo.FindProperty("_sprayPrefab").objectReferenceValue = LoadItem("Item_NicotineSpray");
        propsSo.FindProperty("_cigaretteInRightHand").boolValue = cigaretteRight;
        propsSo.ApplyModifiedPropertiesWithoutUndo();

        Camera camera = Object.FindFirstObjectByType<Camera>();
        PlayerAnimTestDriver driver = root.AddComponent<PlayerAnimTestDriver>();
        SerializedObject driverSo = new SerializedObject(driver);
        driverSo.FindProperty("_animator").objectReferenceValue = animator;
        driverSo.FindProperty("_handProps").objectReferenceValue = props;
        driverSo.FindProperty("_visualRoot").objectReferenceValue = visual.transform;
        driverSo.FindProperty("_camera").objectReferenceValue = camera;
        driverSo.ApplyModifiedPropertiesWithoutUndo();

        if (camera != null)
        {
            camera.transform.position = new Vector3(1.2f, 1.6f, 3.3f);
            camera.transform.LookAt(new Vector3(0f, 1f, 0f));
        }

        EditorSceneManager.SaveScene(scene, TestScenePath);
        Selection.activeGameObject = root;

        string message = "測試場景已建立：" + TestScenePath + "\n"
                       + "香菸放在" + (cigaretteRight ? "右手" : "左手") + (known ? "（依吸菸動作判斷）" : "（無法判斷，先放右手）") + "\n"
                       + "按 Play 後照畫面左上角的按鍵測試。";
        Debug.Log("【ANI 3】" + message);
        EditorUtility.DisplayDialog("ANI 3 完成", message, "好");
    }

    // ───────────────────────────── 選單 4：玩家 Prefab 加上動畫元件 ─────────────────────────────

    private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";

    /// <summary>
    /// 在 Player.prefab 根物件加上 PlayerAnimationDriver、PlayerHandProps，並填好 Controller 與道具 Prefab。
    /// 不放模型（ART01 的工作）；沒有模型時兩個元件什麼都不做。重複執行只會補填參照，不會重複加元件。
    /// </summary>
    [MenuItem("Tools/Smokee/A - ANI 4. 玩家 Prefab 加上動畫元件")]
    public static void AddComponentsToPlayerPrefab()
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            EditorUtility.DisplayDialog("ANI 4", "找不到 PlayerAnimator.controller，請先執行選單 2。", "好");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            PlayerHandProps props = root.GetComponent<PlayerHandProps>();
            if (props == null) props = root.AddComponent<PlayerHandProps>();
            AssignItemPrefabs(props);

            PlayerAnimationDriver driver = root.GetComponent<PlayerAnimationDriver>();
            if (driver == null) driver = root.AddComponent<PlayerAnimationDriver>();
            SerializedObject driverSo = new SerializedObject(driver);
            driverSo.FindProperty("_animatorController").objectReferenceValue = controller;
            driverSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        Debug.Log("【ANI 4】Player.prefab 已加上 PlayerAnimationDriver、PlayerHandProps（沒有放模型，等 ART01）。");
        EditorUtility.DisplayDialog("ANI 4 完成", "Player.prefab 已加上動畫元件。\n現在玩家還是膠囊，這兩個元件不會做任何事。", "好");
    }

    private static void AssignItemPrefabs(PlayerHandProps props)
    {
        SerializedObject so = new SerializedObject(props);
        so.FindProperty("_cigarettePrefab").objectReferenceValue = LoadItem("Item_Cigarette");
        so.FindProperty("_patchPrefab").objectReferenceValue = LoadItem("Item_NicotinePatch");
        so.FindProperty("_gumPrefab").objectReferenceValue = LoadItem("Item_NicotineGum");
        so.FindProperty("_sprayPrefab").objectReferenceValue = LoadItem("Item_NicotineSpray");
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ───────────────────────────── 選單 5：測試場景的 Player 換上 P01 ─────────────────────────────

    /// <summary>
    /// 【只在 TestScene_A 系列場景】在場景裡的 Player 底下放 P01、關掉膠囊外觀，並把 PlayerController 的身體 Renderer 換成模型的。
    /// 只改這個場景裡的 Player（Prefab 的覆寫），不改 Player.prefab；可以用 Ctrl+Z 復原。
    /// </summary>
    [MenuItem("Tools/Smokee/A - ANI 5. 測試：在目前場景的 Player 底下放 P01")]
    public static void PutP01UnderScenePlayer()
    {
        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
        if (!Path.GetFileNameWithoutExtension(scene.path).StartsWith("TestScene_A"))
        {
            EditorUtility.DisplayDialog("ANI 5", "這個選單只能在 TestScene_A 系列的測試場景使用（不能用在 GameScene）。\n目前場景：" + scene.name, "好");
            return;
        }

        PlayerController player = Object.FindFirstObjectByType<PlayerController>();
        GameObject p01Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(P01PrefabPath);
        if (player == null || p01Prefab == null)
        {
            EditorUtility.DisplayDialog("ANI 5", "場景裡找不到 PlayerController，或找不到 P01 外觀 Prefab。", "好");
            return;
        }
        if (player.GetComponent<PlayerAnimationDriver>() == null || player.GetComponent<PlayerHandProps>() == null)
        {
            EditorUtility.DisplayDialog("ANI 5", "Player 身上還沒有動畫元件，請先執行選單 4。", "好");
            return;
        }
        if (player.transform.Find(p01Prefab.name) != null)
        {
            EditorUtility.DisplayDialog("ANI 5", "這個場景的 Player 已經放過 P01 了。", "好");
            return;
        }

        GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(p01Prefab, scene);
        Undo.RegisterCreatedObjectUndo(visual, "ANI 5 放入 P01");
        Undo.SetTransformParent(visual.transform, player.transform, "ANI 5 放入 P01");
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;

        // 舊的膠囊外觀（Body、Nose）整個關掉，切換視角時才不會又被打開
        foreach (string oldName in new[] { "Body", "Nose" })
        {
            Transform old = player.transform.Find(oldName);
            if (old != null)
            {
                Undo.RecordObject(old.gameObject, "ANI 5 關掉膠囊");
                old.gameObject.SetActive(false);
            }
        }

        // 第一人稱時要藏起來的身體 = 模型的所有 Renderer
        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
        SerializedObject controllerSo = new SerializedObject(player);
        SerializedProperty bodyRenderers = controllerSo.FindProperty("_bodyRenderers");
        bodyRenderers.arraySize = renderers.Length;
        for (int i = 0; i < renderers.Length; i++)
        {
            bodyRenderers.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
        }
        controllerSo.ApplyModifiedProperties();

        // 場景裡這一份的動畫元件也補好參照（Prefab 已有的值會沿用）
        AssignItemPrefabs(player.GetComponent<PlayerHandProps>());

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = visual;
        Debug.Log($"【ANI 5】{scene.name} 的 Player 已放入 P01（身體 Renderer {renderers.Length} 個）。要還原：Ctrl+Z 或刪掉 {p01Prefab.name}、打開 Body 與 Nose。");
        EditorUtility.DisplayDialog("ANI 5 完成", "已在 " + scene.name + " 的 Player 底下放入 P01。\n確認沒問題後記得存檔（Ctrl+S）；不想保留就 Ctrl+Z 或不要存檔。", "好");
    }

    private static GameObject LoadItem(string prefabName)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ItemFolder + "/" + prefabName + ".prefab");
        if (prefab == null)
        {
            Debug.LogWarning("[PlayerAnimationTools] 找不到道具 Prefab：" + prefabName);
        }
        return prefab;
    }

    // ───────────────────────────── 選單 6：Player.prefab 換上 P01（正式） ─────────────────────────────

    private const string GameScenePath = "Assets/_Project/Scenes/GameScene.unity";

    /// <summary>
    /// 1. Player.prefab：放入 P01（腳底在原點、面向前方）、關掉膠囊外觀 Body 與 Nose（不刪除）、
    ///    PlayerController 的身體 Renderer 換成模型的（第一人稱時藏起來）。Prefab 直接存檔。
    /// 2. GameScene：Player 根物件被壓扁（Y 縮放不是 1）時，把模型反向縮放，讓模型維持原本比例。GameScene 不自動存檔。
    /// 碰撞體（CharacterController）、攝影機高度都不動。
    /// </summary>
    [MenuItem("Tools/Smokee/A - ANI 6. 玩家 Prefab 換成 P01 模型（正式）")]
    public static void PutP01IntoPlayerPrefab()
    {
        GameObject p01Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(P01PrefabPath);
        if (p01Prefab == null)
        {
            EditorUtility.DisplayDialog("ANI 6", "找不到 P01 外觀 Prefab：" + P01PrefabPath, "好");
            return;
        }
        if (!EditorUtility.DisplayDialog("ANI 6",
                "會做這些事：\n" +
                "1. Player.prefab 放入 P01 模型、關掉膠囊外觀（Body、Nose），Prefab 直接存檔\n" +
                "2. 打開 GameScene，玩家被壓扁的話把模型補回原本比例（不自動存檔，請按 Ctrl + S）\n\n" +
                "⚠ 之前用選單 ANI 5 在測試場景放過 P01 的，那個場景會有兩個模型，請刪掉場景裡多的那個。",
                "開始", "取消"))
        {
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        StringBuilder report = new StringBuilder("【ANI 6. 玩家 Prefab 換成 P01】\n");

        // 1. Player.prefab
        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            if (root.GetComponent<PlayerAnimationDriver>() == null || root.GetComponent<PlayerHandProps>() == null)
            {
                report.AppendLine("⚠ Player.prefab 還沒有動畫元件，請先執行 ANI 4。");
                EditorUtility.DisplayDialog("ANI 6", report.ToString(), "好");
                return;
            }
            Transform existing = root.transform.Find(p01Prefab.name);
            if (existing != null)
            {
                report.AppendLine("略過：Player.prefab 已經有 " + p01Prefab.name);
            }
            else
            {
                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(p01Prefab, root.transform);
                visual.transform.localPosition = Vector3.zero; // Player 的原點就是腳底（CharacterController 中心 y = 1、高 2）
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                foreach (string oldName in new[] { "Body", "Nose" })
                {
                    Transform old = root.transform.Find(oldName);
                    if (old != null) old.gameObject.SetActive(false);
                }

                PlayerController controller = root.GetComponent<PlayerController>();
                if (controller != null)
                {
                    Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
                    SerializedObject so = new SerializedObject(controller);
                    SerializedProperty bodyRenderers = so.FindProperty("_bodyRenderers");
                    bodyRenderers.arraySize = renderers.Length;
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        bodyRenderers.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                report.AppendLine("完成：Player.prefab 放入 " + p01Prefab.name + "，膠囊外觀已關掉");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        // 2. GameScene：補回被壓扁的比例
        if (EditorSceneManager.GetActiveScene().path != GameScenePath)
        {
            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        }
        PlayerController scenePlayer = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
        Transform sceneVisual = scenePlayer != null ? scenePlayer.transform.Find(p01Prefab.name) : null;
        if (sceneVisual == null)
        {
            report.AppendLine("⚠ GameScene 找不到 Player 或 Player 底下的 " + p01Prefab.name);
        }
        else
        {
            Vector3 s = scenePlayer.transform.lossyScale;
            if (Mathf.Abs(s.x - 1f) < 0.001f && Mathf.Abs(s.y - 1f) < 0.001f && Mathf.Abs(s.z - 1f) < 0.001f)
            {
                report.AppendLine("GameScene 的 Player 沒有縮放，模型不用調整");
            }
            else
            {
                Undo.RecordObject(sceneVisual, "補回玩家模型比例");
                sceneVisual.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
                EditorSceneManager.MarkSceneDirty(sceneVisual.gameObject.scene);
                report.AppendLine($"GameScene 的 Player 縮放是 ({s.x:0.##}, {s.y:0.##}, {s.z:0.##})，模型已反向縮放回原本比例（還沒存檔，請按 Ctrl + S）");
            }
            Selection.activeGameObject = sceneVisual.gameObject;
        }

        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("ANI 6 完成", report.ToString(), "好");
    }
}

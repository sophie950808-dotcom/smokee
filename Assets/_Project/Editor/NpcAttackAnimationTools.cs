using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ANI07–09 開場路人動手動畫的 Editor 選單工具（Unity 上方選單 Tools/Smokee）。和 ANI05 的 NpcAnimationTools 是同一個類別（partial）。
/// 1. 設定動手動畫匯入：Anim_NPC_SwingCane／ThrowLollipop／SwingHanger.fbx 改成 Humanoid（和 ANI05 共用玩家的 Avatar），
///    各切成一段 NPC_SwingCane／NPC_ThrowLollipop／NPC_SwingHanger；用老奶奶、小朋友、媽媽的模型分析手的速度，
///    算出關鍵時間點（命中／放手），並檢查道具會不會穿過身體，報告印在 Console。
/// 2. 重建 NPC Animator Controller（含動手）：和 ANI05 選單 2 相同（上半身層多了 SwingCane、ThrowLollipop、SwingHanger）。
/// 3. 建立動手測試場景：TestScene_A_NpcAttack.unity（不加進 Build Settings）。
/// 不碰 GameScene、B 的 Prefab、素材包原檔。
/// </summary>
public static partial class NpcAnimationTools
{
    private const string ParamAttack = "Attack";
    private const string ParamAttackType = "AttackType";
    private const string ParamAttackSpeed = "AttackSpeed";
    private const string AttackTestScenePath = "Assets/_Project/Scenes/TestScene_A_NpcAttack.unity";

    /// <summary>三種動手：Controller 狀態名稱（= 片段名稱去掉 NPC_）、FBX、片段名稱、AttackType、分析用角色、道具、道具上的打擊點、測試場景裡的名稱與位置。</summary>
    private static readonly (NpcAttackKind kind, string state, string fbx, string clip, string character, string prop, string keyPoint, string label, string objectName, Vector3 position)[] Attacks =
    {
        (NpcAttackKind.Cane, "SwingCane", NpcFolder + "/Anim_NPC_SwingCane.fbx", "NPC_SwingCane",
            "P08_Grandma/CharacterVisual_P08_Grandma.prefab", "Item_Cane", "TipPoint", "老奶奶", "Passerby_Grandma", new Vector3(-0.85f, 0f, 0.7f)),
        (NpcAttackKind.Lollipop, "ThrowLollipop", NpcFolder + "/Anim_NPC_ThrowLollipop.fbx", "NPC_ThrowLollipop",
            "P03_Boy/CharacterVisual_P03_Boy.prefab", "Item_Lollipop", "CandyCenter", "小朋友", "Passerby_Kid", new Vector3(0f, 0f, 3f)),
        (NpcAttackKind.Hanger, "SwingHanger", NpcFolder + "/Anim_NPC_SwingHanger.fbx", "NPC_SwingHanger",
            "P10_Mom/CharacterVisual_P10_Mom.prefab", "Item_Hanger", "HitPoint", "媽媽", "Passerby_Mom", new Vector3(0.75f, 0f, 0.65f)),
    };

    // ───────────────────────────── 選單 1：匯入與分析 ─────────────────────────────

    [MenuItem("Tools/Smokee/A - ANI07-09 1. 設定動手動畫匯入")]
    public static void SetupAttackImports()
    {
        StringBuilder report = new StringBuilder("【ANI07-09 1. 設定動手動畫匯入】\n");
        Avatar avatar = AssetDatabase.LoadAllAssetRepresentationsAtPath(AvatarSourcePath).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isHuman)
        {
            Fail("找不到玩家動畫的 Humanoid Avatar（" + AvatarSourcePath + "）。");
            return;
        }

        Dictionary<NpcAttackKind, NpcAnimationDriver.AttackSettings> defaults = ReadDriverDefaults();
        bool anyMissing = false;
        foreach (var attack in Attacks)
        {
            if (!(AssetImporter.GetAtPath(attack.fbx) is ModelImporter importer))
            {
                report.AppendLine("⚠ 找不到 " + attack.fbx + "（檔名要完全一樣），這個動作略過");
                anyMissing = true;
                continue;
            }
            ConfigureRig(importer, avatar);
            importer.clipAnimations = new[] { MakeClip(GetTake(importer), attack.clip, WholeFirst(importer), WholeLast(importer), false, false) };
            importer.SaveAndReimport();

            AnimationClip clip = LoadClip(attack.fbx, attack.clip);
            if (clip == null)
            {
                report.AppendLine("⚠ " + attack.fbx + " 匯入後讀不到片段 " + attack.clip);
                anyMissing = true;
                continue;
            }
            AnalyzeAttack(attack.kind, attack.label, clip, attack.character, attack.prop, attack.keyPoint,
                defaults.TryGetValue(attack.kind, out var settings) ? settings : null, report);
        }

        report.AppendLine("\n說明：「建議關鍵時間點」是手揮最快的那一刻。和程式預設差很多時，把報告貼給 Claude，或直接改 NPC 的 Inspector（動手 → Key Time）。");
        report.AppendLine("「離身體最近」是道具打擊點、道具中段到身體中心線的距離減掉身體半徑；小於 0 表示可能穿過身體，請在測試場景看一下。");
        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog("ANI07-09 1 完成",
            (anyMissing ? "⚠ 有動作沒有處理，請看 Console。\n\n" : "") +
            "動手動畫匯入設定完成。分析報告在 Console（請複製貼給 Claude）。\n下一步：Tools/Smokee/A - ANI07-09 2. 重建 NPC Animator Controller（含動手）", "好");
    }

    /// <summary>新加一個 NpcAnimationDriver 讀程式裡的預設設定（速度、關鍵時間點、道具角度）。</summary>
    private static Dictionary<NpcAttackKind, NpcAnimationDriver.AttackSettings> ReadDriverDefaults()
    {
        var result = new Dictionary<NpcAttackKind, NpcAnimationDriver.AttackSettings>();
        GameObject temp = new GameObject("ANI07-09 temp") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            temp.SetActive(false); // 不要跑 Awake
            NpcAnimationDriver driver = temp.AddComponent<NpcAnimationDriver>();
            SerializedObject so = new SerializedObject(driver);
            result[NpcAttackKind.Cane] = ReadSettings(so, "_cane");
            result[NpcAttackKind.Lollipop] = ReadSettings(so, "_lollipop");
            result[NpcAttackKind.Hanger] = ReadSettings(so, "_hanger");
        }
        finally
        {
            Object.DestroyImmediate(temp);
        }
        return result;
    }

    private static NpcAnimationDriver.AttackSettings ReadSettings(SerializedObject so, string field)
    {
        SerializedProperty p = so.FindProperty(field);
        return new NpcAnimationDriver.AttackSettings(
            p.FindPropertyRelative("Speed").floatValue,
            p.FindPropertyRelative("KeyTime").floatValue,
            p.FindPropertyRelative("AttackDistance").floatValue,
            p.FindPropertyRelative("PropEuler").vector3Value)
        {
            PropPosition = p.FindPropertyRelative("PropPosition").vector3Value
        };
    }

    /// <summary>
    /// 把動畫套在角色上（和 ANI05 一樣用 HumanPoseHandler 擺姿勢，身體固定面向 +Z），每 1/30 秒記錄右手速度，
    /// 並把道具依 NpcAnimationDriver 的握法放在手上，量打擊點與道具中段離身體中心線多近。
    /// </summary>
    private static void AnalyzeAttack(NpcAttackKind kind, string label, AnimationClip clip, string characterPath, string propName,
        string keyPointName, NpcAnimationDriver.AttackSettings settings, StringBuilder report)
    {
        report.AppendLine($"\n■ {label}（{clip.name}，全長 {clip.length:0.00} 秒）");
        GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFolder + "/" + characterPath);
        GameObject propPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ItemFolder + "/" + propName + ".prefab");
        if (modelPrefab == null)
        {
            report.AppendLine("  ⚠ 找不到分析用角色 " + characterPath);
            return;
        }

        // 道具上的打擊點（相對道具根物件，公尺）
        Vector3 keyLocal = Vector3.zero;
        if (propPrefab != null)
        {
            Transform key = propPrefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == keyPointName);
            if (key != null)
            {
                keyLocal = propPrefab.transform.InverseTransformPoint(key.position);
            }
            else
            {
                report.AppendLine("  ⚠ 道具 " + propName + " 裡找不到 " + keyPointName + "，穿模檢查略過");
            }
        }

        GameObject go = Object.Instantiate(modelPrefab);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        HumanPoseHandler handler = null;
        try
        {
            Animator animator = go.GetComponentInChildren<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                report.AppendLine("  ⚠ 分析用角色沒有 Humanoid Animator");
                return;
            }
            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (hand == null || hips == null || head == null)
            {
                report.AppendLine("  ⚠ 分析用角色缺少手、髖或頭的骨頭");
                return;
            }

            string[] muscleNames = HumanTrait.MuscleName;
            AnimationCurve[] muscleCurves = new AnimationCurve[muscleNames.Length];
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                int index = System.Array.IndexOf(muscleNames, binding.propertyName);
                if (index >= 0)
                {
                    muscleCurves[index] = AnimationUtility.GetEditorCurve(clip, binding);
                }
            }

            handler = new HumanPoseHandler(animator.avatar, animator.transform);
            HumanPose pose = new HumanPose();
            handler.GetHumanPose(ref pose);
            Vector3 bodyPosition = pose.bodyPosition;

            float bodyHeight = Mathf.Max(0.5f, head.position.y - go.transform.position.y);
            float bodyRadius = 0.12f * bodyHeight / 1.6f;

            List<(float time, Vector3 hand)> handSamples = new List<(float, Vector3)>();
            float minClear = float.MaxValue;
            float minClearTime = 0f;
            Vector3 gripLocal = Vector3.zero;
            Quaternion gripRotation = Quaternion.identity;
            bool gripReady = false;
            Quaternion propRotation = Quaternion.Euler(settings != null ? settings.PropEuler : Vector3.zero);
            Vector3 propPosition = settings != null ? settings.PropPosition : Vector3.zero;

            for (float t = 0f; t <= clip.length + 0.0001f; t += SampleStep)
            {
                for (int i = 0; i < muscleCurves.Length; i++)
                {
                    pose.muscles[i] = muscleCurves[i] != null ? muscleCurves[i].Evaluate(t) : 0f;
                }
                pose.bodyPosition = bodyPosition;
                pose.bodyRotation = Quaternion.identity;
                handler.SetHumanPose(ref pose);

                if (!gripReady)
                {
                    gripReady = NpcAnimationDriver.ComputeRightGrip(animator, out gripLocal, out gripRotation);
                }
                handSamples.Add((t, hand.position));

                if (gripReady && propPrefab != null && keyLocal != Vector3.zero)
                {
                    Vector3 socketPosition = hand.TransformPoint(gripLocal);
                    Quaternion socketRotation = hand.rotation * gripRotation;
                    Vector3 propOrigin = socketPosition + socketRotation * propPosition;
                    Vector3 keyWorld = propOrigin + socketRotation * propRotation * keyLocal;
                    Vector3 midWorld = Vector3.Lerp(propOrigin, keyWorld, 0.5f);
                    float clear = Mathf.Min(DistanceToSegment(keyWorld, hips.position, head.position),
                                            DistanceToSegment(midWorld, hips.position, head.position)) - bodyRadius;
                    if (clear < minClear)
                    {
                        minClear = clear;
                        minClearTime = t;
                    }
                }
            }

            // 手揮最快的那一刻（前後各平均 1 格），只看 15%～80% 之間
            float bestSpeed = 0f;
            float bestTime = 0f;
            for (int i = 2; i < handSamples.Count - 1; i++)
            {
                float speed = (Vector3.Distance(handSamples[i - 1].hand, handSamples[i - 2].hand)
                               + Vector3.Distance(handSamples[i].hand, handSamples[i - 1].hand)
                               + Vector3.Distance(handSamples[i + 1].hand, handSamples[i].hand)) / (3f * SampleStep);
                float normalized = handSamples[i].time / Mathf.Max(0.01f, clip.length);
                if (normalized < 0.15f || normalized > 0.8f)
                {
                    continue;
                }
                if (speed > bestSpeed)
                {
                    bestSpeed = speed;
                    bestTime = handSamples[i].time;
                }
            }
            float suggested = bestTime / Mathf.Max(0.01f, clip.length);
            string momentName = kind == NpcAttackKind.Lollipop ? "放手" : "命中";
            report.AppendLine($"  建議關鍵時間點（{momentName}）：{bestTime:0.00} 秒 = {suggested:0.00}（手速 {bestSpeed:0.0} 公尺／秒）");
            if (settings != null)
            {
                float diff = Mathf.Abs(settings.KeyTime - suggested);
                report.AppendLine($"  程式預設：Key Time {settings.KeyTime:0.00}、播放速度 {settings.Speed:0.00}（實際約 {clip.length / Mathf.Max(0.1f, settings.Speed):0.00} 秒）"
                                  + (diff > 0.06f ? "　⚠ 和建議差比較多" : "　✓ 接近"));
            }
            if (minClear < float.MaxValue)
            {
                report.AppendLine(minClear < 0f
                    ? $"  ⚠ 道具離身體最近 {minClear * 100f:0} 公分（{minClearTime:0.00} 秒），可能穿過身體"
                    : $"  ✓ 道具離身體最近還有 {minClear * 100f:0} 公分（{minClearTime:0.00} 秒）");
            }
        }
        finally
        {
            handler?.Dispose();
            Object.DestroyImmediate(go);
        }
    }

    private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
        return Vector3.Distance(point, a + ab * t);
    }

    // ───────────────────────────── 選單 2：重建 Controller ─────────────────────────────

    [MenuItem("Tools/Smokee/A - ANI07-09 2. 重建 NPC Animator Controller（含動手）")]
    public static void BuildControllerWithAttacks()
    {
        BuildController();
    }

    /// <summary>上半身層加入三種動手狀態：任何狀態 → 動手（Attack 觸發 + AttackType），播完回到吸菸或空狀態。</summary>
    private static void BuildAttackStates(AnimatorStateMachine sm, AnimatorState hold, AnimatorState empty, StringBuilder report)
    {
        for (int i = 0; i < Attacks.Length; i++)
        {
            var attack = Attacks[i];
            AnimatorState state = AddState(sm, attack.state, LoadClip(attack.fbx, attack.clip),
                new Vector3(950f, 0f + i * 120f, 0f), report);
            state.speedParameterActive = true;
            state.speedParameter = ParamAttackSpeed;

            AnimatorStateTransition enter = AddAnyTransition(sm, state, 0.15f);
            enter.AddCondition(AnimatorConditionMode.If, 0f, ParamAttack);
            enter.AddCondition(AnimatorConditionMode.Equals, (int)attack.kind, ParamAttackType);

            AddTransition(state, hold, 0.2f, 0.92f).AddCondition(AnimatorConditionMode.If, 0f, ParamSmoking);
            AddTransition(state, empty, 0.2f, 0.92f).AddCondition(AnimatorConditionMode.IfNot, 0f, ParamSmoking);
        }
    }

    // ───────────────────────────── 選單 3：測試場景 ─────────────────────────────

    [MenuItem("Tools/Smokee/A - ANI07-09 3. 建立動手測試場景")]
    public static void CreateAttackTestScene()
    {
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        if (controller == null)
        {
            Fail("找不到 NpcAnimator.controller，請先執行選單 ANI07-09 1、2。");
            return;
        }
        if (File.Exists(AttackTestScenePath)
            && !EditorUtility.DisplayDialog("ANI07-09 3", "測試場景已經存在，要重新建立嗎？（場景裡手動調整過的東西會不見）", "重新建立", "取消"))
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

        // 代表玩家的物件（1.7 公尺高的膠囊，腳底在地上）
        GameObject target = new GameObject("PlayerStandIn");
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(target.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.85f, 0f);
        body.transform.localScale = new Vector3(0.5f, 0.85f, 0.5f);

        StringBuilder missing = new StringBuilder();
        NpcAnimationDriver[] drivers = new NpcAnimationDriver[Attacks.Length];
        for (int i = 0; i < Attacks.Length; i++)
        {
            var attack = Attacks[i];
            GameObject character = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFolder + "/" + attack.character);
            GameObject propPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ItemFolder + "/" + attack.prop + ".prefab");
            if (character == null || propPrefab == null)
            {
                missing.AppendLine(character == null ? attack.character : attack.prop);
                continue;
            }

            Vector3 toTarget = -attack.position;
            toTarget.y = 0f;
            GameObject root = new GameObject(attack.objectName);
            root.transform.SetPositionAndRotation(attack.position, Quaternion.LookRotation(toTarget.normalized, Vector3.up));

            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(character, scene);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform, false);

            // 和 GameScene 的開場路人一樣：道具放在根物件底下、名稱 AttackProp_…，Play 時 NpcAnimationDriver 會把它移到右手
            GameObject prop = (GameObject)PrefabUtility.InstantiatePrefab(propPrefab, scene);
            prop.name = "AttackProp_" + attack.prop;
            prop.transform.SetParent(root.transform, false);
            prop.transform.localPosition = new Vector3(0.3f, 0.8f, 0.15f);

            NpcAnimationDriver driver = root.AddComponent<NpcAnimationDriver>();
            SerializedObject so = new SerializedObject(driver);
            so.FindProperty("_controller").objectReferenceValue = controller;
            so.FindProperty("_smokeOnStart").boolValue = false;
            so.FindProperty("_cigaretteVisibleOnStart").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            drivers[i] = driver;
        }

        GameObject testRoot = new GameObject("NpcAttackTest");
        NpcAttackTestDriver testDriver = testRoot.AddComponent<NpcAttackTestDriver>();
        SerializedObject testSo = new SerializedObject(testDriver);
        testSo.FindProperty("_grandma").objectReferenceValue = drivers[0];
        testSo.FindProperty("_kid").objectReferenceValue = drivers[1];
        testSo.FindProperty("_mom").objectReferenceValue = drivers[2];
        testSo.FindProperty("_target").objectReferenceValue = target.transform;
        testSo.ApplyModifiedPropertiesWithoutUndo();

        Camera camera = Object.FindFirstObjectByType<Camera>();
        if (camera != null)
        {
            camera.transform.position = new Vector3(3.6f, 2f, 1.6f);
            camera.transform.LookAt(new Vector3(0f, 0.9f, 1.1f));
        }

        EditorSceneManager.SaveScene(scene, AttackTestScenePath);
        Selection.activeGameObject = testRoot;

        string message = "測試場景已建立：" + AttackTestScenePath + "\n按 Play 後照畫面左上角的按鍵測試。"
                         + (missing.Length > 0 ? "\n\n⚠ 找不到這些角色或道具：\n" + missing : "");
        Debug.Log("【ANI07-09 3】" + message);
        EditorUtility.DisplayDialog("ANI07-09 3 完成", message, "好");
    }
}

using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 【A，2026-12-20】兩個一鍵設定（只改 Prefab，不改場景）：
/// 1. 奶奶的藏寶圖：量出待機時右手手指的實際位置，讓手指貼在地圖背面捏住上緣內側角，紙往身體外側展開、不穿過手。
///    地圖掛在手骨底下，所以揮動、走路時會一起動。想微調：打開 CharacterVisual_P08_Grandma_Map，選右手底下的 PropSocket_R。
/// 1-2. 故事二女孩的手機：同樣量手的位置，手機放到手的前面，手在手機背後握著。
/// 2. BOSS 難度：套用 12/20 的建議數值（可再執行一次「改回原本」）。
/// </summary>
public static class A1220FixTools
{
    private const string GrandmaPath = "Assets/_Project/Prefabs/Characters/P08_Grandma/CharacterVisual_P08_Grandma_Map.prefab";
    private const string GirlPath = "Assets/_Project/Prefabs/Characters/P05_Girl/CharacterVisual_P05_Girl_Phone.prefab";
    private const string IdleClipPath = "Assets/Hodaart/HodaartLowPolyCharacterCollection3/Animations/Idle.anim";
    private const string BossPath = "Assets/_Project/Prefabs/Boss/Boss.prefab";
    private const string SocketName = "PropSocket_R";

    // 藏寶圖紙片：30 × 20 公分，中心點在下緣中央，圖朝 +Z
    private const float MapHeight = 0.20f;
    private const float MapHalfWidth = 0.15f;

    [MenuItem("Tools/Smokee/A - 12-20 奶奶藏寶圖：調整拿的位置")]
    private static void FixGrandmaMap()
    {
        FixHeldProp(GrandmaPath, "奶奶藏寶圖", false);
    }

    [MenuItem("Tools/Smokee/A - 12-20 故事二女孩手機：調整拿的位置")]
    private static void FixGirlPhone()
    {
        FixHeldProp(GirlPath, "女孩手機", true);
    }

    private static void FixHeldProp(string prefabPath, string title, bool phone)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        AnimationClip idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
        if (prefab == null || idle == null)
        {
            EditorUtility.DisplayDialog(title, "找不到角色 Prefab 或待機動畫，沒有修改任何東西。", "好");
            return;
        }

        Vector3 localPos;
        Quaternion localRot;
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        try
        {
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (!ComputeMapPose(instance, idle, phone, out localPos, out localRot))
            {
                EditorUtility.DisplayDialog(title, "找不到右手骨頭，沒有修改任何東西。", "好");
                return;
            }
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            Transform socket = FindDeep(root.transform, SocketName);
            if (socket == null)
            {
                EditorUtility.DisplayDialog(title, "Prefab 裡找不到 " + SocketName + "，沒有修改任何東西。", "好");
                return;
            }
            socket.localPosition = localPos;
            socket.localRotation = localRot;
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        Debug.Log("[12-20] " + title + "位置已更新：" + localPos.ToString("F3"));
        EditorUtility.DisplayDialog(title, "完成！請按 Play 看靜止與做動作時的樣子。", "好");
    }

    private static bool ComputeMapPose(GameObject instance, AnimationClip idle, bool phone, out Vector3 localPos, out Quaternion localRot)
    {
        localPos = Vector3.zero;
        localRot = Quaternion.identity;
        Animator animator = instance.GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman) return false;

        AnimationMode.StartAnimationMode();
        try
        {
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(animator.gameObject, idle, 0f);
            AnimationMode.EndSampling();

            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null) return false;
            Transform index = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);

            Vector3 forward = instance.transform.forward;
            Vector3 fingers = index != null ? (index.position - hand.position).normalized : Vector3.down;
            // 紙面朝前；紙的上方 = 手指的反方向（攤平到紙面上）
            Vector3 up = Vector3.ProjectOnPlane(-fingers, forward);
            up = up.sqrMagnitude > 0.05f ? up.normalized : Vector3.up;
            if (up.y < 0f) up = -up;
            Vector3 outward = Vector3.ProjectOnPlane(instance.transform.right, up).normalized;

            MeasureHand(instance, hand, index, up, forward, outward, phone ? 0.12f : 0.04f, out float tipAlongUp, out float front, out float side);

            // 上緣在指尖往上 3 公分；紙面在手的最前面再往前 0.4 公分（手在紙的背面）；紙往身體外側展開
            float pivotUp = tipAlongUp + 0.03f - MapHeight;
            float pivotSide = side + MapHalfWidth - 0.04f;
            float gap = 0.004f;
            if (phone)
            {
                // 手機 8 × 16 × 1 公分，中心點在正中間：下緣比指尖低 5 公分，稍微往外避開裙子
                pivotUp = tipAlongUp + 0.03f;
                pivotSide = side + 0.02f;
                gap = 0.008f; // 手機一半的厚度＋一點空隙
            }
            Vector3 position = hand.position + up * pivotUp + forward * (front + gap) + outward * pivotSide;

            localPos = hand.InverseTransformPoint(position);
            localRot = Quaternion.Inverse(hand.rotation) * Quaternion.LookRotation(forward, up);
            return true;
        }
        finally
        {
            AnimationMode.StopAnimationMode();
        }
    }

    /// <summary>量手的網格（相對手腕）：指尖的位置、手指最前面、手指左右的中間。讀不到網格時用骨頭估計。</summary>
    private static void MeasureHand(GameObject instance, Transform hand, Transform index, Vector3 up, Vector3 forward, Vector3 outward,
        float overlapHeight, out float tipAlongUp, out float front, out float side)
    {
        tipAlongUp = float.MaxValue;
        front = float.MinValue;
        side = 0f;
        var points = new System.Collections.Generic.List<Vector3>();

        foreach (SkinnedMeshRenderer smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            Mesh mesh = smr.sharedMesh;
            if (mesh == null) continue;
            BoneWeight[] weights = mesh.boneWeights;
            Transform[] bones = smr.bones;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            Vector3[] vertices = baked.vertices;
            for (int i = 0; i < vertices.Length && i < weights.Length; i++)
            {
                int boneIndex = weights[i].boneIndex0; // 影響最大的骨頭
                if (boneIndex < 0 || boneIndex >= bones.Length || bones[boneIndex] == null) continue;
                if (!bones[boneIndex].IsChildOf(hand)) continue;
                points.Add(smr.transform.TransformPoint(vertices[i]) - hand.position);
            }
            Object.DestroyImmediate(baked);
        }

        if (points.Count == 0)
        {
            Vector3 knuckle = index != null ? index.position - hand.position : -up * 0.08f;
            tipAlongUp = Vector3.Dot(knuckle, up) * 1.8f;
            front = Vector3.Dot(knuckle, forward) + 0.04f;
            side = Vector3.Dot(knuckle, outward);
            Debug.LogWarning("[12-20] 讀不到手的網格，改用骨頭估計藏寶圖的位置，可能需要手動微調。");
            return;
        }

        foreach (Vector3 p in points)
        {
            tipAlongUp = Mathf.Min(tipAlongUp, Vector3.Dot(p, up));
        }
        // 只看會和道具重疊的那一段手（指尖往上 overlapHeight 公尺）
        float minSide = float.MaxValue, maxSide = float.MinValue;
        foreach (Vector3 p in points)
        {
            if (Vector3.Dot(p, up) > tipAlongUp + overlapHeight) continue;
            front = Mathf.Max(front, Vector3.Dot(p, forward));
            float s = Vector3.Dot(p, outward);
            minSide = Mathf.Min(minSide, s);
            maxSide = Mathf.Max(maxSide, s);
        }
        side = (minSide + maxSide) * 0.5f;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == name) return t;
        }
        return null;
    }

    // ─────────────────────────── BOSS 難度 ───────────────────────────

    [MenuItem("Tools/Smokee/A - 12-20 BOSS 難度：套用建議數值")]
    private static void ApplyBossDifficulty()
    {
        SetBoss("套用建議數值", 220f, 1f, 8f, 2.2f, 3f, 1.2f);
    }

    [MenuItem("Tools/Smokee/A - 12-20 BOSS 難度：改回原本數值")]
    private static void RevertBossDifficulty()
    {
        SetBoss("改回原本數值", 150f, 0.5f, 6f, 2.6f, 4f, 1.5f);
    }

    private static void SetBoss(string title, float hp, float regen, float ringDamage, float groundInterval, float skyInterval, float windup)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(BossPath);
        try
        {
            BossHealth health = root.GetComponentInChildren<BossHealth>(true);
            BossAttack attack = root.GetComponentInChildren<BossAttack>(true);
            if (health == null || attack == null)
            {
                EditorUtility.DisplayDialog("BOSS 難度", "Boss Prefab 上找不到 BossHealth 或 BossAttack，沒有修改。", "好");
                return;
            }

            var report = new StringBuilder();
            var h = new SerializedObject(health);
            Set(h, "_maxHp", hp, "血量", report);
            Set(h, "_groundRegenPerSmoker", regen, "地面：每位吸菸者每秒回血", report);
            Set(h, "_skyRegenPerSmoker", regen, "天上：每位吸菸者每秒回血", report);
            h.ApplyModifiedPropertiesWithoutUndo();

            var a = new SerializedObject(attack);
            Set(a, "_smokeRingDamage", ringDamage, "菸圈傷害", report);
            Set(a, "_smokeRingInterval", groundInterval, "地面菸圈間隔", report);
            Set(a, "_skyRingInterval", skyInterval, "天上菸圈間隔", report);
            Set(a, "_meleeWindup", windup, "揮拳預備時間", report);
            a.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, BossPath);
            Debug.Log("[12-20] BOSS 難度（" + title + "）\n" + report);
            EditorUtility.DisplayDialog("BOSS 難度", title + "完成：\n\n" + report, "好");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void Set(SerializedObject so, string field, float value, string label, StringBuilder report)
    {
        SerializedProperty property = so.FindProperty(field);
        if (property == null)
        {
            report.AppendLine("⚠ 找不到欄位 " + field);
            return;
        }
        report.AppendLine(label + "：" + property.floatValue.ToString("0.##") + " → " + value.ToString("0.##"));
        property.floatValue = value;
    }
}

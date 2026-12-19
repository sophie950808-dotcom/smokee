using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 揍路人的小彩蛋：玩家揮拳時，前方沒有菸怪或 BOSS 可打，就打到最近的 NPC。
/// NPC 上半身往後彎、晃一下，頭上冒一句台詞（正在吸菸 = 喊痛；沒吸菸 = 叫你不要亂打人），加一聲打擊音效。
/// 純外觀：不扣血、不加淨化、不熄菸，也不影響劇情。PlayerAttack 會自動加到 Player 上，不用手動掛。
/// </summary>
[DefaultExecutionOrder(200)] // 在動畫與其他 LateUpdate 之後才加上彎腰
[DisallowMultipleComponent]
public class NpcPunchReaction : MonoBehaviour
{
    [Header("判定")]
    [Tooltip("打得到 NPC 的水平距離（公尺）")]
    [SerializeField] private float _range = 1.9f;
    [Tooltip("前方幾度內算打到（總角度）")]
    [SerializeField] private float _angle = 100f;

    [Header("反應")]
    [Tooltip("彎腰動作的秒數")]
    [SerializeField] private float _reactSeconds = 0.9f;
    [Tooltip("上半身往後彎幾度（脊椎、胸、頭合計）")]
    [SerializeField] private float _bendAngle = 42f;
    [Tooltip("左右晃動幾度")]
    [SerializeField] private float _shakeAngle = 7f;
    [Tooltip("台詞停留秒數")]
    [SerializeField] private float _bubbleSeconds = 2f;

    [Header("音效")]
    [Tooltip("打中 NPC 的音量（0–1）")]
    [SerializeField, Range(0f, 1f)] private float _hitVolume = 0.75f;

    [Header("台詞")]
    [Tooltip("正在吸菸的 NPC 被打到")]
    [SerializeField] private string[] _smokingLines =
    {
        "啊！好痛好痛！",
        "哎唷！我的菸差點掉了！",
        "痛痛痛！別打了啦！",
        "好啦好啦，我知道抽菸不好嘛！",
    };
    [Tooltip("沒有吸菸的 NPC 被打到")]
    [SerializeField] private string[] _notSmokingLines =
    {
        "不要隨便亂打人啦，我又沒有抽菸！",
        "不可以亂使用暴力！",
        "好痛！你打錯人了吧？",
        "有話好好說，不要動手動腳！",
    };

    private class Reaction
    {
        public Animator Animator;
        public Transform[] Bones;
        public Quaternion[] BaseRotations;    // 動畫給的姿勢
        public Quaternion[] AppliedRotations; // 加上彎腰後的姿勢
        public bool HasApplied;
        public float StartTime;
        public Vector3 PushDirection;
        public Transform Head;
        public AmbientDialogueBubble Bubble;
        public float NextLineTime;
        public int LastLine = -1;
        public bool Bending;
        public string[] Voices;
        public int LastVoice = -1;
        public float NextVoiceTime;
    }

    private readonly Dictionary<Animator, Reaction> _reactions = new Dictionary<Animator, Reaction>();
    private readonly List<Animator> _deadKeys = new List<Animator>();
    private readonly RaycastHit[] _wallHits = new RaycastHit[16];
    private PlayerAttack _attack;

    private void OnEnable()
    {
        _attack = GetComponent<PlayerAttack>();
        if (_attack != null) _attack.OnAttack += HandleAttack;
    }

    private void OnDisable()
    {
        if (_attack != null) _attack.OnAttack -= HandleAttack;
        foreach (Reaction reaction in _reactions.Values)
        {
            RestorePose(reaction);
        }
    }

    private void HandleAttack()
    {
        // 菸怪、BOSS 優先；捏熄 QTE 中不打人
        if (_attack.CurrentTarget != null || SmokerNPC.ActiveQte != null)
        {
            return;
        }

        Animator npc = FindNpcInFront();
        if (npc != null)
        {
            React(npc);
        }
    }

    /// <summary>找前方最近、沒被牆擋住的人形 NPC。</summary>
    private Animator FindNpcInFront()
    {
        Vector3 forward = transform.forward;
        forward.y = 0f;
        Animator best = null;
        float bestDistance = _range;

        foreach (Animator animator in FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!animator.isHuman || animator.transform.IsChildOf(transform)) continue;
            if (animator.GetComponentInParent<BossHealth>() != null) continue;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) continue;

            Vector3 offset = hips.position - transform.position;
            if (Mathf.Abs(offset.y) > 2f) continue;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance > bestDistance) continue;
            if (distance > 0.05f && Vector3.Angle(forward, offset) > _angle * 0.5f) continue;
            if (!IsVisible(animator) || IsBehindWall(hips.position)) continue;

            best = animator;
            bestDistance = distance;
        }
        return best;
    }

    /// <summary>藏起來（Renderer 關掉）的 NPC 不能打。</summary>
    private static bool IsVisible(Animator animator)
    {
        foreach (SkinnedMeshRenderer body in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (body.enabled) return true;
        }
        return false;
    }

    private bool IsBehindWall(Vector3 target)
    {
        Vector3 origin = transform.position + Vector3.up * 1.1f;
        target.y = origin.y;
        Vector3 offset = target - origin;
        float distance = offset.magnitude - 0.35f; // NPC 自己的碰撞體不算牆
        if (distance <= 0f) return false;

        int count = Physics.RaycastNonAlloc(origin, offset.normalized, _wallHits, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider wall = _wallHits[i].collider;
            if (wall.transform.IsChildOf(transform)) continue;
            if (wall is CharacterController || wall is CapsuleCollider) continue; // 人
            return true;
        }
        return false;
    }

    private void React(Animator npc)
    {
        if (!_reactions.TryGetValue(npc, out Reaction reaction))
        {
            reaction = CreateReaction(npc);
            _reactions.Add(npc, reaction);
        }

        Vector3 push = npc.transform.position - transform.position;
        push.y = 0f;
        if (push.sqrMagnitude < 0.0025f)
        {
            push = transform.forward;
            push.y = 0f;
        }
        reaction.PushDirection = push.normalized;
        reaction.StartTime = Time.time;
        reaction.Bending = true;

        PlayHitSound(reaction);

        // 連打時台詞不要一直換，看得完一句
        if (Time.time >= reaction.NextLineTime)
        {
            reaction.NextLineTime = Time.time + 1.2f;
            ShowLine(reaction, IsSmoking(npc) ? _smokingLines : _notSmokingLines);
        }
    }

    /// <summary>NPC 喊「噢！」（依男、女、小孩、長輩挑聲音，音量每次略有不同），底下墊一點拳頭聲。</summary>
    private void PlayHitSound(Reaction reaction)
    {
        UStageAudio.Cue("punch-" + Random.Range(0, 2), _hitVolume * 0.55f);
        if (Time.time < reaction.NextVoiceTime) return; // 連打時等前一聲喊完
        reaction.NextVoiceTime = Time.time + 0.45f;
        string[] voices = reaction.Voices;
        reaction.LastVoice = voices.Length > 1 && reaction.LastVoice == 0 ? 1 : voices.Length > 1 && reaction.LastVoice == 1 ? 0 : Random.Range(0, voices.Length);
        UStageAudio.Cue(voices[reaction.LastVoice], _hitVolume * Random.Range(0.88f, 1f));
    }

    private static readonly string[] MaleVoices = { "npc-ow-male-0", "npc-ow-male-1" };
    private static readonly string[] FemaleVoices = { "npc-ow-female-0", "npc-ow-female-1" };
    private static readonly string[] KidVoices = { "npc-ow-kid-0" };
    private static readonly string[] GrandpaVoices = { "npc-ow-grandpa-0" };
    private static readonly string[] GrandmaVoices = { "npc-ow-grandma-0" };

    /// <summary>所有 NPC 都來自同一套角色（Character 01～10），骨架（Avatar）名稱裡有編號，用編號分辨聲音。</summary>
    private static string[] PickVoices(Animator npc)
    {
        string avatar = npc.avatar != null ? npc.avatar.name : "";
        if (avatar.Contains("Character 02")) return KidVoices;                                     // 小男孩、小學生
        if (avatar.Contains("Character 08")) return GrandpaVoices;                                 // 阿公
        if (avatar.Contains("Character 09")) return GrandmaVoices;                                 // 奶奶、阿嬤
        if (avatar.Contains("Character 04") || avatar.Contains("Character 05") || avatar.Contains("Character 07")) return FemaleVoices;
        return MaleVoices;
    }

    private static Reaction CreateReaction(Animator npc)
    {
        List<Transform> bones = new List<Transform>();
        foreach (HumanBodyBones id in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head })
        {
            Transform bone = npc.GetBoneTransform(id);
            if (bone != null) bones.Add(bone);
        }
        return new Reaction
        {
            Animator = npc,
            Bones = bones.ToArray(),
            BaseRotations = new Quaternion[bones.Count],
            AppliedRotations = new Quaternion[bones.Count],
            Head = npc.GetBoneTransform(HumanBodyBones.Head),
            Voices = PickVoices(npc),
        };
    }

    /// <summary>這位現在是不是正在吸菸。</summary>
    private static bool IsSmoking(Animator npc)
    {
        SmokerNPC smoker = npc.GetComponentInParent<SmokerNPC>();
        if (smoker != null) return smoker.IsSmoking;

        CigaretteAndExhaleVfx vfx = npc.GetComponentInParent<CigaretteAndExhaleVfx>();
        if (vfx != null && vfx.isActiveAndEnabled) return vfx.IsLit;

        NpcAnimationDriver driver = npc.GetComponentInParent<NpcAnimationDriver>();
        return driver != null && driver.IsSmoking;
    }

    private void ShowLine(Reaction reaction, string[] lines)
    {
        if (lines == null || lines.Length == 0)
        {
            return;
        }
        if (reaction.Bubble == null)
        {
            AmbientDialogueManager manager = AmbientDialogueManager.Instance;
            GameObject prefab = manager != null ? manager.BubblePrefab : Resources.Load<GameObject>("UArtAmbientBubble");
            if (prefab == null) return;
            GameObject go = Instantiate(prefab);
            go.name = "PunchBubble";
            reaction.Bubble = go.GetComponentInChildren<AmbientDialogueBubble>(true);
            if (reaction.Bubble == null)
            {
                Destroy(go);
                return;
            }
        }

        // 這位正在說環境台詞時先收起來，兩個氣泡才不會疊在一起
        AmbientDialogue ambient = reaction.Animator.GetComponentInParent<AmbientDialogue>();
        if (ambient != null) ambient.SuppressFor(_bubbleSeconds + 1f);

        int index = Random.Range(0, lines.Length);
        if (index == reaction.LastLine) index = (index + 1) % lines.Length;
        reaction.LastLine = index;
        PlaceBubble(reaction);
        reaction.Bubble.Show(lines[index], _bubbleSeconds, null);
    }

    private static void PlaceBubble(Reaction reaction)
    {
        Vector3 top = reaction.Head != null
            ? TargetMarker.HeadTop(reaction.Head)
            : reaction.Animator.transform.position + Vector3.up * 1.8f;
        reaction.Bubble.transform.root.position = top + Vector3.up * 0.25f;
    }

    private void LateUpdate()
    {
        foreach (KeyValuePair<Animator, Reaction> pair in _reactions)
        {
            if (pair.Key == null)
            {
                _deadKeys.Add(pair.Key); // NPC 被刪掉了
                continue;
            }
            Reaction reaction = pair.Value;
            if (reaction.Bending) UpdateBend(reaction);
            if (reaction.Bubble != null && reaction.Bubble.IsShowing)
            {
                if (pair.Key.gameObject.activeInHierarchy) PlaceBubble(reaction);
                else reaction.Bubble.Hide();
            }
        }

        foreach (Animator key in _deadKeys)
        {
            if (_reactions.TryGetValue(key, out Reaction dead) && dead.Bubble != null)
            {
                Destroy(dead.Bubble.transform.root.gameObject);
            }
            _reactions.Remove(key);
        }
        _deadKeys.Clear();
    }

    private void UpdateBend(Reaction reaction)
    {
        // 動畫這一幀沒有更新骨頭時（例如剛好不在畫面內），先拿掉上一幀加的彎腰，才不會越彎越多
        RestorePose(reaction);

        float t = (Time.time - reaction.StartTime) / Mathf.Max(0.05f, _reactSeconds);
        if (t >= 1f)
        {
            reaction.Bending = false;
            return;
        }

        // 很快往後仰，再慢慢回來，中間左右晃
        float bend = t < 0.18f
            ? Mathf.SmoothStep(0f, 1f, t / 0.18f)
            : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.18f) / 0.82f);
        float shake = Mathf.Sin(t * 30f) * (1f - t) * _shakeAngle;
        Vector3 axis = Vector3.Cross(Vector3.up, reaction.PushDirection);
        int count = reaction.Bones.Length;
        if (count == 0) return;
        Quaternion lean = Quaternion.AngleAxis(_bendAngle * bend / count, axis)
                          * Quaternion.AngleAxis(shake / count, reaction.PushDirection);

        for (int i = 0; i < count; i++)
        {
            reaction.BaseRotations[i] = reaction.Bones[i].localRotation;
        }
        for (int i = 0; i < count; i++)
        {
            reaction.Bones[i].rotation = lean * reaction.Bones[i].rotation;
            reaction.AppliedRotations[i] = reaction.Bones[i].localRotation;
        }
        reaction.HasApplied = true;
    }

    /// <summary>骨頭還停在我們上次設定的角度（動畫沒有重寫）時，改回動畫原本的角度。</summary>
    private static void RestorePose(Reaction reaction)
    {
        if (!reaction.HasApplied) return;
        reaction.HasApplied = false;
        for (int i = 0; i < reaction.Bones.Length; i++)
        {
            Transform bone = reaction.Bones[i];
            if (bone != null && Quaternion.Angle(bone.localRotation, reaction.AppliedRotations[i]) < 0.01f)
            {
                bone.localRotation = reaction.BaseRotations[i];
            }
        }
    }
}

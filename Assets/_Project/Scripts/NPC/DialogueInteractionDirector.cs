using UnityEngine;

/// <summary>
/// 對話互動、眼神對視、講話手勢與抱胸控制器（在 LateUpdate 疊加在 Animator 骨架上，確保動作 100% 看得見！）：
/// - 玩家 ↔ NPC 對話、或小故事中 NPC ↔ NPC 對話時：
///   1. 雙方身體平滑轉向彼此，且頭部骨架（Head）精準轉向對方眼睛高度（真實眼神對視）。
///   2. 說話中的 NPC：雙手做自然小幅度的講話揮動手勢＋溫和點頭。
///   3. 傾聽中或固執的吸菸者（如爸爸、阿公、朋友）：自動做出「抱胸」姿勢，輪到他講話時再轉成手部小幅度比劃！
/// </summary>
[DefaultExecutionOrder(-50)]
public class DialogueInteractionDirector : MonoBehaviour
{
    public static DialogueInteractionDirector Instance { get; private set; }

    private struct RigBones
    {
        public Transform Root;
        public Animator Anim;
        public Transform Head;
        public Transform LeftUpperArm;
        public Transform LeftLowerArm;
        public Transform RightUpperArm;
        public Transform RightLowerArm;
        public bool HasHeldCigarette;
        public bool Valid => Root != null && Anim != null && Anim.isHuman;
    }

    private string _lastSpeaker = string.Empty;
    private Transform _activeSpeaker;
    private Transform _activeListener;
    private RigBones _speakerRig;
    private RigBones _listenerRig;
    private bool _speakerPrefersCrossedArms;
    private bool _listenerPrefersCrossedArms;
    private float _talkTimer;
    private float _blend;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("DialogueInteractionDirector_Auto");
        DontDestroyOnLoad(go);
        go.AddComponent<DialogueInteractionDirector>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        DialogueUI dlg = DialogueUI.Instance;
        if (dlg == null || !dlg.IsShowing)
        {
            _blend = Mathf.MoveTowards(_blend, 0f, Time.unscaledDeltaTime * 6f);
            if (_blend <= 0.001f && _activeSpeaker != null)
            {
                ResetState();
            }
            return;
        }

        string speakerName = dlg.CurrentSpeaker ?? string.Empty;
        if (speakerName != _lastSpeaker)
        {
            _lastSpeaker = speakerName;
            ResolveConversationPair(speakerName);
        }

        float dt = Time.unscaledDeltaTime;
        _talkTimer += dt;
        _blend = Mathf.MoveTowards(_blend, 1f, dt * 5f);

        // 雙方身體平滑轉向彼此
        if (_activeSpeaker != null && _activeListener != null && _activeSpeaker != _activeListener)
        {
            SmoothFaceEachOther(_activeSpeaker, _activeListener, dt);
            SmoothFaceEachOther(_activeListener, _activeSpeaker, dt);
        }
    }

    /// <summary>在 Animator 算完骨架後執行，確保眼神對視、手部小幅度揮動與抱胸姿勢不會被待機動畫蓋掉！</summary>
    private void LateUpdate()
    {
        if (_blend <= 0.001f) return;

        PlayerController pc = FindFirstObjectByType<PlayerController>();
        Transform playerTr = pc != null ? pc.transform : null;

        // 1. 說話者：眼神看著聽眾 ＋ 手部小幅度揮動（手上拿菸時保持右手穩穩持菸不插進胸口，由左手比劃！）＋ 輕微點頭
        if (_speakerRig.Valid && _activeSpeaker != playerTr)
        {
            ApplyEyeContact(_speakerRig, _activeListener, _listenerRig.Head, isSpeaking: true);
            if (_speakerRig.HasHeldCigarette)
            {
                ApplyCigaretteHoldingTalkGesture(_speakerRig, _talkTimer, _blend);
            }
            else if (_speakerPrefersCrossedArms && (_talkTimer % 5.0f) > 3.2f)
            {
                ApplyCrossedArms(_speakerRig, _blend);
            }
            else
            {
                ApplyTalkingHandGesture(_speakerRig, _talkTimer, _blend);
            }
        }

        // 2. 聽眾 NPC：眼神看著說話者 ＋ 傾聽姿勢（空手固執角色抱胸；手上有拿菸則自然持菸不抱胸）
        if (_listenerRig.Valid && _activeListener != playerTr)
        {
            ApplyEyeContact(_listenerRig, _activeSpeaker, _speakerRig.Head, isSpeaking: false);
            if (_listenerPrefersCrossedArms && !_listenerRig.HasHeldCigarette)
            {
                ApplyCrossedArms(_listenerRig, _blend);
            }
        }
    }

    private void ApplyEyeContact(RigBones rig, Transform targetRoot, Transform targetHead, bool isSpeaking)
    {
        if (rig.Head == null || targetRoot == null) return;

        Vector3 targetEyePos = targetHead != null
            ? targetHead.position
            : (targetRoot.position + Vector3.up * 1.48f);

        Vector3 toEye = targetEyePos - rig.Head.position;
        if (toEye.sqrMagnitude < 0.04f) return;

        // 限制頭部轉角在自然範圍內（水平 ±35°、上下 ±20°），避免脖子轉過頭
        Vector3 localDir = rig.Root.InverseTransformDirection(toEye.normalized);
        float yaw = Mathf.Clamp(Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg, -35f, 35f);
        float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(localDir.y, -0.9f, 0.9f)) * Mathf.Rad2Deg, -20f, 20f);

        float talkNod = isSpeaking ? Mathf.Sin(_talkTimer * 6.8f) * 6.5f : Mathf.Sin(_talkTimer * 2.2f) * 2.5f;
        Quaternion eyeRot = Quaternion.Euler((pitch + talkNod) * _blend, yaw * _blend, 0f);
        rig.Head.localRotation = rig.Head.localRotation * eyeRot;
    }

    private static void ApplyCigaretteHoldingTalkGesture(RigBones rig, float t, float weight)
    {
        // 右手拿著香菸時：維持原持菸姿態只做極小幅自然律動（菸穩穩留在手上、火星跟著手走不燙身）；空著的左手做講話小幅比劃！
        float subtleR = Mathf.Sin(t * 3.4f) * 6f;
        if (rig.RightUpperArm != null)
            rig.RightUpperArm.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(8f + subtleR, 0f, -6f), weight);

        float waveL = Mathf.Sin(t * 5.0f) * 14f;
        float liftL = 24f + Mathf.Sin(t * 3.0f) * 8f;
        float elbowL = 38f + Mathf.Sin(t * 5.0f + 0.5f) * 12f;
        if (rig.LeftUpperArm != null)
            rig.LeftUpperArm.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(liftL, 10f, 16f + waveL), weight);
        if (rig.LeftLowerArm != null)
            rig.LeftLowerArm.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(0f, elbowL, -10f), weight);
    }

    private static void ApplyTalkingHandGesture(RigBones rig, float t, float weight)
    {
        // 右手自然抬起小幅度比劃、左手配合輕微擺動
        float waveR = Mathf.Sin(t * 5.2f) * 14f;
        float liftR = 26f + Mathf.Sin(t * 3.1f) * 8f;
        float elbowR = 42f + Mathf.Sin(t * 5.2f + 0.6f) * 14f;

        float waveL = Mathf.Cos(t * 4.0f) * 8f;
        float liftL = 14f + Mathf.Cos(t * 2.6f) * 5f;

        if (rig.RightUpperArm != null)
            rig.RightUpperArm.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(liftR, -10f, -18f + waveR), weight);
        if (rig.RightLowerArm != null)
            rig.RightLowerArm.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(0f, -elbowR, 12f), weight);

        if (rig.LeftUpperArm != null)
            rig.LeftUpperArm.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(liftL, 8f, 14f + waveL), weight);
        if (rig.LeftLowerArm != null)
            rig.LeftLowerArm.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(0f, 24f, -8f), weight);
    }

    private static void ApplyCrossedArms(RigBones rig, float weight)
    {
        // 雙臂往胸前收攏交疊（抱胸姿勢）
        if (rig.RightUpperArm != null)
            rig.RightUpperArm.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(42f, -38f, -24f), weight);
        if (rig.RightLowerArm != null)
            rig.RightLowerArm.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(10f, -88f, 18f), weight);

        if (rig.LeftUpperArm != null)
            rig.LeftUpperArm.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(42f, 38f, 24f), weight);
        if (rig.LeftLowerArm != null)
            rig.LeftLowerArm.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(10f, 88f, -18f), weight);
    }

    private void ResolveConversationPair(string speakerName)
    {
        _talkTimer = 0f;

        PlayerController pc = FindFirstObjectByType<PlayerController>();
        Transform playerTr = pc != null ? pc.transform : null;

        Transform speakerTr = FindCharacterBySpeakerName(speakerName, playerTr);
        Transform listenerTr = null;

        if (speakerTr == playerTr)
        {
            listenerTr = FindNearestTalkingNpc(playerTr, exclude: playerTr);
        }
        else if (speakerTr != null)
        {
            Transform partnerNpc = FindStoryPartnerNpc(speakerName, speakerTr);
            if (partnerNpc != null && partnerNpc.gameObject.activeInHierarchy)
            {
                float distToPartner = Vector3.Distance(speakerTr.position, partnerNpc.position);
                float distToPlayer = playerTr != null ? Vector3.Distance(speakerTr.position, playerTr.position) : 999f;
                listenerTr = (distToPartner <= 8.5f && distToPartner <= distToPlayer + 2.5f) ? partnerNpc : playerTr;
            }
            else
            {
                listenerTr = playerTr;
            }
        }
        else if (playerTr != null)
        {
            speakerTr = FindNearestTalkingNpc(playerTr, exclude: playerTr);
            listenerTr = playerTr;
        }

        _activeSpeaker = speakerTr;
        _activeListener = listenerTr;
        _speakerRig = CacheRig(_activeSpeaker);
        _listenerRig = CacheRig(_activeListener);

        _speakerPrefersCrossedArms = IsStubbornSmokerName(speakerName) || IsStubbornSmokerTransform(_activeSpeaker);
        _listenerPrefersCrossedArms = IsStubbornSmokerTransform(_activeListener);
    }

    private static bool IsStubbornSmokerName(string n)
    {
        return !string.IsNullOrEmpty(n) && (n.Contains("爸爸") || n.Contains("阿公") || n.Contains("朋友"));
    }

    private static bool IsStubbornSmokerTransform(Transform tr)
    {
        if (tr == null) return false;
        string n = tr.name;
        return n.Contains("Dad") || n.Contains("Grandpa") || n.Contains("Friend") || n.Contains("SmokingNPC");
    }

    private static RigBones CacheRig(Transform root)
    {
        var rig = new RigBones { Root = root };
        if (root == null) return rig;

        rig.HasHeldCigarette = root.GetComponentInChildren<HeldCigarette>(false) != null;
        Animator anim = root.GetComponentInChildren<Animator>();
        rig.Anim = anim;
        if (anim != null && anim.isHuman)
        {
            rig.Head = anim.GetBoneTransform(HumanBodyBones.Head);
            rig.LeftUpperArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rig.LeftLowerArm = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            rig.RightUpperArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rig.RightLowerArm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
        }
        return rig;
    }

    private static void SmoothFaceEachOther(Transform self, Transform target, float dt)
    {
        if (self == null || target == null) return;
        Vector3 dir = target.position - self.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.04f) return;
        Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
        self.rotation = Quaternion.Slerp(self.rotation, targetRot, Mathf.Clamp01(dt * 6f));
    }

    private static Transform FindCharacterBySpeakerName(string speaker, Transform playerTr)
    {
        if (string.IsNullOrEmpty(speaker)) return null;
        if (speaker == "你" || speaker.Contains("玩家") || speaker.Contains("主角")) return playerTr;

        if (speaker.Contains("小男孩") || speaker.Contains("小宇")) return FindByNames("NPC_Boy", "Story1_Boy");
        if (speaker.Contains("爸爸")) return FindByMarkerOrName("Story1_Dad", "Dad", "Smoker_Dad");
        if (speaker.Contains("女孩")) return FindByNames("NPC_Girl", "Story2_Girl");
        if (speaker.Contains("朋友")) return FindByMarkerOrName("Story2_Friends", "FriendA", "SmokingNPC");
        if (speaker.Contains("老奶奶") || speaker.Contains("奶奶") || speaker.Contains("阿嬤")) return FindByNames("NPC_Grandma", "Story3_Grandma");
        if (speaker.Contains("阿公") || speaker.Contains("老伴")) return FindByMarkerOrName("Story3_Grandpa", "Grandpa", "Smoker_Grandpa");
        return null;
    }

    private static Transform FindStoryPartnerNpc(string speaker, Transform speakerTr)
    {
        if (speaker.Contains("爸爸")) return FindByNames("NPC_Boy");
        if (speaker.Contains("小男孩") || speaker.Contains("小宇")) return FindByMarkerOrName("Story1_Dad", "Dad");
        if (speaker.Contains("女孩")) return FindByMarkerOrName("Story2_Friends", "FriendA");
        if (speaker.Contains("朋友")) return FindByNames("NPC_Girl");
        if (speaker.Contains("老奶奶") || speaker.Contains("奶奶") || speaker.Contains("阿嬤")) return FindByMarkerOrName("Story3_Grandpa", "Grandpa");
        if (speaker.Contains("阿公")) return FindByNames("NPC_Grandma");
        return null;
    }

    private static Transform FindByMarkerOrName(string markerId, params string[] fallbackNames)
    {
        foreach (StoryActorMarker m in FindObjectsByType<StoryActorMarker>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (m != null && m.Id == markerId && m.gameObject.activeInHierarchy) return m.transform;
        }
        return FindByNames(fallbackNames);
    }

    private static Transform FindByNames(params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            GameObject go = GameObject.Find(names[i]);
            if (go != null && go.activeInHierarchy) return go.transform;
        }
        return null;
    }

    private static Transform FindNearestTalkingNpc(Transform origin, Transform exclude)
    {
        if (origin == null) return null;
        Transform best = null;
        float bestDist = 7.5f;

        foreach (StoryActorMarker m in FindObjectsByType<StoryActorMarker>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (m == null || m.transform == exclude || !m.gameObject.activeInHierarchy) continue;
            float d = Vector3.Distance(origin.position, m.transform.position);
            if (d < bestDist) { bestDist = d; best = m.transform; }
        }
        foreach (SimpleStoryNPC n in FindObjectsByType<SimpleStoryNPC>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (n == null || n.transform == exclude || !n.gameObject.activeInHierarchy) continue;
            float d = Vector3.Distance(origin.position, n.transform.position);
            if (d < bestDist) { bestDist = d; best = n.transform; }
        }
        return best;
    }

    private void ResetState()
    {
        _lastSpeaker = string.Empty;
        _activeSpeaker = null;
        _activeListener = null;
        _speakerRig = default;
        _listenerRig = default;
    }
}

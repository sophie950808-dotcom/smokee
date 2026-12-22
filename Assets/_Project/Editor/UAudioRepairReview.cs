#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Reflection;
/// <summary>驗證音量邏輯，不改玩家音量設定或儲存場景。</summary>
public static class UAudioRepairReview
{
    [MenuItem("Smokee/U 美術/24 音訊音量邏輯檢查")]
    public static void Check()
    {
        if(!Application.isPlaying||SceneManager.GetActiveScene().name!="MainMenu"){Debug.LogWarning("請在主選單 Play 中執行音訊檢查。");return;}
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var go=new GameObject("AudioRepairTransientCheck");
        try
        {
            if(StoryAudioPlayer.Instance)throw new System.InvalidOperationException("目前已有劇情聲音播放器，未建立測試物件。");
            var story=go.AddComponent<StoryAudioPlayer>();foreach(var source in go.GetComponentsInChildren<AudioSource>())source.mute=true;
            story.StartAiDrama(.5f);
            var field=typeof(StoryAudioPlayer).GetField("_phoneMixVolume",flags);float initial=(float)field.GetValue(story);
            for(int i=0;i<5;i++)typeof(StoryAudioPlayer).GetMethod("Update",flags).Invoke(story,null);
            float after=(float)field.GetValue(story);
            if(Mathf.Abs(initial-after)>.00001f)throw new System.InvalidOperationException($"手機音量漂移：{initial} -> {after}");
            var stage=Object.FindFirstObjectByType<UStageAudio>();if(!stage)throw new System.InvalidOperationException("缺少配樂播放器");
            var duck=typeof(UStageAudio).GetField("_duck",flags);float before=(float)duck.GetValue(stage);
            UStageAudio.Cue("victory",.38f,duckMusic:false);
            if(Mathf.Abs(before-(float)duck.GetValue(stage))>.00001f)throw new System.InvalidOperationException("道具提示仍改變配樂壓低時間");
            Debug.Log($"AUDIO_REPAIR_PASS: 手機音量 {initial:F5} -> {after:F5}，道具提示未新增配樂壓低；未變更音量設定。");
        }
        finally{Object.Destroy(go);}
    }
}
#endif

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Animations;
using UnityEngine.Playables;
using System.Collections.Generic;
/// <summary>即時繪製故事模型與手機演出；沒有遊戲判定與輸入。</summary>
public sealed class UStoryModelPreview : MonoBehaviour
{
    private static UStoryModelPreview _warning,_phone;
    private GameObject _stage,_model,_finger;
    private Camera _camera;
    private RenderTexture _target;
    private float _touched,_press;
    private bool _renderRequested;
    private int _hits,_sourceId;
    private Material _material;
    private Rig _body;
    private Transform _phoneRoot;
    private RenderTexture _dramaTarget;
    private Camera _dramaCamera;
    private readonly List<Rig> _rigs=new List<Rig>();
    private sealed class Rig
    {
        public Transform Root;public Animator Animator;public PlayableGraph Graph;public AnimationClipPlayable Clip;public float Length,Clock;
        public void Evaluate(float delta){if(Graph.IsValid()){Clock=(Clock+delta)%Mathf.Max(.1f,Length);Clip.SetTime(Clock);Graph.Evaluate(0);}}
    }
    private Rig CloneRig(Transform source,Transform parent,float height,AnimationClip clip)
    {
        var original=source.GetComponentInChildren<Animator>(true);
        if(!original||!original.avatar||!original.avatar.isHuman)return null;
        var map=new Dictionary<Transform,Transform>();
        Transform Copy(Transform src,Transform owner)
        {var dst=new GameObject(src.name).transform;dst.gameObject.layer=30;dst.SetParent(owner,false);dst.localPosition=src.localPosition;dst.localRotation=src.localRotation;dst.localScale=src.localScale;map[src]=dst;foreach(Transform child in src)Copy(child,dst);return dst;}
        var holder=new GameObject("AnimatedRig").transform;holder.SetParent(parent,false);
        var root=Copy(original.transform,holder);root.localPosition=Vector3.zero;root.localRotation=Quaternion.identity;
        var bounds=new Bounds(original.transform.position,Vector3.zero);
        foreach(var renderer in original.GetComponentsInChildren<Renderer>(true))bounds.Encapsulate(renderer.bounds);
        float scale=height/Mathf.Max(.1f,bounds.size.y);root.localScale=original.transform.lossyScale*scale;
        root.localPosition=-Vector3.Scale(original.transform.InverseTransformPoint(bounds.center),root.localScale);
        foreach(var skin in original.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var target=map[skin.transform].gameObject.AddComponent<SkinnedMeshRenderer>();target.sharedMesh=skin.sharedMesh;target.localBounds=skin.localBounds;target.sharedMaterials=skin.sharedMaterials;target.updateWhenOffscreen=true;
            var bones=new Transform[skin.bones.Length];for(int i=0;i<bones.Length;i++)if(skin.bones[i])map.TryGetValue(skin.bones[i],out bones[i]);target.bones=bones;
            if(skin.rootBone&&map.TryGetValue(skin.rootBone,out var bone))target.rootBone=bone;
        }
        foreach(var mesh in original.GetComponentsInChildren<MeshFilter>(true))if(mesh.sharedMesh&&mesh.TryGetComponent<MeshRenderer>(out var renderer))
        {bool prop=false;for(var node=mesh.transform;node&&node!=original.transform;node=node.parent){string name=node.name.ToLowerInvariant();if(name.Contains("phone")||name.Contains("cigarette")||name.Contains("propsocket")){prop=true;break;}}if(prop)continue;
        map[mesh.transform].gameObject.AddComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;map[mesh.transform].gameObject.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;}
        var animator=root.gameObject.AddComponent<Animator>();animator.avatar=original.avatar;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        var rig=new Rig{Root=holder,Animator=animator};
        if(clip){rig.Graph=PlayableGraph.Create("StoryPreviewAnimation");rig.Graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var output=AnimationPlayableOutput.Create(rig.Graph,"Pose",animator);var playable=AnimationClipPlayable.Create(rig.Graph,clip);rig.Clip=playable;rig.Length=clip.length;output.SetSourcePlayable(playable);rig.Graph.Play();rig.Graph.Evaluate(0);}
        _rigs.Add(rig);return rig;
    }
    private static void Reach(Animator animator,HumanBodyBones upperId,HumanBodyBones lowerId,HumanBodyBones handId,Vector3 target)
    {
        var upper=animator.GetBoneTransform(upperId);var lower=animator.GetBoneTransform(lowerId);var hand=animator.GetBoneTransform(handId);if(!upper||!lower||!hand)return;
        for(int i=0;i<5;i++){lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,target-lower.position)*lower.rotation;upper.rotation=Quaternion.FromToRotation(hand.position-upper.position,target-upper.position)*upper.rotation;}
    }
    private readonly System.Collections.Generic.List<Mesh> _meshes=new System.Collections.Generic.List<Mesh>();
    private readonly System.Collections.Generic.List<GameObject> _actors=new System.Collections.Generic.List<GameObject>();
    /// <summary>以當次路人模型的網格建立隔離的即時演出，不複製角色腳本。</summary>
    public static void Warning(Transform source)
    {
        WarningInRect(new Rect(Screen.width*.5f-Screen.height*.16f,Screen.height*.5f+50,Screen.height*.32f,Screen.height*.38f),source);
    }
    /// <summary>以同一條角色演出流程檢查指定範圍，不修改原人物。</summary>
    public static void WarningInRect(Rect rect,Transform source)
    {
        if(!source)return;
        if(_warning&&_warning._sourceId!=source.GetInstanceID()){Destroy(_warning.gameObject);_warning=null;}
        if(!_warning){_warning=Create("WarningModel");_warning._sourceId=source.GetInstanceID();_warning.CopyModel(source);}
        _warning._touched=Time.unscaledTime;
        _warning.RenderPreview();
        GUI.DrawTexture(rect,_warning._target,ScaleMode.ScaleToFit,true);
    }
    /// <summary>顯示即時手機、短劇演出與按音量鍵的手，成功次數由原遊戲提供。</summary>
    public static void Phone(Rect rect,int hits)
    {
        if(!_phone){_phone=Create("PhoneDrama");_phone.BuildPhone();}
        _phone._touched=Time.unscaledTime;
        _phone.RenderPreview();
        if(hits!=_phone._hits){_phone._hits=hits;_phone._press=.6f;}
        GUI.DrawTexture(rect,_phone._target,ScaleMode.ScaleToFit,true);
        _phone.DrawSubtitle(rect);
    }
    private static UStoryModelPreview Create(string name)
    {
        var go=new GameObject(name);var view=go.AddComponent<UStoryModelPreview>();view.Build();return view;
    }
    private void Build()
    {
        _stage=new GameObject("PreviewStage");_stage.transform.position=new Vector3(12000,12000,12000);
        _target=new RenderTexture(480,680,24);_target.Create();
        var go=new GameObject("PreviewCamera");go.transform.SetParent(_stage.transform,false);_camera=go.AddComponent<Camera>();_camera.enabled=false;_camera.clearFlags=CameraClearFlags.SolidColor;_camera.backgroundColor=Color.clear;_camera.cullingMask=1<<30;_camera.orthographic=true;_camera.orthographicSize=1.6f;_camera.targetTexture=_target;go.transform.localPosition=new Vector3(0,0,-6);
        var shader=Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Color");_material=new Material(shader);_material.color=Color.white;
    }
    private GameObject Shape(string name,PrimitiveType type,Vector3 pos,Vector3 scale,Color color,Transform parent=null)
    {
        var go=GameObject.CreatePrimitive(type);go.name=name;go.layer=30;go.transform.SetParent(parent?parent:_stage.transform,false);go.transform.localPosition=pos;go.transform.localScale=scale;
        var collider=go.GetComponent<Collider>();if(collider)Destroy(collider);
        var material=new Material(_material);material.name="StoryPreviewOwned";material.color=color;go.GetComponent<Renderer>().sharedMaterial=material;return go;
    }
    private void CopyModel(Transform source)
    {
        var library=Resources.Load<UStoryAnimationLibrary>("UStoryAnimationLibrary");
        var rig=CloneRig(source,_stage.transform,2.5f,library?library.Cough:null);
        if(rig!=null){_model=rig.Root.gameObject;rig.Root.localRotation=Quaternion.Euler(0,180,0);}
        var lightGo=new GameObject("PreviewLight");lightGo.transform.SetParent(_stage.transform,false);var light=lightGo.AddComponent<Light>();light.type=LightType.Point;light.range=10;light.intensity=5;light.cullingMask=1<<30;lightGo.transform.localPosition=new Vector3(0,2,-3);
    }
    private void BuildPhone()
    {
        var library=Resources.Load<UStoryAnimationLibrary>("UStoryAnimationLibrary");
        var player=FindFirstObjectByType<PlayerController>();
        Transform source=player?player.transform:library&&library.DramaB?library.DramaB.transform:null;
        if(source){_body=CloneRig(source,_stage.transform,2.6f,library?library.Talk:null);if(_body!=null){_body.Root.localPosition=new Vector3(0,-.55f,.35f);_body.Root.localRotation=Quaternion.Euler(0,180,0);}}
        _phoneRoot=new GameObject("PhoneWithSideButtons").transform;_phoneRoot.SetParent(_stage.transform,false);_phoneRoot.localPosition=new Vector3(0,-.35f,-.5f);_phoneRoot.localScale=Vector3.one*.3f;_phoneRoot.localRotation=Quaternion.Euler(-6,8,-3);
        Shape("PhoneBody",PrimitiveType.Cube,Vector3.zero,new Vector3(1.05f,2.1f,.13f),new Color(.035f,.04f,.05f),_phoneRoot);
        var screen=Shape("PhoneScreen",PrimitiveType.Cube,new Vector3(0,0,-.08f),new Vector3(.94f,1.83f,.02f),Color.white,_phoneRoot);
        Shape("Speaker",PrimitiveType.Cube,new Vector3(0,.99f,-.09f),new Vector3(.25f,.018f,.02f),Color.gray,_phoneRoot);
        Shape("VolumeButton",PrimitiveType.Cube,new Vector3(.55f,.43f,0),new Vector3(.04f,.3f,.07f),Color.gray,_phoneRoot);
        var dramaStage=new GameObject("OriginalCharacterDrama");dramaStage.transform.SetParent(_stage.transform,false);dramaStage.transform.localPosition=new Vector3(30,0,0);
        _dramaTarget=new RenderTexture(320,560,24);_dramaTarget.Create();
        var camGo=new GameObject("DramaCamera");camGo.transform.SetParent(dramaStage.transform,false);var camera=camGo.AddComponent<Camera>();camera.enabled=false;_dramaCamera=camera;camera.targetTexture=_dramaTarget;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.24f,.38f,.43f);camera.cullingMask=1<<30;camera.orthographic=true;camera.orthographicSize=1.65f;camGo.transform.localPosition=new Vector3(0,0,-5);
        if(library){GameObject[] actors={library.DramaA,library.DramaB};for(int i=0;i<actors.Length;i++)if(actors[i]){var actor=CloneRig(actors[i].transform,dramaStage.transform,2.2f,library.Talk);if(actor!=null){actor.Root.localPosition=new Vector3(i==0?-.4f:.4f,-.05f,0);actor.Root.localRotation=Quaternion.Euler(0,i==0?160:200,0);}}}
        var screenMaterial=screen.GetComponent<Renderer>().sharedMaterial;screenMaterial.mainTexture=_dramaTarget;
        if(SystemInfo.graphicsUVStartsAtTop){screenMaterial.mainTextureScale=new Vector2(1,-1);screenMaterial.mainTextureOffset=new Vector2(0,1);}
        var lightGo=new GameObject("PhoneLight");lightGo.transform.SetParent(_stage.transform,false);var light=lightGo.AddComponent<Light>();light.type=LightType.Point;light.range=12;light.intensity=6;light.cullingMask=1<<30;lightGo.transform.localPosition=new Vector3(0,2,-3);
        _camera.orthographicSize=.64f;_camera.transform.localPosition=new Vector3(0,-.35f,-6);
    }
    private void LateUpdate()
    {
        if(Time.unscaledTime-_touched>.3f){Destroy(gameObject);return;}
        bool paused=Time.timeScale<=0;
        if(!paused)foreach(var rig in _rigs)rig.Evaluate(Time.unscaledDeltaTime);
        if(_body!=null&&_phoneRoot)
        {
            float press=Mathf.Sin(Mathf.Clamp01(_press/.6f)*Mathf.PI);
            Reach(_body.Animator,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,_phoneRoot.TransformPoint(new Vector3(-.57f,-.45f,-.12f)));
            Reach(_body.Animator,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,_phoneRoot.TransformPoint(new Vector3(.78f-.18f*press,.43f,-.12f)));
            var index=_body.Animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);if(index)index.localRotation*=Quaternion.Euler(press*22,0,0);
        }
        if(!paused)_press=Mathf.Max(0,_press-Time.unscaledDeltaTime);
        if(_finger)_finger.transform.localPosition=new Vector3(1.05f-Mathf.Sin(_press/.6f*Mathf.PI)*.2f,.55f,-.05f);
        for(int i=0;i<_actors.Count;i++)_actors[i].transform.localRotation=Quaternion.Euler(0,0,Mathf.Sin(Time.unscaledTime*3+i*2)*8);
        // OnGUI 只提出要求；離開 UI 渲染期間後每幀最多繪製一次，避免 URP 重入。
        if(_renderRequested){_renderRequested=false;if(_dramaCamera)RenderCamera(_dramaCamera,_dramaTarget);if(_camera)RenderCamera(_camera,_target);}
    }
    private void DrawSubtitle(Rect rect)
    {
        if(!_phoneRoot)return;
        float factor=Mathf.Min(rect.width/_target.width,rect.height/_target.height);
        float width=_target.width*factor,height=_target.height*factor;
        var point=_camera.WorldToViewportPoint(_phoneRoot.TransformPoint(new Vector3(0,-.65f,-.1f)));
        var left=_camera.WorldToViewportPoint(_phoneRoot.TransformPoint(new Vector3(-.44f,0,-.1f)));
        var right=_camera.WorldToViewportPoint(_phoneRoot.TransformPoint(new Vector3(.44f,0,-.1f)));
        float labelWidth=Mathf.Abs(right.x-left.x)*width;
        float x=rect.x+(rect.width-width)/2+point.x*width;
        float y=rect.y+(rect.height-height)/2+(1-point.y)*height;
        string[] lines={"我宣布！\n這瓶水，由我承包！","等等……\n那是我的水壺！","你成功吸引了\n我的注意！","先把聲音關小啦！"};
        var style=new GUIStyle(GUI.skin.label);style.font=CubicFontThemeRuntime.Theme?CubicFontThemeRuntime.Theme.LegacyFont:null;style.fontSize=Mathf.Max(10,Mathf.RoundToInt(16*factor));style.alignment=TextAnchor.MiddleCenter;style.wordWrap=true;style.normal.textColor=Color.white;
        GUI.Label(new Rect(x-labelWidth/2,y-30*factor,labelWidth,60*factor),lines[Mathf.FloorToInt(Time.timeSinceLevelLoad/3)%lines.Length],style);
    }
    private void RenderPreview()
    {
        if(Event.current.type==EventType.Repaint)_renderRequested=true;
    }
    private static void RenderCamera(Camera camera,RenderTexture target)
    {
        if(GraphicsSettings.currentRenderPipeline)
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
        else camera.Render();
    }
    private void OnDestroy()
    {
        if(_stage)foreach(var camera in _stage.GetComponentsInChildren<Camera>(true)){camera.targetTexture=null;camera.enabled=false;}

        foreach(var rig in _rigs)if(rig.Graph.IsValid())rig.Graph.Destroy();
        if(_dramaTarget){_dramaTarget.Release();Destroy(_dramaTarget);}
        foreach(var mesh in _meshes)Destroy(mesh);
        if(_stage){foreach(var r in _stage.GetComponentsInChildren<Renderer>())foreach(var m in r.sharedMaterials)if(m&&m.name=="StoryPreviewOwned")Destroy(m);Destroy(_stage);}
        if(_material)Destroy(_material);if(_target){_target.Release();Destroy(_target);}
    }
}

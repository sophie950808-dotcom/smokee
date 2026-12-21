using UnityEngine;
using UnityEngine.Rendering;
/// <summary>即時繪製故事模型與手機演出；沒有遊戲判定與輸入。</summary>
public sealed class UStoryModelPreview : MonoBehaviour
{
    private static UStoryModelPreview _warning,_phone;
    private GameObject _stage,_model,_finger;
    private Camera _camera;
    private RenderTexture _target;
    private float _touched,_press;
    private int _hits;
    private Material _material;
    private readonly System.Collections.Generic.List<Mesh> _meshes=new System.Collections.Generic.List<Mesh>();
    private readonly System.Collections.Generic.List<GameObject> _actors=new System.Collections.Generic.List<GameObject>();
    /// <summary>以當次路人模型的網格建立隔離的即時演出，不複製角色腳本。</summary>
    public static void Warning(Transform source)
    {
        if(!source)return;
        if(!_warning){_warning=Create("WarningModel");_warning.CopyModel(source);}
        _warning._touched=Time.unscaledTime;
        GUI.DrawTexture(new Rect(Screen.width*.5f-100,Screen.height*.5f+90,200,240),_warning._target,ScaleMode.ScaleToFit,true);
    }
    /// <summary>顯示即時手機、短劇演出與按音量鍵的手，成功次數由原遊戲提供。</summary>
    public static void Phone(Rect rect,int hits)
    {
        if(!_phone){_phone=Create("PhoneDrama");_phone.BuildPhone();}
        _phone._touched=Time.unscaledTime;
        if(hits!=_phone._hits){_phone._hits=hits;_phone._press=.6f;}
        GUI.DrawTexture(rect,_phone._target,ScaleMode.ScaleToFit,true);
    }
    private static UStoryModelPreview Create(string name)
    {
        var go=new GameObject(name);var view=go.AddComponent<UStoryModelPreview>();view.Build();return view;
    }
    private void Build()
    {
        _stage=new GameObject("PreviewStage");_stage.transform.position=new Vector3(12000,12000,12000);
        _target=new RenderTexture(480,680,24);_target.Create();
        var go=new GameObject("PreviewCamera");go.transform.SetParent(_stage.transform,false);_camera=go.AddComponent<Camera>();_camera.clearFlags=CameraClearFlags.SolidColor;_camera.backgroundColor=Color.clear;_camera.cullingMask=1<<30;_camera.orthographic=true;_camera.orthographicSize=1.6f;_camera.targetTexture=_target;go.transform.localPosition=new Vector3(0,0,-6);
        var shader=Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Color");_material=new Material(shader);_material.color=Color.white;
    }
    private GameObject Shape(string name,PrimitiveType type,Vector3 pos,Vector3 scale,Color color,Transform parent=null)
    {
        var go=GameObject.CreatePrimitive(type);go.name=name;go.layer=30;go.transform.SetParent(parent?parent:_stage.transform,false);go.transform.localPosition=pos;go.transform.localScale=scale;
        var collider=go.GetComponent<Collider>();if(collider)Destroy(collider);
        var material=new Material(_material);material.color=color;go.GetComponent<Renderer>().sharedMaterial=material;return go;
    }
    private void CopyModel(Transform source)
    {
        _model=new GameObject("AnimatedCharacter");_model.transform.SetParent(_stage.transform,false);
        var renderers=source.GetComponentsInChildren<Renderer>(true);var bounds=new Bounds(source.position,Vector3.zero);
        foreach(var r in renderers)if(r is MeshRenderer||r is SkinnedMeshRenderer)bounds.Encapsulate(r.bounds);
        float size=Mathf.Max(.1f,bounds.size.y);
        foreach(var r in renderers)
        {
            Mesh mesh=null;
            if(r is SkinnedMeshRenderer skin){mesh=new Mesh();skin.BakeMesh(mesh);}
            else if(r is MeshRenderer&&r.TryGetComponent<MeshFilter>(out var filter)&&filter.sharedMesh)mesh=Instantiate(filter.sharedMesh);
            if(!mesh)continue;
            var vertices=mesh.vertices;for(int i=0;i<vertices.Length;i++)vertices[i]=(r.transform.TransformPoint(vertices[i])-bounds.center)/size*2.3f;mesh.vertices=vertices;mesh.RecalculateBounds();_meshes.Add(mesh);
            var go=new GameObject(r.name,typeof(MeshFilter),typeof(MeshRenderer));go.layer=30;go.transform.SetParent(_model.transform,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;
        }
        var lightGo=new GameObject("PreviewLight");lightGo.transform.SetParent(_stage.transform,false);var light=lightGo.AddComponent<Light>();light.type=LightType.Point;light.range=10;light.intensity=4;light.cullingMask=1<<30;lightGo.transform.localPosition=new Vector3(0,2,-3);
    }
    private void BuildPhone()
    {
        Shape("PhoneBody",PrimitiveType.Cube,Vector3.zero,new Vector3(1.45f,2.75f,.15f),new Color(.035f,.04f,.05f));
        Shape("PhoneScreen",PrimitiveType.Cube,new Vector3(0,0,-.09f),new Vector3(1.28f,2.4f,.02f),new Color(.18f,.3f,.37f));
        Shape("Speaker",PrimitiveType.Cube,new Vector3(0,1.29f,-.1f),new Vector3(.3f,.025f,.02f),Color.gray);
        Shape("VolumeButton",PrimitiveType.Cube,new Vector3(.76f,.55f,0),new Vector3(.08f,.4f,.1f),Color.gray);
        _finger=Shape("IndexFinger",PrimitiveType.Capsule,new Vector3(1.05f,.55f,-.05f),new Vector3(.18f,.36f,.18f),new Color(.87f,.66f,.48f));
        Shape("HoldingPalm",PrimitiveType.Cube,new Vector3(.95f,-.7f,.04f),new Vector3(.5f,1,.25f),new Color(.87f,.66f,.48f));
        for(int i=0;i<2;i++)
        {
            var actor=new GameObject("DramaActor");actor.transform.SetParent(_stage.transform,false);actor.transform.localPosition=new Vector3(i==0?-.32f:.32f,0,-.15f);
            Shape("Head",PrimitiveType.Sphere,new Vector3(0,.38f,0),Vector3.one*.3f,new Color(.9f,.73f,.56f),actor.transform);
            Shape("Body",PrimitiveType.Capsule,new Vector3(0,-.08f,0),new Vector3(.3f,.35f,.16f),i==0?new Color(.5f,.3f,.6f):new Color(.3f,.6f,.5f),actor.transform);_actors.Add(actor);
        }
    }
    private void LateUpdate()
    {
        if(Time.unscaledTime-_touched>.3f){Destroy(gameObject);return;}
        if(_model)_model.transform.localRotation=Quaternion.Euler(0,170,Mathf.Sin(Time.unscaledTime*8)*5);
        _press=Mathf.Max(0,_press-Time.unscaledDeltaTime);
        if(_finger)_finger.transform.localPosition=new Vector3(1.05f-Mathf.Sin(_press/.6f*Mathf.PI)*.2f,.55f,-.05f);
        for(int i=0;i<_actors.Count;i++)_actors[i].transform.localRotation=Quaternion.Euler(0,0,Mathf.Sin(Time.unscaledTime*3+i*2)*8);
    }
    private void OnDestroy()
    {
        foreach(var mesh in _meshes)Destroy(mesh);
        if(_stage){foreach(var r in _stage.GetComponentsInChildren<Renderer>())foreach(var m in r.sharedMaterials)if(m&&m!=_material&&_model==null)Destroy(m);Destroy(_stage);}
        if(_material)Destroy(_material);if(_target){_target.Release();Destroy(_target);}
    }
}

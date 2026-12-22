using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
/// <summary>子頁與暫停選單共用的遊戲世界模糊背景；不擷取 UI、不改相機設定或遊戲狀態。</summary>
public sealed class UWorldBlurBackdrop : MonoBehaviour
{
    private RawImage _image;
    private RenderTexture _blurred;
    private Material _material;
    private bool _ready;
    /// <summary>為指定畫布加入唯一模糊底圖。</summary>
    public static UWorldBlurBackdrop Ensure(GameObject canvas)
    {
        var view=canvas.GetComponent<UWorldBlurBackdrop>();if(!view)view=canvas.AddComponent<UWorldBlurBackdrop>();view.EnsureImage();return view;
    }
    private void EnsureImage()
    {
        if(_image)return;
        var found=transform.Find("UArtWorldBlurBackdrop");
        if(found)_image=found.GetComponent<RawImage>();
        else{var rect=CUIBuilder.Rect(transform,"UArtWorldBlurBackdrop",Vector2.zero,Vector2.zero);rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;_image=rect.gameObject.AddComponent<RawImage>();}
        _image.raycastTarget=true;_image.transform.SetAsFirstSibling();_image.color=Color.white;
        if(!transform.Find("UArtWorldBlurVeil")){var veil=CUIBuilder.Image(transform,"UArtWorldBlurVeil",Vector2.zero,Vector2.zero,new Color(0,0,0,.34f));var r=veil.rectTransform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;veil.raycastTarget=false;veil.transform.SetSiblingIndex(1);}
    }
    private void OnEnable(){_ready=false;}
    private void LateUpdate()
    {
        if(!_ready)RefreshBackground();
        // 不同視窗比例只裁切背景邊緣，不把街景和人物拉寬或壓扁。
        if(_image&&_image.texture)_image.uvRect=UResponsiveLayout.CoverUV(
            new Vector2(_image.texture.width,_image.texture.height),_image.rectTransform.rect.size);
    }
    /// <summary>更新一次世界背景；主選單沿用與封面相同的街景，遊戲內擷取實際攝影機。</summary>
    public void RefreshBackground()
    {
        EnsureImage();Texture source=null;RenderTexture capture=null;Camera camera=null;RenderTexture previous=null;
        try
        {
            if(Application.isPlaying&&SceneManager.GetActiveScene().name!="MainMenu"&&(camera=Camera.main))
            {capture=RenderTexture.GetTemporary(Mathf.Max(320,Screen.width/3),Mathf.Max(180,Screen.height/3),24);previous=camera.targetTexture;camera.targetTexture=capture;camera.Render();source=capture;}
            else{var art=UArtTheme.Art("menu-world");if(art)source=art.texture;}
            if(source)SetPreview(source);_ready=true;
        }
        finally{if(camera)camera.targetTexture=previous;if(capture)RenderTexture.ReleaseTemporary(capture);}
    }
    /// <summary>同一模糊流程供編輯模式預覽核對；不啟動遊戲。</summary>
    public void SetPreview(Texture source)
    {
        EnsureImage();if(!source)return;var previousActive=RenderTexture.active;
        var shader=Resources.Load<Shader>("UWorldBlur");if(shader&&!_material)_material=new Material(shader);
        if(_blurred){_blurred.Release();DestroyResource(_blurred);}
        int width=480,height=Mathf.Max(1,Mathf.RoundToInt(width*(float)source.height/source.width));
        _blurred=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32);_blurred.Create();
        var temp=RenderTexture.GetTemporary(width,height,0);Graphics.Blit(source,_blurred);
        if(_material){for(int i=0;i<2;i++){_material.SetVector("_Direction",new Vector4(1f/width,0,0,0));Graphics.Blit(_blurred,temp,_material);_material.SetVector("_Direction",new Vector4(0,1f/height,0,0));Graphics.Blit(temp,_blurred,_material);}}
        RenderTexture.ReleaseTemporary(temp);RenderTexture.active=previousActive;_image.texture=_blurred;_ready=true;
    }
    private static void DestroyResource(Object value){if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);}
    private void OnDestroy(){if(_blurred){_blurred.Release();DestroyResource(_blurred);}if(_material)DestroyResource(_material);}
}

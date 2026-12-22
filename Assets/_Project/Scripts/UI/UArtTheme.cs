using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
/// <summary>U01–U54 共用美術與可讀字級；只改外觀，不保存遊戲狀態。</summary>
public static class UArtTheme
{
    public static readonly Color Ink=new Color32(56,49,44,255), Paper=new Color32(242,229,200,255), Orange=new Color32(216,155,68,255), Olive=new Color32(120,150,91,255), Smoke=new Color32(146,146,146,255);
    private static readonly Dictionary<string,Sprite> Sprites=new Dictionary<string,Sprite>();
    private static float _nextScan;
    /// <summary>載入可獨立替換的正式 UI 美術。</summary>
    public static Sprite Art(string name){if(!Sprites.TryGetValue(name,out var s)||!s){s=Resources.Load<Sprite>("UArt/"+name);Sprites[name]=s;}return s;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset(){Sprites.Clear();_nextScan=0;Canvas.preWillRenderCanvases-=BeforeRender;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install(){Canvas.preWillRenderCanvases-=BeforeRender;Canvas.preWillRenderCanvases+=BeforeRender;}
    private static void BeforeRender()
    {
        if(!Application.isPlaying||Time.unscaledTime<_nextScan)return;_nextScan=Time.unscaledTime+.2f;
        if(GameManager.Instance&&!Object.FindFirstObjectByType<PauseMenuUI>(FindObjectsInactive.Include))
        {var bundle=Resources.Load<GameObject>("UArtSettings");if(bundle)Object.Instantiate(bundle).name="UArtSettings";}
        foreach(Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(canvas.gameObject.scene.IsValid()&&canvas.gameObject.scene.isLoaded)Apply(canvas.gameObject);
    }
    /// <summary>套用目前畫布，亦供編輯器批次處理既有 Prefab。</summary>
    public static void Apply(GameObject root)
    {
        foreach(var canvas in root.GetComponentsInChildren<Canvas>(true))UResponsiveLayout.Configure(canvas);
        if(!Art("panel"))return;
        foreach(Slider slider in root.GetComponentsInChildren<Slider>(true))
        {if(slider.handleRect){slider.handleRect.sizeDelta=new Vector2(48,-14);var handle=slider.handleRect.GetComponent<Image>();if(handle){handle.sprite=Art("panel-green");handle.type=Image.Type.Sliced;handle.color=Color.white;}}}
        foreach(Image image in root.GetComponentsInChildren<Image>(true))StyleImage(image);
        foreach(Button button in root.GetComponentsInChildren<Button>(true))StyleButton(button);
        foreach(TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))StyleText(text);
        foreach(Text text in root.GetComponentsInChildren<Text>(true)){text.color=Ink;if(CubicFontThemeRuntime.Theme)text.font=CubicFontThemeRuntime.Theme.LegacyFont;}
    }
    public const float InventorySlotSize=120f, InventorySlotSpacing=140f;
    /// <summary>格子底色保留透明度，圖示與文字不跟著變透明。</summary>
    public static Color InventoryTint(Color color){color.a=.62f;return color;}
    /// <summary>各階段共用的方形道具格、等比例圖示與右下數量文字。</summary>
    public static void InventorySlot(Image frame,Image icon,TMP_Text count)
    {
        if(frame){frame.rectTransform.sizeDelta=new Vector2(InventorySlotSize,InventorySlotSize);frame.sprite=Art("panel");frame.type=Image.Type.Sliced;frame.raycastTarget=false;frame.color=InventoryTint(frame.color);}
        if(icon){var r=icon.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.sizeDelta=new Vector2(76,76);r.anchoredPosition=new Vector2(0,14);icon.preserveAspect=true;icon.raycastTarget=false;}
        InventoryCount(count);
    }
    private static void InventoryCount(TMP_Text count)
    {
        if(!count)return;var r=count.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.sizeDelta=new Vector2(58,28);r.anchoredPosition=new Vector2(9,-31);count.font=CubicFontThemeRuntime.Resolve(count.font);count.fontSize=26;count.enableAutoSizing=true;count.fontSizeMax=26;count.fontSizeMin=24;count.fontStyle=FontStyles.Bold;count.alignment=TextAlignmentOptions.Right;count.textWrappingMode=TextWrappingModes.NoWrap;count.color=Ink;count.margin=Vector4.zero;count.raycastTarget=false;
    }
    /// <summary>共用背包底部位置，保留畫面下緣安全距離。</summary>
    public static void InventoryBar(RectTransform bar)
    {
        bar.anchorMin=bar.anchorMax=new Vector2(.5f,0);bar.pivot=new Vector2(.5f,0);bar.sizeDelta=new Vector2(InventorySlotSpacing*2+InventorySlotSize,InventorySlotSize);bar.anchoredPosition=new Vector2(0,24);
    }
    private static void StyleImage(Image i)
    {
        var ownerCanvas=i.GetComponentInParent<Canvas>(true);
        if(ownerCanvas&&(ownerCanvas.name=="SettingsCanvas"||ownerCanvas.name=="HealthInfoCanvas"||ownerCanvas.name=="CreditCanvas")&&(i.name=="SettingsPanel"||i.name=="HealthInfoPanel"||i.name=="CreditPanel"||i.name=="Viewport"||i.name=="UArtReadingSurface"))
        {i.sprite=null;i.color=Color.clear;if(i.name=="UArtReadingSurface")i.gameObject.SetActive(false);return;}

        if(ownerCanvas&&ownerCanvas.name=="B16_BossBriefingCanvas")
        {if(i.name=="Backdrop"){i.sprite=null;i.color=new Color(0,0,0,.12f);return;}if(i.name=="BriefingCard"){i.sprite=Art("flat-panel");i.type=Image.Type.Sliced;i.color=new Color(1,1,1,.86f);return;}}
        if(i.GetComponentInParent<BossHealthBar>(true)){if(i.name=="Panel")i.enabled=false;return;}
        if(i.GetComponentInParent<QteBarUI>(true)&&!i.name.StartsWith("ComboTile_")){i.enabled=false;return;}
        if(Under<WordRebuildMiniGame>(i)&&i.name=="UArtWordBackground"){i.sprite=null;i.color=new Color(0.05f,0.06f,0.05f,0.46f);return;}
        if(Under<WordRebuildMiniGame>(i)&&i.name=="UArtWordPaperCard"){i.sprite=Art("flat-panel");i.type=Image.Type.Sliced;i.color=new Color32(248,245,232,255);return;}
        if((Under<AlbumFlipMiniGame>(i)||Under<PhotoAlbumMiniGame>(i))&&i.rectTransform.rect.width>=1800){i.sprite=null;i.color=new Color(0.05f,0.06f,0.05f,0.45f);return;}
        if(i.name=="PausePanel"&&i.GetComponentInParent<PauseMenuUI>(true)){i.sprite=Art("flat-panel");i.type=Image.Type.Sliced;i.color=new Color(1,1,1,.86f);return;}
        if(i.GetComponentInParent<PauseMenuUI>(true)&&i.name=="UArtReadingSurface"){i.gameObject.SetActive(false);return;}
        if(i.GetComponentInParent<AmbientDialogueBubble>(true)&&(i.name=="Panel"||i.name=="Tail")){i.color=new Color(1,1,1,.58f);return;}
        if((i.GetComponentInParent<HotbarUI>(true)||i.GetComponentInParent<InventoryUI>(true))&&i.name.StartsWith("Slot")){i.sprite=Art("panel");i.type=Image.Type.Sliced;i.color=InventoryTint(i.color);return;}
        if(i.GetComponentInParent<HotbarUI>(true)&&i.name=="BossGuideBanner"){i.enabled=false;return;}
        if(i.name.StartsWith("UArtHUD"))return;
        if(i.rectTransform.rect.width>=1800&&i.rectTransform.rect.height>=1000&&(i.GetComponentInParent<HUD>(true)||i.GetComponentInParent<DialogueUI>(true)))
        {i.sprite=null;i.color=Color.clear;i.raycastTarget=false;return;}
        if(i.name=="Narration"&&i.GetComponentInParent<NarrationUI>(true))
        {bool subtitle=i.color.a<.5f;i.sprite=subtitle?null:Art("panel");i.type=subtitle?Image.Type.Simple:Image.Type.Sliced;i.color=subtitle?Color.clear:Color.white;return;}
        if(i.name.ToLowerInvariant().Contains("track")&&i.rectTransform.rect.height<36){i.sprite=null;i.type=Image.Type.Simple;i.color=Ink;return;}
        if(i.sprite==Art("panel")||i.sprite==Art("panel-orange")||i.sprite==Art("panel-green")||i.sprite==Art("panel-gray"))return;
        string n=i.name.ToLowerInvariant();if(n.StartsWith("uart")||i.GetComponent<Button>())return;
        if(i.type==Image.Type.Filled){if(i.GetComponentInParent<BossHealthBar>(true))i.color=Orange;return;}
        if(n.Contains("track")&&i.rectTransform.rect.height<36){i.sprite=null;i.type=Image.Type.Simple;i.color=Ink;return;}
        if(n.Contains("portrait")||n.Contains("icon")||n.Contains("marker")||n.Contains("photo")||n.Contains("art")||n.Contains("handle")||n.Contains("selectborder"))return;
        
        var r=i.rectTransform;
        if(r.rect.width>=1800&&r.rect.height>=1000&&(Under<SettingsUI>(i)||Under<HealthInfoUI>(i)||Under<CreditUI>(i)||Under<PauseMenuUI>(i))&&!i.transform.Find("UArtReadingSurface"))
        {var surface=CUIBuilder.Image(i.transform,"UArtReadingSurface",new Vector2(1740,940),Vector2.zero,Color.white);surface.sprite=Art("panel");surface.type=Image.Type.Sliced;surface.raycastTarget=false;surface.transform.SetAsFirstSibling();}
        
        if(i.sprite&&i.sprite.texture&&i.sprite.texture.width>4&&!i.sprite.name.StartsWith("panel")&&!i.sprite.name.StartsWith("UI")&&i.sprite.name!="Background")return;
        if(n.Contains("tail")){i.sprite=Art("tail");i.color=Color.white;i.raycastTarget=false;return;}
        if(n.Contains("fill")){i.color=Olive;return;}
        if(r.rect.width<65||r.rect.height<12)return;
        // 預覽、遊戲與動態建立的平面色塊共用九宮格；保留透明遮罩及世界畫面。
        bool fullScreen=Under<MiniGameView>(i)||Under<SettingsUI>(i)||Under<PauseMenuUI>(i)||Under<HealthInfoUI>(i)||Under<CreditUI>(i)||Under<ItemAcquiredUI>(i)||Under<MedicalRecordUI>(i)||Under<ResultUI>(i);
        if(r.rect.width>=1800&&r.rect.height>=1000&&!fullScreen)return;
        if(fullScreen&&(n.Contains("backdrop")||n=="album"||r.rect.width>=1800&&r.rect.height>=1000)){i.sprite=Art("menu-bg");i.type=Image.Type.Simple;i.color=Color.white;return;}
        if(i.color.a<.3f)return;
        i.sprite=Art(n.Contains("warning")?"panel-orange":"panel");i.type=Image.Type.Sliced;i.color=Color.white;
    }
    /// <summary>四態按鈕由同一套 Sprite 驅動，保留原本點擊事件與鍵盤焦點。</summary>
    public static void StyleButton(Button b)
    {
        if(Application.isPlaying&&!b.GetComponent<UButtonSound>())b.gameObject.AddComponent<UButtonSound>();
        var image=b.targetGraphic as Image;if(!image)image=b.GetComponent<Image>();if(!image)return;
        if(b.name=="BreakWords"){image.sprite=Art("word-card");image.type=Image.Type.Sliced;image.color=new Color32(252,248,236,255);var sentence=b.GetComponentInChildren<TMP_Text>();sentence.fontSize=44;sentence.enableAutoSizing=true;sentence.fontSizeMin=32;sentence.fontSizeMax=44;sentence.color=Ink;return;}
        bool word=b.GetComponentInParent<WordRebuildMiniGame>(true);bool crayon=b.GetComponentInParent<ColoringMiniGame>(true)&&b.name.StartsWith("Crayon");
        if(word||crayon)
        {
            if(word)image.color=Color.white;
            image.sprite=Art("word-card");image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=1;
            b.transition=Selectable.Transition.ColorTint;var colors=ColorBlock.defaultColorBlock;colors.normalColor=Color.white;colors.highlightedColor=new Color(.98f,.92f,.76f);colors.pressedColor=new Color(.8f,.9f,.72f);colors.selectedColor=colors.highlightedColor;b.colors=colors;
            foreach(var label in b.GetComponentsInChildren<TMP_Text>(true)){var r=label.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.sizeDelta=crayon?new Vector2(100,64):image.rectTransform.sizeDelta-new Vector2(32,20);r.anchoredPosition=crayon?new Vector2(22,0):Vector2.zero;label.margin=Vector4.zero;label.fontSize=28;label.enableAutoSizing=true;label.fontSizeMax=30;label.fontSizeMin=24;label.color=Ink;label.alignment=TextAlignmentOptions.Center;}return;
        }
        image.pixelsPerUnitMultiplier=Mathf.Max(1,128f/Mathf.Max(40,image.rectTransform.rect.height));
        foreach(TMP_Text label in b.GetComponentsInChildren<TMP_Text>(true))
        {var rect=label.rectTransform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(12,4);rect.offsetMax=new Vector2(-12,-4);label.alignment=TextAlignmentOptions.Center;}
        foreach(Text label in b.GetComponentsInChildren<Text>(true))
        {label.alignment=TextAnchor.MiddleCenter;label.resizeTextForBestFit=true;label.resizeTextMinSize=24;label.resizeTextMaxSize=36;label.color=Ink;var rect=label.rectTransform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(24,8);rect.offsetMax=new Vector2(-24,-8);}
        if(b.transition==Selectable.Transition.SpriteSwap&&b.spriteState.pressedSprite==Art("button-pressed"))return;
        image.sprite=Art("button-normal");image.type=Image.Type.Sliced;image.color=Color.white;
        b.transition=Selectable.Transition.SpriteSwap;b.spriteState=new SpriteState{highlightedSprite=Art("button-hover"),pressedSprite=Art("button-pressed"),selectedSprite=Art("button-hover"),disabledSprite=Art("button-disabled")};
        foreach(TMP_Text label in b.GetComponentsInChildren<TMP_Text>(true))
        {label.color=Ink;label.fontStyle=FontStyles.Normal;label.alignment=TextAlignmentOptions.Center;label.margin=new Vector4(24,8,24,8);label.enableAutoSizing=true;label.fontSizeMax=36;label.fontSizeMin=24;label.overflowMode=TextOverflowModes.Overflow;}
    }
    private static bool Under<T>(Component c) where T:Component
    {
        var canvas=c.GetComponentInParent<Canvas>(true);string expected=typeof(T).Name;
        if(canvas)
        {
            string owner=canvas.name=="CombatTextCanvas"?"CombatTextUI":canvas.name=="ItemAcquiredCanvas"?"ItemAcquiredUI":canvas.name=="MedicalRecordCanvas"?"MedicalRecordUI":canvas.name=="ChoiceCanvas"?"ChoiceUI":canvas.name=="NarrationCanvas"?"NarrationUI":canvas.name=="HintCanvas"?"DynamicHintUI":canvas.name=="NearbySmokerCanvas"?"NearbySmokerUI":canvas.name=="HotbarCanvas"?"HotbarUI":canvas.name=="NpcIconCanvas"?"NpcStatusIcon":null;
            if(owner!=null)return owner==expected;
        }
        return c.GetComponentInParent<T>(true);
    }
    /// <summary>統一 Cubic 字體、深褐字色與安全字級，保留資料和顯示狀態。</summary>
    public static void StyleText(TMP_Text t)
    {
        if(!t||t.name.StartsWith("UArt"))return;
        var pageCanvas=t.GetComponentInParent<Canvas>(true);
        if(pageCanvas&&(pageCanvas.name=="SettingsCanvas"||pageCanvas.name=="HealthInfoCanvas"||pageCanvas.name=="CreditCanvas"))
        {t.font=CubicFontThemeRuntime.Resolve(t.font);if(!t.GetComponentInParent<Button>(true)){Plain(t);if(t.name=="Title"||t.name=="GameTitle")t.color=new Color(1,.84f,.5f,1);}return;}

        var briefing=t.GetComponentInParent<Canvas>(true);if(briefing&&briefing.name=="B16_BossBriefingCanvas"){t.font=CubicFontThemeRuntime.Resolve(t.font);return;}
        if(t.GetComponentInParent<BossHealthBar>(true)){t.font=CubicFontThemeRuntime.Resolve(t.font);if(t.name!="UArtBossHealthValue")Plain(t);return;}
        if(t.name=="SelectedName"&&(t.GetComponentInParent<InventoryUI>(true)||Under<HotbarUI>(t))){t.font=CubicFontThemeRuntime.Resolve(t.font);t.fontSize=28;t.enableAutoSizing=false;Plain(t);return;}
        if(t.name=="Count"&&(t.GetComponentInParent<InventoryUI>(true)||Under<HotbarUI>(t))){InventoryCount(t);return;}
        t.font=CubicFontThemeRuntime.Resolve(t.font);if(!Under<CreditUI>(t))t.fontStyle=FontStyles.Normal;
        var r=t.rectTransform;bool bubble=Under<AmbientDialogueBubble>(t), floating=Under<CombatTextUI>(t);
        if(Under<CreditUI>(t)||Under<HealthInfoUI>(t))return;
        Color c=Ink;c.a=t.color.a;t.color=c;
        if(t.GetComponentInParent<Button>(true))return;
        if(Under<WordRebuildMiniGame>(t)){if(t.name!="Word"&&t.name!="Index"){Plain(t);if(t.name=="Hint")t.color=new Color(.8f,.8f,.77f,1);}return;}
        if(floating){t.fontSize=36;Plain(t);return;}
        if(bubble)return;
        if(t.GetComponentInParent<Button>(true))return;
        if(Under<HUD>(t)||Under<DynamicHintUI>(t)||Under<NearbySmokerUI>(t)||Under<ExposureWarning>(t)){Plain(t);return;}
        if(Under<HotbarUI>(t)&&(t.name=="BossGuideText"||t.name=="ControlTip")){Plain(t);return;}
        if(Under<QteBarUI>(t)){if(t.name!="KeyLabel")Plain(t);return;}
        if(Under<MedicalRecordUI>(t))return;
        if(Under<ChoiceUI>(t)||Under<DialogueUI>(t)||Under<NarrationUI>(t)||Under<CreditUI>(t)||Under<HealthInfoUI>(t)||Under<ItemAcquiredUI>(t)||Under<MiniGameView>(t))return;
        string n=t.name.ToLowerInvariant();
        if(Under<SettingsUI>(t)||Under<PauseMenuUI>(t)||Under<CreditUI>(t)||Under<HealthInfoUI>(t))t.alignment=n=="body"?TextAlignmentOptions.Top:TextAlignmentOptions.Center;
        if(n.Contains("title")||n=="prompt")t.fontSize=Mathf.Max(48,t.fontSize);
        else if(n.Contains("grade")||n=="rank")t.fontSize=Mathf.Max(72,t.fontSize);
        else t.fontSize=Mathf.Max(r.rect.height<=38?24:36,t.fontSize);
        if(r.rect.height>0&&r.rect.height<50)t.fontSize=Mathf.Min(t.fontSize,Mathf.Max(24,r.rect.height*.8f));
        t.enableAutoSizing=true;t.fontSizeMax=t.fontSize;t.fontSizeMin=24;t.textWrappingMode=TextWrappingModes.Normal;
        if(Under<HUD>(t)||Under<ExposureWarning>(t)||Under<DynamicHintUI>(t)||Under<NearbySmokerUI>(t)){Plain(t);return;}

    }
    /// <summary>移除提示底板，改為帶細陰影的純文字。</summary>
    public static void Plain(TMP_Text text)
    {
        if(!text)return;var plate=text.GetComponent<UArtTextPlate>();if(plate)plate.SetVisible(false);
        text.color=new Color(1,1,1,text.color.a);var shadow=text.GetComponent<UArtPlainText>();if(!shadow)shadow=text.gameObject.AddComponent<UArtPlainText>();shadow.Refresh();
    }
    /// <summary>建立不攔截滑鼠的全幅背景。</summary>
    public static Image Background(Transform parent,string art)
    {
        Transform found=parent.Find("UArtBackground");Image image=found?found.GetComponent<Image>():null;
        if(!image){var r=CUIBuilder.Rect(parent,"UArtBackground",Vector2.zero,Vector2.zero);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.sizeDelta=Vector2.zero;image=r.gameObject.AddComponent<Image>();image.raycastTarget=false;r.SetAsFirstSibling();}
        image.sprite=Art(art);image.color=Color.white;return image;
    }
}

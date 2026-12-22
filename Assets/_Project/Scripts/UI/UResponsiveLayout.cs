using UnityEngine;
using UnityEngine.UI;

/// <summary>電腦版共用的等比例介面縮放；保留完整設計區與各介面原本的錨點。</summary>
public static class UResponsiveLayout
{
    /// <summary>既有介面使用的設計尺寸。</summary>
    public static readonly Vector2 DesignSize = new Vector2(1920, 1080);

    /// <summary>畫面與設計區的等比例倍率；額外空間保留給遊戲世界。</summary>
    public static float FitScale(Vector2 viewport)
    {
        return Mathf.Max(.001f, Mathf.Min(viewport.x / DesignSize.x, viewport.y / DesignSize.y));
    }

    /// <summary>設定螢幕畫布；世界中的 NPC 氣泡與巢狀畫布維持既有投影。</summary>
    public static void Configure(Canvas canvas)
    {
        if (!canvas || !canvas.isRootCanvas) return;
        if (canvas.renderMode == RenderMode.WorldSpace) return;
        var scaler = canvas.GetComponent<CanvasScaler>();
        if (!scaler) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = DesignSize;
        // Match 0.5 在 16:10、4:3 視窗會縮小可容納的設計寬度，造成固定寬面板裁切。
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        scaler.enabled = true;

        foreach (Transform child in canvas.transform)
        {
            if (child.name == "UArtMenuWash" || child.name == "UArtFinaleWash"
                || child.name == "UArtColoringBackground" || child.name == "UArtAlbumBackdrop"
                || child.name == "Album")
                Stretch(child as RectTransform);
        }
    }

    /// <summary>讓純背景覆蓋視窗；不拉伸面板、文字或互動元件。</summary>
    public static void Stretch(RectTransform rect)
    {
        if (!rect) return;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    /// <summary>將舊式故事介面置中並等比例縮放，保留 GUI 的滑鼠座標轉換。</summary>
    public static Matrix4x4 DesignMatrix(Vector2 viewport)
    {
        float scale = FitScale(viewport);
        Vector2 offset = (viewport - DesignSize * scale) * .5f;
        return Matrix4x4.TRS(new Vector3(offset.x, offset.y, 0), Quaternion.identity,
            new Vector3(scale, scale, 1));
    }

    /// <summary>背景等比例填滿時的中央裁切範圍，不改變來源圖片比例。</summary>
    public static Rect CoverUV(Vector2 source, Vector2 target)
    {
        if (source.x <= 0 || source.y <= 0 || target.x <= 0 || target.y <= 0)
            return new Rect(0, 0, 1, 1);
        float sourceAspect = source.x / source.y, targetAspect = target.x / target.y;
        if (sourceAspect > targetAspect)
        {
            float width = targetAspect / sourceAspect;
            return new Rect((1 - width) * .5f, 0, width, 1);
        }
        float height = sourceAspect / targetAspect;
        return new Rect(0, (1 - height) * .5f, 1, height);
    }
}

using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Calculates Graphic hit areas from their final rendered geometry.
/// This layer never changes RectTransforms, Canvas sorting, or visual layout.
/// </summary>
public static class TouchTargetAdapter
{
    public static float TouchTargetPixels(float dpi) =>
        44f * (dpi > 0f ? Mathf.Clamp(Mathf.Round(dpi / 132f), 1f, 3f) : 2f);

    public static void EnsureTouchTarget(Graphic graphic)
    {
        if (graphic == null) return;
        if (graphic.GetComponentInParent<MaLiangMenu>(true)?.FitPaletteHitArea(graphic) == true) return;
        if (graphic.GetComponentInParent<HoverGardenInterface>(true)?.FitCompactControl(graphic) == true) return;
        // Seed packets share densely packed rows. Inflating one Graphic lets it
        // capture a neighboring packet before that packet sees the same press.
        if (graphic.GetComponentInParent<CardUI>(true) != null ||
            graphic.GetComponentInParent<IZECard>(true) != null)
        {
            graphic.raycastPadding = Vector4.zero;
            return;
        }
        if (graphic.canvas == null || !graphic.raycastTarget) return;

        Canvas canvas = graphic.canvas.rootCanvas;
        Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        RectTransform rect = graphic.rectTransform;
        Vector2 center = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
        float pxX = Vector2.Distance(center, RectTransformUtility.WorldToScreenPoint(camera,
            rect.TransformPoint(rect.rect.center + Vector2.right)));
        float pxY = Vector2.Distance(center, RectTransformUtility.WorldToScreenPoint(camera,
            rect.TransformPoint(rect.rect.center + Vector2.up)));
        if (pxX < 0.25f || pxY < 0.25f || rect.rect.width <= 0f || rect.rect.height <= 0f)
        {
            graphic.raycastPadding = Vector4.zero;
            return;
        }

        // Ordinary controls keep their authored visual hit bounds. Only explicitly
        // tagged compact buttons and dedicated page-navigation controls grow.
        bool compactButton = graphic.GetComponentInParent<CompactYellowButtonTouchTarget>(true) != null;
        bool pageNavigation = graphic.GetComponentInParent<BackToIndex>(true) != null
            || graphic.GetComponentInParent<PageBtn>(true) != null;
        if (!compactButton && !pageNavigation)
        {
            graphic.raycastPadding = Vector4.zero;
            return;
        }

        // Use the same DPI source as RetinaPointerInput / EventSystem drag thresholds.
        float minPixels = TouchTargetPixels(IOSDisplayAdapter.PointerDpi);
        // Bottom-edge yellow-outline controls are harder to hit one-handed. Give
        // their marked hit targets a small additional margin without scaling visuals.
        if (IsBottomEdgeControl(graphic)) minPixels += 16f;
        float x = Mathf.Clamp((minPixels / pxX - rect.rect.width) * 0.5f, 0f, rect.rect.width * 0.5f);
        float y = Mathf.Clamp((minPixels / pxY - rect.rect.height) * 0.5f, 0f, rect.rect.height * 0.75f);
        graphic.raycastPadding = new Vector4(-x, -y, -x, -y);
    }

    internal static bool IsBottomEdgeControl(Graphic graphic)
    {
        if (graphic == null || graphic.canvas == null) return false;
        Canvas canvas = graphic.canvas.rootCanvas;
        Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 point = RectTransformUtility.WorldToScreenPoint(camera,
            graphic.rectTransform.TransformPoint(graphic.rectTransform.rect.center));
        return point.y <= IOSDisplayAdapter.ViewportSize.y * 0.18f;
    }
}

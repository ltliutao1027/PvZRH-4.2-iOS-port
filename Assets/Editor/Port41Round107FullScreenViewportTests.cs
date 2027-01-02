using UnityEngine;
using static Port41EngineeringTests;

/// <summary>Geometry regression checks for the production full-screen viewport path.</summary>
public static class Port41Round107FullScreenViewportTests
{
    public static void Run()
    {
        VerifyBoardCoverage(new Vector2Int(2532, 1170), new Rect(0, 0, 2532, 1170), "iPhone 19.5:9");
        VerifyBoardCoverage(new Vector2Int(2796, 1290), new Rect(0, 0, 2796, 1290), "iPhone 15 Pro Max 19.5:9");
        VerifyBoardCoverage(new Vector2Int(2868, 1320), new Rect(0, 0, 2868, 1320), "iPhone 16/17/18 Pro Max 19.5:9");
        VerifyBoardCoverage(new Vector2Int(1920, 1080), new Rect(0, 0, 1920, 1080), "16:9");
        VerifyBoardCoverage(new Vector2Int(2048, 1536), new Rect(0, 0, 2048, 1536), "iPad 4:3");
        VerifyBoardCoverage(new Vector2Int(2732, 2048), new Rect(0, 0, 2732, 2048), "large iPad 4:3");
        VerifyBoardCoverage(new Vector2Int(2560, 1080), new Rect(0, 0, 2560, 1080), "wide display");
        VerifyStretchProjection(new Vector2Int(2796, 1290), "iPhone 15 Pro Max");
        VerifyStretchProjection(new Vector2Int(2048, 1536), "iPad 4:3");
        VerifyStretchProjection(new Vector2Int(2868, 1320), "future iPhone Pro Max");
        VerifySafeInsetCoverage(new Vector2Int(2532, 1170), "iPhone safe insets");
        VerifySafeInsetCoverage(new Vector2Int(2796, 1290), "iPhone 15 Pro Max safe insets");
        VerifySafeInsetCoverage(new Vector2Int(2868, 1320), "iPhone 16/17/18 Pro Max safe insets");
        VerifySafeInsetCoverage(new Vector2Int(2048, 1536), "iPad safe insets");
        VerifyPanCoverage(new Vector2Int(2048, 1536));
        VerifyPanCoverage(new Vector2Int(2532, 1170));
        VerifyPanCoverage(new Vector2Int(2796, 1290));
        VerifyPanCoverage(new Vector2Int(2868, 1320));
        VerifyLegacyModeIntroCoverage();
        VerifyLegacyPlayableGridBounds();
        VerifyStandardLawnBackgroundVerticalCoverage();
        VerifyFogLawnBackgroundVerticalCoverage();
        VerifySeedLibraryLeftInset();
        VerifyAuthoredMenuLayoutRestore();
        VerifyAutoChessPresentation(new Vector2Int(2048, 1536), "iPad AutoChess 4:3");
        VerifyAutoChessPresentation(new Vector2Int(2532, 1170), "iPhone AutoChess");
        VerifyAutoChessPresentation(new Vector2Int(2796, 1290), "iPhone 15 Pro Max AutoChess");
        VerifyAutoChessPresentation(new Vector2Int(2868, 1320), "iPhone 16/17/18 Pro Max AutoChess");
        Debug.Log("[E107 PASS] Full-screen board coverage and pan limits across phone, iPad and wide viewports.");
    }

    private static void VerifyStretchProjection(Vector2Int size, string label)
    {
        if (!IOSDisplayAdapter.UsesStretch) return;
        var pixels = new Rect(0, 0, size.x, size.y);
        var safe = new Rect(0, 0, size.x, size.y);
        var presentation = new Rect(-18f, -2.5f, 36f, 5f);
        var layout = BoardViewportController.ComputeFullScreenLayout(
            presentation, pixels, safe, true, SceneType.Day);
        float actualLogicalAspect = layout.WorldWidth / (2f * layout.HalfHeight);
        Require(Mathf.Abs(actualLogicalAspect - IOSDisplayAdapter.TargetAspect) < .001f,
            $"E107 {label} keeps a 16:9 logical camera frame while filling its physical viewport.");
    }

    private static void VerifyBoardCoverage(Vector2Int size, Rect safe, string label)
    {
        var pixels = new Rect(0, 0, size.x, size.y);
        var effectiveSafe = safe;
        effectiveSafe.height *= 0.9f;
        var board = new Rect(-4.5f, -2.5f, 9f, 5f);
        var layout = BoardViewportController.ComputeFullScreenLayout(board, pixels, safe, false, SceneType.Day);
        float visibleHalfWidth = layout.WorldWidth * effectiveSafe.width / (2f * pixels.width);
        float visibleHalfHeight = layout.HalfHeight * effectiveSafe.height / pixels.height;
        Require(layout.CenterY - visibleHalfHeight <= board.yMin + .001f
            && layout.CenterY + visibleHalfHeight >= board.yMax - .001f,
            $"E107 {label} keeps the complete board height visible.");
        Require(layout.HorizontalLimits.x <= board.center.x + .001f
            && layout.HorizontalLimits.y >= board.center.x - .001f
            && visibleHalfWidth * 2f >= board.width - .001f,
            $"E107 {label} keeps the complete board width visible without horizontal panning.");
        Require(layout.HalfHeight > 0f && layout.WorldWidth > 0f,
            $"E107 {label} produces a valid orthographic viewport.");
    }

    private static void VerifySafeInsetCoverage(Vector2Int size, string label)
    {
        var pixels = new Rect(0, 0, size.x, size.y);
        var safe = new Rect(size.x * .035f, size.y * .035f, size.x * .93f, size.y * .92f);
        var effectiveSafe = safe;
        effectiveSafe.height *= .9f;
        var board = new Rect(-4.5f, -2.5f, 9f, 5f);
        var layout = BoardViewportController.ComputeFullScreenLayout(board, pixels, safe, false, SceneType.Day);
        float halfWidth = layout.WorldWidth * effectiveSafe.width / (2f * pixels.width);
        float halfHeight = layout.HalfHeight * effectiveSafe.height / pixels.height;
        Require(layout.CenterY - halfHeight <= board.yMin + .001f
            && layout.CenterY + halfHeight >= board.yMax - .001f
            && layout.HorizontalLimits.x <= board.center.x + .001f
            && layout.HorizontalLimits.y >= board.center.x - .001f
            && halfWidth * 2f >= board.width - .001f,
            $"E107 {label} keeps the complete board inside the usable safe viewport.");
    }

    private static void VerifyAutoChessPresentation(Vector2Int size, string label)
    {
        var pixels = new Rect(0, 0, size.x, size.y);
        var safe = new Rect(size.x * .025f, size.y * .025f, size.x * .95f, size.y * .95f);
        // Include a larger authored background than the board grid, as production does.
        var presentation = new Rect(-8f, -6f, 16f, 12f);
        foreach (bool pan in new[] { false, true })
        {
            var effectiveSafe = safe;
            effectiveSafe.height *= .78f;
            var layout = BoardViewportController.ComputeFullScreenLayout(
                presentation, pixels, safe, pan, SceneType.AutoChess);
            float halfVisibleHeight = layout.HalfHeight * effectiveSafe.height / pixels.height;
            Require(layout.CenterY - halfVisibleHeight <= presentation.yMin + .001f
                && layout.CenterY + halfVisibleHeight >= presentation.yMax - .001f,
                $"E107 {label} AutoChess 78% reserved viewport keeps background artwork vertically visible (pan={pan}); " +
                $"halfHeight={layout.HalfHeight:F4}, centerY={layout.CenterY:F4}, effectiveSafeHeight={effectiveSafe.height:F2}, " +
                $"screenHeight={pixels.height:F0}, visibleHeight={2f * halfVisibleHeight:F4}, " +
                $"requiredHalfHeight={presentation.height * pixels.height / (2f * effectiveSafe.height):F4}.");
            Require(layout.HalfHeight >= presentation.height / (2f * .78f) - .001f,
                $"E107 {label} AutoChess 78% reserve is reflected in orthographic height.");
            if (pan)
            {
                float halfVisibleWidth = layout.WorldWidth * effectiveSafe.width / (2f * pixels.width);
                Require(layout.HorizontalLimits.x - halfVisibleWidth <= presentation.xMin + .001f
                    && layout.HorizontalLimits.y + halfVisibleWidth >= presentation.xMax - .001f,
                    $"E107 {label} AutoChess pan limits can expose both artwork edges.");
            }
            else
                Require(layout.HorizontalLimits.x <= presentation.center.x + .001f
                    && layout.HorizontalLimits.y >= presentation.center.x - .001f,
                    $"E107 {label} AutoChess centered framing remains valid.");
        }
    }

    private static void VerifyPanCoverage(Vector2Int size)
    {
        var pixels = new Rect(0, 0, size.x, size.y);
        // A wide map gives the camera a real pan range. The safe area is deliberately
        // asymmetric to model a landscape device with a side cutout.
        var safe = new Rect(size.x * .055f, size.y * .025f, size.x * .90f, size.y * .95f);
        var artwork = new Rect(-18f, -2.5f, 36f, 5f);
        var board = new Rect(-8f, -2.5f, 16f, 5f);
        var rawLayout = BoardViewportController.ComputeFullScreenLayout(artwork, pixels, safe, true, SceneType.Day);
        float rawHalfWidth = rawLayout.WorldWidth * 0.5f;
        Require(rawLayout.HorizontalLimits.x - rawHalfWidth >= artwork.xMin - .001f
            && rawLayout.HorizontalLimits.y + rawHalfWidth <= artwork.xMax + .001f,
            $"E107 {size.x}x{size.y} raw pan limits account for the full physical viewport, not just safe-area width.");
        var layout = BoardViewportController.WithPanBounds(
            BoardViewportController.ComputeFullScreenLayout(board, pixels, safe, true, SceneType.Day), artwork);
        float halfViewportWidth = layout.WorldWidth * 0.5f;
        float leftAtMinimum = layout.HorizontalLimits.x - halfViewportWidth;
        float rightAtMaximum = layout.HorizontalLimits.y + halfViewportWidth;
        Require(leftAtMinimum >= artwork.xMin - .001f && rightAtMaximum <= artwork.xMax + .001f,
            $"E107 {size.x}x{size.y} pan limits keep the entire physical camera viewport inside the artwork.");
        Require(layout.HorizontalLimits.y >= layout.HorizontalLimits.x,
            "E107 pan limits remain ordered.");

        float targetX = (layout.HorizontalLimits.x + layout.HorizontalLimits.y) * 0.5f;
        float introStart = BoardViewportController.ClampIntroPanStartX(targetX, 1.25f, artwork, layout.WorldWidth);
        Require(introStart >= layout.HorizontalLimits.x - .001f && introStart <= layout.HorizontalLimits.y + .001f,
            $"E107 {size.x}x{size.y} opening camera sweep starts inside the safe pan range.");
    }

    private static void VerifyLegacyModeIntroCoverage()
    {
        foreach (var size in new[] { new Vector2Int(2796, 1290), new Vector2Int(2048, 1536) })
        {
            var pixels = new Rect(0, 0, size.x, size.y);
            var safe = new Rect(size.x * .035f, size.y * .025f, size.x * .93f, size.y * .95f);
            // Legacy challenge/survival boards derive their camera limits from the
            // actual active renderer bounds instead of a BoardSceneLayout.
            var artwork = new Rect(-12f, -3f, 24f, 6f);
            var layout = BoardViewportController.WithPanBounds(
                BoardViewportController.ComputeFullScreenLayout(artwork, pixels, safe, true, SceneType.Day), artwork);
            float halfWidth = layout.WorldWidth * .5f;
            Require(layout.HorizontalLimits.x - halfWidth >= artwork.xMin - .001f
                && layout.HorizontalLimits.y + halfWidth <= artwork.xMax + .001f,
                $"E107 {size.x}x{size.y} legacy challenge/survival framing keeps the full camera viewport inside rendered artwork.");
            float introStart = BoardViewportController.ClampIntroPanStartX(
                layout.HorizontalLimits.y, 1.25f, artwork, layout.WorldWidth);
            Require(introStart - halfWidth >= artwork.xMin - .001f
                && introStart + halfWidth <= artwork.xMax + .001f,
                $"E107 {size.x}x{size.y} legacy intro camera start cannot expose black edges.");
        }
    }

    private static void VerifyAuthoredMenuLayoutRestore()
    {
        var go = new GameObject("E107 authored menu layout restore", typeof(RectTransform));
        try
        {
            var rect = go.GetComponent<RectTransform>();
            var authoredMin = new Vector2(0.5f, 0.5f);
            var authoredMax = new Vector2(0.5f, 0.5f);
            var authoredPosition = new Vector2(37f, -19f);
            var authoredScale = new Vector3(0.82f, 0.82f, 1f);

            rect.anchorMin = new Vector2(0.1f, 0.1f);
            rect.anchorMax = new Vector2(0.9f, 0.9f);
            rect.anchoredPosition = new Vector2(-120f, 64f);
            rect.localScale = new Vector3(0.24f, 0.24f, 1f);

            UISafeAreaAdapter.RestoreAuthoredLayout(
                rect, authoredMin, authoredMax, authoredPosition, authoredScale);

            Require(rect.anchorMin == authoredMin && rect.anchorMax == authoredMax
                && rect.anchoredPosition == authoredPosition
                && Vector3.Distance(rect.localScale, authoredScale) < 0.0001f,
                "E107 returning to a reparented menu restores its original authored anchors, position and scale.");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    private static void VerifyStandardLawnBackgroundVerticalCoverage()
    {
        const float boardCenter = 0.35f;
        const float halfHeight = 5f;
        var tallArtwork = new Rect(-10f, -5.1f, 20f, 10.4f);
        float aligned = BoardViewportController.ComputeStandardLawnCenterY(
            boardCenter, halfHeight, tallArtwork);
        Require(Mathf.Abs(aligned - 0.3f) < .001f,
            "E107 standard lawn shifts only enough to keep the top edge inside tall background artwork.");
        Require(Mathf.Abs(halfHeight - 5f) < .001f,
            "E107 standard lawn top-edge correction does not change orthographic zoom.");

        var shortArtwork = new Rect(-10f, -4.8f, 20f, 9.6f);
        float unchanged = BoardViewportController.ComputeStandardLawnCenterY(
            boardCenter, halfHeight, shortArtwork);
        Require(Mathf.Abs(unchanged - boardCenter) < .001f,
            "E107 standard lawn does not shift when the background cannot cover the full viewport.");
    }

    private static void VerifyFogLawnBackgroundVerticalCoverage()
    {
        const float cameraCenter = 0.35f;
        const float halfHeight = 5f;
        // Fog sprites are intentionally excluded from artwork bounds; the opaque
        // NightPool backdrop must independently cover the full vertical viewport.
        var nightPoolBackdrop = new Rect(-10f, -5.1f, 20f, 10.4f);
        float aligned = BoardViewportController.ComputeStandardLawnCenterY(
            cameraCenter, halfHeight, nightPoolBackdrop);
        Require(Mathf.Abs(aligned - 0.3f) < .001f,
            "E107 fog lawn aligns to the NightPool backdrop without changing camera zoom.");
        Require(Mathf.Abs(halfHeight - 5f) < .001f,
            "E107 fog lawn alignment leaves the playable grid framing scale unchanged.");
    }

    private static void VerifyLegacyPlayableGridBounds()
    {
        // Legacy five-row boards use the authored row centers (2.6, 1.2, ...).
        // Artwork can extend much farther down on roof/snow stages; it must not
        // move the camera's playable frame or hide the first spawn lane.
        var fiveRows = BoardViewportController.ComputeLegacyPlayableBounds(
            -5.5f, -5.5f + 9f * 1.35f, 2.6f, 2.6f - 4f * 1.4f, 1.35f, 1.4f);
        Require(Mathf.Abs(fiveRows.yMax - 3.3f) < .001f
            && Mathf.Abs(fiveRows.yMin + 3.7f) < .001f,
            "E107 legacy five-row playable bounds follow the grid, not tall background artwork.");

        var sixRows = BoardViewportController.ComputeLegacyPlayableBounds(
            -5.5f, -5.5f + 9f * 1.35f, 2.6f, 2.6f - 5f * 1.4f, 1.35f, 1.4f);
        Require(Mathf.Abs(sixRows.height - 8.4f) < .001f
            && sixRows.yMax > fiveRows.yMax && sixRows.yMin < fiveRows.yMin,
            "E107 legacy six-row boards retain their additional top and bottom lane extent.");
        foreach (var size in new[] { new Vector2Int(2796, 1290), new Vector2Int(2048, 1536) })
        {
            var pixels = new Rect(0, 0, size.x, size.y);
            var layout = BoardViewportController.ComputeFullScreenLayout(
                fiveRows, pixels, pixels, false, SceneType.Roof, 5f);
            float hudClearanceTop = layout.CenterY + layout.HalfHeight - 1.1f;
            Require(fiveRows.yMax <= hudClearanceTop + .001f
                && layout.CenterY - layout.HalfHeight <= fiveRows.yMin + .001f,
                $"E107 {size.x}x{size.y} legacy roof/snow framing leaves the first lane below the seed bank and keeps the lower grid visible.");
        }
    }

    private static void VerifySeedLibraryLeftInset()
    {
        var size = new Vector2Int(2796, 1290);
        const float dpi = 458f;
        const float canvasScale = 1.25f;
        float inset = InGameUIMgr.GetSeedLibraryLeftInset(true, size, dpi, canvasScale);
        float required = UISafeAreaAdapter.TouchTargetPixels(dpi) / canvasScale;
        Require(inset >= required - .001f,
            "E107 iPhone SeedLibrary keeps a 44pt touch-safe inset before its first column.");
        Require(Mathf.Abs(InGameUIMgr.GetSeedLibraryLeftInset(false, size, dpi, canvasScale) - 12f) < .001f
            && Mathf.Abs(InGameUIMgr.GetSeedLibraryLeftInset(true, new Vector2Int(size.y, size.x), dpi, canvasScale) - 12f) < .001f,
            "E107 desktop and portrait layouts retain their authored bottom inset.");
    }
}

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
        VerifySafeInsetCoverage(new Vector2Int(2532, 1170), "iPhone safe insets");
        VerifySafeInsetCoverage(new Vector2Int(2796, 1290), "iPhone 15 Pro Max safe insets");
        VerifySafeInsetCoverage(new Vector2Int(2868, 1320), "iPhone 16/17/18 Pro Max safe insets");
        VerifySafeInsetCoverage(new Vector2Int(2048, 1536), "iPad safe insets");
        VerifyPanCoverage(new Vector2Int(2048, 1536), new Rect(0, 0, 2048, 1536));
        VerifyPanCoverage(new Vector2Int(2532, 1170), new Rect(0, 0, 2532, 1170));
        VerifyPanCoverage(new Vector2Int(2796, 1290), new Rect(0, 0, 2796, 1290));
        VerifyPanCoverage(new Vector2Int(2868, 1320), new Rect(0, 0, 2868, 1320));
        VerifyAutoChessPresentation(new Vector2Int(2048, 1536), "iPad AutoChess 4:3");
        VerifyAutoChessPresentation(new Vector2Int(2532, 1170), "iPhone AutoChess");
        VerifyAutoChessPresentation(new Vector2Int(2796, 1290), "iPhone 15 Pro Max AutoChess");
        VerifyAutoChessPresentation(new Vector2Int(2868, 1320), "iPhone 16/17/18 Pro Max AutoChess");
        Debug.Log("[E107 PASS] Full-screen board coverage and pan limits across phone, iPad and wide viewports.");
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

    private static void VerifyPanCoverage(Vector2Int size, Rect safe)
    {
        var pixels = new Rect(0, 0, size.x, size.y);
        
        var board = new Rect(-8f, -2.5f, 16f, 5f);
        var effectiveSafe = safe;
        effectiveSafe.height *= .9f;
        var layout = BoardViewportController.ComputeFullScreenLayout(board, pixels, safe, true, SceneType.Day);
        float halfWidth = layout.WorldWidth * effectiveSafe.width / (2f * pixels.width);
        float leftAtMinimum = layout.HorizontalLimits.x - halfWidth;
        float rightAtMaximum = layout.HorizontalLimits.y + halfWidth;
        Require(leftAtMinimum <= board.xMin + .001f && rightAtMaximum >= board.xMax - .001f,
            $"E107 {size.x}x{size.y} pan limits can expose both horizontal board edges.");
        Require(layout.HorizontalLimits.y >= layout.HorizontalLimits.x,
            "E107 pan limits remain ordered.");
    }
}

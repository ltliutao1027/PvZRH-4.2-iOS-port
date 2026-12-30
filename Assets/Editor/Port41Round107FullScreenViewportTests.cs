using UnityEngine;
using static Port41EngineeringTests;

/// <summary>Geometry regression checks for the production full-screen viewport path.</summary>
public static class Port41Round107FullScreenViewportTests
{
    public static void Run()
    {
        VerifyBoardCoverage(new Vector2Int(2532, 1170), new Rect(0, 0, 2532, 1170), "iPhone 19.5:9");
        VerifyBoardCoverage(new Vector2Int(1920, 1080), new Rect(0, 0, 1920, 1080), "16:9");
        VerifyBoardCoverage(new Vector2Int(2048, 1536), new Rect(0, 0, 2048, 1536), "iPad 4:3");
        VerifyBoardCoverage(new Vector2Int(2732, 2048), new Rect(0, 0, 2732, 2048), "large iPad 4:3");
        VerifyBoardCoverage(new Vector2Int(2560, 1080), new Rect(0, 0, 2560, 1080), "wide display");
        VerifySafeInsetCoverage(new Vector2Int(2532, 1170), "iPhone safe insets");
        VerifySafeInsetCoverage(new Vector2Int(2048, 1536), "iPad safe insets");
        VerifyPanCoverage(new Vector2Int(2048, 1536), new Rect(0, 0, 2048, 1536));
        VerifyPanCoverage(new Vector2Int(2532, 1170), new Rect(0, 0, 2532, 1170));
        Debug.Log("[E107 PASS] Full-screen board coverage and pan limits across phone, iPad and wide viewports.");
    }

    private static void VerifyBoardCoverage(Vector2Int size, Rect safe, string label)
    {
        var pixels = new Rect(0, 0, size.x, size.y);
        safe.height *= .9f; // Mirror the production full-screen BoardViewportController margin.
        var board = new Rect(-4.5f, -2.5f, 9f, 5f);
        var layout = BoardViewportController.ComputeLayout(board, pixels, safe, false);
        float visibleHalfWidth = layout.WorldWidth * safe.width / (2f * pixels.width);
        float visibleHalfHeight = layout.HalfHeight * safe.height / pixels.height;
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
        safe.height *= .9f; // Mirror the production full-screen margin. 
        var board = new Rect(-4.5f, -2.5f, 9f, 5f);
        var layout = BoardViewportController.ComputeLayout(board, pixels, safe, false);
        float halfWidth = layout.WorldWidth * safe.width / (2f * pixels.width);
        float halfHeight = layout.HalfHeight * safe.height / pixels.height;
        Require(layout.CenterY - halfHeight <= board.yMin + .001f
            && layout.CenterY + halfHeight >= board.yMax - .001f
            && layout.HorizontalLimits.x <= board.center.x + .001f
            && layout.HorizontalLimits.y >= board.center.x - .001f
            && halfWidth * 2f >= board.width - .001f,
            $"E107 {label} keeps the complete board inside the usable safe viewport.");
    }

    private static void VerifyPanCoverage(Vector2Int size, Rect safe)
    {
        var pixels = new Rect(0, 0, size.x, size.y);
        safe.height *= .9f; // Mirror the production full-screen margin.
        var board = new Rect(-8f, -2.5f, 16f, 5f);
        var layout = BoardViewportController.ComputeLayout(board, pixels, safe, true);
        float halfWidth = layout.WorldWidth * safe.width / (2f * pixels.width);
        float leftAtMinimum = layout.HorizontalLimits.x - halfWidth;
        float rightAtMaximum = layout.HorizontalLimits.y + halfWidth;
        Require(leftAtMinimum <= board.xMin + .001f && rightAtMaximum >= board.xMax - .001f,
            $"E107 {size.x}x{size.y} pan limits can expose both horizontal board edges.");
        Require(layout.HorizontalLimits.y >= layout.HorizontalLimits.x,
            "E107 pan limits remain ordered.");
    }
}

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// CI smoke check: opens the actual game scene and runs the focused full-screen
/// geometry regression suite without entering PlayMode or requiring a GPU.
/// </summary>
public static class Port41ViewportSmoke
{
    public static void Run()
    {
        const string scenePath = "Assets/Scenes/level0.unity";
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "level0")
            throw new System.InvalidOperationException(
                $"Viewport smoke failed: scene did not load correctly ({scenePath}).");

        Debug.Log($"[VIEWPORT SMOKE PASS] Loaded actual game scene: {scene.path}; " +
                  $"root objects={scene.rootCount}; active build target={EditorUserBuildSettings.activeBuildTarget}.");

        Port41Round107FullScreenViewportTests.Run();
        Debug.Log("[VIEWPORT SMOKE PASS] Full-screen geometry checks passed for iPhone Pro Max and iPad viewports.");
        EditorApplication.Exit(0);
    }
}

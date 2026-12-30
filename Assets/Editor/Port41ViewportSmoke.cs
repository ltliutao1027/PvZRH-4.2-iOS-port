using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Fast CI smoke check: verifies Unity can open the actual game scene without
/// entering PlayMode or running the full viewport/touch regression suite.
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

        EditorApplication.Exit(0);
    }
}

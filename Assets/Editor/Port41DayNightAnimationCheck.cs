using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class Port41DayNightAnimationCheck
{
    private const string DayPath = "Assets/Resources/background/sixrow/Day.prefab";
    private const string NightPath = "Assets/Resources/background/sixrow/Night.prefab";
    private const string EventName = "AnimGive";

    [Serializable]
    private sealed class PrefabResult
    {
        public string prefab;
        public bool loaded;
        public int missingScriptSlots;
        public int animatorCount;
        public int controllerCount;
        public int clipCount;
        public int matchingEventCount;
        public int validReceiverCount;
        public List<string> findings = new List<string>();
    }

    [Serializable]
    private sealed class Report
    {
        public string checkedAtUtc;
        public string unityVersion;
        public string result;
        public List<PrefabResult> prefabs = new List<PrefabResult>();
        public List<string> errors = new List<string>();
    }

    public static void Run()
    {
        var report = new Report
        {
            checkedAtUtc = DateTime.UtcNow.ToString("O"),
            unityVersion = Application.unityVersion
        };

        try
        {
            report.prefabs.Add(CheckPrefab(DayPath));
            report.prefabs.Add(CheckPrefab(NightPath));
            if (report.prefabs.Any(p => !p.loaded || p.findings.Count > 0))
                report.result = "failed";
            else
                report.result = "passed";
        }
        catch (Exception ex)
        {
            report.result = "error";
            report.errors.Add(ex.ToString());
            Debug.LogException(ex);
        }

        string outputPath = Environment.GetEnvironmentVariable("PORT41_VERIFICATION_ROOT");
        if (string.IsNullOrEmpty(outputPath))
            outputPath = Path.Combine(Application.dataPath, "../../logs");
        Directory.CreateDirectory(outputPath);
        string reportPath = Path.GetFullPath(Path.Combine(outputPath, "day-night-animation-report.json"));
        File.WriteAllText(reportPath, JsonUtility.ToJson(report, true) + Environment.NewLine);

        Debug.Log("[Port41DayNightAnimationCheck] " + report.result + " | " + reportPath);
        foreach (PrefabResult prefab in report.prefabs)
            Debug.Log("[Port41DayNightAnimationCheck] " + prefab.prefab +
                " | missing scripts=" + prefab.missingScriptSlots +
                " | animators=" + prefab.animatorCount +
                " | clips=" + prefab.clipCount +
                " | AnimGive events=" + prefab.matchingEventCount +
                " | valid receivers=" + prefab.validReceiverCount);

        int exitCode = report.result == "passed" ? 0 : 1;
        if (Application.isBatchMode)
            EditorApplication.Exit(exitCode);
        else if (exitCode != 0)
            throw new InvalidOperationException("Day/Night animation validation failed. See the Unity console.");
    }

    private static PrefabResult CheckPrefab(string path)
    {
        var result = new PrefabResult { prefab = path };
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            result.findings.Add("Prefab could not be loaded.");
            return result;
        }

        result.loaded = true;
        foreach (Transform node in prefab.GetComponentsInChildren<Transform>(true))
        {
            int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject);
            result.missingScriptSlots += missing;
            if (missing > 0)
                result.findings.Add(HierarchyPath(node) + ": " + missing + " missing script slot(s).");
        }

        Animator[] animators = prefab.GetComponentsInChildren<Animator>(true);
        result.animatorCount = animators.Length;
        if (animators.Length == 0)
            result.findings.Add("No Animator component found.");

        foreach (Animator animator in animators)
        {
            RuntimeAnimatorController controller = animator.runtimeAnimatorController;
            if (controller == null)
            {
                result.findings.Add(HierarchyPath(animator.transform) + ": Animator has no controller.");
                continue;
            }

            result.controllerCount++;
            AnimationClip[] clips = controller.animationClips ?? Array.Empty<AnimationClip>();
            foreach (AnimationClip clip in clips.Where(c => c != null).Distinct())
            {
                result.clipCount++;
                AnimationEvent[] events = AnimationUtility.GetAnimationEvents(clip);
                foreach (AnimationEvent animationEvent in events.Where(e => e.functionName == EventName))
                {
                    result.matchingEventCount++;
                    if (HasCompatibleReceiver(animator.gameObject, animationEvent))
                        result.validReceiverCount++;
                    else
                        result.findings.Add(HierarchyPath(animator.transform) + ": clip '" +
                            clip.name + "' has " + EventName + " but no compatible receiver method on the Animator GameObject.");
                }
            }
        }

        if (result.matchingEventCount == 0)
            result.findings.Add("No " + EventName + " animation event found in the Animator controller clips.");
        if (result.validReceiverCount != result.matchingEventCount)
            result.findings.Add("Animation event receiver count does not match event count.");

        return result;
    }

    private static bool HasCompatibleReceiver(GameObject target, AnimationEvent animationEvent)
    {
        foreach (MonoBehaviour component in target.GetComponents<MonoBehaviour>())
        {
            if (component == null)
                continue;

            MethodInfo[] methods = component.GetType().GetMethods(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (MethodInfo method in methods)
            {
                if (method.Name != animationEvent.functionName || method.IsGenericMethod ||
                    method.ReturnType != typeof(void))
                    continue;

                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length == 0)
                    return true;
                if (parameters.Length != 1)
                    continue;

                Type parameterType = parameters[0].ParameterType;
                if (parameterType == typeof(AnimationEvent) ||
                    parameterType == typeof(float) ||
                    parameterType == typeof(int) ||
                    parameterType == typeof(string) ||
                    typeof(UnityEngine.Object).IsAssignableFrom(parameterType))
                    return true;
            }
        }
        return false;
    }

    private static string HierarchyPath(Transform node)
    {
        string path = node.name;
        while (node.parent != null)
        {
            node = node.parent;
            path = node.name + "/" + path;
        }
        return path;
    }
}

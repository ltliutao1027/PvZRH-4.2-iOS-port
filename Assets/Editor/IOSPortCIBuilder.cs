using System;
using System.IO;

/// <summary>
/// CI entry point for exporting the Unity project as an iOS Xcode project.
/// GameCI custom build methods do not inherit workflow environment variables,
/// so the export path and app identifier are set here explicitly.
/// </summary>
public static class IOSPortCIBuilder
{
    public static void PerformIOSBuild()
    {
        string projectRoot = Directory.GetCurrentDirectory();
        Environment.SetEnvironmentVariable(
            "PORT41_IOS_EXPORT_PATH",
            Path.Combine(projectRoot, "XcodeExport"));
        Environment.SetEnvironmentVariable(
            "PORT41_IOS_BUNDLE_ID",
            "com.lianolt.pvzrh");
        Environment.SetEnvironmentVariable(
            "PORT41_IOS_TEAM_ID",
            "");

        IOSPortBuilder.PerformIOSBuild();
    }
}

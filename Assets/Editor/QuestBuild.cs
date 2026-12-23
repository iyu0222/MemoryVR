using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>選單「VR 測試 > 打包 Quest APK」：輸出到專案旁邊的 Builds/MemoryVR.apk。</summary>
public static class QuestBuild
{
    [MenuItem("VR 測試/打包 Quest APK")]
    public static void Build()
    {
        UseInstalledAndroidTools();
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/MemoryVR.apk"));
        Directory.CreateDirectory(Path.GetDirectoryName(path));

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/SampleScene.unity" },
            locationPathName = path,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android
        });
        Debug.Log("QUESTBUILD " + report.summary.result + " errors=" + report.summary.totalErrors + " " + path);
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    // 這版 Unity 沒有安裝 Android SDK/NDK 時，借用同一台電腦上其他版本的：
    // SDK 用專案旁邊的 AndroidSDK 資料夾（複製自 2022.3 的 SDK 和 6000.3 的 CMake，因為打包時需要可寫入的位置），
    // NDK 用 2022.3 的（版本和 2023.2 需要的相同）
    static void UseInstalledAndroidTools()
    {
        string own = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines/AndroidPlayer");
        if (Directory.Exists(Path.Combine(own, "SDK/platform-tools"))) return;

        string editors = Path.GetFullPath(Path.Combine(EditorApplication.applicationContentsPath, "../../.."));
        string sdk = Path.GetFullPath(Path.Combine(Application.dataPath, "../../AndroidSDK"));
        string ndk = Path.Combine(editors, "2022.3.62f3/Editor/Data/PlaybackEngines/AndroidPlayer/NDK").Replace('/', '\\');
        if (Directory.Exists(sdk)) AndroidExternalToolsSettings.sdkRootPath = sdk;
        if (Directory.Exists(ndk)) AndroidExternalToolsSettings.ndkRootPath = ndk;
    }
}

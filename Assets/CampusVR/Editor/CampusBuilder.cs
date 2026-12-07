using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// PICO 4 打包入口（菜单里能用，命令行批量构建也能用）。
///
/// 命令行（Unity 关着的时候也行）：
/// <code>
/// "E:\Tuanjiehub\2022.3.62f3\Editor\Unity.exe" -batchmode -quit ^
///   -projectPath "E:\unityprojects\CampusVRCoreMigration" ^
///   -buildTarget Android -executeMethod CampusBuilder.BuildAndroidApk ^
///   -logFile "Builds\build.log"
/// </code>
///
/// 签名（keystore 绝对路径 + 口令）由 <see cref="CampusSigningSetup"/> 在构建前自动注入，
/// 这里不用管；它用工程里的 Keys/campusvr-dev.keystore，alias=campusvr。
///
/// 产物：<c>Builds/CampusVR-PICO.apk</c>（包名 com.campusvr.tour，IL2CPP / ARM64）
///
/// 注意：脚本后端（IL2CPP）已写死在 ProjectSettings 里，这里**不再去设**
/// （`NamedBuildTarget` 这版引擎没有，`BuildTargetGroup` 重载在新版被标弃用，绕开最稳）。
/// </summary>
public static class CampusBuilder
{
    /// <summary>要打进包的场景（顺序 = Build Settings 里的顺序，第一个即启动场景）。</summary>
    private static readonly string[] Scenes =
    {
        "Assets/CampusVR/Scenes/Hall.unity",
        "Assets/CampusVR/Scenes/Model_Dormitory.unity",
        "Assets/CampusVR/Scenes/Model_Classroom.unity",
        "Assets/CampusVR/Scenes/Scene_Panorama.unity",
    };

    private const string ApkName = "CampusVR-PICO.apk";

    [MenuItem("Tools/CampusVR/打包/① 出 PICO APK（Android / IL2CPP / ARM64）", false, 60)]
    public static void MenuBuildAndroid()
    {
        string apk = BuildInternal();
        if (!string.IsNullOrEmpty(apk)) Debug.Log("[CampusBuilder] OK -> " + apk);
    }

    [MenuItem("Tools/CampusVR/打包/② 出 APK 并打印安装命令", false, 61)]
    public static void MenuBuildAndInstall()
    {
        string apk = BuildInternal();
        if (string.IsNullOrEmpty(apk)) return;
        Debug.Log("[CampusBuilder] APK 已就绪：" + apk +
                  "\n装到设备：\n  adb install -r \"" + apk + "\"\n" +
                  "启动：\n  adb shell am start -n com.campusvr.tour/com.unity3d.player.UnityPlayerActivity");
    }

    /// <summary>命令行入口：失败时把退出码置为非 0，便于 CI/脚本判断。</summary>
    public static void BuildAndroidApk()
    {
        BuildInternal();
    }

    private static string BuildInternal()
    {
        string projectRoot = Path.GetDirectoryName(Application.dataPath);
        if (string.IsNullOrEmpty(projectRoot)) projectRoot = Directory.GetCurrentDirectory();

        // 1) 场景校验（少一个就会运行时黑屏/切场景失败）
        List<string> scenes = new List<string>();
        for (int i = 0; i < Scenes.Length; i++)
        {
            string full = Path.Combine(projectRoot, Scenes[i].Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full))
            {
                Fail("场景缺失：" + Scenes[i]);
                return null;
            }
            scenes.Add(Scenes[i]);
        }

        // 2) 平台（PICO 必须 Android + ARM64；IL2CPP 已在 ProjectSettings 里）
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            Debug.Log("[CampusBuilder] 切换构建目标 -> Android");
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        }
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

        // 3) 输出
        string outDir = Path.Combine(projectRoot, "Builds");
        if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
        string apkPath = Path.Combine(outDir, ApkName);

        Debug.Log(string.Format(
            "[CampusBuilder] 开始打包\n  包名={0}\n  versionCode={1}\n  架构={2}\n  API={3}/{4}\n  场景={5} 个\n  输出={6}",
            PlayerSettings.applicationIdentifier,
            PlayerSettings.Android.bundleVersionCode,
            PlayerSettings.Android.targetArchitectures,
            PlayerSettings.Android.minSdkVersion,
            PlayerSettings.Android.targetSdkVersion,
            scenes.Count,
            apkPath));

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(),
            locationPathName = apkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        Debug.Log(string.Format(
            "[CampusBuilder] 打包结束：result={0} 大小={1:F1} MB 错误={2} 警告={3} 耗时={4:F1} 分钟",
            summary.result,
            summary.totalSize / (1024f * 1024f),
            summary.totalErrors,
            summary.totalWarnings,
            summary.totalTime.TotalMinutes));

        if (summary.result != BuildResult.Succeeded)
        {
            Fail("打包失败：" + summary.result + "（看上面 Console / build.log 的报错）");
            return null;
        }
        return apkPath;
    }

    private static void Fail(string message)
    {
        Debug.LogError("[CampusBuilder] " + message);
        if (Application.isBatchMode) EditorApplication.Exit(1);
    }
}

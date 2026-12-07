#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Android 签名前置钩子（PICO 构建必需）。
///
/// 有两个必须在这里补的坑：
/// 1) **keystore 路径必须是绝对路径**。Unity 把 PlayerSettings.Android.keystoreName 原样写进
///    生成的 launcher/build.gradle（`storeFile file('...')`），而该路径是相对 **launcher 模块目录**
///    （Library/Bee/Android/Prj/IL2CPP/Gradle/launcher/）解析的，写相对路径必然找不到文件，
///    Gradle 会在 `:launcher:validateSigningRelease` 直接失败。
/// 2) **口令不落盘**。AndroidKeystorePass / AndroidKeyaliasPass 不会持久化到 ProjectSettings.asset，
///    编辑器重启后即为空，构建会报 "Unable to sign the application; please provide passwords!"。
///
/// 所以每次构建 Android 前，从工程根目录（由 Application.dataPath 推得）计算绝对路径并注入口令。
/// 换机器/换 clone 都不用改配置；正式发布换 keystore 时只需替换 Keys/ 下的文件并改这里的口令。
/// </summary>
public sealed class CampusSigningSetup : IPreprocessBuildWithReport
{
    private const string KeystoreRelativePath = "Keys/campusvr-dev.keystore";
    private const string KeyaliasName = "campusvr";
    private const string KeystorePassword = "campusvr";
    private const string KeyaliasPassword = "campusvr";

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.Android)
            return;

        string projectRoot = System.IO.Path.GetDirectoryName(Application.dataPath);
        string keystorePath = System.IO.Path.Combine(projectRoot, KeystoreRelativePath).Replace('\\', '/');

        if (!System.IO.File.Exists(keystorePath))
        {
            Debug.LogError("[CampusSigning] 找不到 keystore: " + keystorePath +
                           "。请确认 Keys/campusvr-dev.keystore 已随工程一并拷贝。");
            return;
        }

        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = keystorePath;
        PlayerSettings.Android.keyaliasName = KeyaliasName;
        PlayerSettings.Android.keystorePass = KeystorePassword;
        PlayerSettings.Android.keyaliasPass = KeyaliasPassword;

        Debug.Log("[CampusSigning] 已在构建前注入签名配置（绝对路径）: " + keystorePath + " alias=" + KeyaliasName);
    }
}
#endif

using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性数据迁移（v3）：
/// - v2：把旧检查点里的讲解迁进流程资产（删掉检查点讲解字段之后需要刷一次）；
/// - v3：场景接线——写死检查点 checkpointId，并给大厅的导游加"跟随玩家"组件。
///
/// 行为：
/// - 只在工程里的版本标记（ProjectSettings/GuideFlowDataVersion.txt）低于当前版本时执行；
/// - 等编辑器导入/编译结束、非 Play 模式后再动手；
/// - 成功后写标记，之后永远不再自动执行（仍可手动点菜单）。
/// </summary>
[InitializeOnLoad]
public static class GuideFlowAutoMigrate
{
    private const string MarkerPath = "ProjectSettings/GuideFlowDataVersion.txt";
    private const string Version = "3";
    private const string SessionKey = "CampusVR.GuideFlow.AutoMigrate";

    private static int warmupFrames;

    static GuideFlowAutoMigrate()
    {
        if (IsDone()) return;
        EditorApplication.update += WaitAndRun;
    }

    private static bool IsDone()
    {
        return File.Exists(MarkerPath) && File.ReadAllText(MarkerPath).Trim() == Version;
    }

    private static void WaitAndRun()
    {
        if (IsDone())
        {
            EditorApplication.update -= WaitAndRun;
            return;
        }

        // 让编辑器先把启动场景、资产导入、脚本编译都处理完，再动资产/场景
        if (warmupFrames < 120)
        {
            warmupFrames++;
            return;
        }

        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        EditorApplication.update -= WaitAndRun;

        // 同一次编辑器会话里失败也不要反复重试（避免无限弹日志）；下次打开重新来
        if (SessionState.GetBool(SessionKey, false)) return;
        SessionState.SetBool(SessionKey, true);

        RunMigration();
    }

    private static void RunMigration()
    {
        Debug.Log("[GuideFlow] 检测到引导流程数据结构升级，开始一次性自动迁移…");
        try
        {
            // v2：把旧检查点讲解迁进流程资产（只对更早版本的工程执行一次，避免覆盖之后的手改）
            string current = File.Exists(MarkerPath) ? File.ReadAllText(MarkerPath).Trim() : string.Empty;
            if (current != "2")
            {
                GuideFlowSetup.MenuOverwriteDefaults();
            }

            // v3：场景接线（检查点 id + 大厅导游跟随组件）；幂等
            GuideFlowSetup.WireAllScenes();

            Directory.CreateDirectory(Path.GetDirectoryName(MarkerPath));
            File.WriteAllText(MarkerPath, Version);

            Debug.Log("[GuideFlow] 自动迁移完成（v" + Version + "）。之后改讲解只需要编辑 Assets/CampusVR/GuideFlow/*.asset。");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[GuideFlow] 自动迁移失败（未写版本标记，下次打开会重试）：" + e);
        }
    }
}

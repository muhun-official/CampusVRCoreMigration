using UnityEngine;

/// <summary>
/// 场景切换的唯一出口（大厅地图台、旧传送门、模型的返回都走这里）。
///
/// 为什么要有这一层：改造前"换场景"只有一个入口 <see cref="CampusTourPortal"/>，
/// 引导流程靠监听它的静态事件 <c>CampusTourPortal.Used</c> 实现"使用传送门"这个触发条件。
/// 现在多了"地图选楼"这条路，如果各自直接调 <c>SceneManager.LoadScene</c>，
/// 流程就会漏掉事件、也没法统一做淡入淡出。所以：
///
///   CampusTourPortal ┐
///   CampusMapTable   ├─→ CampusSceneRouter ─→ CampusVRCoreBootstrap ─→ SceneManager.LoadScene
///   （将来其它入口） ┘         └─→ event Used(sceneName) ─→ GuideFlowDirector（触发条件"使用传送门"）
///
/// 语义提醒：
/// - <see cref="Enter"/> 用于"前往某个展区场景"，同时记住回大厅时该落在哪个出生点
///   （默认 <see cref="DefaultHallReturn"/>，即大厅地图台前，这样回来正好还能继续挑地方）。
/// - <see cref="ReturnToHall"/> 用于"按 B 直接回大厅"，落在进场景前记录的那个出生点。
/// </summary>
public static class CampusSceneRouter
{
    /// <summary>大厅场景名（与 CampusVRCoreBootstrap.HallScene 保持一致）。</summary>
    public const string HallScene = "Hall";

    /// <summary>从地图/展区回大厅时的默认落点（大厅 `出生点` 分组里的空物体名）。</summary>
    public const string DefaultHallReturn = "MapReturn";

    /// <summary>任何入口把玩家送往某场景时广播（参数为目标场景名，便于流程按场景过滤）。</summary>
    public static event System.Action<string> Used;

    /// <summary>是否正在切场景（防止同一帧被两个入口重复触发）。</summary>
    public static bool IsLeaving { get; private set; }

    /// <summary>
    /// 前往目标场景。目标为 Hall 时直接落在 <paramref name="hallReturnSpawn"/>（缺省地图台前）；
    /// 目标为展区场景时，把 <paramref name="hallReturnSpawn"/> 记成"以后回大厅的落点"。
    /// </summary>
    public static void Enter(string sceneName, string hallReturnSpawn)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogWarning("[CampusSceneRouter] 目标场景名为空，已忽略。");
            return;
        }
        if (IsLeaving)
        {
            Debug.Log("[CampusSceneRouter] 上一次切换还没完成，已忽略重复请求。");
            return;
        }

        string spawn = string.IsNullOrEmpty(hallReturnSpawn) ? DefaultHallReturn : hallReturnSpawn;
        IsLeaving = true;
        Raise(sceneName);

        if (IsHall(sceneName))
            CampusVRCoreBootstrap.EnterSceneAt(sceneName, spawn);
        else
            CampusVRCoreBootstrap.EnterModel(sceneName, spawn);
    }

    /// <summary>回到大厅，落在进入展区前记录的那个出生点（旧传送门的"回大厅"语义）。</summary>
    public static void ReturnToHall()
    {
        if (IsLeaving)
        {
            Debug.Log("[CampusSceneRouter] 上一次切换还没完成，已忽略重复请求。");
            return;
        }

        IsLeaving = true;
        Raise(HallScene);
        CampusVRCoreBootstrap.ReturnToHall();
    }

    public static bool IsHall(string sceneName)
    {
        return string.Equals(sceneName, HallScene, System.StringComparison.OrdinalIgnoreCase);
    }

    private static void Raise(string sceneName)
    {
        System.Action<string> handler = Used;
        if (handler != null) handler(sceneName);
    }

    /// <summary>场景加载完成后复位（Bootstrap 在 OnSceneLoaded 里调用）。</summary>
    internal static void ResetAfterLoad()
    {
        IsLeaving = false;
    }
}

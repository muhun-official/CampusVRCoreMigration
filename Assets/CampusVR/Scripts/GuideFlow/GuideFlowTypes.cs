using System;
using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// 引导流程事件的触发方式。
/// 每一步"事件"（GuideFlowEvent）都从下面选一种触发条件，条件满足时执行它的动作列表。
/// </summary>
public enum GuideTriggerType
{
    [Tooltip("流程开始时立刻触发（开篇介绍用这个）")]
    OnFlowStart = 0,

    [Tooltip("玩家走进指定检查点时触发（检查点需填 checkpointId）")]
    OnCheckpoint = 1,

    [Tooltip("流程开始后延迟若干秒触发（定时提示用这个）")]
    OnDelay = 2,

    [Tooltip("玩家按下主键(A/X，桌面 M)时触发")]
    OnInputPrimary = 3,

    [Tooltip("玩家使用传送门时触发（可限定目标场景）")]
    OnPortalUsed = 4,

    [Tooltip("某个标记(marker)被置位时触发（跨场景接力用这个）")]
    OnFlagSet = 5,

    [Tooltip("只能由脚本调用 GuideFlowDirector.Fire() 手动触发")]
    Manual = 6,
}

/// <summary>
/// 引导流程事件里可执行的动作类型。一个事件可以按顺序串多个动作。
/// </summary>
public enum GuideActionType
{
    [Tooltip("让导游说一句台词（字幕，可停留）")]
    Say = 0,

    [Tooltip("播放视频库里的视频（默认等播完再继续）")]
    PlayVideo = 1,

    [Tooltip("播放一段语音")]
    PlayVoice = 2,

    [Tooltip("让导游走到某个站位（或指定 Transform）")]
    MoveGuide = 3,

    [Tooltip("显示一个物体")]
    ShowObject = 4,

    [Tooltip("隐藏一个物体")]
    HideObject = 5,

    [Tooltip("设置/清除一个流程标记")]
    SetFlag = 6,

    [Tooltip("等待若干秒")]
    Wait = 7,

    [Tooltip("一直等到玩家按主键")]
    WaitForPrimary = 8,

    // 9 保留（原 LoadScene，已移除：换场景统一走传送门 CampusTourPortal，不再设第二条路径）

    [Tooltip("切换导游差分立绘")]
    SetExpression = 10,

    [Tooltip("清空当前字幕")]
    ClearLine = 11,

    [Tooltip("结束整个流程（不再响应后续事件）")]
    EndFlow = 12,
}

/// <summary>
/// 一个动作。所有类型的字段都放在同一个类里（而不是继承），
/// 这样在 Inspector 里只显示当前类型用得到的字段，序列化也稳。
/// </summary>
[Serializable]
public sealed class GuideFlowAction
{
    public GuideActionType type = GuideActionType.Say;

    [Tooltip("Say：字幕内容")]
    [TextArea(2, 6)]
    public string text;

    [Tooltip("Say：说完后停留几秒（0 = 立刻执行下一个动作）")]
    public float holdSeconds = 2.5f;

    [Tooltip("PlayVoice：语音片段")]
    public AudioClip voice;

    [Tooltip("PlayVideo：视频库里的 id（如 classroom）")]
    public string videoId;

    [Tooltip("PlayVideo：循环播放")]
    public bool loopVideo;

    [Tooltip("PlayVideo：等视频播完再执行下一个动作")]
    public bool waitForVideo = true;

    [Tooltip("MoveGuide：导游 stations 数组下标（0 起）")]
    public int stationIndex;

    [Tooltip("MoveGuide：也可以直接指定一个目标 Transform（优先于下标）")]
    public Transform targetTransform;

    [Tooltip("MoveGuide：等导游走到位再执行下一个动作")]
    public bool waitForMove;

    [Tooltip("ShowObject / HideObject：目标物体")]
    public GameObject targetObject;

    [Tooltip("SetFlag：标记名（跨场景有效，如 visit.classroom）")]
    public string flagName;

    [Tooltip("SetFlag：true=置位，false=清除")]
    public bool flagValue = true;

    [Tooltip("Wait：等待秒数")]
    public float waitSeconds = 1f;

    [Tooltip("SetExpression：差分立绘下标（0 起）")]
    public int expressionIndex;
}

/// <summary>
/// 一个"事件"：触发条件 + 动作列表。整套引导流程就是若干事件的集合，
/// 玩家在场景里走动/按键会让对应事件依次排队执行。
/// </summary>
[Serializable]
public sealed class GuideFlowEvent
{
    [Tooltip("事件名（只在 Inspector 里看，方便整理）")]
    public string title = "新事件";

    [Tooltip("取消勾选后本事件不参与运行")]
    public bool enabled = true;

    [Tooltip("只触发一次（跨场景记忆）；不勾 = 每次满足条件都会触发，流程结束后也继续生效")]
    public bool once = true;

    [Tooltip("触发条件")]
    public GuideTriggerType trigger = GuideTriggerType.OnCheckpoint;

    [Tooltip("OnCheckpoint：检查点 id（在检查点组件的 checkpointId 里填）")]
    public string checkpointId;

    [Tooltip("OnPortalUsed：限定目标场景（留空 = 任意传送门）")]
    public string portalScene;

    [Tooltip("OnDelay：流程开始后等几秒")]
    public float delay = 2f;

    [Tooltip("OnFlagSet：等待哪个标记")]
    public string flag;

    [Tooltip("可选条件：该标记未置位时忽略本事件")]
    public string onlyIfFlag;

    [Tooltip("可选条件：该标记已置位时忽略本事件")]
    public string skipIfFlag;

    [Tooltip("按顺序执行的动作")]
    public GuideFlowAction[] actions = new GuideFlowAction[0];
}

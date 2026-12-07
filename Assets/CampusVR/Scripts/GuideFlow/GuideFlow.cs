using UnityEngine;

/// <summary>
/// 一套引导流程（场景级资产）。在 Project 里选中它，Inspector 就是可编辑的事件列表。
/// 新建：Project 右键 Create > CampusVR > 引导流程。
///
/// 注意：文件名必须叫 GuideFlow.cs——Unity 只按"文件名 = 类名"生成 MonoScript，
/// 否则资产里的 m_Script 会变成 0（资产打不开）。事件/动作的数据类放在 GuideFlowTypes.cs。
/// </summary>
[CreateAssetMenu(fileName = "GuideFlow", menuName = "CampusVR/引导流程", order = 10)]
public sealed class GuideFlow : ScriptableObject
{
    [Tooltip("流程 ID（跨场景记忆用；留空自动用资产名）")]
    public string flowId;

    [Tooltip("流程说明（只给人看）")]
    [TextArea(2, 4)]
    public string note;

    [Tooltip("进入该场景后自动开始")]
    public bool autoStart = true;

    [Tooltip("开始前等待几秒（等玩家出生、资源就绪）")]
    public float startDelay = 1.2f;

    [Tooltip("本流程用到的视频库（可留空，运行时会用导游身上的视频播放器里的库）")]
    public GuideVideoLibrary library;

    [Tooltip("事件列表")]
    public GuideFlowEvent[] events = new GuideFlowEvent[0];

    /// <summary>跨场景记忆用的流程标识。</summary>
    public string Id { get { return string.IsNullOrEmpty(flowId) ? name : flowId; } }
}

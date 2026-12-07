using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 跨场景的流程记忆（静态，场景切换不丢；重新 Play 时自动清空）。
/// 事件系统靠它实现"只播一次""回到大厅接着讲""教室看完了再收尾"。
/// </summary>
public static class GuideFlowMemory
{
    private static readonly HashSet<string> flags = new HashSet<string>();
    private static readonly HashSet<string> doneEvents = new HashSet<string>();
    private static readonly HashSet<string> completedFlows = new HashSet<string>();

    /// <summary>每次进入 Play 都清空（即使关掉了 Domain Reload 也不会带着上次的状态）。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        ResetAll();
    }

    public static bool HasFlag(string flag)
    {
        return !string.IsNullOrEmpty(flag) && flags.Contains(flag);
    }

    public static void SetFlag(string flag, bool value = true)
    {
        if (string.IsNullOrEmpty(flag)) return;
        if (value) flags.Add(flag);
        else flags.Remove(flag);
    }

    public static bool IsEventDone(string flowId, int index)
    {
        return doneEvents.Contains(Key(flowId, index));
    }

    public static void MarkEventDone(string flowId, int index)
    {
        doneEvents.Add(Key(flowId, index));
    }

    public static bool IsFlowCompleted(string flowId)
    {
        return !string.IsNullOrEmpty(flowId) && completedFlows.Contains(flowId);
    }

    public static void MarkFlowCompleted(string flowId)
    {
        if (!string.IsNullOrEmpty(flowId)) completedFlows.Add(flowId);
    }

    /// <summary>清空所有记忆（调试用：重新体验整套引导）。</summary>
    public static void ResetAll()
    {
        flags.Clear();
        doneEvents.Clear();
        completedFlows.Clear();
    }

    private static string Key(string flowId, int index)
    {
        return (flowId ?? string.Empty) + "#" + index;
    }
}

/// <summary>
/// 引导流程导演：读取场景里的 GuideFlow 资产，按"事件"驱动导游。
///
/// 工作方式：
/// - 每个事件有触发条件（进入检查点 / 定时 / 按键 / 标记 / 传送门 / 流程开始）。
/// - 事件触发时如果导演正忙，会**排队**（不会两条台词打架），忙完依次执行。
/// - 每个事件的动作按顺序执行：说话、播视频、走位、显隐物体、设置标记、切表情、结束导览。
/// - `once` 的事件执行过就记进 GuideFlowMemory，跨场景不会重播；
///   `once=false` 的事件每次满足条件都会触发，**导览结束后（EndFlow）也继续生效**，
///   所以"自由漫游时走近检查点还能听讲解"不需要第二套系统。
/// - 玩家按扳机可以跳过当前台词/视频（allowSkip）。
///
/// 检查点（CampusTourCheckpoint）只是触发区，台词/视频/走位全部写在本流程资产里。
/// 场景装配：把本组件和 GuideFlow 资产放到场景里任意物体上即可（见 HOWTO_引导流程.md）。
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("CampusVR/Guide Flow Director")]
public sealed class GuideFlowDirector : MonoBehaviour
{
    [Header("流程资产")]
    [Tooltip("本场景的引导流程（留空 = 只响应手动 Fire）")]
    public GuideFlow flow;

    [Tooltip("场景里的导游（留空自动查找）")]
    public CampusTourGuide guide;

    [Tooltip("导游的视频讲解屏（留空自动查找）")]
    public GuideVideoPresenter video;

    [Header("运行")]
    [Tooltip("进入场景后自动开始")]
    public bool autoStart = true;

    [Tooltip("允许玩家按扳机跳过当前台词/视频")]
    public bool allowSkip = true;

    [Tooltip("在 Console 打印每个事件的执行情况（调试用）")]
    public bool logEvents;

    /// <summary>某个事件开始执行。</summary>
    public event Action<GuideFlowEvent, int> EventStarted;

    /// <summary>某个事件执行完毕。</summary>
    public event Action<GuideFlowEvent, int> EventFinished;

    /// <summary>整个流程结束（EndFlow 或已播放过）。</summary>
    public event Action<GuideFlow> FlowCompleted;

    public bool IsRunning { get { return started; } }
    public bool IsBusy { get { return current != null; } }
    public GuideFlowEvent CurrentEvent { get { return current; } }
    public int CurrentEventIndex { get { return currentIndex; } }

    private GuideFlowEvent current;
    private int currentIndex = -1;
    private readonly Queue<int> pending = new Queue<int>();
    private readonly List<Coroutine> schedules = new List<Coroutine>();
    private bool started;
    private bool skipRequested;
    private bool flowEnded;

    private void Awake()
    {
        if (guide == null) guide = FindObjectOfType<CampusTourGuide>();
        if (video == null) video = FindObjectOfType<GuideVideoPresenter>();
        if (video != null && video.guide == null) video.guide = guide;
        if (video != null && video.library == null && flow != null) video.library = flow.library;
    }

    private void OnEnable()
    {
        CampusTourCheckpoint.Entered += OnCheckpointEntered;
        // 监听"场景路由"而不是某个具体传送门：大厅地图选楼、旧传送门、将来的其它入口
        // 都能触发 OnPortalUsed 这个条件，流程资产不用改。
        CampusSceneRouter.Used += OnPortalUsed;
    }

    private void OnDisable()
    {
        CampusTourCheckpoint.Entered -= OnCheckpointEntered;
        CampusSceneRouter.Used -= OnPortalUsed;
        StopFlow();
    }

    private IEnumerator Start()
    {
        if (!autoStart || flow == null) yield break;
        if (flow.startDelay > 0f) yield return new WaitForSeconds(flow.startDelay);
        StartFlow();
    }

    // ---------------------------------------------------------------- 对外接口

    /// <summary>开始执行流程（默认使用 Inspector 上挂的 flow）。</summary>
    public void StartFlow()
    {
        StartFlow(flow);
    }

    /// <summary>
    /// 开始执行指定流程。
    /// 流程"完成"（EndFlow）之后仍然会继续响应 once=false 的事件（自由漫游讲解），
    /// 所以这里不再因为已完成而整体不启动。
    /// </summary>
    public void StartFlow(GuideFlow asset)
    {
        if (asset == null) return;
        if (started) return;
        flow = asset;

        started = true;
        flowEnded = false;
        if (guide == null) guide = FindObjectOfType<CampusTourGuide>();
        if (video == null) video = FindObjectOfType<GuideVideoPresenter>();
        if (video != null && video.library == null && flow.library != null) video.library = flow.library;

        if (logEvents)
        {
            Debug.Log("[GuideFlow] 开始流程：" + flow.Id +
                      (GuideFlowMemory.IsFlowCompleted(flow.Id) ? "（导览已完成，只响应可重复事件）" : string.Empty));
        }

        GuideFlowEvent[] events = flow.events;
        for (int i = 0; i < events.Length; i++)
        {
            GuideFlowEvent ev = events[i];
            if (ev == null || !ev.enabled) continue;

            switch (ev.trigger)
            {
                case GuideTriggerType.OnFlowStart:
                    Fire(i, ev);
                    break;
                case GuideTriggerType.OnDelay:
                    schedules.Add(StartCoroutine(DelayFire(i, ev)));
                    break;
                case GuideTriggerType.OnInputPrimary:
                    schedules.Add(StartCoroutine(InputPoll(i, ev)));
                    break;
                case GuideTriggerType.OnFlagSet:
                    schedules.Add(StartCoroutine(FlagPoll(i, ev)));
                    break;
                // OnCheckpoint / OnPortalUsed / Manual 由事件回调或外部调用触发
            }
        }

        // 玩家出生点常常落在某个检查点里：那时候流程还没开始，检查点的上报被忽略了，
        // 所以流程启动后补一次"已经在范围内"的检查，避免开篇漏讲。
        FireCheckpointsPlayerIsInside();
    }

    /// <summary>把"玩家当前已经站在里面"的检查点事件补触发一次。</summary>
    private void FireCheckpointsPlayerIsInside()
    {
        if (!started || flow == null) return;
        CampusTourCheckpoint[] checkpoints = FindObjectsOfType<CampusTourCheckpoint>();
        for (int c = 0; c < checkpoints.Length; c++)
        {
            CampusTourCheckpoint cp = checkpoints[c];
            if (cp == null || string.IsNullOrEmpty(cp.checkpointId) || !cp.IsPlayerInside) continue;
            string id = cp.checkpointId;
            GuideFlowEvent[] events = flow.events;
            for (int i = 0; i < events.Length; i++)
            {
                GuideFlowEvent ev = events[i];
                if (ev == null || !ev.enabled || ev.trigger != GuideTriggerType.OnCheckpoint) continue;
                if (!string.Equals(ev.checkpointId, id, StringComparison.OrdinalIgnoreCase)) continue;
                Fire(i, ev);
            }
        }
    }

    /// <summary>停止流程（不标记完成）。</summary>
    public void StopFlow()
    {
        started = false;
        flowEnded = false;
        for (int i = 0; i < schedules.Count; i++)
        {
            if (schedules[i] != null) StopCoroutine(schedules[i]);
        }
        schedules.Clear();
        pending.Clear();
        current = null;
        currentIndex = -1;
        skipRequested = false;
        if (video != null) video.Stop();
    }

    /// <summary>立刻跳过当前台词/视频的等待。</summary>
    public void SkipCurrent()
    {
        skipRequested = true;
    }

    /// <summary>手动触发某个事件（Manual 触发方式或脚本调试用）。</summary>
    public void Fire(int index)
    {
        if (flow == null || index < 0 || index >= flow.events.Length) return;
        Fire(index, flow.events[index]);
    }

    /// <summary>手动触发第一件事先匹配标题的事件（调试方便）。</summary>
    public void Fire(string title)
    {
        if (flow == null || string.IsNullOrEmpty(title)) return;
        for (int i = 0; i < flow.events.Length; i++)
        {
            if (flow.events[i] != null && flow.events[i].title == title)
            {
                Fire(i, flow.events[i]);
                return;
            }
        }
    }

    // ---------------------------------------------------------------- 触发

    private void OnCheckpointEntered(CampusTourCheckpoint checkpoint)
    {
        if (!started || flow == null || checkpoint == null) return;
        string id = checkpoint.checkpointId;
        if (string.IsNullOrEmpty(id)) return;

        GuideFlowEvent[] events = flow.events;
        for (int i = 0; i < events.Length; i++)
        {
            GuideFlowEvent ev = events[i];
            if (ev == null || !ev.enabled || ev.trigger != GuideTriggerType.OnCheckpoint) continue;
            if (!string.Equals(ev.checkpointId, id, StringComparison.OrdinalIgnoreCase)) continue;
            Fire(i, ev);
        }
    }

    private void OnPortalUsed(string sceneName)
    {
        if (!started || flow == null) return;
        GuideFlowEvent[] events = flow.events;
        for (int i = 0; i < events.Length; i++)
        {
            GuideFlowEvent ev = events[i];
            if (ev == null || !ev.enabled || ev.trigger != GuideTriggerType.OnPortalUsed) continue;
            if (!string.IsNullOrEmpty(ev.portalScene) &&
                !string.Equals(ev.portalScene, sceneName, StringComparison.OrdinalIgnoreCase)) continue;
            Fire(i, ev);
        }
    }

    private void Fire(int index, GuideFlowEvent ev)
    {
        if (!started || flow == null || ev == null || !ev.enabled) return;
        // 导览结束（EndFlow）后只跳过"只触发一次"的事件；
        // once=false 的检查点讲解继续生效 —— 自由漫游时照样能听。
        if (ev.once && GuideFlowMemory.IsFlowCompleted(flow.Id)) return;
        if (ev.once && GuideFlowMemory.IsEventDone(flow.Id, index)) return;
        if (!string.IsNullOrEmpty(ev.onlyIfFlag) && !GuideFlowMemory.HasFlag(ev.onlyIfFlag)) return;
        if (!string.IsNullOrEmpty(ev.skipIfFlag) && GuideFlowMemory.HasFlag(ev.skipIfFlag)) return;

        if (current != null)
        {
            if (pending.Count < 16) pending.Enqueue(index);
            return;
        }

        StartCoroutine(RunEvent(index, ev));
    }

    private IEnumerator DelayFire(int index, GuideFlowEvent ev)
    {
        if (ev.delay > 0f) yield return new WaitForSeconds(ev.delay);
        Fire(index, ev);
    }

    private IEnumerator InputPoll(int index, GuideFlowEvent ev)
    {
        while (started)
        {
            if (ev.once && GuideFlowMemory.IsEventDone(flow.Id, index)) yield break;
            if (CampusInput.PrimaryPressed())
            {
                Fire(index, ev);
                yield break;
            }
            yield return null;
        }
    }

    private IEnumerator FlagPoll(int index, GuideFlowEvent ev)
    {
        if (string.IsNullOrEmpty(ev.flag)) yield break;
        while (started)
        {
            if (ev.once && GuideFlowMemory.IsEventDone(flow.Id, index)) yield break;
            if (GuideFlowMemory.HasFlag(ev.flag))
            {
                Fire(index, ev);
                yield break;
            }
            yield return null;
        }
    }

    // ---------------------------------------------------------------- 事件执行

    private IEnumerator RunEvent(int index, GuideFlowEvent ev)
    {
        current = ev;
        currentIndex = index;
        flowEnded = false;
        if (ev.once) GuideFlowMemory.MarkEventDone(flow.Id, index);
        if (logEvents) Debug.Log("[GuideFlow] ▶ 事件 " + (index + 1) + "：" + ev.title);
        if (EventStarted != null) EventStarted(ev, index);

        GuideFlowAction[] actions = ev.actions;
        for (int a = 0; a < (actions == null ? 0 : actions.Length); a++)
        {
            if (actions[a] == null) continue;
            yield return RunAction(actions[a]);
            if (flowEnded) break;
        }

        if (EventFinished != null) EventFinished(ev, index);
        if (logEvents) Debug.Log("[GuideFlow] ■ 事件结束 " + (index + 1) + "：" + ev.title);

        current = null;
        currentIndex = -1;
        SkipNextQueueFlush();
    }

    private void SkipNextQueueFlush()
    {
        if (pending.Count == 0 || flow == null) return;
        int next = pending.Dequeue();
        if (next >= 0 && next < flow.events.Length) Fire(next, flow.events[next]);
    }

    private IEnumerator RunAction(GuideFlowAction action)
    {
        switch (action.type)
        {
            case GuideActionType.Say:
                if (guide != null && !string.IsNullOrEmpty(action.text)) guide.Say(action.text);
                if (action.holdSeconds > 0f) yield return Wait(action.holdSeconds, true);
                break;

            case GuideActionType.PlayVideo:
            {
                bool startedPlay = false;
                if (video != null) startedPlay = video.Play(action.videoId, action.loopVideo);
                else if (logEvents) Debug.LogWarning("[GuideFlow] 场景里没有 GuideVideoPresenter，跳过视频 " + action.videoId);

                if (startedPlay && action.waitForVideo)
                {
                    while (video != null && video.IsPlaying)
                    {
                        if (ConsumeSkip())
                        {
                            video.Stop();
                            break;
                        }
                        yield return null;
                    }
                }
                break;
            }

            case GuideActionType.PlayVoice:
                if (guide != null && action.voice != null) guide.PlayClip(action.voice);
                break;

            case GuideActionType.MoveGuide:
                if (guide != null)
                {
                    if (action.targetTransform != null) guide.MoveTo(action.targetTransform);
                    else guide.GotoStation(action.stationIndex);

                    if (action.waitForMove)
                    {
                        float guard = 0f;
                        while (guide.IsWalking && guard < 20f)
                        {
                            guard += Time.deltaTime;
                            yield return null;
                        }
                    }
                }
                break;

            case GuideActionType.ShowObject:
                if (action.targetObject != null) action.targetObject.SetActive(true);
                break;

            case GuideActionType.HideObject:
                if (action.targetObject != null) action.targetObject.SetActive(false);
                break;

            case GuideActionType.SetFlag:
                GuideFlowMemory.SetFlag(action.flagName, action.flagValue);
                break;

            case GuideActionType.Wait:
                if (action.waitSeconds > 0f) yield return Wait(action.waitSeconds, true);
                break;

            case GuideActionType.WaitForPrimary:
                while (true)
                {
                    if (CampusInput.PrimaryPressed()) break;
                    if (ConsumeSkip()) break;
                    yield return null;
                }
                break;

            case GuideActionType.SetExpression:
                if (guide != null) guide.SetExpression(action.expressionIndex);
                break;

            case GuideActionType.ClearLine:
                if (guide != null) guide.ClearLine();
                break;

            case GuideActionType.EndFlow:
                if (flow != null) GuideFlowMemory.MarkFlowCompleted(flow.Id);
                pending.Clear();
                flowEnded = true;
                if (FlowCompleted != null && flow != null) FlowCompleted(flow);
                if (logEvents && flow != null) Debug.Log("[GuideFlow] ⏹ 导览结束：" + flow.Id + "（可重复事件仍会响应）");
                yield break;
        }
    }

    // ---------------------------------------------------------------- 工具

    private IEnumerator Wait(float seconds, bool skippable)
    {
        float t = 0f;
        while (t < seconds)
        {
            if (skippable && ConsumeSkip()) yield break;
            t += Time.deltaTime;
            yield return null;
        }
    }

    private bool ConsumeSkip()
    {
        bool manual = skipRequested;
        skipRequested = false;
        if (manual) return true;
        if (!allowSkip) return false;
        // 扳机：不和"主键进传送门 / 次键返回大厅"打架
        return CampusInput.NextPressed();
    }
}

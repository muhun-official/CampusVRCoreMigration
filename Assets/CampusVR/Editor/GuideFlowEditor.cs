using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 引导流程的可视化编辑面板。
/// 选中任意 GuideFlow 资产（Project 里 Create > CampusVR > 引导流程）即可在这里：
/// - 增删/上移下移事件
/// - 选触发条件（进检查点 / 定时 / 按键 / 标记 / 传送门 / 流程开始）
/// - 增删动作（说台词 / 播视频 / 走位 / 显隐物体 / 设标记 / 切立绘 / 结束）
/// 改完自动存盘（Undo 可回退），Play 即生效。
/// </summary>
[CustomEditor(typeof(GuideFlow))]
public sealed class GuideFlowEditor : Editor
{
    private static readonly string[] TriggerNames =
    {
        "流程开始", "进入检查点", "定时", "按主键", "使用传送门", "标记置位", "手动调用",
    };

    // 动作下拉：显式列出"显示名 -> 枚举值"，避免枚举出现空洞后下标错位（如已移除的 LoadScene）
    private static readonly GuideActionType[] ActionOrder =
    {
        GuideActionType.Say,
        GuideActionType.PlayVideo,
        GuideActionType.PlayVoice,
        GuideActionType.MoveGuide,
        GuideActionType.ShowObject,
        GuideActionType.HideObject,
        GuideActionType.SetFlag,
        GuideActionType.Wait,
        GuideActionType.WaitForPrimary,
        GuideActionType.SetExpression,
        GuideActionType.ClearLine,
        GuideActionType.EndFlow,
    };

    private static readonly string[] ActionNames =
    {
        "说台词", "播视频", "播语音", "导游走位", "显示物体", "隐藏物体",
        "设置标记", "等待", "等玩家按键", "切换立绘", "清空字幕", "结束流程",
    };

    private readonly Dictionary<int, bool> openEvents = new Dictionary<int, bool>();

    public override void OnInspectorGUI()
    {
        GuideFlow flow = (GuideFlow)target;
        if (flow == null) return;

        Undo.RecordObject(flow, "编辑引导流程");

        EditorGUILayout.HelpBox(
            "每个「事件」= 一个触发条件 + 一串动作。\n" +
            "同时被触发的事件会排队执行（不会两条台词打架）。\n" +
            "「只触发一次」= 跨场景记忆、导览只讲一遍；不勾 = 每次满足条件都讲，导览结束后走近检查点也还能听。\n" +
            "Play 后：玩家按扳机可跳过当前台词/视频。",
            MessageType.Info);

        flow.flowId = EditorGUILayout.TextField(new GUIContent("流程 ID", "跨场景记忆用；留空用资产名"), flow.flowId);
        flow.note = EditorGUILayout.TextArea(flow.note ?? string.Empty, GUILayout.MinHeight(34));
        flow.autoStart = EditorGUILayout.Toggle(new GUIContent("进入场景自动开始"), flow.autoStart);
        flow.startDelay = EditorGUILayout.FloatField(new GUIContent("开始延迟（秒）", "等玩家出生、资源就绪"), flow.startDelay);
        flow.library = (GuideVideoLibrary)EditorGUILayout.ObjectField(
            new GUIContent("视频库", "动作里「播视频」按 id 从这里取片段"), flow.library, typeof(GuideVideoLibrary), false);

        EditorGUILayout.Space();
        DrawValidation(flow);
        EditorGUILayout.Space();

        if (flow.events == null) flow.events = new GuideFlowEvent[0];

        for (int i = 0; i < flow.events.Length; i++)
        {
            if (flow.events[i] == null) flow.events[i] = new GuideFlowEvent();
            DrawEvent(flow, i);
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("＋ 添加事件", GUILayout.Height(26)))
        {
            Undo.RecordObject(flow, "添加事件");
            List<GuideFlowEvent> list = new List<GuideFlowEvent>(flow.events);
            list.Add(new GuideFlowEvent
            {
                title = "新事件",
                trigger = GuideTriggerType.OnCheckpoint,
                actions = new[] { new GuideFlowAction { type = GuideActionType.Say, text = "在这里写导游词。", holdSeconds = 3f } },
            });
            flow.events = list.ToArray();
            EditorUtility.SetDirty(flow);
        }

        if (GUI.changed)
        {
            EditorUtility.SetDirty(flow);
            AssetDatabase.SaveAssets();
        }
    }

    // ---------------------------------------------------------------- 事件

    private void DrawEvent(GuideFlow flow, int index)
    {
        GuideFlowEvent ev = flow.events[index];
        bool open;
        if (!openEvents.TryGetValue(index, out open)) open = true;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.BeginHorizontal();
        open = EditorGUILayout.Foldout(open, (index + 1) + ". " + (string.IsNullOrEmpty(ev.title) ? "未命名事件" : ev.title), true);
        openEvents[index] = open;

        if (GUILayout.Button("↑", GUILayout.Width(24))) MoveEvent(flow, index, -1);
        if (GUILayout.Button("↓", GUILayout.Width(24))) MoveEvent(flow, index, 1);
        if (GUILayout.Button("复制", GUILayout.Width(44))) DuplicateEvent(flow, index);
        if (GUILayout.Button("删除", GUILayout.Width(44))) RemoveEvent(flow, index);
        EditorGUILayout.EndHorizontal();

        if (open)
        {
            ev.title = EditorGUILayout.TextField("事件名", ev.title);
            ev.enabled = EditorGUILayout.Toggle("启用", ev.enabled);
            ev.once = EditorGUILayout.Toggle(new GUIContent("只触发一次", "跨场景记忆，回大厅不会重播"), ev.once);

            int trigger = EditorGUILayout.Popup("触发条件", (int)ev.trigger, TriggerNames);
            ev.trigger = (GuideTriggerType)trigger;

            switch (ev.trigger)
            {
                case GuideTriggerType.OnCheckpoint:
                    ev.checkpointId = EditorGUILayout.TextField(new GUIContent("检查点 id", "检查点组件 checkpointId 填同一个值"), ev.checkpointId);
                    DrawCheckpointHints(ev.checkpointId);
                    break;
                case GuideTriggerType.OnDelay:
                    ev.delay = EditorGUILayout.FloatField(new GUIContent("延迟（秒）", "流程开始后等多久"), ev.delay);
                    break;
                case GuideTriggerType.OnPortalUsed:
                    ev.portalScene = EditorGUILayout.TextField(new GUIContent("限定目标场景", "留空=任意传送门"), ev.portalScene);
                    break;
                case GuideTriggerType.OnFlagSet:
                    ev.flag = EditorGUILayout.TextField(new GUIContent("等待标记", "如 visit.classroom"), ev.flag);
                    break;
            }

            ev.onlyIfFlag = EditorGUILayout.TextField(new GUIContent("仅当标记已置位", "留空=不限制"), ev.onlyIfFlag);
            ev.skipIfFlag = EditorGUILayout.TextField(new GUIContent("标记已置位则跳过", "留空=不限制"), ev.skipIfFlag);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("动作（按顺序执行）", EditorStyles.boldLabel);
            DrawActions(ev);
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawActions(GuideFlowEvent ev)
    {
        if (ev.actions == null) ev.actions = new GuideFlowAction[0];

        for (int a = 0; a < ev.actions.Length; a++)
        {
            if (ev.actions[a] == null) ev.actions[a] = new GuideFlowAction();
            DrawAction(ev, a);
        }

        if (GUILayout.Button("＋ 添加动作", GUILayout.Height(22)))
        {
            List<GuideFlowAction> list = new List<GuideFlowAction>(ev.actions);
            list.Add(new GuideFlowAction { type = GuideActionType.Say, text = "继续写导游词。", holdSeconds = 3f });
            ev.actions = list.ToArray();
        }
    }

    private void DrawAction(GuideFlowEvent ev, int index)
    {
        GuideFlowAction action = ev.actions[index];
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.BeginHorizontal();
        int currentIndex = System.Array.IndexOf(ActionOrder, action.type);
        if (currentIndex < 0) currentIndex = 0;
        int picked = EditorGUILayout.Popup(currentIndex, ActionNames, GUILayout.Width(110));
        action.type = ActionOrder[picked];

        if (GUILayout.Button("↑", GUILayout.Width(22))) MoveAction(ev, index, -1);
        if (GUILayout.Button("↓", GUILayout.Width(22))) MoveAction(ev, index, 1);
        if (GUILayout.Button("✕", GUILayout.Width(24)))
        {
            List<GuideFlowAction> list = new List<GuideFlowAction>(ev.actions);
            list.RemoveAt(index);
            ev.actions = list.ToArray();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            return;
        }
        EditorGUILayout.EndHorizontal();

        switch (action.type)
        {
            case GuideActionType.Say:
                action.text = EditorGUILayout.TextArea(action.text ?? string.Empty, GUILayout.MinHeight(44));
                action.holdSeconds = EditorGUILayout.FloatField("停留（秒）", action.holdSeconds);
                break;
            case GuideActionType.PlayVideo:
                action.videoId = EditorGUILayout.TextField(new GUIContent("视频 id", "视频库里的 id，如 classroom"), action.videoId);
                DrawVideoHints(action.videoId);
                action.waitForVideo = EditorGUILayout.Toggle("等播完再继续", action.waitForVideo);
                action.loopVideo = EditorGUILayout.Toggle("循环播放", action.loopVideo);
                break;
            case GuideActionType.PlayVoice:
                action.voice = (AudioClip)EditorGUILayout.ObjectField("语音", action.voice, typeof(AudioClip), false);
                break;
            case GuideActionType.MoveGuide:
                action.stationIndex = EditorGUILayout.IntField(new GUIContent("站位下标", "导游 stations 数组下标，0 起"), action.stationIndex);
                action.targetTransform = (Transform)EditorGUILayout.ObjectField(
                    new GUIContent("目标点（可选）", "优先于站位下标"), action.targetTransform, typeof(Transform), true);
                action.waitForMove = EditorGUILayout.Toggle("等走到位", action.waitForMove);
                break;
            case GuideActionType.ShowObject:
            case GuideActionType.HideObject:
                action.targetObject = (GameObject)EditorGUILayout.ObjectField("目标物体", action.targetObject, typeof(GameObject), true);
                break;
            case GuideActionType.SetFlag:
                action.flagName = EditorGUILayout.TextField(new GUIContent("标记名", "建议用 a.b 形式，如 visit.classroom"), action.flagName);
                action.flagValue = EditorGUILayout.Toggle("置位（关掉=清除）", action.flagValue);
                break;
            case GuideActionType.Wait:
                action.waitSeconds = EditorGUILayout.FloatField("等待（秒）", action.waitSeconds);
                break;
            case GuideActionType.SetExpression:
                action.expressionIndex = EditorGUILayout.IntField("立绘下标", action.expressionIndex);
                break;
        }

        EditorGUILayout.EndVertical();
    }

    // ---------------------------------------------------------------- 小工具

    private static void MoveEvent(GuideFlow flow, int index, int delta)
    {
        int to = index + delta;
        if (to < 0 || to >= flow.events.Length) return;
        GuideFlowEvent tmp = flow.events[index];
        flow.events[index] = flow.events[to];
        flow.events[to] = tmp;
        EditorUtility.SetDirty(flow);
    }

    private static void DuplicateEvent(GuideFlow flow, int index)
    {
        List<GuideFlowEvent> list = new List<GuideFlowEvent>(flow.events);
        GuideFlowEvent copy = JsonUtility.FromJson<GuideFlowEvent>(JsonUtility.ToJson(flow.events[index]));
        copy.title = flow.events[index].title + "（副本）";
        list.Insert(index + 1, copy);
        flow.events = list.ToArray();
        EditorUtility.SetDirty(flow);
    }

    private static void RemoveEvent(GuideFlow flow, int index)
    {
        List<GuideFlowEvent> list = new List<GuideFlowEvent>(flow.events);
        list.RemoveAt(index);
        flow.events = list.ToArray();
        EditorUtility.SetDirty(flow);
    }

    private static void MoveAction(GuideFlowEvent ev, int index, int delta)
    {
        int to = index + delta;
        if (to < 0 || to >= ev.actions.Length) return;
        GuideFlowAction tmp = ev.actions[index];
        ev.actions[index] = ev.actions[to];
        ev.actions[to] = tmp;
    }

    private static void DrawCheckpointHints(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        CampusTourCheckpoint[] all = Object.FindObjectsOfType<CampusTourCheckpoint>();
        bool found = false;
        for (int i = 0; i < all.Length; i++)
        {
            if (string.Equals(all[i].checkpointId, id)) { found = true; break; }
        }
        if (!found)
            EditorGUILayout.HelpBox("当前打开的场景里没有 checkpointId = " + id + " 的检查点（还没接线？）", MessageType.Warning);
    }

    private void DrawVideoHints(string id)
    {
        GuideFlow flow = target as GuideFlow;
        GuideVideoLibrary lib = flow != null ? flow.library : null;
        if (lib == null || string.IsNullOrEmpty(id)) return;
        string reason = lib.Explain(id);
        if (reason != null)
            EditorGUILayout.HelpBox(reason, MessageType.Warning);
    }

    private static void DrawValidation(GuideFlow flow)
    {
        List<string> issues = new List<string>();
        if (flow.library == null) issues.Add("没有指定视频库：所有「播视频」动作都会失败。");
        if (flow.events == null || flow.events.Length == 0) issues.Add("流程里还没有事件。");

        if (flow.events != null)
        {
            for (int i = 0; i < flow.events.Length && issues.Count < 8; i++)
            {
                GuideFlowEvent ev = flow.events[i];
                if (ev == null || !ev.enabled) continue;
                string name = (i + 1) + "." + (string.IsNullOrEmpty(ev.title) ? "未命名" : ev.title);
                if (ev.actions == null || ev.actions.Length == 0) issues.Add(name + "：没有动作。");

                if (ev.trigger == GuideTriggerType.OnCheckpoint && string.IsNullOrEmpty(ev.checkpointId))
                    issues.Add(name + "：选了「进入检查点」但没填检查点 id。");
                if (ev.trigger == GuideTriggerType.OnFlagSet && string.IsNullOrEmpty(ev.flag))
                    issues.Add(name + "：选了「标记置位」但没填标记名。");
                if (ev.trigger == GuideTriggerType.OnDelay && ev.delay < 0f)
                    issues.Add(name + "：延迟不能为负。");

                if (ev.actions == null) continue;
                for (int a = 0; a < ev.actions.Length && issues.Count < 8; a++)
                {
                    GuideFlowAction act = ev.actions[a];
                    if (act == null) continue;
                    if (act.type == GuideActionType.Say && string.IsNullOrEmpty(act.text))
                        issues.Add(name + "：有一个「说台词」没写内容。");
                    if (act.type == GuideActionType.PlayVideo)
                    {
                        if (string.IsNullOrEmpty(act.videoId))
                            issues.Add(name + "：「播视频」没填 id。");
                        else if (flow.library != null)
                        {
                            string reason = flow.library.Explain(act.videoId);
                            if (reason != null) issues.Add(name + "：播视频会被跳过 —— " + reason);
                        }
                    }
                }
            }
        }

        if (issues.Count == 0)
        {
            EditorGUILayout.HelpBox("校验通过：没有明显问题。", MessageType.None);
        }
        else
        {
            for (int i = 0; i < issues.Count; i++) EditorGUILayout.HelpBox(issues[i], MessageType.Warning);
        }
    }
}

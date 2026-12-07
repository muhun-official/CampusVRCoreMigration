using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

/// <summary>
/// 引导流程的"一次性装配"工具（也留成菜单，方便以后重跑）。
///
/// 菜单：Tools > CampusVR > 引导流程
///   ① 重建默认流程与视频库（不覆盖已存在的手改资产）
///   ② 给导游预制体加视频屏
///   ③ 装配全部主场景（Hall / Model_Dormitory / Model_Classroom）
///   ④ 一键重建（①+②+③，首次搭环境用这个）
///   ⑤ 校验所有流程资产
/// </summary>
public static class GuideFlowSetup
{
    public const string FlowFolder = "Assets/CampusVR/GuideFlow";
    public const string VideoFolder = "Assets/CampusVR/Art/Videos";
    public const string LibraryPath = FlowFolder + "/GuideVideoLibrary.asset";
    public const string MaterialPath = "Assets/CampusVR/Art/Architecture/Materials/Campus_GuideVideo.mat";
    public const string GuidePrefabPath = "Assets/CampusVR/Prefabs/TourGuide/Guide_Presenter.prefab";

    public const string HallScenePath = "Assets/CampusVR/Scenes/Hall.unity";
    public const string DormScenePath = "Assets/CampusVR/Scenes/Model_Dormitory.unity";
    public const string ClassScenePath = "Assets/CampusVR/Scenes/Model_Classroom.unity";

    // 素材文件名 -> 视频库条目。场景没做出来的先标预留。
    private static readonly string[] VideoIds = { "classroom", "canteen", "computer_room", "basketball_court", "badminton_court" };
    private static readonly string[] VideoTitles = { "主教学楼 · 教室", "食堂", "计算机机房", "篮球场", "室内羽毛球场" };
    private static readonly bool[] VideoReserved = { false, true, true, true, true };
    private static readonly string[] VideoNotes =
    {
        "介绍主教学楼与教室，目前给 Model_Classroom 用。",
        "预留：软件里还没有食堂场景，先不启用。",
        "预留：软件里还没有机房场景，先不启用。",
        "预留：软件里还没有篮球场场景，先不启用。",
        "预留：软件里还没有羽毛球场场景，先不启用。",
    };

    // ---------------------------------------------------------------- 菜单

    [MenuItem("Tools/CampusVR/引导流程/① 重建默认流程与视频库", false, 10)]
    public static void MenuBuildAssets()
    {
        MoveVideosToArt();
        EnsureVideoMaterial();
        GuideVideoLibrary lib = BuildLibrary();
        BuildDefaultFlows(lib, false);
        AssetDatabase.SaveAssets();
        Debug.Log("[GuideFlow] 流程与视频库已就绪：" + FlowFolder);
    }

    [MenuItem("Tools/CampusVR/引导流程/② 给导游预制体加视频屏", false, 11)]
    public static void MenuUpdatePrefab()
    {
        MoveVideosToArt();
        Material mat = EnsureVideoMaterial();
        GuideVideoLibrary lib = BuildLibrary();
        UpdateGuidePrefab(lib, mat);
        AssetDatabase.SaveAssets();
        Debug.Log("[GuideFlow] 导游预制体已加视频屏");
    }

    [MenuItem("Tools/CampusVR/引导流程/③ 装配全部主场景", false, 12)]
    public static void MenuWireScenes()
    {
        WireAllScenes();
        Debug.Log("[GuideFlow] 三个主场景已装配引导流程");
    }

    [MenuItem("Tools/CampusVR/引导流程/★ 一键重建（首次搭环境）", false, 1)]
    public static void RebuildAll()
    {
        MoveVideosToArt();
        Material mat = EnsureVideoMaterial();
        GuideVideoLibrary lib = BuildLibrary();
        BuildDefaultFlows(lib, false);
        UpdateGuidePrefab(lib, mat);
        AssetDatabase.SaveAssets();
        WireAllScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[GuideFlow] 一键重建完成");
    }

    [MenuItem("Tools/CampusVR/引导流程/④ 覆盖默认流程与视频库（会丢掉手改）", false, 13)]
    public static void MenuOverwriteDefaults()
    {
        MoveVideosToArt();
        GuideVideoLibrary lib = BuildLibrary();
        BuildDefaultFlows(lib, true);
        AssetDatabase.SaveAssets();
        Debug.Log("[GuideFlow] 默认流程与视频库已覆盖");
    }

    [MenuItem("Tools/CampusVR/引导流程/⑤ 校验所有流程资产", false, 30)]
    public static void MenuValidate()    {
        string[] guids = AssetDatabase.FindAssets("t:GuideFlow", new[] { FlowFolder });
        int problems = 0;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GuideFlow flow = AssetDatabase.LoadAssetAtPath<GuideFlow>(path);
            if (flow == null) continue;
            problems += Validate(flow);
        }
        Debug.Log(problems == 0
            ? "[GuideFlow] 校验通过：" + guids.Length + " 个流程资产没有发现明显问题。"
            : "[GuideFlow] 校验发现 " + problems + " 处问题，详见 Console 警告。");
    }

    // ---------------------------------------------------------------- 资产

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(FlowFolder)) AssetDatabase.CreateFolder("Assets/CampusVR", "GuideFlow");
        if (!AssetDatabase.IsValidFolder(VideoFolder)) AssetDatabase.CreateFolder("Assets/CampusVR/Art", "Videos");
    }

    /// <summary>把用户直接丢在 Assets/Resources 里的 0-4.mp4 收进 Art/Videos（保留 GUID）。</summary>
    private static void MoveVideosToArt()
    {
        EnsureFolders();
        bool moved = false;
        for (int i = 0; i < 5; i++)
        {
            string name = i + ".mp4";
            string from = "Assets/Resources/" + name;
            string to = VideoFolder + "/" + name;
            if (!File.Exists(from)) continue;
            if (File.Exists(to)) continue;
            string error = AssetDatabase.MoveAsset(from, to);
            if (string.IsNullOrEmpty(error)) moved = true;
            else Debug.LogWarning("[GuideFlow] 移动视频失败 " + from + " -> " + to + "：" + error);
        }
        if (moved)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }

    private static Material EnsureVideoMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat != null) return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Texture");
        mat = new Material(shader);
        mat.name = "Campus_GuideVideo";
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.05f, 0.06f, 0.07f, 1f));
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.05f, 0.06f, 0.07f, 1f));
        AssetDatabase.CreateAsset(mat, MaterialPath);
        return mat;
    }

    private static GuideVideoLibrary BuildLibrary()
    {
        EnsureFolders();
        GuideVideoLibrary lib = AssetDatabase.LoadAssetAtPath<GuideVideoLibrary>(LibraryPath);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<GuideVideoLibrary>();
            AssetDatabase.CreateAsset(lib, LibraryPath);
        }

        List<GuideVideoLibrary.Entry> entries = new List<GuideVideoLibrary.Entry>();
        if (Directory.Exists(VideoFolder))
        {
            string[] files = Directory.GetFiles(VideoFolder, "*.mp4");
            System.Array.Sort(files, (a, b) => ParseNumber(a).CompareTo(ParseNumber(b)));
            foreach (string file in files)
            {
                string name = Path.GetFileNameWithoutExtension(file);
                int index;
                int.TryParse(name, out index);
                bool known = index >= 0 && index < VideoIds.Length && name == index.ToString();
                GuideVideoLibrary.Entry entry = new GuideVideoLibrary.Entry
                {
                    id = known ? VideoIds[index] : "video_" + name,
                    title = known ? VideoTitles[index] : name,
                    note = known ? VideoNotes[index] : "自动扫描到的视频：" + name,
                    reservedForLater = known && VideoReserved[index],
                    clip = AssetDatabase.LoadAssetAtPath<VideoClip>(VideoFolder + "/" + Path.GetFileName(file)),
                };
                entries.Add(entry);
            }
        }

        lib.entries = entries.ToArray();
        EditorUtility.SetDirty(lib);
        return lib;
    }

    private static int ParseNumber(string path)
    {
        int value;
        return int.TryParse(Path.GetFileNameWithoutExtension(path), out value) ? value : 999;
    }

    // ---------------------------------------------------------------- 默认流程内容

    private static GuideFlowEvent Event(string title, GuideTriggerType trigger, params GuideFlowAction[] actions)
    {
        return new GuideFlowEvent { title = title, trigger = trigger, actions = actions };
    }

    private static GuideFlowAction Say(string text, float hold)
    {
        return new GuideFlowAction { type = GuideActionType.Say, text = text, holdSeconds = hold };
    }

    private static GuideFlowAction Video(string id)
    {
        return new GuideFlowAction { type = GuideActionType.PlayVideo, videoId = id, waitForVideo = true };
    }

    private static GuideFlowAction Move(int station)
    {
        return new GuideFlowAction { type = GuideActionType.MoveGuide, stationIndex = station };
    }

    private static GuideFlowAction Flag(string name)
    {
        return new GuideFlowAction { type = GuideActionType.SetFlag, flagName = name, flagValue = true };
    }

    private static GuideFlowAction EndFlow()
    {
        return new GuideFlowAction { type = GuideActionType.EndFlow };
    }

    /// <summary>
    /// 写一个流程资产。先把字段全部填好再 CreateAsset：
    /// CreateAsset 之后的修改可能被随后的资产导入覆盖（踩过坑：events 一直是 0）。
    /// </summary>
    private static GuideFlow SaveFlow(string fileName, string flowId, string note, float startDelay,
        GuideVideoLibrary lib, GuideFlowEvent[] events, bool overwrite)
    {
        string path = FlowFolder + "/" + fileName + ".asset";
        GuideFlow flow = AssetDatabase.LoadAssetAtPath<GuideFlow>(path);
        if (flow != null && !overwrite) return flow;

        bool created = flow == null;
        if (created) flow = ScriptableObject.CreateInstance<GuideFlow>();

        flow.flowId = flowId;
        flow.note = note;
        flow.autoStart = true;
        flow.startDelay = startDelay;
        flow.library = lib;
        flow.events = events;

        if (created) AssetDatabase.CreateAsset(flow, path);
        else EditorUtility.SetDirty(flow);

        return flow;
    }

    private static void BuildDefaultFlows(GuideVideoLibrary lib, bool overwrite)
    {
        EnsureFolders();

        // ---------------- 大厅
        GuideFlowEvent welcome = Event("开场自我介绍", GuideTriggerType.OnFlowStart,
            Say("同学你好，我是今天的校园引导员。这次由我带你逛一圈校园，路上我会边走边讲。", 3.5f),
            Move(0),
            Flag("hall.started"));

        GuideFlowEvent overview = CheckpointEvent("welcome", "大厅总览",
            "这里是大厅：左手边是宿舍展区，右前方是教室展区，中间那面墙是校园照片墙。", 4f);

        GuideFlowEvent dorm = CheckpointEvent("dorm", "宿舍展区提示",
            "这边是宿舍展区。踏上蓝色传送门、按 A 键（桌面按 M），我们进去看看宿舍内部。", 3.5f);

        GuideFlowEvent classroom = CheckpointEvent("class", "教室展区提示",
            "这里通向主教学楼。按 A 键进去，我会给你放一段教室的介绍视频。", 3.5f);

        GuideFlowEvent gallery = CheckpointEvent("gallery", "照片墙提示",
            "这是校园照片墙。走进球内按 A 键锁定视角，再用扳机一张张翻看。", 4f);

        GuideFlowEvent closing = Event("教室参观后的收尾", GuideTriggerType.OnFlagSet,
            Say("刚才的教室介绍看完了。校园里还有食堂、计算机机房和运动场，等这些场景做好，我再带你去看。", 4.5f),
            Flag("hall.intro.done"),
            EndFlow());
        closing.flag = "visit.classroom";

        SaveFlow("Hall_Flow", "hall",
            "大厅开篇引导：自我介绍 → 大厅总览 → 宿舍/教室展区 → 照片墙 → 教室参观后的收尾。",
            1.2f, lib, new[] { welcome, overview, dorm, classroom, gallery, closing }, overwrite);

        // ---------------- 宿舍建模场景
        // 原来的三个检查点讲解全部迁到这里（可重复触发），流程不再另外写开场词，避免一句话两个来源。
        GuideFlowEvent dormCp1 = CheckpointEvent("dorm_1", "宿舍检查点 1（入口）",
            "欢迎来到学生宿舍建模展区。这里展示了宿舍内的床位、书桌与储物空间布局。", 3.5f);
        GuideFlowEvent dormCp2 = CheckpointEvent("dorm_2", "宿舍检查点 2（细节）",
            "请绕行查看模型细节，感受宿舍空间尺度。", 3f);
        GuideFlowEvent dormCp3 = CheckpointEvent("dorm_3", "宿舍检查点 3（出口）",
            "参观完毕，踏上北侧传送门或按 R 返回大厅。", 4f);

        GuideFlowEvent dormReturn = Event("返回提示", GuideTriggerType.OnDelay,
            Say("看完后按 B 键（桌面按 R），或者走到北侧传送门按 A，就能回到大厅。", 4f),
            Flag("visit.dormitory"),
            EndFlow());
        dormReturn.delay = 6f;

        SaveFlow("Dormitory_Flow", "dormitory",
            "宿舍展区引导：三个检查点讲解（可重复）+ 返回提示（该场景暂无可用视频，视频库里 1-4 号为预留）。",
            1.5f, lib, new[] { dormCp1, dormCp2, dormCp3, dormReturn }, overwrite);

        // ---------------- 教室建模场景（当前唯一启用视频的场景）
        GuideFlowEvent classCp1 = CheckpointEvent("class_1", "教室检查点 1（入口）",
            "欢迎来到教室建模展区。这里展示了讲台、课桌椅与黑板的典型布局。", 3.5f);
        GuideFlowEvent classCp2 = CheckpointEvent("class_2", "教室检查点 2（采光）",
            "注意教室的整体朝向与采光设计。", 3f);
        GuideFlowEvent classCp3 = CheckpointEvent("class_3", "教室检查点 3（出口）",
            "参观完毕，踏上北侧传送门或按 R 返回大厅。", 4f);

        GuideFlowEvent classVideo = Event("教室视频讲解", GuideTriggerType.OnDelay,
            Say("我先放一段介绍，你跟着看就行。", 1.5f),
            Video("classroom"),
            Say("视频看完了。你可以走近看看课桌、讲台和黑板。", 3.5f),
            Flag("visit.classroom"),
            EndFlow());
        classVideo.delay = 3.5f;

        // 视频没看完就按 B 回大厅的情况：离开前也把"参观过教室"记上，
        // 否则大厅那边等不到标记，收尾事件会一直挂着。
        GuideFlowEvent classEarlyReturn = Event("提前返回也记一次", GuideTriggerType.OnPortalUsed,
            Flag("visit.classroom"),
            EndFlow());
        classEarlyReturn.portalScene = "Hall";

        SaveFlow("Classroom_Flow", "classroom",
            "教室引导：三个检查点讲解（可重复）+ 播放视频库 classroom（0.mp4，主教学楼/教室）。",
            1.5f, lib, new[] { classCp1, classCp2, classCp3, classVideo, classEarlyReturn }, overwrite);
    }

    /// <summary>构造一个"进检查点就说一句"的可重复事件（原检查点讲解迁移到这里）。</summary>
    private static GuideFlowEvent CheckpointEvent(string checkpointId, string title, string line, float hold)
    {
        GuideFlowEvent ev = Event(title, GuideTriggerType.OnCheckpoint, Say(line, hold));
        ev.checkpointId = checkpointId;
        ev.once = false; // 不勾"只触发一次"：导览结束后自由漫游再走近还能听
        return ev;
    }

    // ---------------------------------------------------------------- 预制体

    private static void UpdateGuidePrefab(GuideVideoLibrary lib, Material mat)
    {
        if (!File.Exists(GuidePrefabPath))
        {
            Debug.LogError("[GuideFlow] 找不到导游预制体：" + GuidePrefabPath);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(GuidePrefabPath);
        try
        {
            CampusTourGuide guide = root.GetComponent<CampusTourGuide>();
            if (guide == null)
            {
                Debug.LogError("[GuideFlow] 导游预制体根物体上没有 CampusTourGuide");
                return;
            }

            GuideVideoPresenter presenter = root.GetComponent<GuideVideoPresenter>();
            if (presenter == null) presenter = root.AddComponent<GuideVideoPresenter>();

            presenter.guide = guide;
            presenter.portrait = guide.portrait;
            presenter.library = lib;
            presenter.screenHeight = 1.5f;
            presenter.screenOffset = new Vector3(0.95f, 1.15f, 0f);

            Transform screen = root.transform.Find("GuideVideoScreen");
            if (screen == null)
            {
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "GuideVideoScreen";
                Collider collider = quad.GetComponent<Collider>();
                if (collider != null) Object.DestroyImmediate(collider);
                quad.transform.SetParent(root.transform, false);
                screen = quad.transform;
            }
            screen.localPosition = presenter.screenOffset;
            screen.localRotation = Quaternion.identity;
            screen.localScale = new Vector3(presenter.screenHeight * 9f / 16f, presenter.screenHeight, 1f);

            MeshRenderer renderer = screen.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = mat;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            presenter.screen = screen;

            PrefabUtility.SaveAsPrefabAsset(root, GuidePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ---------------------------------------------------------------- 场景装配

    public static void WireAllScenes()
    {
        EditorSceneManager.SaveOpenScenes();
        WireScene(HallScenePath, "Hall_Flow", true);
        WireScene(DormScenePath, "Dormitory_Flow", false);
        WireScene(ClassScenePath, "Classroom_Flow", false);
        EditorSceneManager.OpenScene(HallScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
    }

    private static void WireScene(string scenePath, string flowAssetName, bool hall)
    {
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        CampusTourGuide guide = Object.FindObjectOfType<CampusTourGuide>();
        if (guide == null)
        {
            Debug.LogError("[GuideFlow] " + scenePath + " 里找不到 CampusTourGuide，跳过");
            return;
        }

        GuideVideoPresenter presenter = guide.GetComponent<GuideVideoPresenter>();
        if (presenter == null) presenter = guide.gameObject.AddComponent<GuideVideoPresenter>();
        presenter.guide = guide;
        presenter.portrait = guide.portrait;

        // 大厅：导游跟着玩家走；建模场景保持"站在站位讲解"
        CampusGuideFollower follower = guide.GetComponent<CampusGuideFollower>();
        if (hall)
        {
            if (follower == null) follower = guide.gameObject.AddComponent<CampusGuideFollower>();
            follower.guide = guide;
            follower.pauseWhileFlowBusy = true;
            EditorUtility.SetDirty(follower);
        }
        else if (follower != null)
        {
            Object.DestroyImmediate(follower, true);
        }

        GuideFlow flow = AssetDatabase.LoadAssetAtPath<GuideFlow>(FlowFolder + "/" + flowAssetName + ".asset");
        GuideVideoLibrary lib = AssetDatabase.LoadAssetAtPath<GuideVideoLibrary>(LibraryPath);
        if (flow != null && flow.library == null) flow.library = lib;
        presenter.library = lib;

        // 检查点只当触发区：这里统一写好 id，台词/动作都在流程资产里
        CampusTourCheckpoint[] checkpoints = Object.FindObjectsOfType<CampusTourCheckpoint>();
        foreach (CampusTourCheckpoint cp in checkpoints)
        {
            string name = cp.gameObject.name;
            if (hall)
            {
                if (name.Contains("Welcome")) cp.checkpointId = "welcome";
                else if (name.Contains("Dorm")) cp.checkpointId = "dorm";
                else if (name.Contains("Class")) cp.checkpointId = "class";
                else if (name.Contains("Gallery")) cp.checkpointId = "gallery";
            }
            else
            {
                // Checkpoint_1 / _2 / _3 -> dorm_1 / class_1 ...
                string prefix = scenePath.Contains("Dormitory") ? "dorm" : "class";
                int cut = name.LastIndexOf('_');
                string suffix = cut >= 0 ? name.Substring(cut + 1) : name;
                cp.checkpointId = prefix + "_" + suffix;
            }
            EditorUtility.SetDirty(cp);
        }

        // 流程导演
        GameObject root = FindRoot(scene, "引导流程");
        if (root == null)
        {
            root = new GameObject("引导流程");
            SceneManager.MoveGameObjectToScene(root, scene);
        }

        Transform child = root.transform.Find("GuideFlow");
        GameObject directorGo = child != null ? child.gameObject : null;
        if (directorGo == null)
        {
            directorGo = new GameObject("GuideFlow");
            directorGo.transform.SetParent(root.transform, false);
        }

        GuideFlowDirector director = directorGo.GetComponent<GuideFlowDirector>();
        if (director == null) director = directorGo.AddComponent<GuideFlowDirector>();
        director.flow = flow;
        director.guide = guide;
        director.video = presenter;
        director.autoStart = true;

        EditorUtility.SetDirty(guide);
        EditorUtility.SetDirty(presenter);
        EditorUtility.SetDirty(director);
        EditorUtility.SetDirty(directorGo);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[GuideFlow] 已装配 " + scenePath + "（流程：" + flowAssetName + "）");
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name == name) return roots[i];
        }
        return null;
    }

    // ---------------------------------------------------------------- 校验

    private static int Validate(GuideFlow flow)
    {
        int problems = 0;
        if (flow.events == null || flow.events.Length == 0)
        {
            Debug.LogWarning("[GuideFlow] " + flow.name + "：没有事件", flow);
            return 1;
        }

        for (int i = 0; i < flow.events.Length; i++)
        {
            GuideFlowEvent ev = flow.events[i];
            if (ev == null || !ev.enabled) continue;
            string name = flow.name + " / " + (i + 1) + "." + ev.title;

            if (ev.actions == null || ev.actions.Length == 0)
            {
                Debug.LogWarning("[GuideFlow] " + name + "：没有动作", flow);
                problems++;
            }

            if (ev.trigger == GuideTriggerType.OnCheckpoint && string.IsNullOrEmpty(ev.checkpointId))
            {
                Debug.LogWarning("[GuideFlow] " + name + "：检查点 id 为空", flow);
                problems++;
            }

            if (ev.actions == null) continue;
            for (int a = 0; a < ev.actions.Length; a++)
            {
                GuideFlowAction act = ev.actions[a];
                if (act == null) continue;
                if (act.type == GuideActionType.Say && string.IsNullOrEmpty(act.text))
                {
                    Debug.LogWarning("[GuideFlow] " + name + "：空台词", flow);
                    problems++;
                }
                if (act.type == GuideActionType.PlayVideo)
                {
                    if (flow.library == null)
                    {
                        Debug.LogWarning("[GuideFlow] " + name + "：没有视频库", flow);
                        problems++;
                    }
                    else
                    {
                        string reason = flow.library.Explain(act.videoId);
                        if (reason != null)
                        {
                            Debug.LogWarning("[GuideFlow] " + name + "：" + reason, flow);
                            problems++;
                        }
                    }
                }
            }
        }
        return problems;
    }
}

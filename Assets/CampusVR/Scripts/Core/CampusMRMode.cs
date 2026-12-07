using System;
using System.Collections.Generic;
using UnityEngine;

#if ENABLE_PICO_XR_SDK || ENABLE_PICO_OPENXR_SDK
using ByteDance.PICO.XR;
#endif

/// <summary>
/// MR（视频透视）开关 + "把 3D 校园沙盘放到真实桌面上"。
///
/// **一句话**：按一下，房间消失、真实的房间通过摄像头透出来，校园沙盘缩小后摆在你面前的桌面上；
/// 再按一下，恢复成原来的 VR 大厅。
///
/// **按什么键**
/// - PICO 手柄：菜单键（menu / ≡）
/// - 键盘：`M`（电脑上验收用）
/// - 也可以在代码里直接调 <see cref="Toggle"/> / <see cref="EnterMR"/> / <see cref="ExitMR"/>（以后接 UI 按钮）
///
/// **进 MR 时做了四件事**（每一件都会在退出时原样还原）
/// 1. 打开透视：<c>PXR_Manager.EnableVideoSeeThrough = true</c>，同时把相机的
///    Clear Flags 改成 SolidColor、背景色 alpha 改成 0 —— 这是 PICO 官方要求的透视前置条件，
///    少一步就只会看到"黑底"而不是摄像头画面；
/// 2. 隐藏虚拟房间：把 <see cref="hideRoots"/> 里的场景根节点（默认「地面」「墙体」「标牌」）里
///    所有 **Renderer 关掉、碰撞体保留**。不关渲染的话，虚拟地板会画在真实地板**上面**
///    （透视没有深度遮挡，近处的虚拟物永远盖住真实世界）；而保留碰撞体，
///    玩家才站得住、也走不出追踪区；
///    另外 <see cref="mrHideObjects"/> 里的物件（默认导游的讲解视频屏）也一起藏掉渲染，
///    但保留逻辑——在真实房间里那块白板正好挡在沙盘正前方；
/// 3. 摆沙盘：把地图台整体缩到 <see cref="mapScale"/>、平移到面前 <see cref="distanceFromViewer"/> 米、
///    并转向玩家；默认藏掉 0.76 m 高的展台底座，让**盘面本身**正好贴在
///    <see cref="tableHeight"/> 高度（默认 0.74 m，标准桌高）上；
/// 4. 换光照：天空盒被 SolidColor 关掉了，环境光只剩黑色会把沙盘打成一片黑，
///    所以临时把环境光切成 Flat 灰光（<see cref="ambientLight"/>），退出时还原；
/// 5. 锁移动：MR 里瞬移/转向关掉（<see cref="lockLocomotion"/>）——
///    你已经站在真实桌子前面，瞬移走开只会让沙盘留在原地对不上桌子。
///
/// **为什么沙盘要缩小**：VR 里那张沙盘是 1.22 × 0.95 m 的"展台"，直接搬到桌面上会有一半悬在桌外。
/// 缩到 0.6 左右正好是一张桌子的中心摆件尺寸，手柄射线照旧能指（碰撞体一起缩放）。
///
/// **编辑器里是什么效果**：没有摄像头画面，所以是"黑板 + 沙盘摆桌面高度"的近似预览——
/// 位置、缩放、朝向都能先调好，透视本身必须打包到真机验证（编辑器内调透视原生接口会抛异常，
/// 这里已捕获并只提示一次，不会中断 Play）。
/// </summary>
[DisallowMultipleComponent]
public sealed class CampusMRMode : MonoBehaviour
{
    [Header("开关")]
    [Tooltip("场景启动时就进入 MR 模式")]
    public bool startInMR = false;
    [Tooltip("键盘 M 切换（电脑上验收用）")]
    public bool keyboardToggle = true;
    [Tooltip("手柄菜单键切换")]
    public bool controllerMenuToggle = true;
    [Tooltip("暂停/失焦时自动退出 MR（PICO 官方要求：应用恢复后必须重新打开透视）")]
    public bool exitOnPause = true;

    [Header("透视")]
    [Tooltip("调用 SDK 打开视频透视；关掉则只做视觉模拟（编辑器里调试用）")]
    public bool enableSeeThrough = true;

    [Header("MR 里要隐藏的虚拟房间（场景根节点名）")]
    [Tooltip("按名字找场景根节点，把里面所有 Renderer 关掉。只关渲染、保留碰撞体——" +
             "否则地板一消失玩家就会掉下去，墙也会被穿过去")]
    public string[] hideRoots = { "地面", "墙体", "标牌" };

    [Header("沙盘摆到桌面上")]
    [Tooltip("MR 里是否把地图台搬到面前（关掉则留在 VR 原位，只切透视）")]
    public bool moveMapToTable = true;
    [Tooltip("桌面高度（米）。地图台的底面会正好落在这个高度上")]
    public float tableHeight = 0.74f;
    [Tooltip("沙盘中心离玩家多远（米，水平方向）")]
    public float distanceFromViewer = 1.15f;
    [Tooltip("额外的高度微调（米）。桌面量出来偏高/偏低时改这个")]
    public float heightOffset = 0f;
    [Tooltip("沙盘缩放（1 = VR 原大；0.55 左右正好是一张桌子的摆件）")]
    [Range(0.2f, 1.5f)] public float mapScale = 0.55f;
    [Tooltip("MR 里藏掉展台底座（默认藏），让盘面直接贴在桌面上；" +
             "关掉则整个展台连底座一起摆在桌上，盘面会高出桌面约 0.4 m")]
    public bool hidePedestal = true;

    [Header("MR 里额外藏掉的物件（按名字，场景内深层查找）")]
    [Tooltip("按名字把 Renderer 关掉、逻辑保留。默认藏导游的讲解视频屏——" +
             "在真实房间里它就是一块悬空的白板，正好挡在沙盘前面")]
    public string[] mrHideObjects = { "GuideVideoScreen" };

    [Header("MR 里锁住移动")]
    [Tooltip("关掉瞬移/转向。你已经站在真实桌子前面，跑开只会让沙盘留在原地对不上桌")]
    public bool lockLocomotion = true;

    [Header("MR 里替换的环境光")]
    [Tooltip("天空盒被关掉后用来照亮虚拟物体的平光颜色")]
    public Color ambientLight = new Color(0.72f, 0.72f, 0.72f);

    // ------------------------------------------------------------------ 状态

    /// <summary>当前是否处于 MR 模式（供 UI/调试面板读）。</summary>
    public bool IsOn { get { return active; } }

    /// <summary>场景里是否有 MR 模式开着（供 HUD 显示）。</summary>
    public static bool AnyActive { get; private set; }

    private bool active;
    private bool snapshotValid;
    private bool seeThroughWarned;

    private CampusMapTable mapTable;
    private Transform mapRoot;

    private Vector3 mapOriginPos;
    private Quaternion mapOriginRot;
    private Vector3 mapOriginScale;

    private Camera cam;
    private CameraClearFlags camOriginFlags;
    private Color camOriginBackground;

    private UnityEngine.Rendering.AmbientMode ambientOriginMode;
    private Color ambientOriginColor;

    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private readonly List<bool> hiddenRendererStates = new List<bool>();

    private GameObject pedestal;
    private bool pedestalOriginActive;

    private GameObject mapSign;
    private bool mapSignOriginActive;

    /// <summary>盘面底面相对地图根节点的本地 y。摆到桌面时要减掉它，否则盘面会被底座抬到胸口。</summary>
    private float plateLocalY;
    private bool plateMeasured;

    private CampusLocomotion locomotion;
    private bool locomotionOriginEnabled;

    // ------------------------------------------------------------------ 生命周期

    private void Awake()
    {
        ResolveRefs();
    }

    /// <summary>
    /// 找引用。**每次进 MR 前都会再调一次**：
    /// 地图台、瞬移组件、玩家相机都是运行时才出现的（rig 由 CampusVRCoreBootstrap 装载），
    /// 只靠 Awake 一次会在"组件比 rig 先醒"或编辑器里直接点开关时拿到 null。
    /// </summary>
    private void ResolveRefs()
    {
        if (mapTable == null) mapTable = FindObjectOfType<CampusMapTable>();
        if (mapTable != null)
        {
            mapRoot = mapTable.transform;
            // 地图台的子物体局部 y 从 0 起（底座贴地）
            if (pedestal == null) pedestal = FindDeepChild(mapRoot, "Pedestal");
            if (mapSign == null) mapSign = FindDeepChild(mapRoot, "MapSign");
        }
        else
        {
            Debug.LogWarning("[CampusMR] 场景里没有 CampusMapTable，MR 模式只会切透视/隐藏房间，不会摆沙盘。", this);
        }

        if (cam == null) cam = ResolveCamera();
    }

    /// <summary>
    /// 量出盘面底面相对地图根节点的本地高度。
    /// 地图台的层次是「底座(Pedestal，约 0.76 m 高) → 盘面(MapPlate)」，
    /// 想让盘面**贴在**桌面上，就必须把这段底座高度减掉，不然盘面会被抬到胸口高度。
    /// </summary>
    private void MeasurePlate()
    {
        if (plateMeasured || mapRoot == null || mapTable == null || mapTable.rotateRoot == null) return;

        Renderer[] renderers = mapTable.rotateRoot.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            if (renderers[i] != null) bounds.Encapsulate(renderers[i].bounds);
        }

        Vector3 local = mapRoot.InverseTransformPoint(bounds.min);
        plateLocalY = local.y;
        plateMeasured = true;
    }

    private void Start()
    {
        if (startInMR) EnterMR();
    }

    private void Update()
    {
        if (!ToggleRequested()) return;
        Toggle();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && exitOnPause && active) ExitMR();
    }

    /// <summary>退出 MR 必须把透视关掉：<see cref="PXR_Manager.EnableVideoSeeThrough"/> 是静态状态，
    /// 不还原会让下一个场景（宿舍/教室/全景）也变成"黑底透视"，那三个场景是没有透视背景的板子。</summary>
    private void OnDisable()
    {
        if (active) ExitMR();
        AnyActive = false;
    }

    private void OnDestroy()
    {
        if (active) ExitMR();
        AnyActive = false;
    }

    // ------------------------------------------------------------------ 对外

    public void Toggle()
    {
        if (active) ExitMR();
        else EnterMR();
    }

    public void EnterMR()
    {
        if (active) return;
        ResolveRefs();
        CaptureSnapshot();

        ApplyRoomHidden(true);
        ApplyCamera(true);
        ApplyMapPlacement(true);
        ApplyLocomotionLock(true);
        ApplySeeThrough(true);

        active = true;
        AnyActive = true;
        Debug.Log("[CampusMR] 进入 MR：透视开、虚拟房间已隐藏、沙盘落在 " + tableHeight.ToString("F2") + " m 桌面上。");
    }

    public void ExitMR()
    {
        if (!active) return;
        active = false;
        AnyActive = false;

        ApplySeeThrough(false);
        ApplyLocomotionLock(false);
        RestoreMapPlacement();
        RestoreCamera();
        ApplyRoomHidden(false);

        Debug.Log("[CampusMR] 退出 MR：恢复 VR 大厅。");
    }

    // ------------------------------------------------------------------ 输入

    private bool ToggleRequested()
    {
        bool pressed = false;
        if (controllerMenuToggle) pressed |= CampusInput.MenuPressed();
        if (keyboardToggle) pressed |= CampusInput.MrToggleKeyPressed();
        return pressed;
    }

    // ------------------------------------------------------------------ 透视

    private void ApplySeeThrough(bool on)
    {
        if (!enableSeeThrough) return;

#if ENABLE_PICO_XR_SDK || ENABLE_PICO_OPENXR_SDK
        try
        {
            PXR_Manager.EnableVideoSeeThrough = on;
        }
        catch (Exception e)
        {
            // 编辑器里没有 PICO 运行时（或在没有 Live Preview 的机器上），原生入口不存在会抛异常。
            // 这不是错误配置，Play 模式照样能看"黑板 + 桌面沙盘"的近似效果。
            if (!seeThroughWarned)
            {
                seeThroughWarned = true;
                Debug.LogWarning("[CampusMR] 透视原生接口不可用（" + e.GetType().Name +
                                 "）。编辑器内属正常，请打包到 PICO 真机验证透视。", this);
            }
        }
#else
        if (!seeThroughWarned)
        {
            seeThroughWarned = true;
            Debug.LogWarning("[CampusMR] 当前平台未定义 ENABLE_PICO_XR_SDK，只做视觉模拟（无透视）。", this);
        }
#endif
    }

    // ------------------------------------------------------------------ 隐藏房间

    /// <summary>
    /// 隐藏/恢复虚拟房间。
    /// **只关 Renderer，不关 GameObject**：地面/墙体的碰撞体必须留着，
    /// 否则玩家会直接掉出场景（地板碰撞没了），也会穿墙走出追踪区。
    /// </summary>
    private void ApplyRoomHidden(bool hide)
    {
        if (hide)
        {
            hiddenRenderers.Clear();
            hiddenRendererStates.Clear();

            GameObject[] roots = gameObject.scene.GetRootGameObjects();

            // 1) 房间根节点：整棵树的渲染关掉（碰撞体保留）
            if (hideRoots != null)
            {
                for (int i = 0; i < roots.Length; i++)
                {
                    GameObject go = roots[i];
                    if (go == null || go == gameObject) continue;
                    if (!NameListed(hideRoots, go.name)) continue;
                    HideRenderersOf(go);
                }
            }

            // 2) 额外点名的物件（深层查找，比如导游的视频屏）
            if (mrHideObjects != null && mrHideObjects.Length > 0)
            {
                for (int i = 0; i < roots.Length; i++)
                {
                    if (roots[i] == null) continue;
                    Transform[] all = roots[i].GetComponentsInChildren<Transform>(true);
                    for (int t = 0; t < all.Length; t++)
                    {
                        if (all[t] == null) continue;
                        if (!NameListed(mrHideObjects, all[t].name)) continue;
                        HideRenderersOf(all[t].gameObject);
                    }
                }
            }

            if (hidePedestal)
            {
                // 底座 + 挂在上面的名牌一起藏：留着的话它们会插进真实桌面里
                if (pedestal != null)
                {
                    pedestalOriginActive = pedestal.activeSelf;
                    pedestal.SetActive(false);
                }
                if (mapSign != null)
                {
                    mapSignOriginActive = mapSign.activeSelf;
                    mapSign.SetActive(false);
                }
            }
        }
        else
        {
            for (int i = 0; i < hiddenRenderers.Count; i++)
            {
                // 切场景时这些对象可能已经被销毁，判空是必须的
                if (hiddenRenderers[i] != null) hiddenRenderers[i].enabled = hiddenRendererStates[i];
            }
            hiddenRenderers.Clear();
            hiddenRendererStates.Clear();

            if (hidePedestal)
            {
                if (pedestal != null) pedestal.SetActive(pedestalOriginActive);
                if (mapSign != null) mapSign.SetActive(mapSignOriginActive);
            }
        }
    }

    private void HideRenderersOf(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int r = 0; r < renderers.Length; r++)
        {
            Renderer item = renderers[r];
            if (item == null) continue;
            hiddenRenderers.Add(item);
            hiddenRendererStates.Add(item.enabled);
            item.enabled = false;
        }
    }

    private static bool NameListed(string[] names, string name)
    {
        if (names == null) return false;
        for (int i = 0; i < names.Length; i++)
        {
            if (!string.IsNullOrEmpty(names[i]) && names[i] == name) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ 相机 / 光照

    private void CaptureSnapshot()
    {
        if (snapshotValid) return;

        if (mapRoot != null)
        {
            mapOriginPos = mapRoot.position;
            mapOriginRot = mapRoot.rotation;
            mapOriginScale = mapRoot.localScale;
        }

        cam = ResolveCamera();
        if (cam != null)
        {
            camOriginFlags = cam.clearFlags;
            camOriginBackground = cam.backgroundColor;
        }

        ambientOriginMode = RenderSettings.ambientMode;
        ambientOriginColor = RenderSettings.ambientLight;

        snapshotValid = true;
    }

    private void ApplyCamera(bool on)
    {
        if (cam == null) cam = ResolveCamera();
        if (cam == null) return;

        if (on)
        {
            // PICO 透视的硬性前置条件：清屏方式必须是纯色，且背景色 alpha = 0
            cam.clearFlags = CameraClearFlags.SolidColor;
#if UNITY_EDITOR
            // 编辑器没有摄像头画面，用近黑底当"虚拟 MR 底板"，避免透明黑导致的奇怪观感
            cam.backgroundColor = new Color(0.02f, 0.02f, 0.03f, 1f);
#else
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
#endif
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambientLight;
        }
        else
        {
            cam.clearFlags = camOriginFlags;
            cam.backgroundColor = camOriginBackground;
            RenderSettings.ambientMode = ambientOriginMode;
            RenderSettings.ambientLight = ambientOriginColor;
        }
    }

    private void RestoreCamera()
    {
        if (cam == null) return;
        cam.clearFlags = camOriginFlags;
        cam.backgroundColor = camOriginBackground;
        RenderSettings.ambientMode = ambientOriginMode;
        RenderSettings.ambientLight = ambientOriginColor;
    }

    // ------------------------------------------------------------------ 锁移动

    /// <summary>
    /// MR 里把瞬移/转向关掉：玩家已经站在真实桌子前面，
    /// 一旦瞬移走开，沙盘就留在原地对不上桌子了，还不如让他转头看。
    /// 组件由 <see cref="CampusVRCoreBootstrap"/> 在装载 rig 后挂上，所以这里必须懒找。
    /// </summary>
    private void ApplyLocomotionLock(bool on)
    {
        if (!lockLocomotion) return;

        if (locomotion == null) locomotion = FindObjectOfType<CampusLocomotion>();
        if (locomotion == null) return;

        if (on)
        {
            locomotionOriginEnabled = locomotion.IsEnabled;
            locomotion.SetLocomotionEnabled(false);
        }
        else
        {
            locomotion.SetLocomotionEnabled(locomotionOriginEnabled);
        }
    }

    // ------------------------------------------------------------------ 摆沙盘

    private void ApplyMapPlacement(bool on)
    {
        if (!moveMapToTable || mapRoot == null) return;
        if (!on) return;

        Transform viewer = CampusVRCoreBootstrap.Viewer;
        if (viewer == null && cam != null) viewer = cam.transform;
        if (viewer == null) return;

        Vector3 forward = viewer.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = new Vector3(0f, 0f, 1f);
        forward.Normalize();

        Vector3 target = viewer.position + forward * distanceFromViewer;

        MeasurePlate();
        float y = tableHeight + heightOffset;
        // 藏掉底座时，把「底座到盘面」这段本地高度减掉，盘面正好落在桌面上
        if (hidePedestal && plateMeasured) y -= plateLocalY * mapScale;
        target.y = y;

        mapRoot.position = target;
        // 沙盘的"正面"朝本地 -Z（名牌 MapSign 挂在 -Z 侧），所以根节点的 +Z 应与玩家视线同向
        mapRoot.rotation = Quaternion.Euler(0f, viewer.eulerAngles.y, 0f);
        mapRoot.localScale = mapOriginScale * mapScale;
    }

    private void RestoreMapPlacement()
    {
        if (!moveMapToTable || mapRoot == null) return;
        mapRoot.position = mapOriginPos;
        mapRoot.rotation = mapOriginRot;
        mapRoot.localScale = mapOriginScale;
    }

    // ------------------------------------------------------------------ 工具

    private static Camera ResolveCamera()
    {
        Transform viewer = CampusVRCoreBootstrap.Viewer;
        if (viewer != null)
        {
            Camera c = viewer.GetComponent<Camera>();
            if (c != null) return c;
        }
        return Camera.main;
    }

    private static GameObject FindDeepChild(Transform root, string name)
    {
        if (root == null) return null;
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name == name) return all[i].gameObject;
        }
        return null;
    }
}

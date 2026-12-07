using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 校园导览应用的精简运行时引导器（旧版"纯代码拼场景"已整体移除，场景改为真实预制件/素材组装）。
/// 职责只剩三件：
/// 1) 场景加载后若缺 XR Origin，从 Resources/CampusCore 装载官方 VR Core 预制体；
/// 2) 按 spawn 点名（默认 PlayerSpawn）把玩家放到当前场景的入口；
/// 3) 装载 XR Interaction Simulator（含桌面键盘兜底移动 CampusDesktopFallback）。
/// 跨场景入口统一由场景内的 CampusTourPortal 调用 EnterModel / ReturnToHall 完成。
/// </summary>
public static class CampusVRCoreBootstrap
{
    private const string HallScene = "Hall";
    private const string RigResource = "Core/Complete XR Origin Set Up Variant";
    private const string SimulatorResource = "Core/XR Interaction Simulator";
    private const string DefaultSpawn = "PlayerSpawn";

    private static string pendingSpawn = DefaultSpawn;
    private static string hallReturnSpawn = DefaultSpawn;
    private static Transform viewer;

    /// <summary>当前玩家视角（XR 相机或桌面相机），供触发类脚本使用。</summary>
    public static Transform Viewer => viewer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CampusSceneRouter.ResetAfterLoad();
        EnsureRigAndSimulator();
        ApplyCjkFontFallback(scene);
    }

    /// <summary>
    /// 中文字幕保险（PICO/Android 真机必需）：
    /// 独立机上没有任何可用的系统中文字体族，<c>Font.CreateDynamicFontFromOSFont</c> 在 Android 上
    /// 拿不到字形（旧实现在这里会整体失效）。所以兜底必须来自"随包字体资产"——
    /// 即 TMP 默认字体 <c>Assets/CampusVR/Fonts/AlibabaPuHuiTi SDF</c>（动态图集 + 多图集，含 CJK）。
    /// 这里只给"没有显式指定字体"的 TMP 文本补上默认字体，绝不覆盖美术指定的字体。
    /// 注：本项目已无 legacy TextMesh 组件（全项目 0 个），故不再处理 TextMesh。
    /// </summary>
    private static void ApplyCjkFontFallback(Scene scene)
    {
        TMP_FontAsset defaultFont = TMP_Settings.defaultFontAsset;
        if (defaultFont == null) return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (TMP_Text label in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (label != null && label.font == null) label.font = defaultFont;
            }
        }
    }

    /// <summary>从大厅/任一场景进入建模场景；hallSpawn 记录回来时在大厅应落脚的出生点名。</summary>
    public static void EnterModel(string sceneName, string hallSpawn)
    {
        hallReturnSpawn = string.IsNullOrEmpty(hallSpawn) ? DefaultSpawn : hallSpawn;
        pendingSpawn = DefaultSpawn;
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }

    /// <summary>返回大厅，落在进入前记录的大厅出生点。</summary>
    public static void ReturnToHall()
    {
        pendingSpawn = hallReturnSpawn;
        SceneManager.LoadScene(HallScene, LoadSceneMode.Single);
    }

    /// <summary>
    /// 直接切到某个场景并落在指定出生点（地图选楼用）。
    /// 与 <see cref="EnterModel"/> 的区别：这里不"记住回大厅落点"，目标场景说什么就是什么，
    /// 所以既能用来进大厅（落在地图台前），也能用来进任意展区（落在它自己的 PlayerSpawn）。
    /// </summary>
    public static void EnterSceneAt(string sceneName, string spawn)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogWarning("[CampusVR] EnterSceneAt 缺少场景名。");
            return;
        }
        pendingSpawn = string.IsNullOrEmpty(spawn) ? DefaultSpawn : spawn;
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }

    /// <summary>
    /// 是否允许装载 XR Interaction Simulator。
    /// 仅编辑器与桌面播放器（Windows/macOS/Linux）需要它来做无设备演示与无头验收；
    /// Android/PICO 等真机平台一律不装载，避免模拟设备与真实追踪冲突。
    /// </summary>
    private static bool ShouldLoadSimulator()
    {
#if UNITY_EDITOR
        return true;
#else
        return Application.platform == RuntimePlatform.WindowsPlayer
            || Application.platform == RuntimePlatform.OSXPlayer
            || Application.platform == RuntimePlatform.LinuxPlayer;
#endif
    }

    private static void EnsureRigAndSimulator()
    {
        XROrigin origin = Object.FindObjectOfType<XROrigin>();
        if (origin == null)
        {
            GameObject rigPrefab = Resources.Load<GameObject>(RigResource);
            if (rigPrefab == null)
            {
                Debug.LogError("VR Core XR Origin 预制体未导入。", null);
                return;
            }

            GameObject rig = Object.Instantiate(rigPrefab);
            rig.name = "Campus VR Core XR Origin";
            origin = rig.GetComponentInChildren<XROrigin>();
        }

        Transform spawn = GameObject.Find(pendingSpawn)?.transform;
        if (spawn == null && pendingSpawn != DefaultSpawn)
            spawn = GameObject.Find(DefaultSpawn)?.transform;
        if (spawn != null)
            origin.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
        pendingSpawn = DefaultSpawn;

        viewer = origin.Camera != null ? origin.Camera.transform : Camera.main?.transform;

        // 桌面 WASD 兜底只在编辑器/桌面播放器装。PICO 是 Android 真机：装上去纯属死重量
        //（设备上 Keyboard.current 恒为 null，Update 会立刻 return），而且不该出现在发布包里。
        if (ShouldLoadSimulator() && origin.GetComponent<CampusDesktopFallback>() == null)
            origin.gameObject.AddComponent<CampusDesktopFallback>();

        // 移动全部交给官方 XRI：摇杆前推 = 手柄射线传送（TeleportationArea），左右 = SnapTurnProvider。
        // CampusLocomotion 只做“关掉抢输入的 provider + 配 30° + 全景/MR 锁移动 + 传送区兜底”。
        if (origin.GetComponent<CampusLocomotion>() == null)
            origin.gameObject.AddComponent<CampusLocomotion>();

        // 真机排障：摇杆/传送状态一变就写一条 logcat（`adb logcat -s Unity`）。
        // 只在编辑器/开发包里打开——正式演示包不刷日志、也不画 F1 面板。
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        CampusInput.LogDiagnostics = true;
#endif
#if UNITY_EDITOR
        CampusInput.ShowDebugHud = true;
#endif

        // 视频屏自愈守卫：真机上 presenter 的屏幕材质与 screenMaterial 会不一致、贴图为空，
        // 表现就是"视频在解码但屏幕全黑"。见 CampusVideoScreenGuard 注释。
        if (origin.GetComponent<CampusVideoScreenGuard>() == null)
            origin.gameObject.AddComponent<CampusVideoScreenGuard>();

        // XR Interaction Simulator 只是"没有 VR 设备时"的编辑器/桌面调试工具。
        // PICO 是 Android 真机：若在此实例化，模拟出来的 HMD 与手柄会和真实 PICO 的
        // 头部/手柄追踪抢占同一套 XR 输入，导致设备上追踪异常，因此必须排除。
        // 这与工程自身的 XRDeviceSimulatorSettings（AutomaticallyInstantiateInEditorOnly = 1）保持一致。
        if (ShouldLoadSimulator() && Object.FindObjectOfType<XRInteractionSimulatorMarker>() == null)
        {
            GameObject simulatorPrefab = Resources.Load<GameObject>(SimulatorResource);
            if (simulatorPrefab != null)
            {
                GameObject simulator = Object.Instantiate(simulatorPrefab);
                simulator.name = "XR Interaction Simulator (Official)";
                simulator.AddComponent<XRInteractionSimulatorMarker>();
            }
            else
            {
                Debug.LogWarning("未找到 XR Interaction Simulator 预制体；键盘移动仍可使用。", null);
            }
        }
    }
}

/// <summary>防止 Simulator 重复装载的标记。</summary>
public sealed class XRInteractionSimulatorMarker : MonoBehaviour { }

/// <summary>
/// 桌面/编辑器兜底：**只负责"看"**——按住鼠标右键拖动 = 转头；
/// PageUp/PageDown = 临时升降（够不够得着高处的面板）。
///
/// 位移/传送不再由这里负责：
/// - 编辑器 Play 时自动装载的 XR Interaction Simulator 用 `WASD` + `Q/E` 移动虚拟身体；
/// - 真机/没有模拟器时用摇杆前推传送（官方 XRI 传送，见 <see cref="CampusLocomotion"/>）。
/// 早先这里也用 WASD 平移，会和模拟器的 WASD 同时生效（走两倍速度），所以去掉了。
/// </summary>
public sealed class CampusDesktopFallback : MonoBehaviour
{
    private const float MoveSpeed = 3f;
    private const float LookSpeed = 0.12f;

    private XROrigin origin;
    private Transform head;
    private float pitch;

    private void Awake()
    {
        origin = GetComponent<XROrigin>();
        head = origin != null && origin.Camera != null ? origin.Camera.transform : transform;
    }

    private void Update()
    {
        if (Keyboard.current == null || origin == null)
            return;

        // 只保留"临时升降"，方便够到高处的面板
        float vertical = (Keyboard.current.pageUpKey.isPressed ? 1f : 0f) -
                         (Keyboard.current.pageDownKey.isPressed ? 1f : 0f);
        if (!Mathf.Approximately(vertical, 0f))
            origin.MoveCameraToWorldLocation(head.position + Vector3.up * (vertical * MoveSpeed * Time.deltaTime));

        if (Mouse.current != null && Mouse.current.rightButton.isPressed)
        {
            Vector2 delta = Mouse.current.delta.ReadValue();
            origin.transform.Rotate(Vector3.up, delta.x * LookSpeed, Space.World);
            pitch = Mathf.Clamp(pitch - delta.y * LookSpeed, -70f, 70f);
            head.localEulerAngles = new Vector3(pitch, 0f, 0f);
        }
    }
}


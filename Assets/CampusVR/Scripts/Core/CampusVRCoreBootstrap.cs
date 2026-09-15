using System.Linq;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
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
        EnsureRigAndSimulator();
        ApplyCjkTextFonts(scene);
    }

    private static Font osCjkFont;

    /// <summary>
    /// 中文字幕保险：部分平台对内置字体/自定义字体没有 CJK 字形回退，会出现 ? 或空字。
    /// 这里把场景内所有传统 TextMesh 统一指向一个本机常见中文字体族的动态字体
    /// （SimHei → 微软雅黑 → 等线 → 黑体），保证中文/英文都正常显示。
    /// 字体资产仍以 Assets/CampusVR/Fonts/simhei.ttf 提供编辑器内预览与打包兜底。
    /// </summary>
    private static void ApplyCjkTextFonts(Scene scene)
    {
        if (osCjkFont == null)
        {
            string[] candidates = { "SimHei", "Microsoft YaHei", "DengXian", "黑体" };
            foreach (string name in candidates)
            {
                Font f = Font.CreateDynamicFontFromOSFont(name, 16);
                if (f != null) { osCjkFont = f; break; }
            }
        }
        if (osCjkFont == null) return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (TextMesh tm in root.GetComponentsInChildren<TextMesh>(true))
            {
                // 只给“没设字体”的文本兜底，绝不覆盖美术指定的项目字体（如普惠体）。
                if (tm != null && tm.font == null) tm.font = osCjkFont;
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
        if (origin.GetComponent<CampusDesktopFallback>() == null)
            origin.gameObject.AddComponent<CampusDesktopFallback>();

        if (Object.FindObjectOfType<XRInteractionSimulatorMarker>() == null)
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
/// 桌面/编辑器兜底移动：WASD 平移、Q/E(或 PageUp/Down) 升降、按住鼠标右键转向。
/// 演示与无头验收时无需 VR 设备即可走动查看。
/// </summary>
public sealed class CampusDesktopFallback : MonoBehaviour
{
    private const float MoveSpeed = 5f;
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

        Vector2 input = new Vector2(
            (Keyboard.current.dKey.isPressed ? 1f : 0f) - (Keyboard.current.aKey.isPressed ? 1f : 0f),
            (Keyboard.current.wKey.isPressed ? 1f : 0f) - (Keyboard.current.sKey.isPressed ? 1f : 0f));
        if (input.sqrMagnitude > 0f)
        {
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized;
            Vector3 displacement = (forward * input.y + right * input.x).normalized * (MoveSpeed * Time.deltaTime);
            origin.MoveCameraToWorldLocation(head.position + displacement);
        }

        float vertical = ((Keyboard.current.eKey.isPressed || Keyboard.current.pageUpKey.isPressed) ? 1f : 0f) -
                         ((Keyboard.current.qKey.isPressed || Keyboard.current.pageDownKey.isPressed) ? 1f : 0f);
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

/// <summary>统一的操作输入：主键(进入/确认)、次键(返回)、N 键(下一张/切换)。VR 下取右手控制器。</summary>
public static class CampusInput
{
    public static bool PrimaryPressed() => (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame) || RightButtonPressed("primaryButton");
    public static bool NextPressed() => (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame) || RightButtonPressed("primaryButton");
    public static bool ReturnPressed() => (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) || RightButtonPressed("secondaryButton");

    private static bool RightButtonPressed(string controlName)
    {
        return InputSystem.devices.OfType<XRController>()
            .Any(controller => controller.usages.Contains(CommonUsages.RightHand) &&
                controller.TryGetChildControl<ButtonControl>(controlName) != null &&
                controller.TryGetChildControl<ButtonControl>(controlName).wasPressedThisFrame);
    }
}

using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

/// <summary>
/// 校园导览的统一输入层（PICO 适配版，键位按主流 VR 习惯）。
///
/// **输入源**：Unity Input System 的 action。资产在
/// `Assets/CampusVR/Resources/Core/CampusControls.inputactions`，运行时按字符串 `Core/CampusControls` 装载。
/// 手柄与键盘绑在**同一个 action** 上，所以“真机按扳机 / 电脑按 T”走的是同一条路径：
/// 本类不再自己扫设备、不再自己读键盘；按键边沿交给 <c>WasPressedThisFrame</c>，
/// 只有摇杆的“推一下触发一次”还在这里做（约 20 行阈值逻辑）。
///
/// **语义映射（学 Half-Life: Alyx 那套）**
///   扳机 Trigger（A/X 也算） → 互动 <see cref="InteractPressed"/>（地图选楼、按钮、抓取确认）
///   侧键 Grip                → 抓握 <see cref="GrabPressed"/> / <see cref="GrabHeld"/>
///   摇杆                     → <see cref="LeftStick"/> / <see cref="RightStick"/>
///                              （全景翻图等业务用；移动/传送已交给官方 XRI，见 <see cref="CampusLocomotion"/>）
///   摇杆左右                 → 转向（snap 30°）
///   B / Y                    → 返回 <see cref="BackPressed"/>
///   菜单键 ≡                 → <see cref="MenuPressed"/>；键盘 M 单独走 <see cref="MrToggleKeyPressed"/>
///   摇杆按下                 → 预留 <see cref="StickClickedPressed"/>（Phase 2 呼出浮空地图）
///
/// **电脑上的调试键位**（同一张 action 表里的键盘绑定，不需要另写代码）：
///   扳机 `T`/`F`、侧键 `G`、返回 `B`、透视 `M`、摇杆 `I K J L`（前/后/左/右）。
///
/// **改键位**：只改 CampusControls.inputactions，不用改代码；改完在 Inspector 里能看到绑定，
/// 真机排查请用 `Window > Analysis > Input Debugger`（本类 F1 面板只显示读数，不参与判定）。
///
/// 注：PICO SDK 已为 Input System 注册 `PXR_Controller` 布局（triggerPressed / gripPressed /
/// primaryButton / secondaryButton / thumbstick / thumbstickClicked / menu），所以手柄这一侧
/// 只需要写路径，不需要在代码里按控件名做别名探测。
/// </summary>
public static class CampusInput
{
    /// <summary>
    /// 适配/验收期置 true：每次识别到按键都会 Debug.Log，便于用 adb logcat 核对真机按键。
    /// 正式演示前建议改回 false（否则每次按键都会刷一条日志）。
    /// </summary>
    public static bool LogPulses = false;

    /// <summary>编辑器里在 Game 视图左上角画一个小面板，实时显示摇杆与设备（F1 开关；默认关）。</summary>
    public static bool ShowDebugHud = false;

    /// <summary>
    /// 诊断开关：为 true 时，摇杆/手柄状态一有变化就写一条 logcat（`adb logcat -s Unity`）。
    /// 真机上排查“摇杆没反应”用；bootstrap 只在编辑器/开发包里打开。
    /// </summary>
    public static bool LogDiagnostics = false;

    /// <summary>自动化验收用：置 true 后摇杆值直接读下面两个字段，不再读设备。</summary>
    public static bool UseDebugStick;
    public static Vector2 DebugLeftStick;
    public static Vector2 DebugRightStick;

    private const string AssetResourcePath = "Core/CampusControls";

    private static InputActionAsset s_Asset;
    private static InputAction s_Interact;
    private static InputAction s_Back;
    private static InputAction s_Grip;
    private static InputAction s_StickClick;
    private static InputAction s_Menu;
    private static InputAction s_MrToggle;
    private static InputAction s_LeftStick;
    private static InputAction s_RightStick;

    private static bool s_Installed;
    private static bool s_LeftEdgeArmed = true;
    private static bool s_RightEdgeArmed = true;
    private static bool s_DeviceDumped;
    private static string s_LastDiagLine;
    private static CampusInputPump s_Pump;

    /// <summary>是否检测到可用的 XR 手柄（真机为 PICO 手柄；编辑器里是模拟器）。</summary>
    public static bool XrAvailable
    {
        get { return XRController.leftHand != null || XRController.rightHand != null; }
    }

    // ------------------------------------------------------------------ 按键

    /// <summary>扳机（互动/确认）。A/X 与键盘 T/F 都绑在同一个 action 上。</summary>
    public static bool InteractPressed() { return Down(s_Interact); }

    /// <summary>B / Y（返回、退出）。键盘 B 同样绑在这个 action 上。</summary>
    public static bool BackPressed() { return Down(s_Back); }

    /// <summary>侧键按下的那一帧（握把）。</summary>
    public static bool GrabPressed() { return Down(s_Grip); }

    /// <summary>侧键是否**按住**（抓取/拖动用状态量，不是边沿）。</summary>
    public static bool GrabHeld() { return s_Grip != null && s_Grip.IsPressed(); }

    public static bool StickClickedPressed() { return Down(s_StickClick); }

    public static bool MenuPressed() { return Down(s_Menu); }

    /// <summary>键盘 M：MR（透视）模式开关，电脑上验收用；真机请按手柄菜单键。</summary>
    public static bool MrToggleKeyPressed() { return Down(s_MrToggle); }

    // -------------------------------------------------------------- 旧名字兼容
    // 老代码用的是 PrimaryPressed / ReturnPressed / NextPressed，这里直接转发，
    // 保证改动面最小；新代码请用上面的新名字。

    public static bool PrimaryPressed() { return InteractPressed(); }
    public static bool ReturnPressed() { return BackPressed(); }
    public static bool NextPressed() { return InteractPressed(); }

    // ------------------------------------------------------------------ 摇杆

    /// <summary>左摇杆（前推 = 传送瞄准，左右 = 转向）。</summary>
    public static Vector2 LeftStick
    {
        get { return UseDebugStick ? DebugLeftStick : ReadStick(s_LeftStick); }
    }

    /// <summary>右摇杆（全景场景里左右 = 上一张/下一张）。</summary>
    public static Vector2 RightStick
    {
        get { return UseDebugStick ? DebugRightStick : ReadStick(s_RightStick); }
    }

    /// <summary>摇杆向右推过阈值（边沿：推一下只触发一次，回中才能再推）。</summary>
    public static bool StickRightPressed() { return StickEdge(1f, ref s_RightEdgeArmed); }

    /// <summary>摇杆向左推过阈值（边沿）。</summary>
    public static bool StickLeftPressed() { return StickEdge(-1f, ref s_LeftEdgeArmed); }

    /// <summary>
    /// 摇杆阈值边沿：左右两个方向各自有回中标志，互不抢。
    /// （旧实现共用一个标志，两个消费方先后调用会互相吞掉边沿。）
    /// </summary>
    private static bool StickEdge(float sign, ref bool armed)
    {
        // 左右摇杆哪个推得多就用哪个，两只手都行
        Vector2 left = LeftStick, right = RightStick;
        float x = Mathf.Abs(right.x) > Mathf.Abs(left.x) ? right.x : left.x;

        if (Mathf.Abs(x) < 0.35f) armed = true;
        bool fire = armed && Mathf.Abs(x) >= 0.7f && Mathf.Sign(x) == sign;
        if (fire) armed = false;
        return fire;
    }

    private static Vector2 ReadStick(InputAction action)
    {
        return action != null ? action.ReadValue<Vector2>() : Vector2.zero;
    }

    // ------------------------------------------------------------------ 内部

    /// <summary>
    /// 关掉 Domain Reload（Enter Play Mode Options）时静态字段会跨 Play 保留：
    /// 这里统一清一遍，保证每次进 Play 都重新装载 action 资产。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_Installed = false;
        s_Asset = null;
        s_Interact = null;
        s_Back = null;
        s_Grip = null;
        s_StickClick = null;
        s_Menu = null;
        s_MrToggle = null;
        s_LeftStick = null;
        s_RightStick = null;
        s_Pump = null;
        s_LeftEdgeArmed = true;
        s_RightEdgeArmed = true;
        s_DeviceDumped = false;
        s_LastDiagLine = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if (s_Installed) return;
        s_Installed = true;

        s_Asset = Resources.Load<InputActionAsset>(AssetResourcePath);
        if (s_Asset == null)
        {
            Debug.LogError("[CampusInput] 找不到输入资产 Assets/CampusVR/Resources/" + AssetResourcePath +
                           ".inputactions，所有手柄/键盘按键都会失效。请确认资产没有被改名或移动。");
            return;
        }

        s_Interact = FindAction("Interact");
        s_Back = FindAction("Back");
        s_Grip = FindAction("Grip");
        s_StickClick = FindAction("StickClick");
        s_Menu = FindAction("Menu");
        s_MrToggle = FindAction("MrToggle");
        s_LeftStick = FindAction("LeftStick");
        s_RightStick = FindAction("RightStick");

        s_Asset.Enable();

        // HUD / logcat 只在编辑器与开发包里存在，正式包不带这个物体。
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        CreatePump();
#endif
    }

    private static InputAction FindAction(string actionName)
    {
        InputAction action = s_Asset != null ? s_Asset.FindAction(actionName, false) : null;
        if (action == null)
            Debug.LogError("[CampusInput] 输入资产里缺少 action：" + actionName + "（见 CampusControls.inputactions）");
        return action;
    }

    private static bool Down(InputAction action)
    {
        if (action == null) return false;
        bool pressed = action.WasPressedThisFrame();
        if (pressed && LogPulses) Debug.Log("[CampusInput] " + action.name);
        return pressed;
    }

    private static void CreatePump()
    {
        if (s_Pump != null) return;
        GameObject go = new GameObject("[CampusInputPump]");
        Object.DontDestroyOnLoad(go);
        s_Pump = go.AddComponent<CampusInputPump>();
    }

    /// <summary>由 CampusInputPump 每帧调用：F1 面板开关 + 真机诊断日志。</summary>
    internal static void Tick()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f1Key.wasPressedThisFrame)
            ShowDebugHud = !ShowDebugHud;
#endif

        if (!LogDiagnostics) return;
        DumpDevicesOnce();
        LogDiagIfChanged();
    }

    /// <summary>
    /// 一次性把当前所有输入设备（名字/布局/用途/左右手）写进 logcat。
    /// 真机上“摇杆没反应”时看这条就知道：是没识别到设备，还是布局/命名和预期不一致。
    /// </summary>
    public static void DumpDevicesOnce()
    {
        if (s_DeviceDumped || Time.frameCount < 60) return;   // 等 XR 设备起来
        s_DeviceDumped = true;

        StringBuilder sb = new StringBuilder();
        sb.Append("[InputDevices] 设备数=").Append(InputSystem.devices.Count);
        for (int i = 0; i < InputSystem.devices.Count; i++)
        {
            InputDevice device = InputSystem.devices[i];
            if (device == null) continue;
            sb.Append("\n  ").Append(device.name).Append(" | layout=").Append(device.layout);
            sb.Append(" | usages=");
            for (int u = 0; u < device.usages.Count; u++) sb.Append(device.usages[u]).Append(',');
        }

        XRController left = XRController.leftHand;
        XRController right = XRController.rightHand;
        sb.Append("\n  [Campus] 左手=").Append(left != null ? left.layout.ToString() : "无")
          .Append(" 右手=").Append(right != null ? right.layout.ToString() : "无")
          .Append(" 资产=").Append(s_Asset != null ? s_Asset.name : "未装载");

        Debug.Log(sb.ToString());
    }

    /// <summary>摇杆值有变化时才写一条日志，避免刷屏。</summary>
    public static void LogDiagIfChanged()
    {
        if (!LogDiagnostics) return;

        Vector2 left = LeftStick;
        Vector2 right = RightStick;
        string line = "L=" + left.ToString("F2") + " R=" + right.ToString("F2") +
                      " xr=" + (XrAvailable ? "Y" : "N") +
                      " devs=" + InputSystem.devices.Count;
        if (line == s_LastDiagLine) return;
        s_LastDiagLine = line;
        Debug.Log("[Stick] " + line);
    }
}

/// <summary>
/// 只做两件事的采样泵：F1 面板与诊断日志（真机 logcat）。
/// 输入判定已经全部交给 Input System 的 action，这里不再参与。
/// </summary>
internal sealed class CampusInputPump : MonoBehaviour
{
    private GUIStyle m_Style;

    private void Update()
    {
        CampusInput.Tick();
    }

    private void OnGUI()
    {
        if (!CampusInput.ShowDebugHud) return;
        if (m_Style == null)
        {
            m_Style = new GUIStyle(GUI.skin.label);
            m_Style.fontSize = 14;
            m_Style.normal.textColor = Color.white;
        }

        Vector2 left = CampusInput.LeftStick;
        Vector2 right = CampusInput.RightStick;
        string text =
            "摇杆 L " + left.ToString("F2") + "   R " + right.ToString("F2") + "\n" +
            (CampusInput.XrAvailable ? "XR 手柄：已识别" : "XR 手柄：未识别") +
            "   设备数 " + InputSystem.devices.Count + "\n" +
            "T/F 互动 · G 抓握 · B 返回 · M 透视 · I K J L 摇杆";

        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(8, 8, 460, 92), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(16, 12, 440, 86), text, m_Style);
    }
}

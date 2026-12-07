using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Climbing;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>
/// 官方移动（XR Interaction Toolkit 3.x）的**配置与开关**，不含任何移动算法。
///
/// **移动全部由官方组件完成**
///   传送：摇杆前推 → <see cref="ControllerInputActionManager"/> 打开 Teleport Interactor
///         → <see cref="XRRayInteractor"/> 打中 <see cref="TeleportationArea"/> →
///           松开摇杆 → <see cref="TeleportationProvider"/> 按落点重定位。
///   转向：<see cref="SnapTurnProvider"/>（左右推杆 30°，后推 180°，绕脚下转）。
///   执行：官方 LocomotionMediator + XRBodyTransformer（脚底对齐、CharacterController 约束）。
///
/// **本类只做四件事**
///   1. 关掉会抢同一根摇杆/同一个侧键的官方 provider（连续移动、连续转向、抓取移动、攀爬、跳跃）；
///   2. 把 SnapTurnProvider 配成 30°（官方默认 45°）并打开 180° 回身；
///   3. 万一场景里没有 <see cref="TeleportationArea"/>，按 Floor*/Ground* 命名给可站立面补一个
///      （正常应该在预制体上手工加，这里只是兜底，会打 Warning）；
///   4. 给“全景场景 / MR 模式里锁移动”提供一个统一开关（<see cref="SetLocomotionEnabled"/>）。
///
/// 挂载：由 <see cref="CampusVRCoreBootstrap"/> 在 rig 就位后自动加到 XR Origin 上。
/// </summary>
[DisallowMultipleComponent]
public sealed class CampusLocomotion : MonoBehaviour
{
    [Header("官方 SnapTurnProvider")]
    [Tooltip("每次 snap 转多少度（官方默认 45）")]
    public float snapTurnDegrees = 30f;

    [Header("按键分工")]
    [Tooltip("传送 + 转向放在哪只手：true = 左手（保持本项目原键位：左摇杆前推传送、左右转身）；false = 官方默认右手")]
    public bool teleportWithLeftHand = true;

    [Header("场景兜底")]
    [Tooltip("进入场景时是否允许移动；全景/MR 会运行时调用 SetLocomotionEnabled(false)")]
    public bool startEnabled = true;

    [Tooltip("场景里没有 TeleportationArea 时，按 Floor*/Ground* 命名给可站立面自动补一个（会打 Warning）")]
    public bool autoCreateTeleportAreas = true;

    private XROrigin m_Origin;
    private SnapTurnProvider m_SnapTurn;
    private readonly List<ControllerInputActionManager> m_Ciams = new List<ControllerInputActionManager>();
    private readonly List<GameObject> m_TeleportInteractors = new List<GameObject>();
    private readonly RaycastHit[] m_HitBuffer = new RaycastHit[8];
    private int m_TeleportLayerMask;
    private bool m_Enabled = true;

    /// <summary>当前是否允许移动（全景场景与 MR 模式会临时关掉）。</summary>
    public bool IsEnabled => m_Enabled;

    private void Awake()
    {
        m_Origin = GetComponent<XROrigin>();
        if (m_Origin == null) m_Origin = FindObjectOfType<XROrigin>();

        m_TeleportLayerMask = InteractionLayerMask.GetMask("Teleport");
        if (m_TeleportLayerMask == 0) m_TeleportLayerMask = 1 << 31;   // 保底：Teleport 层是第 31 位

        DisableConflictingProviders();
        CacheLocomotionParts();
    }

    private void Start()
    {
        ConfigureSnapTurn();
        ApplyHandAssignment();

        if (autoCreateTeleportAreas) EnsureTeleportAreas();
        EnsureFallbackGround();

        if (!startEnabled) SetLocomotionEnabled(false);
    }

    // ------------------------------------------------------------------ 开关

    /// <summary>
    /// 全景场景（用摇杆左右翻图）和 MR 模式（已经站在真实桌子前）要锁移动，统一走这里。
    /// 关掉的是官方 SnapTurnProvider + CIAM；Teleport Interactor 会一起 SetActive(false)，
    /// 避免“锁了移动但摇杆一推还弹出传送射线”。
    /// </summary>
    public void SetLocomotionEnabled(bool on)
    {
        m_Enabled = on;

        for (int i = 0; i < m_Ciams.Count; i++)
        {
            if (m_Ciams[i] != null) m_Ciams[i].enabled = on;
        }

        if (m_SnapTurn != null) m_SnapTurn.enabled = on;

        if (!on)
        {
            for (int i = 0; i < m_TeleportInteractors.Count; i++)
            {
                if (m_TeleportInteractors[i] != null) m_TeleportInteractors[i].SetActive(false);
            }
        }
    }

    // ------------------------------------------------------------------ 配置

    /// <summary>
    /// 官方 provider 都挂在 rig 上，这里只关掉“和本工程键位冲突”的那些：
    /// 连续移动/连续转向（同一根摇杆）、抓取移动/攀爬（同一个侧键）、跳跃（A 键已被互动占用）。
    /// </summary>
    private void DisableConflictingProviders()
    {
        foreach (ContinuousMoveProvider provider in GetComponentsInChildren<ContinuousMoveProvider>(true)) provider.enabled = false;
        foreach (DynamicMoveProvider provider in GetComponentsInChildren<DynamicMoveProvider>(true)) provider.enabled = false;
        foreach (ContinuousTurnProvider provider in GetComponentsInChildren<ContinuousTurnProvider>(true)) provider.enabled = false;
        foreach (GrabMoveProvider provider in GetComponentsInChildren<GrabMoveProvider>(true)) provider.enabled = false;
        foreach (TwoHandedGrabMoveProvider provider in GetComponentsInChildren<TwoHandedGrabMoveProvider>(true)) provider.enabled = false;
        foreach (ClimbProvider provider in GetComponentsInChildren<ClimbProvider>(true)) provider.enabled = false;
        foreach (JumpProvider provider in GetComponentsInChildren<JumpProvider>(true)) provider.enabled = false;
    }

    private void CacheLocomotionParts()
    {
        m_Ciams.Clear();
        m_TeleportInteractors.Clear();

        foreach (ControllerInputActionManager ciam in GetComponentsInChildren<ControllerInputActionManager>(true))
        {
            if (ciam != null) m_Ciams.Add(ciam);
        }

        // 传送射线靠“交互层里有没有 Teleport 这一位”来认，不依赖 GameObject 名字。
        foreach (XRRayInteractor ray in GetComponentsInChildren<XRRayInteractor>(true))
        {
            if (ray == null) continue;
            if ((ray.interactionLayers.value & m_TeleportLayerMask) == 0) continue;
            m_TeleportInteractors.Add(ray.gameObject);
        }

        m_SnapTurn = GetComponentInChildren<SnapTurnProvider>(true);
    }

    /// <summary>
    /// CIAM 用 <c>smoothMotionEnabled</c> 决定“哪只手管连续移动、哪只手管传送+转向”：
    /// false = 传送/转向，true = 连续移动。这里按项目原键位把传送放左手（官方默认是右手）。
    /// 连续移动的 provider 已经被关掉，所以另一只手不会真的平移。
    /// </summary>
    private void ApplyHandAssignment()
    {
        if (!m_Enabled) return;

        for (int i = 0; i < m_Ciams.Count; i++)
        {
            ControllerInputActionManager ciam = m_Ciams[i];
            if (ciam == null) continue;

            bool isLeft = ciam.name.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool isRight = ciam.name.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isLeft && !isRight) continue;   // 名字认不出来就保持官方默认

            bool teleportHand = teleportWithLeftHand ? isLeft : isRight;
            ciam.smoothMotionEnabled = !teleportHand;
        }
    }

    private void ConfigureSnapTurn()
    {
        if (m_SnapTurn == null)
        {
            Debug.LogWarning("[CampusLocomotion] rig 上没找到 SnapTurnProvider，转向可能不可用。");
            return;
        }

        m_SnapTurn.turnAmount = snapTurnDegrees;
        m_SnapTurn.enableTurnLeftRight = true;
        m_SnapTurn.enableTurnAround = true;
        // 不强行打开：全景场景可能在 Start 里已经先调用了 SetLocomotionEnabled(false)，
        // 这里必须尊重当前开关状态，否则会被“配置”重新打开。
        m_SnapTurn.enabled = m_Enabled;
    }

    // ------------------------------------------------------------------ 场景兜底

    /// <summary>
    /// 官方传送只认 <see cref="TeleportationArea"/>。正常做法是在可站立面预制体（Floor_4x4 等）上挂好；
    /// 这里只兜底：场景里一个 Area 都没有时，按命名给地面补，并打 Warning 提醒改成资产化。
    /// </summary>
    private void EnsureTeleportAreas()
    {
        if (FindObjectOfType<TeleportationArea>(true) != null) return;

        int added = 0;
        Collider[] colliders = FindObjectsOfType<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider collider = colliders[i];
            if (!IsWalkableCandidate(collider)) continue;

            TeleportationArea area = collider.gameObject.AddComponent<TeleportationArea>();
            area.interactionLayers = m_TeleportLayerMask;
            added++;
        }

        if (added > 0)
            Debug.LogWarning("[CampusLocomotion] 场景里没有 TeleportationArea，已按命名自动补 " + added +
                             " 个。请改成在 Floor_4x4 等预制体上手工挂 TeleportationArea（交互层 Teleport）。");
        else
            Debug.LogError("[CampusLocomotion] 场景里既没有 TeleportationArea，也没找到可补的地面——官方传送不可用。");
    }

    private bool IsWalkableCandidate(Collider collider)
    {
        if (collider == null || collider.isTrigger) return false;
        if (collider.GetComponent<TeleportationArea>() != null) return false;
        if (m_Origin != null && collider.transform.IsChildOf(m_Origin.transform)) return false;
        if (!NameMentionsFloor(collider.transform)) return false;

        // 只认“朝上的面”：从包围盒顶上往下打，打到它自己且法线朝上才算地面
        Bounds bounds = collider.bounds;
        Vector3 from = new Vector3(bounds.center.x, bounds.max.y + 0.05f, bounds.center.z);
        if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, bounds.size.y + 0.1f, ~0, QueryTriggerInteraction.Ignore))
            return false;

        return hit.collider == collider && hit.normal.y >= 0.7f;
    }

    private static bool NameMentionsFloor(Transform transform)
    {
        for (int depth = 0; transform != null && depth < 4; depth++, transform = transform.parent)
        {
            string name = transform.name;
            if (name.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (name.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }

    /// <summary>出生点脚下若探测不到地面（模型场景可能没碰撞体），补一块隐形地面（带 TeleportationArea）。</summary>
    private void EnsureFallbackGround()
    {
        Transform spawn = null;
        GameObject spawnGo = GameObject.Find("PlayerSpawn");
        if (spawnGo != null) spawn = spawnGo.transform;

        Vector3 center = spawn != null ? spawn.position : (m_Origin != null ? m_Origin.transform.position : Vector3.zero);
        if (HasGroundBelow(center + Vector3.up * 1.5f, 4f)) return;

        GameObject floor = new GameObject("CampusFallbackGround");
        floor.transform.SetPositionAndRotation(center + Vector3.down * 0.05f, Quaternion.identity);
        BoxCollider box = floor.AddComponent<BoxCollider>();
        box.size = new Vector3(200f, 0.1f, 200f);
        floor.AddComponent<TeleportationArea>().interactionLayers = m_TeleportLayerMask;
        Debug.Log("[CampusLocomotion] 出生点脚下无地面，已生成隐形兜底地面: " + floor.transform.position);
    }

    private bool HasGroundBelow(Vector3 from, float distance)
    {
        int count = Physics.RaycastNonAlloc(from, Vector3.down, m_HitBuffer, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider collider = m_HitBuffer[i].collider;
            if (collider == null) continue;
            if (m_Origin != null && collider.transform.IsChildOf(m_Origin.transform)) continue;
            return true;
        }
        return false;
    }
}

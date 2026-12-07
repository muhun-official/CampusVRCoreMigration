using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>
/// **已弃用（2026-12）：移动全部交回官方 XRI，见 <see cref="CampusLocomotion"/>。**
/// 本类不再由 <see cref="CampusVRCoreBootstrap"/> 挂载，仅保留作回退参考：
/// 真要回退时，在 Bootstrap 里重新 <c>AddComponent&lt;CampusTeleportLocomotion&gt;()</c> 即可
/// （它会重新关掉官方 provider，并接管瞄准/落地）。
///
/// 下面是它当初存在的理由（历史记录，已不成立）：
///
/// **操作**
/// - **左摇杆前推**：从脚下往前画一条弧线，长度随推杆幅度变化（1.2 m ~ 8 m），
///   落点是可站立地面时画一个圈，**松手就落地**。拉回中位则取消。
/// - **摇杆左右**：snap 转向（默认 30°，推到底转一格，回中才能再转）。
/// - 侧键**不再**负责瞬移 —— 它现在是"抓握"，在地图上按住可以抓转沙盘。
///
/// **当初为什么不直接用 XRI Starter Assets 那套**
///   1) 它的瞬移靠 `ControllerInputActionManager`（CIAM）在"摇杆推入"时才打开
///      `Teleport Interactor`，当时实测在 PICO 上它一直 inactive，弧线不出现；
///   2) 它的 teleport 确认键走 XRI 内部选择通道，当时无法静态确认绑的是哪个键；
///   3) 场景里原本没有任何 `TeleportationArea`，XRI 射线没有落点。
///   所以这里自己做瞄准 + 命中判定，落地动作仍交给 XRI 的 <see cref="TeleportationProvider"/> 执行
///   （走 XRBodyTransformer + CharacterController，能正确处理贴地与碰撞）。
///
/// 现在这三条都解决了：CIAM 的 Teleport Mode 是“摇杆前推（Sector 北）”，
/// rig（XRI Starter Assets 的 XR Origin (XR Rig)）已经接好 Teleport Interactor；
/// `Floor_4x4` 预制体上补了 `TeleportationArea`；
/// 键位就是“推杆出射线、松手落地”，不需要扳机。
/// </summary>
[System.Obsolete("移动已改用官方 XRI（由 CampusLocomotion 配置）。本类保留作回退，不再自动挂载。", false)]
[DisallowMultipleComponent]
public sealed class CampusTeleportLocomotion : MonoBehaviour
{
    [Header("传送（摇杆前推）")]
    [Tooltip("推杆超过这个值开始瞄准")]
    public float aimThreshold = 0.55f;
    [Tooltip("松回到这个值以下就落地")]
    public float releaseThreshold = 0.30f;
    [Tooltip("最短传送距离(米)")]
    public float minDistance = 1.2f;
    [Tooltip("最长传送距离(米)")]
    public float maxDistance = 8f;
    [Tooltip("弧线视觉的拱高(米)")]
    public float arcPeakHeight = 0.55f;
    [Tooltip("落点允许的最大坡度（命中面法线 y 分量下限，越高越平）")]
    public float minSurfaceNormalY = 0.7f;
    [Tooltip("落点向前留出的余量(米)，避免贴墙站")]
    public float wallPadding = 0.35f;

    [Header("转向（摇杆左右）")]
    [Tooltip("每次 snap 转多少度")]
    public float snapTurnDegrees = 30f;
    [Tooltip("推杆超过这个值触发转向")]
    public float turnThreshold = 0.7f;
    [Tooltip("回中到多少以下才能再转一次")]
    public float turnRearmThreshold = 0.35f;
    [Tooltip("左摇杆左右也能转向")]
    public bool turnWithLeftStick = true;
    [Tooltip("右摇杆左右也能转向")]
    public bool turnWithRightStick = true;

    [Header("外观")]
    [Tooltip("是否显示瞄准弧线与落点圈")]
    public bool showAim = true;
    [Tooltip("弧线宽度(米)")]
    public float arcWidth = 0.02f;
    [Tooltip("落点圈的半径(米)")]
    public float ringRadius = 0.28f;
    [Tooltip("落点圈的宽度(米)")]
    public float ringWidth = 0.035f;
    [Tooltip("弧线采样段数")]
    public int arcSegments = 24;
    [Tooltip("落点圈的分段数")]
    public int ringSegments = 36;

    private XROrigin m_Origin;
    private TeleportationProvider m_TeleportProvider;
    private LineRenderer m_Arc;
    private LineRenderer m_Ring;
    private Material m_LineMaterial;

    private bool m_Aiming;
    private bool m_HasTarget;
    private bool m_TurnArmed = true;
    private Vector3 m_TargetPoint;

    // 复用缓冲，避免每帧 GC
    private readonly RaycastHit[] m_HitBuffer = new RaycastHit[8];

    private void Awake()
    {
        m_Origin = GetComponent<XROrigin>();
        if (m_Origin == null) m_Origin = Object.FindObjectOfType<XROrigin>();

        m_TeleportProvider = GetComponentInChildren<TeleportationProvider>(true);
        if (m_TeleportProvider == null) m_TeleportProvider = Object.FindObjectOfType<TeleportationProvider>();
    }

    private void Start()
    {
        DisableConflictingLocomotion();
        BuildVisuals();
        EnsureStandableGround();
    }

    /// <summary>关掉会和我们抢输入/抢射线的旧通道。</summary>
    private void DisableConflictingLocomotion()
    {
        if (m_Origin == null) return;

        foreach (ContinuousMoveProvider move in m_Origin.GetComponentsInChildren<ContinuousMoveProvider>(true)) move.enabled = false;
        foreach (DynamicMoveProvider move in m_Origin.GetComponentsInChildren<DynamicMoveProvider>(true)) move.enabled = false;
        foreach (ContinuousTurnProvider turn in m_Origin.GetComponentsInChildren<ContinuousTurnProvider>(true)) turn.enabled = false;
        // SnapTurn 也由本组件接管（否则同一根摇杆被两边读，会转两倍）
        foreach (SnapTurnProvider turn in m_Origin.GetComponentsInChildren<SnapTurnProvider>(true)) turn.enabled = false;
        foreach (ControllerInputActionManager ciam in m_Origin.GetComponentsInChildren<ControllerInputActionManager>(true)) ciam.enabled = false;

        // XRI 自带的瞬移射线：我们用自己的弧线
        foreach (UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor ray in m_Origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor>(true))
        {
            if (ray.name.IndexOf("Teleport", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ray.enabled = false;
                ray.gameObject.SetActive(false);
            }
        }

        // 抓取式移动/攀爬：XRI 默认把 "Grab Move" 绑在 GripButton 上，会和"侧键=抓握"抢键
        int disabled = 0;
        foreach (MonoBehaviour mb in m_Origin.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == null) continue;
            string typeName = mb.GetType().Name;
            if (typeName.IndexOf("GrabMove", System.StringComparison.Ordinal) < 0 &&
                typeName.IndexOf("Climb", System.StringComparison.Ordinal) < 0) continue;
            mb.enabled = false;
            disabled++;
        }
        if (disabled > 0) Debug.Log("[CampusTeleport] 已关闭 " + disabled + " 个抓取/攀爬移动组件（避免和侧键抓握抢键）。");
    }

    private void BuildVisuals()
    {
        m_LineMaterial = ResolveLineMaterial();

        if (m_Arc == null)
        {
            GameObject go = new GameObject("CampusTeleportArc");
            go.transform.SetParent(transform, false);
            m_Arc = go.AddComponent<LineRenderer>();
            m_Arc.useWorldSpace = true;
            m_Arc.startWidth = arcWidth;
            m_Arc.endWidth = arcWidth * 0.4f;
            m_Arc.numCapVertices = 2;
            m_Arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Arc.receiveShadows = false;
            if (m_LineMaterial != null) m_Arc.material = m_LineMaterial;
            m_Arc.enabled = false;
        }

        if (m_Ring == null)
        {
            GameObject go = new GameObject("CampusTeleportRing");
            go.transform.SetParent(transform, false);
            m_Ring = go.AddComponent<LineRenderer>();
            m_Ring.useWorldSpace = true;
            m_Ring.loop = true;
            m_Ring.positionCount = Mathf.Max(8, ringSegments);
            m_Ring.startWidth = ringWidth;
            m_Ring.endWidth = ringWidth;
            m_Ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Ring.receiveShadows = false;
            if (m_LineMaterial != null) m_Ring.material = m_LineMaterial;
            m_Ring.enabled = false;
        }
    }

    /// <summary>
    /// 材质必须来自 Resources：项目里没有任何资产引用 URP/Unlit，它会被打包裁剪，
    /// 运行时 Shader.Find 大概率返回 null（那样弧线/圈就是不可见的）。
    /// </summary>
    private Material ResolveLineMaterial()
    {
        Material mat = Resources.Load<Material>("Core/CampusTeleportArc");
        if (mat != null) return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogWarning("[CampusTeleport] 找不到可用 shader，瞬移弧线可能不可见。请运行菜单 CampusVR/修复运行时材质与 shader 裁剪。");
            return null;
        }
        mat = new Material(shader);
        mat.color = new Color(0.3f, 0.85f, 1f, 1f);
        return mat;
    }

    /// <summary>出生点脚下若探测不到地面（模型场景的 FBX 可能没碰撞体），补一块隐形地面。</summary>
    private void EnsureStandableGround()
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
        InteractionLayerMask all = new InteractionLayerMask();
        all.value = -1;
        floor.AddComponent<TeleportationArea>().interactionLayers = all;
        Debug.Log("[CampusTeleport] 出生点脚下无地面，已生成隐形兜底地面: " + floor.transform.position);
    }

    private bool HasGroundBelow(Vector3 from, float distance)
    {
        int count = Physics.RaycastNonAlloc(from, Vector3.down, m_HitBuffer, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider c = m_HitBuffer[i].collider;
            if (c == null) continue;
            if (m_Origin != null && c.transform.IsChildOf(m_Origin.transform)) continue;
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ 每帧

    private void Update()
    {
        Transform viewer = ResolveViewer();
        if (viewer == null) return;

        // 用**幅度**判断推杆，并且**左右摇杆都认**：
        // - 真机（PICO）摇杆 Y 轴的正方向不一定和编辑器里的模拟器一致，
        //   只认 y > 0 会出现"往前推没反应、往后拉才有弧线"；
        // - 有人习惯推右摇杆，只读左手会让人以为"摇杆坏了"。
        Vector2 stickL = CampusInput.LeftStick;
        Vector2 stickR = CampusInput.RightStick;
        Vector2 stick = Mathf.Abs(stickL.y) >= Mathf.Abs(stickR.y) ? stickL : stickR;
        float push = Mathf.Abs(stick.y);
        float sign = stick.y >= 0f ? 1f : -1f;

        if (CampusInput.LogDiagnostics && (push > 0.15f || m_Aiming) && Time.unscaledTime >= m_NextDiagLog)
        {
            m_NextDiagLog = Time.unscaledTime + 0.5f;
            Debug.Log("[Teleport] stickL=" + stickL.ToString("F2") + " stickR=" + stickR.ToString("F2") +
                      " push=" + push.ToString("F2") + " aiming=" + m_Aiming + " target=" + m_HasTarget +
                      " provider=" + (m_TeleportProvider != null));
        }

        if (push >= aimThreshold)
        {
            m_Aiming = true;
            UpdateAim(viewer, push, sign);
            if (m_Arc != null) m_Arc.enabled = showAim;
            if (m_Ring != null) m_Ring.enabled = showAim && m_HasTarget;
            return;
        }

        // 松开：有过有效落点就落地
        if (m_Aiming && push <= releaseThreshold)
        {
            if (m_HasTarget) TryTeleport();
            m_Aiming = false;
            m_HasTarget = false;
        }

        if (m_Arc != null) m_Arc.enabled = false;
        if (m_Ring != null) m_Ring.enabled = false;

        // 不瞄准时才响应转向，免得"往前推的同时左右微动"误触发
        UpdateSnapTurn();
    }

    private float m_NextDiagLog;

    /// <summary>
    /// 拿头显相机。`CampusVRCoreBootstrap.Viewer` 在极少数时序下可能还没赋值，
    /// 这里补两级兜底（Camera.main → rig 下任意 Camera），避免整个 Update 静默 return。
    /// </summary>
    private Transform ResolveViewer()
    {
        Transform viewer = CampusVRCoreBootstrap.Viewer;
        if (viewer != null) return viewer;

        if (m_CameraFallback == null) m_CameraFallback = Camera.main;
        if (m_CameraFallback == null && m_Origin != null) m_CameraFallback = m_Origin.GetComponentInChildren<Camera>(true);
        if (m_CameraFallback != null) return m_CameraFallback.transform;

        if (Time.frameCount % 300 == 0)
            Debug.LogWarning("[CampusTeleport] 还没找到头显相机，瞬移/转向暂停中。");
        return null;
    }

    private Camera m_CameraFallback;

    private void UpdateSnapTurn()
    {
        float x = 0f;
        if (turnWithLeftStick) x = CampusInput.LeftStick.x;
        if (turnWithRightStick)
        {
            float rx = CampusInput.RightStick.x;
            if (Mathf.Abs(rx) > Mathf.Abs(x)) x = rx;
        }

        if (Mathf.Abs(x) < turnRearmThreshold) m_TurnArmed = true;
        if (!m_TurnArmed || Mathf.Abs(x) < turnThreshold) return;

        SnapTurn(Mathf.Sign(x) * snapTurnDegrees);
        m_TurnArmed = false;
    }

    /// <summary>绕头显位置原地转身（转完把头显放回原处，不然人会甩出去）。</summary>
    private void SnapTurn(float degrees)
    {
        if (m_Origin == null) return;
        Transform viewer = CampusVRCoreBootstrap.Viewer;
        if (viewer == null) return;

        Vector3 head = viewer.position;
        m_Origin.transform.rotation = Quaternion.AngleAxis(degrees, Vector3.up) * m_Origin.transform.rotation;
        m_Origin.MoveCameraToWorldLocation(head);
    }

    /// <summary>
    /// 瞄准：沿"头显水平朝向"往前找落点，距离随推杆幅度 1.2 ~ 8 m。
    /// 先看前方有没有挡（挡了就贴着挡的东西停），再往下探地面。
    /// </summary>
    private void UpdateAim(Transform viewer, float push, float sign)
    {
        Vector3 head = viewer.position;
        Vector3 dir = Vector3.ProjectOnPlane(viewer.forward, Vector3.up);
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.ProjectOnPlane(viewer.right, Vector3.up);
        dir.Normalize();
        // 往后拉就是"往身后传"，方向反过来
        if (sign < 0f) dir = -dir;

        float t = Mathf.InverseLerp(aimThreshold, 1f, push);
        float distance = Mathf.Lerp(minDistance, maxDistance, t);

        m_HasTarget = false;

        // 1) 前方障碍：从眼睛高度往前打一条射线
        int count = Physics.RaycastNonAlloc(head, dir, m_HitBuffer, distance, ~0, QueryTriggerInteraction.Ignore);
        float usable = distance;
        bool wallHit = false;
        float wallDistance = float.MaxValue;
        Vector3 wallPoint = Vector3.zero;

        for (int i = 0; i < count; i++)
        {
            Collider c = m_HitBuffer[i].collider;
            if (c == null) continue;
            if (m_Origin != null && c.transform.IsChildOf(m_Origin.transform)) continue;
            if (m_HitBuffer[i].distance < wallDistance)
            {
                wallDistance = m_HitBuffer[i].distance;
                wallPoint = m_HitBuffer[i].point;
                wallHit = true;
            }
        }
        if (wallHit) usable = Mathf.Max(minDistance * 0.5f, wallDistance - wallPadding);

        // 2) 地面：从候选点上方往下探。
        //    只看**最近的那一次**命中：最近的是沙盘台就直接判定"不能落"，
        //    不能"跳过台身继续往下打"—— 那样会落到桌子底下的地板，人就被塞进桌子里了。
        Vector3 probe = new Vector3(head.x, head.y, head.z) + dir * usable;
        count = Physics.RaycastNonAlloc(probe + Vector3.up * 1.5f, Vector3.down, m_HitBuffer, 6f, ~0, QueryTriggerInteraction.Ignore);

        float bestDrop = float.MaxValue;
        Vector3 land = Vector3.zero;
        Vector3 normal = Vector3.up;
        int nearest = -1;
        float nearestDist = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Collider c = m_HitBuffer[i].collider;
            if (c == null) continue;
            if (m_Origin != null && c.transform.IsChildOf(m_Origin.transform)) continue;
            if (m_HitBuffer[i].distance >= nearestDist) continue;
            nearestDist = m_HitBuffer[i].distance;
            nearest = i;
        }

        if (nearest >= 0)
        {
            Collider hitCol = m_HitBuffer[nearest].collider;
            bool isMapTable = hitCol.GetComponentInParent<CampusMapTable>() != null;
            bool walkable = m_HitBuffer[nearest].normal.y >= minSurfaceNormalY;
            if (!isMapTable && walkable)
            {
                bestDrop = m_HitBuffer[nearest].distance;
                land = m_HitBuffer[nearest].point;
                normal = m_HitBuffer[nearest].normal;
            }
        }

        Vector3 arcStart = new Vector3(head.x, head.y - 0.85f, head.z) + dir * 0.15f;

        if (bestDrop < float.MaxValue)
        {
            m_HasTarget = true;
            m_TargetPoint = land;
            DrawArc(arcStart, land);
            DrawRing(land, normal);
        }
        else
        {
            // 没地面可落：弧线停在前方（有墙就停在墙前），但不允许落地
            Vector3 stop = wallHit ? wallPoint : probe;
            DrawArc(arcStart, stop);
        }
    }

    /// <summary>画一条从起点拱到落点的弧线（纯视觉，抛物线形状）。</summary>
    private void DrawArc(Vector3 start, Vector3 end)
    {
        if (m_Arc == null) return;
        int segments = Mathf.Max(4, arcSegments);
        m_Arc.positionCount = segments;
        for (int i = 0; i < segments; i++)
        {
            float k = i / (float)(segments - 1);
            Vector3 p = Vector3.Lerp(start, end, k);
            p.y += 4f * arcPeakHeight * k * (1f - k);
            m_Arc.SetPosition(i, p);
        }
    }

    /// <summary>在落点地面画一个平躺的圆环（跟随地面法线）。</summary>
    private void DrawRing(Vector3 center, Vector3 normal)
    {
        if (m_Ring == null) return;

        Vector3 up = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
        Vector3 right = Vector3.Cross(Vector3.forward, up);
        if (right.sqrMagnitude < 0.001f) right = Vector3.Cross(Vector3.right, up);
        right.Normalize();
        Vector3 forward = Vector3.Cross(up, right).normalized;

        int segments = m_Ring.positionCount;
        for (int i = 0; i < segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            Vector3 offset = right * (Mathf.Cos(angle) * ringRadius) + forward * (Mathf.Sin(angle) * ringRadius);
            m_Ring.SetPosition(i, center + offset + up * 0.012f);
        }
    }

    private void TryTeleport()
    {
        if (m_TeleportProvider == null || m_Origin == null)
        {
            Debug.LogWarning("[CampusTeleport] 缺少 TeleportationProvider，瞬移不可用。");
            return;
        }

        TeleportRequest request = new TeleportRequest();
        request.destinationPosition = m_TargetPoint;
        request.destinationRotation = m_Origin.transform.rotation;
        request.matchOrientation = MatchOrientation.None;
        request.requestTime = Time.time;

        if (m_TeleportProvider.QueueTeleportRequest(request))
            Debug.Log("[CampusTeleport] 瞬移到 " + m_TargetPoint.ToString("F2"));
        else
            Debug.LogWarning("[CampusTeleport] 瞬移请求被拒（provider=" + m_TeleportProvider.GetInstanceID() +
                             "，可能是没有 LocomotionSystem / 正在传送中）");
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 0.5f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, maxDistance);
    }
}

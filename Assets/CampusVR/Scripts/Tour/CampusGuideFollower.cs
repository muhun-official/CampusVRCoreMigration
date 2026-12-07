using UnityEngine;

/// <summary>
/// 让导游跟着玩家走（目前挂在 Hall 场景的导游上）。
///
/// 行为：
/// - 计算一个"跟随点"：玩家右前方（左右/前后偏移可调），不让导游贴着玩家脸站；
/// - 玩家走远超过 <see cref="startDistance"/> 才开始追，追到 <see cref="stopDistance"/> 以内就停，
///   中间有一段缓冲，不会在原地抖；
/// - 追的速度用 <see cref="followSpeed"/>（比玩家略快一点才不会越拉越远）；
/// - 引导流程正在讲话/播视频时先不跟（<see cref="pauseWhileFlowBusy"/>），
///   等这句讲完再跟，避免"边走边讲"或者把导游从站位上拽走；
/// - 导游停下后会自动面向玩家（朝向逻辑在 CampusTourGuide 里）。
///
/// 装配：把本组件加到导游物体上，target 留空即用玩家头显相机。
/// 只想要"大厅跟随"，就在 Hall 场景的导游实例上加，别的场景不加。
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("CampusVR/Guide Follower")]
public sealed class CampusGuideFollower : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("导游（留空自动取本物体上的 CampusTourGuide）")]
    public CampusTourGuide guide;

    [Tooltip("跟随目标（留空 = 玩家头显相机）")]
    public Transform target;

    [Tooltip("引导流程导演（留空自动查找；用于讲解时暂停跟随）")]
    public GuideFlowDirector director;

    [Header("跟随点")]
    [Tooltip("跟随点相对玩家的左右偏移(米)，正=玩家右侧")]
    public float sideOffset = 0.9f;

    [Tooltip("跟随点相对玩家的前后偏移(米)，正=玩家前方（负=跟在身后）")]
    public float forwardOffset = 1.0f;

    [Tooltip("离跟随点的高度偏移(米)，一般保持 0（导游脚底贴地）")]
    public float heightOffset = 0f;

    [Header("距离与速度")]
    [Tooltip("玩家离导游超过这个距离，导游开始追(米)")]
    public float startDistance = 2.6f;

    [Tooltip("追到离玩家这个距离以内就停(米)")]
    public float stopDistance = 1.8f;

    [Tooltip("跟随移动速度(米/秒)，建议略快于玩家行走速度")]
    public float followSpeed = 2.6f;

    [Header("讲解优先")]
    [Tooltip("引导流程正在讲话/播视频时暂停跟随（讲完再追）")]
    public bool pauseWhileFlowBusy = true;

    /// <summary>调试用：当前是否处于"追赶"状态。</summary>
    public bool IsFollowing { get; private set; }

    private void Awake()
    {
        if (guide == null) guide = GetComponent<CampusTourGuide>();
    }

    private void OnDisable()
    {
        if (guide != null) guide.StopMoving();
        IsFollowing = false;
    }

    private void Update()
    {
        if (guide == null) return;

        Transform player = target != null ? target : CampusVRCoreBootstrap.Viewer;
        if (player == null) return;

        if (director == null) director = FindObjectOfType<GuideFlowDirector>();
        if (pauseWhileFlowBusy && director != null && director.IsBusy)
        {
            // 讲解/播视频期间不抢走位：让流程的走位与台词完整播完
            IsFollowing = false;
            return;
        }

        Vector3 playerPos = player.position;
        Vector2 flatPlayer = new Vector2(playerPos.x, playerPos.z);
        Vector2 flatGuide = new Vector2(transform.position.x, transform.position.z);
        float distance = Vector2.Distance(flatPlayer, flatGuide);

        if (distance > startDistance) IsFollowing = true;
        else if (distance < stopDistance) IsFollowing = false;

        if (!IsFollowing)
        {
            guide.StopMoving();
            return;
        }

        // 跟随点：玩家的右前方（按玩家水平朝向算，忽略俯仰）
        Vector3 forward = Vector3.ProjectOnPlane(player.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        Vector3 destination = playerPos + right * sideOffset + forward * forwardOffset;
        destination.y = guide.transform.position.y + heightOffset;
        guide.MoveTo(destination, followSpeed);
    }

    private void OnDrawGizmosSelected()
    {
        Transform player = target != null ? target : CampusVRCoreBootstrap.Viewer;
        if (player == null) return;
        Vector3 forward = Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 point = player.position + right * sideOffset + forward * forwardOffset;
        point.y = transform.position.y;
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
        Gizmos.DrawWireSphere(point, 0.2f);
        Gizmos.DrawLine(transform.position, point);
    }
}

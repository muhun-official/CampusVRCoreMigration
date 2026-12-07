using UnityEngine;

/// <summary>
/// 校园导览"检查点"：**只负责感知与外观，不含任何讲解内容**。
///
/// 职责边界（和引导流程的分工）：
/// - 这里：判定玩家是否走进半径、点亮地面圆环/浮动箭头、广播 <see cref="Entered"/>。
/// - 引导流程：GuideFlowDirector 监听 Entered，按 checkpointId 匹配事件，执行"说话/播视频/走位/设标记"。
///
/// 所以"靠近检查点说什么、切什么表情、让导游走哪"全部在
/// Assets/CampusVR/GuideFlow/*.asset 里改，这里不要再加讲解字段。
/// </summary>
public sealed class CampusTourCheckpoint : MonoBehaviour
{
    [Header("触发区")]
    [Tooltip("玩家进入该半径(米)触发一次")]
    public float radius = 3f;
    [Tooltip("离开 半径*resetScale 后才允许再次触发")]
    public float resetScale = 1.6f;
    [Tooltip("检查点 id：引导流程里的事件用同一个 id 关联（如 welcome / dorm / class / gallery）")]
    public string checkpointId;

    [Header("高亮外观(可选子物体)")]
    [Tooltip("地面发光圆环，进入范围点亮")]
    public Transform ring;
    [Tooltip("浮动箭头，进入范围显示并上下浮动")]
    public Transform arrow;
    public float bobSpeed = 1.6f;
    public float bobAmp = 0.12f;

    /// <summary>玩家进入检查点时广播（引导流程导演订阅）。</summary>
    public static event System.Action<CampusTourCheckpoint> Entered;

    private bool played;
    private float baseArrowY;

    private void Awake()
    {
        if (arrow != null) baseArrowY = arrow.localPosition.y;
    }

    private void Update()
    {
        Transform viewer = CampusVRCoreBootstrap.Viewer;
        if (viewer == null) return;

        float d = Vector3.Distance(viewer.position, transform.position);
        float showDist = radius * 1.15f;

        if (ring != null) ring.gameObject.SetActive(d <= showDist);
        if (arrow != null)
        {
            arrow.gameObject.SetActive(d <= showDist);
            if (d <= showDist)
            {
                float y = baseArrowY + Mathf.Sin(Time.time * bobSpeed) * bobAmp;
                arrow.localPosition = new Vector3(arrow.localPosition.x, y, arrow.localPosition.z);
            }
        }

        if (d <= radius && !played)
        {
            played = true;
            if (Entered != null) Entered(this);
        }
        else if (d > radius * resetScale && played)
        {
            played = false;
        }
    }

    /// <summary>检查点是否处于"可再次触发"状态（供调试/UI）。</summary>
    public bool CanRetrigger { get { return !played; } }

    /// <summary>玩家此刻是否已经在触发半径内（流程开始时补触发用）。</summary>
    public bool IsPlayerInside
    {
        get
        {
            Transform viewer = CampusVRCoreBootstrap.Viewer;
            if (viewer == null) return false;
            return Vector3.Distance(viewer.position, transform.position) <= radius;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}

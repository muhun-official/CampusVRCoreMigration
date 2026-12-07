using UnityEngine;

/// <summary>
/// 校园导览"传送门"：走近后按主键(A 键 / 键盘 M)进入目标场景。
/// - 目标为 Model_* 时经 <see cref="CampusSceneRouter"/> 进入（记录返回出生点）。
/// - 目标为 Hall 时回大厅（落在进场景前记录的大厅出生点）。
/// - disc 为可选的传送门圆盘外观，玩家在范围内会变色提示。
///
/// 改造后：实际切场景统一由 <see cref="CampusSceneRouter"/> 执行（大厅地图台走同一条路），
/// 本类只负责"靠近判定 + 提示 + 触发"。<see cref="Used"/> 事件保留给需要旧接口的代码，
/// 引导流程现在监听的是 <c>CampusSceneRouter.Used</c>，所以地图选楼也能触发"使用传送门"条件。
/// </summary>
public sealed class CampusTourPortal : MonoBehaviour
{
    [Header("目标")]
    [Tooltip("目标场景名：Model_Dormitory / Model_Classroom / Hall")]
    public string targetScene = "Model_Dormitory";
    [Tooltip("进入建模场景前记录的大厅出生点（用于按 R/次键 返回）")]
    public string returnSpawn = "DormitoryReturn";
    [Tooltip("触发半径(米)")]
    public float radius = 4f;
    [Tooltip("true=需按主键进入；false=走近即进")]
    public bool requireButton = true;
    [Tooltip("目标是 Hall 时，场景内任意位置按 R/次键 也可返回大厅")]
    public bool returnWithSecondary = true;

    [Header("外观(可选)")]
    [Tooltip("传送门圆盘/面板外观，范围内会高亮")]
    public Renderer disc;
    [Tooltip("高亮色")]
    public Color highlightColor = new Color(0.3f, 0.9f, 0.6f, 1f);
    [Tooltip("常态色")]
    public Color idleColor = new Color(0.3f, 0.55f, 0.78f, 1f);

    private bool locked;

    /// <summary>传送门被使用时广播（引导流程导演订阅；参数是即将离开时所在的传送门）。</summary>
    public static event System.Action<CampusTourPortal> Used;

    private void Update()
    {
        Transform viewer = CampusVRCoreBootstrap.Viewer;
        if (viewer == null || locked) return;

        bool close = Vector3.Distance(viewer.position, transform.position) <= radius;
        if (disc != null)
        {
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            disc.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", close ? highlightColor : idleColor);
            disc.SetPropertyBlock(mpb);
        }

        if (close && (!requireButton || CampusInput.PrimaryPressed()))
        {
            locked = true; // 防重复触发
            if (Used != null) Used(this);
            if (CampusSceneRouter.IsHall(targetScene))
                CampusSceneRouter.ReturnToHall();
            else
                CampusSceneRouter.Enter(targetScene, returnSpawn);
            return;
        }

        // 返回大厅类的传送门：允许 R/次键 在场景内任意位置快捷返回
        bool isHallTarget = CampusSceneRouter.IsHall(targetScene);
        if (!locked && returnWithSecondary && isHallTarget && CampusInput.ReturnPressed())
        {
            locked = true;
            if (Used != null) Used(this);
            CampusSceneRouter.ReturnToHall();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 0.5f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}

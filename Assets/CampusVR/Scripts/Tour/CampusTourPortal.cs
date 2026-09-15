using UnityEngine;

/// <summary>
/// 校园导览"传送门"：走近后按主键(M/右手主键)进入目标场景。
/// - 目标为 Model_* 时调用 CampusVRCoreBootstrap.EnterModel（记录返回出生点）。
/// - 目标为 Hall 时调用 ReturnToHall（回到进场景前记录的大厅出生点）。
/// - disc 为可选的传送门圆盘外观，玩家在范围内会变色提示。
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
            if (string.Equals(targetScene, "Hall", System.StringComparison.OrdinalIgnoreCase))
                CampusVRCoreBootstrap.ReturnToHall();
            else
                CampusVRCoreBootstrap.EnterModel(targetScene, returnSpawn);
            return;
        }

        // 返回大厅类的传送门：允许 R/次键 在场景内任意位置快捷返回
        bool isHallTarget = string.Equals(targetScene, "Hall", System.StringComparison.OrdinalIgnoreCase);
        if (!locked && returnWithSecondary && isHallTarget && CampusInput.ReturnPressed())
        {
            locked = true;
            CampusVRCoreBootstrap.ReturnToHall();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 0.5f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}

using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// 全景照片观看锁定：玩家在全景球范围内按主键（A 键 / 键盘 M）后，
/// 把玩家视角锁到球心（<see cref="centerPoint"/>，默认本物体位置），
/// 从而获得完整的 360° 全景观看体验。
/// - 锁定期间仍可用头部/手柄左右自由环视，但位置被钉在球心；
/// - 按 B 键（/ 键盘 R）退出锁定并回到原来的站位（再次按主键也会退出）。
/// 与 <see cref="CampusGalleryViewer"/> 配合：球内扣扳机切换照片。
/// </summary>
public sealed class CampusPanoramaLock : MonoBehaviour
{
    [Header("触发范围")]
    [Tooltip("玩家距离小于该值(米)时才可以按主键锁定视角")]
    public float radius = 4.6f;

    [Tooltip("锁定后的视角位置（留空=本物体位置，即全景球球心）")]
    public Transform centerPoint;

    [Tooltip("锁定期间是否显示提示（若指定了 guide，会把提示交给导游字幕）")]
    public CampusTourGuide guide;
    [Tooltip("锁定成功时的提示文案")]
    public string lockHint = "全景观看模式：扣扳机切换照片，按 B 键退出。";

    private XROrigin origin;
    private bool locked;
    private Vector3 savedOriginPosition;
    private Quaternion savedOriginRotation;

    /// <summary>当前是否处于锁定观看状态。</summary>
    public bool IsLocked { get { return locked; } }

    private void Awake()
    {
        origin = Object.FindObjectOfType<XROrigin>();
        if (guide == null) guide = Object.FindObjectOfType<CampusTourGuide>();
    }

    private void Update()
    {
        if (origin == null)
        {
            origin = Object.FindObjectOfType<XROrigin>();
            if (origin == null) return;
        }

        if (locked)
        {
            // 退出：R / 次键，或再次按主键
            if (CampusInput.ReturnPressed() || CampusInput.PrimaryPressed()) Unlock();
            return;
        }

        Transform viewer = CampusVRCoreBootstrap.Viewer;
        if (viewer == null) return;
        if (Vector3.Distance(viewer.position, transform.position) <= radius && CampusInput.PrimaryPressed())
            Lock();
    }

    private void LateUpdate()
    {
        if (!locked || origin == null) return;
        Vector3 target = centerPoint != null ? centerPoint.position : transform.position;
        origin.MoveCameraToWorldLocation(target);
    }

    /// <summary>锁定到球心（记录当前位置以便退出时还原）。</summary>
    public void Lock()
    {
        if (locked || origin == null) return;
        if (guide == null) guide = Object.FindObjectOfType<CampusTourGuide>();
        savedOriginPosition = origin.transform.position;
        savedOriginRotation = origin.transform.rotation;
        locked = true;
        if (guide != null && !string.IsNullOrEmpty(lockHint)) guide.Say(lockHint);
    }

    /// <summary>退出锁定并还原到进入前的位置。</summary>
    public void Unlock()
    {
        if (!locked || origin == null) return;
        origin.transform.SetPositionAndRotation(savedOriginPosition, savedOriginRotation);
        locked = false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 0.6f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}

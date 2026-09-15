using UnityEngine;

/// <summary>
/// 校园导览"检查点"：玩家靠近半径即触发导游词（自由触发，可重复触发）。
/// - ring  / arrow 为可选子物体（地面圆环 + 浮动箭头），进入范围自动点亮/隐藏。
/// - 触发内容可让导游 Say 台词、切差分表情、播语音；guide 为空时自动查找场景里的 CampusTourGuide。
/// - 视角复用 CampusVRCoreBootstrap.Viewer（VR 头显或桌面相机）。
/// </summary>
public sealed class CampusTourCheckpoint : MonoBehaviour
{
    [Header("触发")]
    [Tooltip("玩家进入该半径(米)触发一次")]
    public float radius = 3f;
    [Tooltip("离开 半径*resetScale 后才允许再次触发")]
    public float resetScale = 1.6f;

    [Header("导游词")]
    [TextArea(1, 4)]
    [Tooltip("本检查点的导游讲解词")]
    public string line = "这里有一处校园景观。";
    [Tooltip("预留：本段讲解语音（可选）")]
    public AudioClip voiceLine;
    [Tooltip("想让导游切换的差分立绘下标(-1=不切换)")]
    public int expressionIndex = -1;
    [Tooltip("触发时让导游走到第几个站位(-1=不驱动；索引对应导游 stations 数组)")]
    public int advanceGuideStation = -1;
    [Tooltip("场景里的导游（留空自动查找第一个）")]
    public CampusTourGuide guide;

    [Header("高亮外观(可选子物体)")]
    [Tooltip("地面发光圆环，进入范围点亮")]
    public Transform ring;
    [Tooltip("浮动箭头，进入范围显示并上下浮动")]
    public Transform arrow;
    [Tooltip("箭头悬浮高度(相对检查点)")]
    public float arrowHeight = 2.2f;
    public float bobSpeed = 1.6f;
    public float bobAmp = 0.12f;

    private bool played;
    private float baseArrowY;

    private void Awake()
    {
        if (arrow != null) baseArrowY = arrow.localPosition.y;
        if (guide == null) guide = Object.FindObjectOfType<CampusTourGuide>();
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
            Trigger();
        }
        else if (d > radius * resetScale && played)
        {
            played = false;
        }
    }

    private void Trigger()
    {
        if (guide == null) return;
        if (!string.IsNullOrEmpty(line)) guide.Say(line);
        if (expressionIndex >= 0) guide.SetExpression(expressionIndex);
        if (voiceLine != null) guide.PlayClip(voiceLine);
        if (advanceGuideStation >= 0) guide.GotoStation(advanceGuideStation);
    }

    /// <summary>检查点是否处于"可再次触发"状态（供调试/UI）。</summary>
    public bool CanRetrigger { get { return !played; } }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}

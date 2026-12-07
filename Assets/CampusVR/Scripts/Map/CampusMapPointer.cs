using UnityEngine;

/// <summary>
/// 地图台的"指向"视觉：从手柄射出一条细线，落点画一个小圆环。
///
/// 状态三色：
/// - 悬停（可进入）    青色，圆环是空心圈
/// - 锁定（悬停够久）  亮青色，圆环收拢成实心小点 —— 表示"现在按 A 就会过去"
/// - 未开放            灰色，圆环空心
///
/// 材质复用瞬移弧线的 `Core/CampusTeleportArc.mat`（URP Unlit，已在 Resources 里，
/// 不会被打包裁掉）；运行时 clone 一份改颜色，不影响瞬移弧线。
/// </summary>
[DisallowMultipleComponent]
public sealed class CampusMapPointer : MonoBehaviour
{
    [Tooltip("线条材质模板（留空自动取 Resources/Core/CampusTeleportArc）")]
    public Material lineMaterialTemplate;

    [Header("尺寸（米）")]
    [Tooltip("线条宽度")]
    public float width = 0.004f;
    [Tooltip("落点圆环半径")]
    public float ringRadius = 0.022f;
    [Tooltip("落点圆环线宽")]
    public float ringWidth = 0.005f;
    [Tooltip("圆环分段数")]
    public int ringSegments = 24;

    [Header("颜色")]
    public Color hoverColor = new Color(0.30f, 0.85f, 1f, 1f);
    public Color lockedColor = new Color(0.55f, 1f, 0.85f, 1f);
    public Color blockedColor = new Color(0.62f, 0.65f, 0.70f, 1f);

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private LineRenderer line;
    private LineRenderer ring;
    private Material material;
    private float currentRingRadius;
    private bool built;

    private void Awake()
    {
        Build();
    }

    /// <summary>显示射线与落点。locked=true 时圆环收拢成实心点。</summary>
    public void Show(Vector3 from, Vector3 to, bool available, bool locked)
    {
        Build();
        if (line == null) return;

        Color c = !available ? blockedColor : (locked ? lockedColor : hoverColor);
        ApplyColor(c);

        line.enabled = true;
        line.positionCount = 2;
        line.SetPosition(0, from);
        line.SetPosition(1, to);

        if (ring != null)
        {
            ring.enabled = true;
            float targetRadius = !available ? ringRadius : (locked ? ringRadius * 0.45f : ringRadius);
            currentRingRadius = targetRadius;
            DrawRing(to);
        }
    }

    /// <summary>隐藏（玩家走远 / 没有命中 / 场景切换中）。</summary>
    public void Hide()
    {
        if (line != null) line.enabled = false;
        if (ring != null) ring.enabled = false;
    }

    private void Build()
    {
        if (built) return;
        built = true;

        Material template = lineMaterialTemplate;
        if (template == null) template = Resources.Load<Material>("Core/CampusTeleportArc");
        if (template != null) material = new Material(template);
        else Debug.LogWarning("[CampusMapPointer] 找不到线条材质，指向射线将不可见。");

        line = CreateLine("MapPointerRay", 2, false);
        ring = CreateLine("MapPointerRing", Mathf.Max(8, ringSegments), true);
        Hide();
    }

    private LineRenderer CreateLine(string name, int positions, bool loop)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = loop;
        lr.positionCount = positions;
        lr.textureMode = LineTextureMode.Stretch;
        lr.numCapVertices = 2;
        lr.numCornerVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.startWidth = loop ? ringWidth : width;
        lr.endWidth = loop ? ringWidth : width * 0.6f;
        if (material != null) lr.sharedMaterial = material;
        lr.enabled = false;
        return lr;
    }

    private void DrawRing(Vector3 center)
    {
        if (ring == null) return;
        // 地图是水平的：圆环直接平躺在 XZ 平面上（不跟随命中面法线，读数更稳）
        Vector3 up = Vector3.up;
        int segments = ring.positionCount;
        for (int i = 0; i < segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * currentRingRadius;
            ring.SetPosition(i, center + offset + up * 0.002f);
        }
    }

    private void ApplyColor(Color c)
    {
        if (material == null) return;
        material.SetColor(BaseColorId, c);
        material.SetColor(ColorId, c);
    }
}

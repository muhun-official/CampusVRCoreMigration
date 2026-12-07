using UnityEngine;

/// <summary>
/// 地图上的一栋楼（挂在校园地图 FBX 的每个建筑子物体上）。
///
/// 职责只有三件，都是"表现"层面的：
/// 1. 记住自己的数据（中文名 / 目标场景 / 回大厅落点 / 强调色），由 <see cref="CampusMapTable"/>
///    在 Awake 时从 <see cref="CampusMapCatalog"/> 灌进来 —— 所以想改对应关系，改配置资产即可；
/// 2. 悬停时**抬升一点点**并改颜色（"这栋被选中了"的最直观反馈）；
/// 3. 未开放的楼保持暗色。
///
/// 为什么不换材质做高亮：22 栋楼共用 1 个材质（1 个 DrawCall 批次），
/// 换材质会拆批次；这里用 <see cref="MaterialPropertyBlock"/> 覆盖单栋的颜色，零额外开销。
/// </summary>
[DisallowMultipleComponent]
public sealed class CampusMapBuilding : MonoBehaviour
{
    [Header("数据（由地图台从配置表自动填入，一般不用手改）")]
    [Tooltip("FBX 里的节点名，如 A_library；生成工具自动填")]
    public string nodeName = "";
    [Tooltip("名牌显示名")]
    public string displayName = "";
    [Tooltip("目标场景名；留空 = 未开放")]
    public string sceneName = "";
    [Tooltip("回大厅落点（大厅里的空物体名）")]
    public string returnSpawn = "MapReturn";
    [Tooltip("名牌第二行备注（留空自动）")]
    public string note = "";
    [Tooltip("可进入时的强调色")]
    public Color accent = new Color(0.30f, 0.85f, 0.65f, 1f);
    [Tooltip("可选：这栋楼自己的全景照片（未开放时点开看）")]
    public Texture2D[] photos;

    [Header("表现")]
    [Tooltip("悬停时沿竖直方向抬起多少（米，世界尺度）")]
    public float hoverLift = 0.012f;
    [Tooltip("抬起动画的阻尼（越大越快）")]
    public float liftDamping = 14f;
    [Tooltip("悬停时混入强调色的比例（0~1）")]
    [Range(0f, 1f)] public float hoverTint = 0.55f;
    [Tooltip("未开放楼的颜色亮度系数")]
    [Range(0f, 1f)] public float unavailableBrightness = 0.55f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private Vector3 homeLocalPosition;
    private float parentScaleY = 1f;
    private Color baseColor = Color.white;
    private bool hovered;
    private float lift;

    /// <summary>名牌要用的名字（没配中文名就退回节点名）。</summary>
    public string DisplayName
    {
        get { return string.IsNullOrEmpty(displayName) ? nodeName : displayName; }
    }

    /// <summary>名牌副标题。</summary>
    public string Note
    {
        get
        {
            if (!string.IsNullOrEmpty(note)) return note;
            return IsAvailable ? "可进入" : "建设中";
        }
    }

    /// <summary>是否已接上场景。</summary>
    public bool IsAvailable { get { return !string.IsNullOrEmpty(sceneName); } }

    private void Awake()
    {
        Cache();
        ApplyTint();
        SnapLift();
    }

    private void OnEnable()
    {
        Cache();
        ApplyTint();
        SnapLift();
    }

    private void OnDisable()
    {
        hovered = false;
        lift = 0f;
        if (renderers != null && block != null)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].SetPropertyBlock(null);
            }
        }
        transform.localPosition = homeLocalPosition;
    }

    /// <summary>配置表 → 本组件（<see cref="CampusMapTable"/> 调用）。</summary>
    public void Configure(CampusMapCatalog.Entry entry)
    {
        if (entry == null) return;
        displayName = entry.displayName;
        sceneName = entry.sceneName;
        returnSpawn = string.IsNullOrEmpty(entry.returnSpawn) ? "MapReturn" : entry.returnSpawn;
        note = entry.note;
        accent = entry.accent;
        photos = entry.photos;
        ApplyTint();
    }

    /// <summary>悬停开关。</summary>
    public void SetHover(bool on)
    {
        if (hovered == on) return;
        hovered = on;
        ApplyTint();
    }

    /// <summary>取本栋楼的世界包围盒（名牌定位、拾取体生成都用它）。</summary>
    public bool TryGetWorldBounds(out Bounds bounds)
    {
        bounds = new Bounds(transform.position, Vector3.zero);
        if (renderers == null) Cache();
        if (renderers == null) return false;

        bool any = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || !r.enabled) continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return any;
    }

    private void Cache()
    {
        homeLocalPosition = transform.localPosition;
        if (renderers == null || renderers.Length == 0)
            renderers = GetComponentsInChildren<Renderer>(true);
        if (block == null) block = new MaterialPropertyBlock();

        // 抬升是"世界尺度"的，父级（建筑组）可能被竖向拉高过，这里换算一次
        parentScaleY = transform.parent != null ? Mathf.Abs(transform.parent.lossyScale.y) : 1f;
        if (parentScaleY < 0.0001f) parentScaleY = 1f;

        baseColor = Color.white;
        if (renderers != null)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r.sharedMaterial == null) continue;
                Material m = r.sharedMaterial;
                if (m.HasProperty(BaseColorId)) { baseColor = m.GetColor(BaseColorId); break; }
                if (m.HasProperty(ColorId)) { baseColor = m.GetColor(ColorId); break; }
            }
        }
    }

    /// <summary>按"是否可用 + 是否悬停"算出颜色，写进 MPB（不实例化材质）。</summary>
    private void ApplyTint()
    {
        if (renderers == null) return;

        Color c;
        Color emission = Color.black;

        if (!IsAvailable)
        {
            c = baseColor * Mathf.Clamp01(unavailableBrightness);
            if (hovered)
            {
                c = Color.Lerp(c, Color.white, 0.25f);
                emission = c * 0.15f;
            }
        }
        else if (hovered)
        {
            c = Color.Lerp(baseColor, accent, Mathf.Clamp01(hoverTint));
            c = Color.Lerp(c, Color.white, 0.12f);
            emission = accent * 0.45f;
        }
        else
        {
            c = baseColor;
        }
        c.a = 1f;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            block.SetColor(ColorId, c);
            block.SetColor(EmissionColorId, emission);
            r.SetPropertyBlock(block);
        }
    }

    private void SnapLift()
    {
        lift = 0f;
        transform.localPosition = homeLocalPosition;
    }

    private void Update()
    {
        float target = hovered ? hoverLift : 0f;
        if (Mathf.Approximately(lift, target)) return;

        float k = 1f - Mathf.Exp(-Mathf.Max(0.01f, liftDamping) * Time.deltaTime);
        lift = Mathf.Lerp(lift, target, k);
        if (Mathf.Abs(lift - target) < 0.0002f) lift = target;

        // 世界尺度 → 本物体局部尺度
        float localY = lift / parentScaleY;
        transform.localPosition = homeLocalPosition + Vector3.up * localY;
    }
}

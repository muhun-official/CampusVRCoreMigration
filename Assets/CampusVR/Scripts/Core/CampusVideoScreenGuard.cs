using System.Reflection;
using UnityEngine;

/// <summary>
/// 视频屏修复守卫（PICO 真机黑屏）。
///
/// 真机现象：VideoPlayer 确实在解码（frame 在走），但屏幕是全黑。
/// 定位到的两处原因：
/// 1) 屏幕 Quad 用的材质里 <c>_BaseMap</c> 没绑 RenderTexture（贴图为空）；
/// 2) 材质的 <c>_BaseColor</c> 是接近黑的 (0.06,0.07,0.08) —— 那是"未播放"时的底色，
///    而 URP Unlit 会用它去 **乘** <c>_BaseMap</c>，于是视频即使绑上了也只有 6% 亮度，
///    肉眼就是黑屏。
/// 另外 <c>GuideVideoPresenter</c> 直接改的是**共享材质资产**，在编辑器/打包环境下都可能被回滚。
///
/// 因此这里不再碰共享材质，而是：
/// - 克隆一份自己持有的材质实例挂到 Quad 上；
/// - 播放中：<c>_BaseMap/_MainTex/mainTexture</c> 绑 RenderTexture，<c>_BaseColor/_Color</c> 置白；
/// - 没在播：底色恢复成深色（保持"屏幕关闭"的观感）。
/// 每 0.25 秒巡检，幂等；修好时各打一条日志，便于真机排查。
/// </summary>
[DisallowMultipleComponent]
public sealed class CampusVideoScreenGuard : MonoBehaviour
{
    private const float CheckInterval = 0.25f;
    private const string ScreenMaterialResource = "Core/CampusVideoScreen";

    private static readonly Color OffColor = new Color(0.06f, 0.07f, 0.08f, 1f);
    private static readonly Color OnColor = Color.white;

    private static readonly FieldInfo TextureField =
        typeof(GuideVideoPresenter).GetField("texture", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

    private static readonly FieldInfo ScreenField =
        typeof(GuideVideoPresenter).GetField("screen", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

    private Material m_SourceMaterial;
    private Material m_OwnMaterial;
    private float m_NextCheck;
    private bool m_LoggedMaterial;
    private bool m_LoggedBind;
    private bool m_LoggedMissing;

    private void Start()
    {
        m_SourceMaterial = Resources.Load<Material>(ScreenMaterialResource);
        if (m_SourceMaterial == null)
            Debug.LogWarning("[CampusVideo] 找不到 Resources/" + ScreenMaterialResource +
                             "，视频屏可能黑屏。请运行菜单 CampusVR/修复运行时材质与 shader 裁剪。");
    }

    private void Update()
    {
        if (Time.unscaledTime < m_NextCheck) return;
        m_NextCheck = Time.unscaledTime + CheckInterval;
        Repair();
    }

    private void Repair()
    {
        GuideVideoPresenter[] presenters = Object.FindObjectsOfType<GuideVideoPresenter>(true);
        for (int i = 0; i < presenters.Length; i++)
        {
            GuideVideoPresenter presenter = presenters[i];
            if (presenter == null) continue;

            Transform screen = ScreenField != null ? ScreenField.GetValue(presenter) as Transform : null;
            if (screen == null) continue;                       // 还没播过，Quad 尚未创建

            RenderTexture rt = TextureField != null ? TextureField.GetValue(presenter) as RenderTexture : null;

            // 用自己持有的材质实例，避免改共享资产被回滚
            if (m_OwnMaterial == null)
            {
                Material source = presenter.screenMaterial != null ? presenter.screenMaterial : m_SourceMaterial;
                if (source == null)
                {
                    if (!m_LoggedMissing)
                    {
                        m_LoggedMissing = true;
                        Debug.LogWarning("[CampusVideo] 找不到视频屏材质（screenMaterial 与 Resources 都为空）。");
                    }
                    continue;
                }
                m_OwnMaterial = new Material(source);
                m_OwnMaterial.name = "CampusVideoScreen (Runtime)";
            }

            MeshRenderer renderer = screen.GetComponent<MeshRenderer>();
            if (renderer == null) continue;

            if (renderer.sharedMaterial != m_OwnMaterial)
            {
                renderer.sharedMaterial = m_OwnMaterial;
                if (!m_LoggedMaterial)
                {
                    m_LoggedMaterial = true;
                    Debug.Log("[CampusVideo] 视频屏已切换到自有材质实例（避免共享材质被回滚）。");
                }
            }

            if (rt != null)
            {
                // 播放中：绑 RT + 底色置白（否则视频会被 0.06 的底色乘成黑色）
                if (m_OwnMaterial.HasProperty("_BaseMap")) m_OwnMaterial.SetTexture("_BaseMap", rt);
                if (m_OwnMaterial.HasProperty("_MainTex")) m_OwnMaterial.SetTexture("_MainTex", rt);
                if (m_OwnMaterial.HasProperty("_BaseColor")) m_OwnMaterial.SetColor("_BaseColor", OnColor);
                if (m_OwnMaterial.HasProperty("_Color")) m_OwnMaterial.SetColor("_Color", OnColor);
                m_OwnMaterial.mainTexture = rt;

                if (!m_LoggedBind)
                {
                    m_LoggedBind = true;
                    Debug.Log("[CampusVideo] 已绑定 " + rt.name + "(" + rt.width + "x" + rt.height + ") 到视频屏并把底色置白。");
                }
            }
            else
            {
                // 没在播：恢复深色底
                if (m_OwnMaterial.HasProperty("_BaseColor")) m_OwnMaterial.SetColor("_BaseColor", OffColor);
                if (m_OwnMaterial.HasProperty("_Color")) m_OwnMaterial.SetColor("_Color", OffColor);
            }
        }
    }
}

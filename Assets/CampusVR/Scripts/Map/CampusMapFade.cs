using System.Collections;
using UnityEngine;

/// <summary>
/// 切场景时的黑场过渡（"淡出 → 换场景 → 淡入"）。
///
/// 实现要点：
/// - 一块 Unlit 半透明 quad，每帧挂到相机正前方（距离 = 相机近裁剪面 + 5 cm），
///   尺寸按相机 FOV 算，所以不管 PICO 的 near clip / FOV 是多少都能盖满视野；
/// - 过渡期间物体设为 `DontDestroyOnLoad`，切场景不会把它一起销毁，淡入能接着做；
/// - 淡出期间把玩家**钉在原地**（<c>CampusTeleportLocomotion</c> 也关掉），避免"黑屏时还能走"。
///
/// 用法：<c>CampusMapFade.Play(material, sceneName, spawn, 0.22f)</c>
/// 返回值 false 表示没有材质可用，调用方应直接切场景（退化为硬切）。
/// </summary>
[DisallowMultipleComponent]
public sealed class CampusMapFade : MonoBehaviour
{
    private const string RootName = "[CampusFade]";

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int ZTestId = Shader.PropertyToID("_ZTest");

    private Material material;
    private MeshRenderer quad;
    private float alpha;

    /// <summary>是否正在过渡（地图台据此吞掉输入）。</summary>
    public static bool IsPlaying { get; private set; }

    /// <summary>
    /// 淡出 → 切场景 → 淡入。返回 false 表示没材质、请调用方直接切场景。
    /// </summary>
    public static bool Play(Material fadeMaterial, string sceneName, string spawn, float duration)
    {
        if (fadeMaterial == null)
            return false;
        if (string.IsNullOrEmpty(sceneName))
            return false;

        CampusMapFade fade = FindOrCreate();
        if (fade == null) return false;

        fade.StartCoroutine(fade.CoPlay(fadeMaterial, sceneName, spawn, Mathf.Max(0.05f, duration)));
        return true;
    }

    private static CampusMapFade FindOrCreate()
    {
        CampusMapFade existing = Object.FindObjectOfType<CampusMapFade>();
        if (existing != null) return existing;

        GameObject go = new GameObject(RootName);
        Object.DontDestroyOnLoad(go);
        return go.AddComponent<CampusMapFade>();
    }

    private void Awake()
    {
        // 保证是根物体（DontDestroyOnLoad 只对根物体有效；预制体里就算挂在别的节点下也没事）
        if (transform.parent != null) transform.SetParent(null, true);
    }

    private IEnumerator CoPlay(Material fadeMaterial, string sceneName, string spawn, float duration)
    {
        IsPlaying = true;
        BuildQuad(fadeMaterial);

        yield return CoFade(1f, duration * 0.5f);
        CampusSceneRouter.Enter(sceneName, spawn);
        yield return null; // 等新场景加载
        yield return CoFade(0f, duration * 0.5f);

        IsPlaying = false;
        SetAlpha(0f);
        if (quad != null) quad.enabled = false;
    }

    private IEnumerator CoFade(float target, float seconds)
    {
        float from = alpha;
        float t = 0f;
        while (t < seconds)
        {
            t += Time.deltaTime;
            SetAlpha(Mathf.Lerp(from, target, seconds <= 0f ? 1f : Mathf.Clamp01(t / seconds)));
            yield return null;
        }
        SetAlpha(target);
    }

    private void BuildQuad(Material fadeMaterial)
    {
        if (material != null) Destroy(material);
        material = new Material(fadeMaterial);
        // 保证真的盖在前面：不写深度、挡不住任何深度测试、双面可见
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_Cull", 0f);
        material.SetFloat(ZTestId, (float)UnityEngine.Rendering.CompareFunction.Always);
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 100;

        if (quad == null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "CampusFadeQuad";
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            quad = go.GetComponent<MeshRenderer>();
            quad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            quad.receiveShadows = false;
        }
        quad.sharedMaterial = material;
        quad.enabled = alpha > 0.001f;
    }

    private void SetAlpha(float value)
    {
        alpha = Mathf.Clamp01(value);
        if (material != null)
        {
            Color c = new Color(0f, 0f, 0f, alpha);
            material.SetColor(BaseColorId, c);
            material.SetColor(ColorId, c);
        }
        if (quad != null) quad.enabled = alpha > 0.001f;
    }

    private void LateUpdate()
    {
        if (quad == null) return;

        Camera cam = ResolveCamera();
        if (cam == null) return;

        if (quad.transform.parent != cam.transform)
            quad.transform.SetParent(cam.transform, false);

        float distance = Mathf.Max(0.02f, cam.nearClipPlane + 0.05f);
        quad.transform.localPosition = new Vector3(0f, 0f, distance);
        quad.transform.localRotation = Quaternion.identity;

        // 按垂直 FOV 算高度，再乘 2.2 的余量，确保任何宽高比都盖满
        float height = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 2.2f;
        quad.transform.localScale = new Vector3(height, height, 1f);
    }

    private static Camera ResolveCamera()
    {
        Transform viewer = CampusVRCoreBootstrap.Viewer;
        if (viewer != null)
        {
            Camera c = viewer.GetComponent<Camera>();
            if (c != null) return c;
        }
        return Camera.main;
    }
}

using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// 地图台上"看某栋楼的全景照片"的预览球（未开放建筑用）。
///
/// 做法和走廊里的 `Sphere_Gallery` 一致，只是球体在运行时生成并**套在玩家头上**：
/// 1. 选中一栋没接场景的楼 → 在玩家当前位置生成一个双面 Unlit 全景球（默认半径 8 m，可调）；
/// 2. 玩家视角被钉在球心（复用 <c>XROrigin.MoveCameraToWorldLocation</c>，和
///    <see cref="CampusPanoramaLock"/> 是同一套），扣扳机翻页，按 B 退出；
/// 3. 退出时还原站位并销毁球体。
///
/// 照片来源优先级：配置表里这栋楼的 `photos` → 地图台上的总照片表（默认 36 张校园全景）。
/// 因为"哪张照片对应哪栋楼"没有现成数据，默认全部可用、任意楼都能翻全校园，后续按需补配置即可。
/// </summary>
[DisallowMultipleComponent]
public sealed class CampusMapPanoPreview : MonoBehaviour
{
    [Header("外观")]
    [Tooltip("全景球材质模板（双面 Unlit，建议直接用 Pano_Dormitory.mat），留空会自动建一个")]
    public Material sphereMaterialTemplate;
    [Tooltip("球体半径（米）；玩家在球心")]
    public float radius = 8f;

    [Header("照片")]
    [Tooltip("没有单独配置照片时用的总照片表（默认由生成工具填 36 张校园全景）")]
    public Texture2D[] defaultPhotos;

    [Header("提示")]
    [Tooltip("打开时的提示语（交给导游字幕；留空则不说）")]
    public string openHint = "全景预览：扣扳机切换照片，按 B 键返回地图。";
    [Tooltip("可选：当前照片序号字幕")]
    public TMPro.TMP_Text caption;

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int CullId = Shader.PropertyToID("_Cull");

    private GameObject sphere;
    private Material material;
    private Texture2D[] photos;
    private int index;
    private string title;

    private XROrigin origin;
    private CampusTourGuide guide;
    private Vector3 savedOriginPosition;
    private Quaternion savedOriginRotation;
    private bool open;

    /// <summary>是否正在看全景（地图台据此冻结指向与输入）。</summary>
    public bool IsOpen { get { return open; } }

    /// <summary>打开某栋楼的全景（<paramref name="list"/> 为空则用总照片表）。</summary>
    public void Open(string buildingName, Texture2D[] list)
    {
        if (open) Close();

        photos = (list != null && list.Length > 0) ? list : defaultPhotos;
        if (photos == null || photos.Length == 0)
        {
            Say((string.IsNullOrEmpty(buildingName) ? "这栋楼" : buildingName) + " 还没有全景照片。");
            return;
        }

        if (origin == null) origin = Object.FindObjectOfType<XROrigin>();
        if (origin == null || origin.Camera == null)
        {
            Debug.LogWarning("[CampusMapPano] 找不到 XR Origin，无法打开全景预览。");
            return;
        }

        title = buildingName;
        index = 0;
        BuildSphere();

        savedOriginPosition = origin.transform.position;
        savedOriginRotation = origin.transform.rotation;
        open = true;

        ApplyPhoto();
        Say(openHint);
    }

    /// <summary>关闭预览，还原站位。</summary>
    public void Close()
    {
        if (!open) return;
        open = false;

        if (origin != null)
            origin.transform.SetPositionAndRotation(savedOriginPosition, savedOriginRotation);

        if (sphere != null) sphere.SetActive(false);
        if (material != null) Destroy(material);
        material = null;
    }

    private void Update()
    {
        if (!open) return;

        if (CampusInput.ReturnPressed())
        {
            Close();
            return;
        }
        if (CampusInput.NextPressed())
        {
            index++;
            if (index >= photos.Length) index = 0;
            ApplyPhoto();
        }
    }

    private void LateUpdate()
    {
        if (!open || origin == null || sphere == null) return;
        origin.MoveCameraToWorldLocation(sphere.transform.position);
    }

    private void BuildSphere()
    {
        if (sphere == null)
        {
            sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "CampusPanoPreviewSphere";
            Collider col = sphere.GetComponent<Collider>();
            if (col != null) Destroy(col);

            MeshRenderer mr = sphere.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        if (material == null)
        {
            Material template = sphereMaterialTemplate;
            if (template == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader != null)
                {
                    template = new Material(shader);
                    template.SetFloat(CullId, 0f); // 双面
                }
            }
            if (template == null)
            {
                Debug.LogWarning("[CampusMapPano] 没有可用的全景球材质（请在 Inspector 指定 Pano_Dormitory.mat）。");
                return;
            }
            material = new Material(template);
            material.SetFloat(CullId, 0f);
        }

        MeshRenderer renderer = sphere.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;

        Transform viewer = CampusVRCoreBootstrap.Viewer;
        Vector3 center = viewer != null ? viewer.position : transform.position;
        sphere.transform.SetPositionAndRotation(center, Quaternion.identity);
        sphere.transform.localScale = Vector3.one * (radius * 2f);
        sphere.SetActive(true);
    }

    private void ApplyPhoto()
    {
        if (photos == null || photos.Length == 0) return;
        Texture2D tex = photos[Mathf.Clamp(index, 0, photos.Length - 1)];
        if (material != null && tex != null)
        {
            material.SetTexture(BaseMapId, tex);
            material.SetTexture(MainTexId, tex);
        }
        if (caption != null)
            caption.text = (string.IsNullOrEmpty(title) ? "全景预览" : title) + "  " + (index + 1) + "/" + photos.Length;
    }

    private void Say(string line)
    {
        if (string.IsNullOrEmpty(line)) return;
        if (guide == null) guide = Object.FindObjectOfType<CampusTourGuide>();
        if (guide != null) guide.Say(line);
        else Debug.Log("[CampusMapPano] " + line);
    }
}

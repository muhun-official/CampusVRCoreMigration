using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 全景照片浏览球（数据驱动，无运行时生成）：
/// 玩家进入 radius 范围后按 N(或右手主键) 切换下一张；photos 在 Inspector 直接增删/排序。
/// 球体材质用双面 Unlit，相机在球内时能看到完整全景。
/// </summary>
public sealed class CampusGalleryViewer : MonoBehaviour
{
    [Header("触发")]
    [Tooltip("玩家与该物体距离小于该值(米)时才响应切换")]
    public float radius = 4.3f;

    [Header("照片")]
    [Tooltip("照片纹理列表（从 Project 直接拖入，顺序即播放顺序）")]
    public List<Texture2D> photos = new List<Texture2D>();
    [Tooltip("true=到最后一张后回到第一张循环")]
    public bool loop = true;

    [Header("显示")]
    [Tooltip("被切换纹理的渲染器（默认本物体的 MeshRenderer）")]
    public Renderer target;
    [Tooltip("可选：当前照片名称/序号字幕(TextMeshPro)")]
    public TMPro.TMP_Text caption;
    [Tooltip("字幕前缀，如“校园掠影 3/37：”")]
    public string captionPrefix = "";

    private int index;

    private void Awake()
    {
        if (target == null) target = GetComponent<Renderer>();
        if (photos != null && photos.Count > 0 && target != null)
        {
            // 初始显示列表第一张（Editor 里拖好即可预览）
            target.material.mainTexture = photos[0];
        }
    }

    private void Update()
    {
        Transform viewer = CampusVRCoreBootstrap.Viewer;
        if (viewer == null || target == null || photos == null || photos.Count == 0)
            return;

        if (Vector3.Distance(viewer.position, transform.position) <= radius && CampusInput.NextPressed())
        {
            index++;
            if (index >= photos.Count)
                index = loop ? 0 : photos.Count - 1;
            target.material.mainTexture = photos[index];
            if (caption != null)
                caption.text = captionPrefix + (index + 1) + "/" + photos.Count;
        }
    }
}

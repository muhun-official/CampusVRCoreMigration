using TMPro;
using UnityEngine;

/// <summary>
/// 全景场景里的一个可点方块（缩略图 / 上一张 / 下一张 / 回大厅）。
///
/// 为什么用 3D 方块而不是 uGUI：本工程全项目没有一个 XR UI 输入模块
/// （没有 XRUIInputModule / TrackedDeviceGraphicRaycaster），现有交互一律是
/// "物理射线 + CampusInput 取边沿"。这里沿用同一套，PICO 真机行为可预测。
///
/// 每个按钮持有自己的材质实例，所以悬停只需要改自己的 _BaseColor，互不影响。
/// </summary>
[DisallowMultipleComponent]
public sealed class CampusPanoButton : MonoBehaviour
{
    public enum Kind
    {
        Thumbnail = 0,
        Prev = 1,
        Next = 2,
        Back = 3
    }

    [Tooltip("按钮类型")]
    public Kind kind = Kind.Thumbnail;
    [Tooltip("缩略图按钮：它当前显示的是第几张")]
    public int index;

    public Renderer body;
    public TMP_Text label;

    [Tooltip("常态色（会被乘到贴图上，白=原色）")]
    public Color idleColor = new Color(0.82f, 0.85f, 0.9f, 1f);
    [Tooltip("悬停色")]
    public Color hoverColor = new Color(1f, 1f, 1f, 1f);
    [Tooltip("悬停时的缩放倍数")]
    public float hoverScale = 1.08f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private Material material;
    private Vector3 baseScale;
    private bool hovered;

    /// <summary>由 <see cref="CampusPanoGallery"/> 在生成按钮时调用（根物体缩放保持 1）。</summary>
    public void Init(Material instance)
    {
        material = instance;
        baseScale = transform.localScale;
        Apply(false);
    }

    public void SetHover(bool on)
    {
        if (hovered == on) return;
        hovered = on;
        Apply(on);
    }

    /// <summary>换贴图（缩略图滑动时用）。</summary>
    public void SetTexture(Texture2D texture)
    {
        if (material == null || texture == null) return;
        material.SetTexture("_BaseMap", texture);
        material.SetTexture("_MainTex", texture);
    }

    /// <summary>换文字（上一张/下一张/回大厅）。</summary>
    public void SetLabel(string text)
    {
        if (label != null) label.text = text;
    }

    private void Apply(bool on)
    {
        if (material != null)
        {
            Color c = on ? hoverColor : idleColor;
            material.SetColor(BaseColorId, c);
            material.SetColor(ColorId, c);
        }
        transform.localScale = baseScale * (on ? Mathf.Max(1f, hoverScale) : 1f);
    }
}

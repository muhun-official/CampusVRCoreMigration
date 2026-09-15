using UnityEngine;

/// <summary>
/// 世界空间 UI 面板自适应：让面板尺寸跟着 TextMeshPro 文字走，并把文字统一到固定字高。
/// 用法：挂在标牌/对话框/传送门标签的**根物体**上，指定 text（TMP）与 panels（面板子物体），
/// 面板会按“文字实际大小 + 留白”自动缩放，无需手调。
/// </summary>
public sealed class CampusPanelFitter : MonoBehaviour
{
    [Header("内容")]
    [Tooltip("要参与测量的 TextMeshPro 文本")]
    public TMPro.TMP_Text text;

    [Header("自动缩放的面板")]
    [Tooltip("这些面板会按文字大小自动缩放（通常：白底 + 描边）")]
    public Transform[] panels;

    [Tooltip("面板左右额外留白(米)")]
    public float paddingX = 0.28f;
    [Tooltip("面板上下额外留白(米)")]
    public float paddingY = 0.22f;

    [Header("文字尺寸")]
    [Tooltip("目标单字高度(米)；面板与文字都会按它统一")]
    public float charHeight = 0.075f;
    [Tooltip("行距系数")]
    public float lineSpacing = 1.25f;
    [Tooltip("第 2 个及以后面板每层外扩的尺寸(米)，用于让描边露出来")]
    public float outlineExtra = 0.12f;

    private string lastText;

    private void LateUpdate()
    {
        if (text == null) return;
        if (text.text == lastText) return;
        lastText = text.text;
        Apply();
    }

    /// <summary>立即按当前文字重算文字缩放与面板尺寸。</summary>
    public void Apply()
    {
        if (text == null || string.IsNullOrEmpty(text.text)) return;

        text.ForceMeshUpdate();
        Vector2 pref = text.GetPreferredValues(text.text);
        if (pref.x <= 0.0001f || pref.y <= 0.0001f) return;

        int lines = 1;
        for (int i = 0; i < text.text.Length; i++) if (text.text[i] == '\n') lines++;

        float lineH = pref.y / lines;
        float s = (charHeight * lineSpacing) / Mathf.Max(0.0001f, lineH);
        text.transform.localScale = Vector3.one * s;

        float worldW = pref.x * s;
        float worldH = pref.y * s;
        if (panels == null) return;
        for (int i = 0; i < panels.Length; i++)
        {
            Transform p = panels[i];
            if (p == null) continue;
            // 第一个面板是内层（白底），其后的（描边等）依次外扩 outlineExtra，保证描边可见
            float extra = outlineExtra * i;
            p.localScale = new Vector3(worldW + paddingX + extra, worldH + paddingY + extra, 1f);
        }
    }
}

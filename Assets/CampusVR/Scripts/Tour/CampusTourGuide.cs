using UnityEngine;

/// <summary>
/// 校园导览导游立绘控制器。
/// - 立绘(SpriteRenderer)默认朝向相机(Billboard)，可关。
/// - expressions 预留多张动作差分立绘，SetExpression(0..n) 切换。
/// - stations 是场景里的"导游站"空物体，导游自动在站间移动；也可用 GotoStation 指定。
/// - 字幕用 TextMeshPro（字体资产 Assets/CampusVR/Fonts/AlibabaPuHuiTi SDF.asset，动态图集）。
/// - 面板尺寸由 CampusPanelFitter 按文字自动计算。
/// - voice / voiceLines 预留语音位（目前无语音素材，接上即可用）。
/// </summary>
public sealed class CampusTourGuide : MonoBehaviour
{
    [Header("立绘")]
    [Tooltip("SpriteRenderer 立绘（人物脚底对准本物体原点）")]
    public SpriteRenderer portrait;
    [Tooltip("动作差分立绘，0 为默认；SetExpression(index) 切换")]
    public Sprite[] expressions;
    [Tooltip("立绘是否始终面向玩家相机")]
    public bool billboard = true;
    [Tooltip("转向插值速度")]
    public float turnSpeed = 6f;

    [Header("字幕与语音")]
    [Tooltip("人物前方的字幕（TextMeshPro；字体资产：Fonts/AlibabaPuHuiTi SDF.asset）")]
    public TMPro.TMP_Text subtitle;
    [TextArea(1, 3)]
    [Tooltip("开场默认台词")]
    public string defaultLine = "你好，欢迎来到校园导览！";
    [Tooltip("字幕每行最多字符数（0=不自动换行）")]
    public int wrapChars = 14;
    [Tooltip("语音播放器（预留）")]
    public AudioSource voice;
    [Tooltip("语音台词（预留，与 expressions/检查点对应）")]
    public AudioClip[] voiceLines;

    [Header("对话框")]
    [Tooltip("无文字时自动隐藏字幕与对话框")]
    public bool hideDialogWhenEmpty = true;
    [Tooltip("面板自适应组件（留空则在本物体或子物体上自动查找；尺寸由它按文字计算）")]
    public CampusPanelFitter panelFitter;

    [Header("站位移动")]
    [Tooltip("导游站（场景中的空物体）；留空则不移动")]
    public Transform[] stations;
    [Tooltip("站间移动速度")]
    public float moveSpeed = 1.6f;
    [Tooltip("true=自动依序拜访所有站后回到开头(演示)；false=只停在 GotoStation 指定的站")]
    public bool autoVisit = true;
    [Tooltip("到站停留秒数")]
    public float dwellSeconds = 2.5f;

    private int stationIndex;
    private float idleTimer;
    private Transform cam;

    private void Awake()
    {
        cam = Camera.main != null ? Camera.main.transform : null;
        if (panelFitter == null) panelFitter = GetComponentInChildren<CampusPanelFitter>(true);
        if (portrait != null) SetExpression(0);
        if (subtitle != null && !string.IsNullOrEmpty(defaultLine)) Say(defaultLine);
    }

    private void LateUpdate()
    {
        if (billboard)
        {
            // 视角来源：优先用引导器提供的玩家视角（VR 头显相机），退化为 Camera.main。
            Transform viewer = CampusVRCoreBootstrap.Viewer;
            if (viewer == null)
            {
                if (cam == null && Camera.main != null) cam = Camera.main.transform;
                viewer = cam;
            }
            if (viewer != null)
            {
                // TextMesh / Sprite 的正面朝 -Z：让自身 +Z 背对相机，子物体保持 identity 旋转即可正对相机。
                Vector3 away = transform.position - viewer.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.0001f)
                {
                    Quaternion target = Quaternion.LookRotation(away.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, target, turnSpeed * Time.deltaTime);
                }
            }
        }
        MoveBetweenStations();
    }

    private void MoveBetweenStations()
    {
        if (stations == null || stations.Length == 0) return;
        int last = autoVisit ? stations.Length - 1 : stationIndex;
        if (stationIndex > last) stationIndex = last;
        Transform target = stations[stationIndex];
        if (target == null) return;

        float d = Vector3.Distance(transform.position, target.position);
        if (d > 0.05f)
        {
            transform.position = Vector3.MoveTowards(transform.position, target.position, moveSpeed * Time.deltaTime);
            idleTimer = 0f;
        }
        else
        {
            idleTimer += Time.deltaTime;
            if (idleTimer >= dwellSeconds)
            {
                idleTimer = 0f;
                if (autoVisit)
                {
                    stationIndex = (stationIndex + 1) % stations.Length;
                }
            }
        }
    }

    /// <summary>显示一句导游词（自动按 wrapChars 换行；面板尺寸交给 CampusPanelFitter 自适应）。</summary>
    public void Say(string text)
    {
        if (subtitle == null) return;
        string wrapped = string.IsNullOrEmpty(text) ? string.Empty : Wrap(text, wrapChars);
        bool hasText = !string.IsNullOrEmpty(wrapped);
        subtitle.text = wrapped;
        subtitle.gameObject.SetActive(hideDialogWhenEmpty ? hasText : true);
        if (hasText && panelFitter != null) panelFitter.Apply();
    }

    /// <summary>按每行 wrapChars 个字符折行（保留原有换行）。0 表示不折行。</summary>
    private static string Wrap(string text, int perLine)
    {
        if (perLine <= 0) return text;
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        string[] paragraphs = text.Split('\n');
        for (int p = 0; p < paragraphs.Length; p++)
        {
            if (p > 0) sb.Append('\n');
            string seg = paragraphs[p];
            for (int i = 0; i < seg.Length; i += perLine)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(seg, i, System.Math.Min(perLine, seg.Length - i));
            }
        }
        return sb.ToString();
    }

    /// <summary>隐藏字幕与对话框。</summary>
    public void ClearLine()
    {
        if (subtitle != null) subtitle.gameObject.SetActive(false);
    }

    /// <summary>切换到某张差分立绘（越界则忽略）。</summary>
    public void SetExpression(int index)
    {
        if (portrait == null || expressions == null || expressions.Length == 0) return;
        if (index >= 0 && index < expressions.Length && expressions[index] != null)
            portrait.sprite = expressions[index];
    }

    /// <summary>播放语音（voiceLines 按下标，越界忽略）。</summary>
    public void PlayVoice(int index)
    {
        if (voice == null || voiceLines == null) return;
        if (index >= 0 && index < voiceLines.Length && voiceLines[index] != null)
        {
            voice.clip = voiceLines[index];
            voice.Play();
        }
    }

    /// <summary>直接播一段 AudioClip（检查点传入自己的 voiceLine）。</summary>
    public void PlayClip(AudioClip clip)
    {
        if (voice != null && clip != null)
        {
            voice.clip = clip;
            voice.Play();
        }
    }

    /// <summary>移动到第 i 个站（0 起）。</summary>
    public void GotoStation(int index)
    {
        if (stations == null || stations.Length == 0) return;
        stationIndex = Mathf.Clamp(index, 0, stations.Length - 1);
        idleTimer = 0f;
    }

    /// <summary>下一个站（演示推进用）。</summary>
    public void NextStation()
    {
        if (stations == null || stations.Length == 0) return;
        stationIndex = (stationIndex + 1) % stations.Length;
        idleTimer = 0f;
    }

    private void OnDrawGizmosSelected()
    {
        if (stations == null) return;
        Gizmos.color = Color.cyan;
        foreach (Transform s in stations)
        {
            if (s != null) Gizmos.DrawWireSphere(s.position, 0.15f);
        }
    }
}

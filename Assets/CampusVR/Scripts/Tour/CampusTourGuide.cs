using UnityEngine;

/// <summary>
/// 校园导览的"导游本体"：只管表现与移动，不含讲解内容。
///
/// - 讲解内容（台词/视频/走位/表情）全部交给引导流程（GuideFlow）驱动，
///   本类只提供被调用的能力：Say / SetExpression / PlayClip / MoveTo / GotoStation。
/// - stations 是导游可站的路点；流程的 MoveGuide 动作按数组下标或直接给 Transform 调用。
/// - 立绘(Billboard)、字幕（TextMeshPro + 动态图集）、对话框尺寸（CampusPanelFitter）都在这里。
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
    [Tooltip("开场默认台词（流程接管后会被第一句台词覆盖）")]
    public string defaultLine = "你好，欢迎来到校园导览！";
    [Tooltip("字幕每行最多字符数（0=不自动换行）")]
    public int wrapChars = 14;
    [Tooltip("语音播放器（引导流程的 PlayVoice 动作用它）")]
    public AudioSource voice;

    [Header("对话框")]
    [Tooltip("无文字时自动隐藏字幕与对话框")]
    public bool hideDialogWhenEmpty = true;
    [Tooltip("面板自适应组件（留空则在本物体或子物体上自动查找；尺寸由它按文字计算）")]
    public CampusPanelFitter panelFitter;

    [Header("走位路点")]
    [Tooltip("导游站（场景中的空物体）；流程的 MoveGuide 按数组下标取用")]
    public Transform[] stations;
    [Tooltip("移动速度")]
    public float moveSpeed = 1.6f;

    private int stationIndex;
    private Transform cam;
    private Transform walkTarget;
    private Vector3 walkPosition;
    private bool hasWalkPosition;
    private float walkSpeed;
    private bool holdPosition;
    private Vector3 moveDir;

    private void Awake()
    {
        cam = Camera.main != null ? Camera.main.transform : null;
        if (panelFitter == null) panelFitter = GetComponentInChildren<CampusPanelFitter>(true);
        if (portrait != null) SetExpression(0);
        if (subtitle != null && !string.IsNullOrEmpty(defaultLine)) Say(defaultLine);
    }

    private void LateUpdate()
    {
        MoveBetweenStations();
        if (billboard) UpdateFacing();
    }

    /// <summary>
    /// 朝向：走路时朝行进方向（避免"倒着走"），站定时面向玩家。
    /// 约定：TextMesh / Sprite 正面在 -Z，所以根物体 +Z 指向"面向"的反方向。
    /// </summary>
    private void UpdateFacing()
    {
        // 视角来源：优先用引导器提供的玩家视角（VR 头显相机），退化为 Camera.main。
        Transform viewer = CampusVRCoreBootstrap.Viewer;
        if (viewer == null)
        {
            if (cam == null && Camera.main != null) cam = Camera.main.transform;
            viewer = cam;
        }
        if (viewer == null) return;

        Vector3 desiredForward;
        if (IsMoving && moveDir.sqrMagnitude > 0.0001f)
            desiredForward = -moveDir;                                  // 面朝行进方向
        else
            desiredForward = transform.position - viewer.position;      // 站定面向玩家

        desiredForward.y = 0f;
        if (desiredForward.sqrMagnitude < 0.0001f) return;
        Quaternion target = Quaternion.LookRotation(desiredForward.normalized, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, target, turnSpeed * Time.deltaTime);
    }

    private void MoveBetweenStations()
    {
        Vector3 destination;
        if (!TryGetDestination(out destination))
        {
            moveDir = Vector3.zero;
            return;
        }

        Vector3 delta = destination - transform.position;
        delta.y = 0f;
        float distance = delta.magnitude;
        if (distance < 0.02f)
        {
            moveDir = Vector3.zero;
            return;
        }

        moveDir = delta / distance;
        float speed = walkSpeed > 0f ? walkSpeed : moveSpeed;
        transform.position += moveDir * Mathf.Min(speed * Time.deltaTime, distance);
    }

    /// <summary>当前移动目标：直接目标点 > 指定 Transform > 站位数组（被 StopMoving 按住时没有）。</summary>
    private bool TryGetDestination(out Vector3 destination)
    {
        if (walkTarget != null)
        {
            destination = walkTarget.position;
            return true;
        }
        if (hasWalkPosition)
        {
            destination = walkPosition;
            return true;
        }
        if (!holdPosition && stations != null && stations.Length > 0)
        {
            Transform station = stations[Mathf.Clamp(stationIndex, 0, stations.Length - 1)];
            if (station != null)
            {
                destination = station.position;
                return true;
            }
        }
        destination = transform.position;
        return false;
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

    /// <summary>直接播一段 AudioClip（引导流程的 PlayVoice 动作调用）。</summary>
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
        walkTarget = null;
        hasWalkPosition = false;
        holdPosition = false;
        stationIndex = Mathf.Clamp(index, 0, stations.Length - 1);
    }

    /// <summary>引导流程用：直接走向一个 Transform（跟随玩家时也走这个）。</summary>
    public void MoveTo(Transform target)
    {
        walkTarget = target;
        hasWalkPosition = false;
        holdPosition = false;
        walkSpeed = moveSpeed;
    }

    /// <summary>走向一个世界坐标点（导游跟随用）。</summary>
    public void MoveTo(Vector3 position)
    {
        MoveTo(position, moveSpeed);
    }

    /// <summary>走向一个世界坐标点，并指定这一段的移动速度。</summary>
    public void MoveTo(Vector3 position, float speed)
    {
        walkTarget = null;
        walkPosition = position;
        hasWalkPosition = true;
        holdPosition = false;
        walkSpeed = speed > 0f ? speed : moveSpeed;
    }

    /// <summary>停止走位并原地站好（不会自动走回站位）。</summary>
    public void StopMoving()
    {
        walkTarget = null;
        hasWalkPosition = false;
        holdPosition = true;
        walkSpeed = moveSpeed;
    }

    /// <summary>导游是否还在走向目标点（流程等走位完成用）。</summary>
    public bool IsWalking
    {
        get
        {
            Vector3 destination;
            return TryGetDestination(out destination) && Vector3.Distance(transform.position, destination) > 0.06f;
        }
    }

    /// <summary>导游这一刻是否在移动（朝向用：移动时朝行进方向）。</summary>
    public bool IsMoving
    {
        get
        {
            Vector3 destination;
            return TryGetDestination(out destination) && (destination - transform.position).sqrMagnitude > 0.0004f;
        }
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

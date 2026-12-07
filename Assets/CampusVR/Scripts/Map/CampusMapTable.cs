using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 大厅"校园地图台"的主控：把 3D 沙盘地图变成唯一的传送入口。
///
/// 交互（PICO 手柄 / 编辑器）：
/// - 站在台前（默认 3.6 m 内）→ 右手柄（或头显）射出一条细线；
/// - 指到某栋楼 → 楼体抬起 + 变色 + 头顶浮出名牌；
/// - 在同一栋楼上停留 <see cref="lockSeconds"/> 秒 → 落点圆环收拢（"已锁定"）；
/// - 按主键（A / 键盘 T，与 <see cref="CampusInput.InteractPressed"/> 一致）→ 可进入的楼：淡出并进入它的场景；
///   未开放的楼：打开它的全景照片预览（见 <see cref="CampusMapPanoPreview"/>）。
///
/// 为什么"停留够久才能按 A"：主键 A 在本工程里同时被检查点确认、全景锁定使用，
/// 玩家走过路过手一抖就切场景的体验很糟，所以加了一道锁定门槛。
///
/// 相关：<see cref="CampusMapCatalog"/>（建筑 ↔ 场景的配置）、<see cref="CampusMapBuilding"/>（单栋楼表现）、
/// <see cref="CampusMapPointer"/>（指向视觉）、<see cref="CampusMapFade"/>（黑场过渡）、
/// <see cref="CampusSceneRouter"/>（实际切场景）。
/// </summary>
[DisallowMultipleComponent]
public sealed class CampusMapTable : MonoBehaviour
{
    [Header("数据（唯一配置源）")]
    [Tooltip("建筑 ↔ 场景对应表；留空则只用预制体上每栋楼自己的字段")]
    public CampusMapCatalog catalog;

    [Header("判定（米）")]
    [Tooltip("玩家离台中心多近才允许指向")]
    public float activateRadius = 3.6f;
    [Tooltip("手柄射线最长多少米（要够得着站在判定范围边缘时的最远那栋楼）")]
    public float maxRayDistance = 4.5f;
    [Tooltip("在同一栋楼上停留多久才允许按 A（防手抖）")]
    public float lockSeconds = 0.3f;
    [Tooltip("进入判定范围后多少秒内忽略按键（防上一场景的按键残留）")]
    public float inputGraceSeconds = 0.35f;
    [Tooltip("手柄射线没指中时，是否用视线射线兜底（编辑器验收、或低头看桌面时很省力）")]
    public bool gazeFallback = true;

    [Header("盘面朝向")]
    [Tooltip("盘面自动转向玩家（地图上方=远侧），走位换角度不用绕桌")]
    public bool autoFacePlayer = true;
    [Tooltip("转向的吸附步进（度）；90 = 只朝四个方向，0 = 连续跟随")]
    public float faceStepDegrees = 90f;
    [Tooltip("转向阻尼，越大越快")]
    public float faceDamping = 5f;
    [Tooltip("要旋转的盘面（留空自动找子物体 MapPlate）")]
    public Transform rotateRoot;

    [Header("抓握旋转（侧键）")]
    [Tooltip("按住侧键可以在水平面上抓着沙盘转（会关掉自动朝向，按 B 交还）")]
    public bool allowGrabRotate = true;
    [Tooltip("拖动角度的增益：1 = 手柄绕台心转多少就转多少")]
    [Range(0.2f, 3f)] public float grabRotateGain = 1f;

    [Header("名牌")]
    [Tooltip("悬停名牌（TMP）；留空会运行时自动建一个")]
    public TMP_Text hoverLabel;
    [Tooltip("名牌单字高度（米）。TMP 世界空间的字号不是米，统一按这个目标值缩放")]
    public float labelCharHeight = 0.05f;
    [Tooltip("名牌底面高出楼顶多少米")]
    public float labelRise = 0.04f;

    [Header("切换")]
    [Tooltip("黑场过渡材质（URP Unlit 半透明）；留空 = 硬切场景")]
    public Material fadeMaterial;
    [Tooltip("过渡总时长（秒），淡出/淡入各一半")]
    public float fadeSeconds = 0.25f;

    [Header("未开放楼：全景预览")]
    [Tooltip("全景预览组件（留空自动在本物体上找/建）")]
    public CampusMapPanoPreview panoPreview;
    [Tooltip("全景照片库：未开放的楼会按名字从这里挑照片（图书馆→图书馆1楼/内部…）")]
    public CampusPanoLibrary panoLibrary;
    [Tooltip("楼里没单独配照片、也没在库里匹配到时用的总照片表")]
    public Texture2D[] fallbackPhotos;

    [Header("引用（留空自动找）")]
    [Tooltip("指向射线的视觉组件")]
    public CampusMapPointer pointer;

    private readonly Dictionary<string, CampusMapBuilding> index = new Dictionary<string, CampusMapBuilding>();
    private readonly RaycastHit[] hits = new RaycastHit[12];

    private CampusMapBuilding hovered;
    private float hoveredTime;
    private float enteredRangeAt = -1f;
    private bool busy;
    private bool grabbing;
    private Vector3 grabLastPosition;
    private string lastLabelText;

    private void Awake()
    {
        ResolveRefs();
        RebuildIndex();
    }

    private void Start()
    {
        HideAll();
    }

    /// <summary>重新读配置表（改了配置资产后想热更可手动调）。</summary>
    public void RebuildIndex()
    {
        index.Clear();

        CampusMapBuilding[] all = GetComponentsInChildren<CampusMapBuilding>(true);
        for (int i = 0; i < all.Length; i++)
        {
            CampusMapBuilding b = all[i];
            if (b == null) continue;

            string raw = !string.IsNullOrEmpty(b.nodeName) ? b.nodeName : b.name;
            string key = CampusMapCatalog.Normalize(raw);
            if (key.Length == 0) continue;
            if (index.ContainsKey(key)) continue;
            index[key] = b;

            CampusMapCatalog.Entry entry = catalog != null ? catalog.Find(raw) : null;
            if (entry != null) b.Configure(entry);
            else if (string.IsNullOrEmpty(b.displayName)) b.displayName = b.name;
        }

        if (index.Count == 0)
            Debug.LogWarning("[CampusMap] 地图台子物体里没找到任何 CampusMapBuilding —— 先跑一次 " +
                             "Tools > CampusVR > 地图 > ① 生成地图台预制体。");
    }

    private void ResolveRefs()
    {
        if (rotateRoot == null)
        {
            Transform plate = transform.Find("MapPlate");
            if (plate != null) rotateRoot = plate;
        }

        if (pointer == null) pointer = GetComponentInChildren<CampusMapPointer>(true);
        if (pointer == null)
        {
            GameObject go = new GameObject("Pointer");
            go.transform.SetParent(transform, false);
            pointer = go.AddComponent<CampusMapPointer>();
        }

        if (panoPreview == null) panoPreview = GetComponentInChildren<CampusMapPanoPreview>(true);
    }

    private void Update()
    {
        if (busy || CampusMapFade.IsPlaying)
        {
            HideAll();
            return;
        }

        if (panoPreview != null && panoPreview.IsOpen)
        {
            HideAll();
            return;
        }

        Transform viewer = CampusVRCoreBootstrap.Viewer;
        if (viewer == null)
        {
            HideAll();
            return;
        }

        UpdateFacing(viewer);

        if (Vector3.Distance(viewer.position, transform.position) > activateRadius)
        {
            ClearHover();
            HideAll();
            enteredRangeAt = -1f;
            return;
        }

        if (enteredRangeAt < 0f) enteredRangeAt = Time.time;

        Transform hand = CampusHands.Right;
        if (hand == null)
        {
            HideAll();
            return;
        }

        // B：把"抓乱了"的盘面交还给自动朝向
        if (CampusInput.BackPressed() && !autoFacePlayer)
        {
            autoFacePlayer = true;
            grabbing = false;
            Debug.Log("[CampusMap] 沙盘恢复自动朝向。");
        }

        // 侧键按住 = 抓住沙盘：围着台心左右拖，盘面跟着转（会关掉自动朝向）
        HandleGrab(hand);
        if (grabbing)
        {
            ClearHover();
            HideAll();
            return;
        }

        Ray handRay = new Ray(hand.position, hand.forward);
        RaycastHit hit;
        Vector3 rayFrom = hand.position;
        CampusMapBuilding target = FindBuilding(handRay, out hit);

        // 注视兜底：手柄没指中时，用视线射线再试一次。
        // 两个原因：1) 编辑器里模拟器的手柄是水平朝向，指不到 0.95 m 高的桌面；
        //           2) 真机上"低头看着桌面直接按 A"是最省力的姿势。
        if (target == null && gazeFallback && viewer != hand)
        {
            Ray gazeRay = new Ray(viewer.position, viewer.forward);
            RaycastHit gazeHit;
            CampusMapBuilding gazeTarget = FindBuilding(gazeRay, out gazeHit);
            if (gazeTarget != null)
            {
                target = gazeTarget;
                hit = gazeHit;
                rayFrom = viewer.position;
            }
        }

        if (target != hovered)
        {
            if (hovered != null) hovered.SetHover(false);
            hovered = target;
            hoveredTime = 0f;
            if (hovered != null) hovered.SetHover(true);
        }
        else if (hovered != null)
        {
            hoveredTime += Time.deltaTime;
        }

        if (hovered == null)
        {
            HidePointer();
            HideLabel();
            return;
        }

        bool locked = hoveredTime >= lockSeconds;
        if (pointer != null) pointer.Show(rayFrom, hit.point, hovered.IsAvailable, locked);
        UpdateLabel(viewer);
        HandleInput(locked);
    }

    /// <summary>
    /// 按住侧键（Grip）抓转沙盘：把手柄在水平面上绕着台心拖动，盘面跟着转。
    /// 一旦抓过就关掉"自动朝向玩家"，否则两者会打架；按 B 可以交还自动朝向。
    /// </summary>
    private void HandleGrab(Transform hand)
    {
        if (!allowGrabRotate || rotateRoot == null)
        {
            grabbing = false;
            return;
        }

        if (!CampusInput.GrabHeld())
        {
            grabbing = false;
            return;
        }

        if (!grabbing)
        {
            grabbing = true;
            grabLastPosition = hand.position;
            autoFacePlayer = false;          // 手动摆过就别再自己转回去
            return;
        }

        Vector3 a = grabLastPosition - transform.position;
        Vector3 b = hand.position - transform.position;
        a.y = 0f;
        b.y = 0f;
        if (a.sqrMagnitude > 0.0004f && b.sqrMagnitude > 0.0004f)
        {
            float delta = Vector3.SignedAngle(a, b, Vector3.up);
            if (Mathf.Abs(delta) > 0.01f)
                rotateRoot.Rotate(0f, delta * grabRotateGain, 0f, Space.World);
        }
        grabLastPosition = hand.position;
    }

    private void HandleInput(bool locked)
    {
        if (hovered == null || !locked) return;
        if (Time.time - enteredRangeAt < inputGraceSeconds) return;

        if (!CampusInput.InteractPressed()) return;

        CampusMapBuilding target = hovered;
        if (target.IsAvailable) Activate(target);
        else OpenPano(target);
    }

    /// <summary>进入目标场景（唯一出口：<see cref="CampusSceneRouter"/>）。</summary>
    private void Activate(CampusMapBuilding target)
    {
        busy = true;
        HideAll();

        string scene = target.sceneName;
        string spawn = string.IsNullOrEmpty(target.returnSpawn) ? CampusSceneRouter.DefaultHallReturn : target.returnSpawn;

        Debug.Log("[CampusMap] 前往「" + target.DisplayName + "」→ " + scene + "（回大厅落点 " + spawn + "）");

        if (CampusMapFade.Play(fadeMaterial, scene, spawn, fadeSeconds)) return;
        CampusSceneRouter.Enter(scene, spawn);
    }

    private void OpenPano(CampusMapBuilding target)
    {
        if (panoPreview == null)
        {
            Debug.Log("[CampusMap] 「" + target.DisplayName + "」未开放，且没有配置全景预览组件。");
            return;
        }

        Texture2D[] list = (target.photos != null && target.photos.Length > 0) ? target.photos : PhotosFor(target.DisplayName);
        HideAll();
        panoPreview.Open(target.DisplayName, list);
    }

    /// <summary>
    /// 给"还没建场景的楼"找照片：优先按**名字**匹配（楼叫"图书馆"→ 图书馆1楼/图书馆内部…），
    /// 匹配不到再用地图台上配的通用照片表，最后退到整个全景库。
    /// </summary>
    private Texture2D[] PhotosFor(string placeName)
    {
        if (panoLibrary != null)
        {
            Texture2D[] matched = panoLibrary.CollectMatching(placeName);
            if (matched != null && matched.Length > 0)
            {
                Debug.Log("[CampusMap] 「" + placeName + "」匹配到全景照片 " + matched.Length + " 张。");
                return matched;
            }
        }
        if (fallbackPhotos != null && fallbackPhotos.Length > 0) return fallbackPhotos;
        if (panoLibrary != null) return panoLibrary.CollectPhotos();
        return new Texture2D[0];
    }

    /// <summary>盘面朝向：让"地图的上方"永远在玩家对面（沙盘的常规看法）。</summary>
    private void UpdateFacing(Transform viewer)
    {
        if (!autoFacePlayer || rotateRoot == null) return;

        Vector3 away = transform.position - viewer.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.0004f) return;

        float yaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
        if (faceStepDegrees > 1f) yaw = Mathf.Round(yaw / faceStepDegrees) * faceStepDegrees;

        Quaternion target = Quaternion.Euler(0f, yaw, 0f);
        float k = 1f - Mathf.Exp(-Mathf.Max(0.01f, faceDamping) * Time.deltaTime);
        rotateRoot.rotation = Quaternion.Slerp(rotateRoot.rotation, target, k);
    }

    private CampusMapBuilding FindBuilding(Ray ray, out RaycastHit result)
    {
        result = default(RaycastHit);

        // 用 QueryTriggerInteraction.Collide：地图上的拾取体都是 trigger，
        // 这样瞬移弧线（用 Ignore）打不到地图上，玩家不会"瞬移到沙盘顶上"。
        int count = Physics.RaycastNonAlloc(ray, hits, maxRayDistance, ~0, QueryTriggerInteraction.Collide);
        CampusMapBuilding found = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;

            CampusMapBuilding b = col.GetComponentInParent<CampusMapBuilding>();
            if (b == null) continue;
            if (hits[i].distance >= bestDistance) continue;

            bestDistance = hits[i].distance;
            found = b;
            result = hits[i];
        }
        return found;
    }

    private void UpdateLabel(Transform viewer)
    {
        EnsureLabel();
        if (hoverLabel == null) return;

        Bounds bounds;
        if (!hovered.TryGetWorldBounds(out bounds))
        {
            HideLabel();
            return;
        }

        Vector3 position = bounds.center + Vector3.up * (bounds.extents.y + labelRise);
        hoverLabel.transform.position = position;

        // 本工程的字体/文字正面在 -Z，所以让 +Z 背离玩家
        Vector3 forward = position - viewer.position;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            forward = rotateRoot != null ? rotateRoot.forward : Vector3.forward;
        hoverLabel.transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);

        hoverLabel.text = hovered.IsAvailable
            ? hovered.DisplayName + "\n<size=55%>" + hovered.Note + "</size>"
            : hovered.DisplayName + "\n<size=55%>建设中 · 按 A 看全景</size>";

        FitLabel();
        if (hoverLabel.gameObject != null) hoverLabel.gameObject.SetActive(true);
    }

    /// <summary>
    /// 把名牌缩放到"单字 <see cref="labelCharHeight"/> 米"。
    /// TMP 世界空间的字号单位不是米，直接给 fontSize 会大得离谱；
    /// 做法和项目里的 <see cref="CampusPanelFitter"/> 一致：先量首选尺寸，再按目标字高算缩放。
    /// 只在文字变化时重算（ForceMeshUpdate 会重建网格，不能逐帧调）。
    /// </summary>
    private void FitLabel()
    {
        if (hoverLabel == null) return;
        if (hoverLabel.text == lastLabelText) return;
        lastLabelText = hoverLabel.text;

        hoverLabel.enableWordWrapping = false;
        hoverLabel.ForceMeshUpdate();

        Vector2 pref = hoverLabel.GetPreferredValues(hoverLabel.text);
        if (pref.x <= 0.0001f || pref.y <= 0.0001f) return;

        int lines = 1;
        string t = hoverLabel.text;
        for (int i = 0; i < t.Length; i++) if (t[i] == '\n') lines++;

        float lineHeight = pref.y / lines;
        float scale = Mathf.Max(0.0001f, labelCharHeight) / Mathf.Max(0.0001f, lineHeight);

        // rect 放大一点，避免被 TMP 裁掉
        hoverLabel.rectTransform.sizeDelta = new Vector2(pref.x + 2f, pref.y + 2f);
        hoverLabel.transform.localScale = Vector3.one * scale;
    }

    private void EnsureLabel()
    {
        if (hoverLabel != null) return;

        GameObject go = new GameObject("HoverLabel");
        go.transform.SetParent(transform, false);

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = "";
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = false;
        tmp.fontSize = 24f;
        tmp.enableWordWrapping = false;
        tmp.rectTransform.localScale = Vector3.one;

        hoverLabel = tmp;
        go.SetActive(false);
    }

    private void ClearHover()
    {
        if (hovered != null) hovered.SetHover(false);
        hovered = null;
        hoveredTime = 0f;
    }

    private void HidePointer()
    {
        if (pointer != null) pointer.Hide();
    }

    private void HideLabel()
    {
        if (hoverLabel != null && hoverLabel.gameObject != null) hoverLabel.gameObject.SetActive(false);
    }

    private void HideAll()
    {
        HidePointer();
        HideLabel();
    }

    private void OnDisable()
    {
        ClearHover();
        HideAll();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.85f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, activateRadius);
    }
}

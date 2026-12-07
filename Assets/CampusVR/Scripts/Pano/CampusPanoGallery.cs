using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 全景照片场景的主控（Scene_Panorama）。
///
/// 做法（和同类 VR 全景应用的成熟做法一致）：
/// 1. **照片当天空盒**：用 Unity 内置的 `Skybox/Panoramic`（经纬度 360 映射）把 2:1 全景铺成
///    无穷远的背景。比"反法线大球"的好处：没有几何体、没有接缝、天然无视差、
///    一个 DrawCall，极点在着色器里处理，移动端最省。
/// 2. **控制条**：正前方 2.2 m 一段弧形控制条 —— 5 个缩略图 + 上一张/下一张 + 回大厅 +
///    标题（第几张/共几张）+ 一行操作提示。悬停高亮、按 A 确认。
/// 3. **换图过渡**：换贴图时把 `_Exposure` 从 0 拉回 1（0.35 s），像一个柔和的黑场，不硬切。
/// 4. **不让人走**：全景是"无穷远"的图，走动只会离开控制条，所以进场景后关掉瞬移。
///
/// 输入沿用全项目统一的 `CampusInput`：
///   A（键盘 M）选中 · 扳机（键盘 N）下一张 · B（键盘 R）回大厅。
/// </summary>
[DisallowMultipleComponent]
public sealed class CampusPanoGallery : MonoBehaviour
{
    [Header("数据")]
    [Tooltip("全景照片库（扫描 Art/Panoramas 自动生成）")]
    public CampusPanoLibrary library;
    [Tooltip("Skybox/Panoramic 材质模板（运行时 clone 一份，不污染资产）")]
    public Material skyboxTemplate;
    [Tooltip("按钮/缩略图的 URP Unlit 白色模板材质")]
    public Material buttonTemplate;

    [Header("布局（米 / 度）")]
    [Tooltip("控制条到玩家的距离")]
    public float arcRadius = 1.95f;
    [Tooltip("缩略图中心高度")]
    public float thumbY = 1.32f;
    [Tooltip("缩略图尺寸（米）")]
    public float thumbWidth = 0.32f;
    public float thumbHeight = 0.16f;
    [Tooltip("缩略图之间的角度间隔")]
    public float thumbStepDeg = 11f;
    [Tooltip("显示几个缩略图（奇数，中间那个是当前照片）")]
    public int thumbSlots = 5;
    [Tooltip("标题高度")]
    public float captionY = 1.56f;
    [Tooltip("回大厅按钮高度")]
    public float backY = 1.74f;
    [Tooltip("操作提示高度")]
    public float hintY = 1.13f;
    [Tooltip("标题字高（米）")]
    public float captionCharHeight = 0.060f;
    [Tooltip("操作提示字高（米）")]
    public float hintCharHeight = 0.038f;
    [Tooltip("按钮文字字高（米）")]
    public float buttonCharHeight = 0.060f;

    [Header("交互")]
    [Tooltip("手柄没指中时用视线兜底（编辑器验收必需）")]
    public bool gazeFallback = true;
    [Tooltip("换图淡入时长（秒）")]
    public float fadeSeconds = 0.35f;
    [Tooltip("射线最长距离")]
    public float maxRayDistance = 4f;

    [Header("文案")]
    public string captionFormat = "校园全景  {0}/{1}    {2}";
    public string hintText = "扳机 选中 · 摇杆左右 换一张 · B 回大厅";

    private const int SkyMappingLatLong = 1;
    private const int SkyImageType360 = 0;

    private readonly RaycastHit[] hits = new RaycastHit[8];
    private readonly List<CampusPanoButton> thumbs = new List<CampusPanoButton>();

    private CampusPanoButton prevButton;
    private CampusPanoButton nextButton;
    private CampusPanoButton backButton;
    private TMP_Text caption;
    private TMP_Text hint;
    private CampusMapPointer pointer;

    private Material sky;
    private CampusPanoButton hovered;
    private int index;
    private float enteredAt;
    private Coroutine fadeRoutine;
    private bool leaving;

    private void Awake()
    {
        BuildSkybox();
        BuildUi();
        BuildPointer();
    }

    private void Start()
    {
        // 全景是无穷远背景，走动/转身只会离开控制条 —— 进场景直接锁掉官方移动（瞬移 + snap 转向）
        CampusLocomotion locomotion = Object.FindObjectOfType<CampusLocomotion>();
        if (locomotion != null) locomotion.SetLocomotionEnabled(false);

        enteredAt = Time.time;
        Show(0, false);
    }

    // ------------------------------------------------------------------ 构建

    private void BuildSkybox()
    {
        if (skyboxTemplate == null)
        {
            Debug.LogWarning("[CampusPano] 没有指定 skyboxTemplate，全景将不可见（先跑 Tools > CampusVR > 全景 > ①）。");
            return;
        }
        sky = new Material(skyboxTemplate);
        sky.SetFloat("_Mapping", SkyMappingLatLong);
        sky.SetFloat("_ImageType", SkyImageType360);
        sky.SetFloat("_MirrorOnBack", 0f);
        sky.SetFloat("_Rotation", 0f);
        RenderSettings.skybox = sky;

        // 让环境光也从这张全景来，控制条会被照片的颜色染上，观感更"在里面"
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
        DynamicGI.UpdateEnvironment();
    }

    private void BuildUi()
    {
        Transform root = transform;

        // 缩略图（弧形排布，中间那个 = 当前）
        int slots = Mathf.Max(1, thumbSlots | 1); // 强制奇数
        for (int s = 0; s < slots; s++)
        {
            float deg = (s - (slots / 2)) * thumbStepDeg;
            CampusPanoButton b = CreateButton(root, "Thumb_" + s, CampusPanoButton.Kind.Thumbnail,
                deg, thumbY, thumbWidth, thumbHeight, null);
            b.index = s;
            thumbs.Add(b);
        }

        float sideDeg = (thumbSlots / 2) * thumbStepDeg + 9f;
        prevButton = CreateButton(root, "Prev", CampusPanoButton.Kind.Prev, -sideDeg, thumbY, 0.18f, 0.18f, "‹");
        nextButton = CreateButton(root, "Next", CampusPanoButton.Kind.Next, sideDeg, thumbY, 0.18f, 0.18f, "›");
        backButton = CreateButton(root, "Back", CampusPanoButton.Kind.Back, 0f, backY, 0.44f, 0.15f, "回大厅");

        caption = CreateLabel(root, "Caption", new Vector3(0f, captionY, arcRadius * 0.97f), captionCharHeight);
        hint = CreateLabel(root, "Hint", new Vector3(0f, hintY, arcRadius * 0.97f), hintCharHeight);
        hint.text = hintText;
        hint.color = new Color(0.75f, 0.8f, 0.88f, 1f);
    }

    private void BuildPointer()
    {
        GameObject go = new GameObject("Pointer");
        go.transform.SetParent(transform, false);
        pointer = go.AddComponent<CampusMapPointer>();
        pointer.ringRadius *= 0.6f;
        pointer.width *= 0.8f;
        pointer.Hide();
    }

    private CampusPanoButton CreateButton(Transform parent, string name, CampusPanoButton.Kind kind,
        float deg, float y, float width, float height, string text)
    {
        // 根物体保持缩放 1：悬停时整块（底板 + 文字）一起放大，文字不会被拉变形
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = Polar(deg, y);

        // Quad 的正面朝 -Z（项目里 Sprite/TMP 都是这个约定），所以让 +Z 水平地"背离玩家"，
        // 正面就正好对着玩家；只看水平方向，避免把按钮扭成仰俯角。
        Vector3 flat = new Vector3(root.transform.localPosition.x, 0f, root.transform.localPosition.z);
        if (flat.sqrMagnitude < 0.0001f) flat = Vector3.forward;
        root.transform.localRotation = Quaternion.LookRotation(flat.normalized, Vector3.up);

        // 缩略图后面垫一层深色边框，不然几张照片贴在空气里显得散
        if (kind == CampusPanoButton.Kind.Thumbnail)
        {
            GameObject frame = GameObject.CreatePrimitive(PrimitiveType.Quad);
            frame.name = "Frame";
            frame.transform.SetParent(root.transform, false);
            frame.transform.localPosition = new Vector3(0f, 0f, 0.006f);            frame.transform.localScale = new Vector3(width * 1.09f, height * 1.14f, 1f);
            MeshCollider fc = frame.GetComponent<MeshCollider>();
            if (fc != null) Object.Destroy(fc);
            MeshRenderer fr = frame.GetComponent<MeshRenderer>();
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fr.receiveShadows = false;
            Material fm = new Material(buttonTemplate != null ? buttonTemplate : fr.sharedMaterial);
            fm.SetColor("_BaseColor", new Color(0.10f, 0.11f, 0.14f, 1f));
            fm.SetColor("_Color", new Color(0.10f, 0.11f, 0.14f, 1f));
            fr.sharedMaterial = fm;
        }

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Quad";
        quad.transform.SetParent(root.transform, false);
        quad.transform.localPosition = Vector3.zero;
        quad.transform.localRotation = Quaternion.identity;
        quad.transform.localScale = new Vector3(width, height, 1f);

        // 拾取体放在 quad 上（跟着尺寸走），必须是 trigger：
        // 瞬移弧线用的是 Ignore，这样按钮不会变成"可传送的落脚点"
        MeshCollider old = quad.GetComponent<MeshCollider>();
        if (old != null) Object.Destroy(old);
        BoxCollider box = quad.AddComponent<BoxCollider>();
        box.size = new Vector3(1f, 1f, 0.05f);
        box.isTrigger = true;

        MeshRenderer mr = quad.GetComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        Material mat = new Material(buttonTemplate != null ? buttonTemplate : mr.sharedMaterial);
        mr.sharedMaterial = mat;

        CampusPanoButton button = root.AddComponent<CampusPanoButton>();
        button.kind = kind;
        button.body = mr;
        button.Init(mat);

        if (!string.IsNullOrEmpty(text))
        {
            TMP_Text label = CreateLabel(root.transform, "Label", new Vector3(0f, 0f, -0.012f), buttonCharHeight);
            label.text = text;
            button.label = label;
        }
        return button;
    }

    /// <summary>极坐标定位：0° 在正前方（+Z），角度增大偏向右手（+X）。</summary>
    private Vector3 Polar(float deg, float y)
    {
        float rad = deg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(rad) * arcRadius, y, Mathf.Cos(rad) * arcRadius);
    }

    /// <summary>世界空间文字：按"单字高度"缩放（TMP 世界空间的字号单位不是米）。</summary>
    private TMP_Text CreateLabel(Transform parent, string name, Vector3 localPosition, float charHeight)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = "";
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = false;
        tmp.fontSize = 24f;
        tmp.enableWordWrapping = false;
        if (tmp.font == null) tmp.font = TMP_Settings.defaultFontAsset;

        tmp.ForceMeshUpdate();
        Vector2 pref = tmp.GetPreferredValues("全景 99/99 · 未命名");
        float lineHeight = Mathf.Max(0.0001f, pref.y);
        tmp.rectTransform.sizeDelta = new Vector2(pref.x + 4f, pref.y + 2f);
        go.transform.localScale = Vector3.one * (charHeight / lineHeight);
        return tmp;
    }

    // ------------------------------------------------------------------ 每帧

    private void Update()
    {
        if (leaving || library == null || library.Count == 0) return;

        if (CampusInput.BackPressed())
        {
            GoBack();
            return;
        }

        // 摇杆左右 = 上一张 / 下一张（推一下换一张，回中才能再推）
        if (CampusInput.StickRightPressed()) Show(index + 1, true);
        else if (CampusInput.StickLeftPressed()) Show(index - 1, true);

        Transform viewer = CampusVRCoreBootstrap.Viewer;
        if (viewer == null) return;

        Transform hand = CampusHands.Right;
        CampusPanoButton target = null;
        RaycastHit hit = default(RaycastHit);
        Vector3 rayFrom = Vector3.zero;
        bool hasRay = false;

        if (hand != null)
        {
            rayFrom = hand.position;
            hasRay = true;
            target = Pick(new Ray(hand.position, hand.forward), out hit);
        }
        if (target == null && gazeFallback)
        {
            rayFrom = viewer.position;
            hasRay = true;
            target = Pick(new Ray(viewer.position, viewer.forward), out hit);
        }

        if (target != hovered)
        {
            if (hovered != null) hovered.SetHover(false);
            hovered = target;
            if (hovered != null) hovered.SetHover(true);
        }

        if (pointer != null)
        {
            if (hasRay && hovered != null) pointer.Show(rayFrom, hit.point, true, false);
            else pointer.Hide();
        }

        if (hovered != null && Time.time - enteredAt > 0.35f && CampusInput.InteractPressed())
            Activate(hovered);
    }

    private CampusPanoButton Pick(Ray ray, out RaycastHit result)
    {
        result = default(RaycastHit);
        int count = Physics.RaycastNonAlloc(ray, hits, maxRayDistance, ~0, QueryTriggerInteraction.Collide);
        CampusPanoButton found = null;
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider == null) continue;
            CampusPanoButton b = hits[i].collider.GetComponentInParent<CampusPanoButton>();
            if (b == null) continue;
            if (hits[i].distance >= best) continue;
            best = hits[i].distance;
            found = b;
            result = hits[i];
        }
        return found;
    }

    private void Activate(CampusPanoButton button)
    {
        if (button == null) return;
        switch (button.kind)
        {
            case CampusPanoButton.Kind.Prev: Show(index - 1, true); break;
            case CampusPanoButton.Kind.Next: Show(index + 1, true); break;
            case CampusPanoButton.Kind.Back: GoBack(); break;
            default: Show(index + (button.index - (thumbs.Count / 2)), true); break;
        }
    }

    // ------------------------------------------------------------------ 显示

    /// <summary>切到第 index 张（环形）。</summary>
    public void Show(int newIndex, bool animate)
    {
        if (library == null || library.Count == 0) return;

        index = library.Wrap(newIndex);
        CampusPanoLibrary.Entry entry = library.Get(index);
        if (entry == null || entry.photo == null) return;

        if (sky != null)
        {
            sky.SetTexture("_MainTex", entry.photo);
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeExposure(fadeSeconds));
            DynamicGI.UpdateEnvironment();
        }

        if (caption != null)
            caption.text = string.Format(captionFormat, index + 1, library.Count, entry.ResolvedName);

        RefreshThumbnails();
    }

    private void RefreshThumbnails()
    {
        int slots = thumbs.Count;
        for (int s = 0; s < slots; s++)
        {
            int photoIndex = library.Wrap(index + (s - (slots / 2)));
            CampusPanoButton b = thumbs[s];
            CampusPanoLibrary.Entry e = library.Get(photoIndex);
            b.index = s;
            if (e != null && e.photo != null) b.SetTexture(e.photo);
            b.idleColor = (photoIndex == index)
                ? new Color(1f, 1f, 1f, 1f)
                : new Color(0.55f, 0.6f, 0.68f, 1f);
        }
    }

    private IEnumerator FadeExposure(float seconds)
    {
        if (sky == null) yield break;
        float t = 0f;
        while (t < seconds)
        {
            t += Time.deltaTime;
            sky.SetFloat("_Exposure", Mathf.Clamp01(t / Mathf.Max(0.01f, seconds)));
            yield return null;
        }
        sky.SetFloat("_Exposure", 1f);
    }

    private void GoBack()
    {
        if (leaving) return;
        leaving = true;
        if (pointer != null) pointer.Hide();
        // 回大厅落在大厅地图台前（和地图选楼的回程落点一致）
        CampusSceneRouter.ReturnToHall();
    }

    private void OnDisable()
    {
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
    }
}

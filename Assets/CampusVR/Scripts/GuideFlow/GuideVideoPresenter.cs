using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// 虚拟引导员的"视频讲解屏"：把视频播在导游身旁的一块世界空间面板上。
///
/// 设计要点（为什么这么做）：
/// - 视频是竖屏 720×1280 的人物讲解片，所以屏幕按视频宽高比自动缩放（默认高 1.5m，
///   宽度随比例变），播放时把导游立绘暂时收起，看起来就是"导游在讲话"。
/// - 屏幕跟随导游转身（导游本身在做 Billboard），所以玩家从任何角度都能正对屏幕。
/// - 视频播到 RenderTexture 上再贴到面板，PICO（Android）用硬件解码，性能比
///   "Camera 直视外部纹理"更可控；贴图分辨率可调（默认高度 960，够清晰又省带宽）。
/// - 没有素材时不炸：Play() 返回 false 并打一条警告，流程继续走字幕。
/// </summary>
[DisallowMultipleComponent]
public sealed class GuideVideoPresenter : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("视频播放器（留空则运行时自动创建）")]
    public VideoPlayer player;

    [Tooltip("视频库（留空则用流程资产上的库）")]
    public GuideVideoLibrary library;

    [Tooltip("导游（留空自动取本物体/子物体上的 CampusTourGuide）")]
    public CampusTourGuide guide;

    [Tooltip("播放时要收起的立绘（留空自动取导游的 portrait）")]
    public SpriteRenderer portrait;

    [Tooltip("视频面板（留空则自动创建一块 Quad）")]
    public Transform screen;

    [Header("摆放")]
    [Tooltip("面板相对导游的位置（导游本地坐标，米）")]
    public Vector3 screenOffset = new Vector3(0.95f, 1.15f, 0f);

    [Tooltip("面板高度（米）；宽度按视频宽高比自动算")]
    public float screenHeight = 1.5f;

    [Tooltip("面板是否始终正对玩家（作为导游子物体时一般不用勾）")]
    public bool autoFaceViewer;

    [Tooltip("面板底色/材质（留空自动生成 Unlit 材质）")]
    public Material screenMaterial;

    [Header("性能")]
    [Tooltip("渲染贴图目标高度（宽度按视频比例算；0 = 用视频原始尺寸）")]
    public int textureHeight = 960;

    [Tooltip("低延迟模式（降低首帧等待，PICO 上建议开）")]
    public bool lowLatency = true;

    [Header("行为")]
    [Tooltip("播放视频时收起导游立绘")]
    public bool hidePortraitWhilePlaying = true;

    [Tooltip("播放结束后自动隐藏面板")]
    public bool hideWhenStopped = true;

    [Tooltip("缺少视频素材时打警告（只提示一次/个 id）")]
    public bool logMissingVideo = true;

    /// <summary>视频是否正在播放。</summary>
    public bool IsPlaying { get; private set; }

    /// <summary>视频播放结束（或被 Stop）时回调。</summary>
    public event Action Finished;

    private RenderTexture texture;
    private MeshRenderer screenRenderer;
    private AudioSource audioSource;
    private VideoClip currentClip;
    private Coroutine showRoutine;
    private bool portraitHidden;
    private bool subscribed;

    private void Awake()
    {
        if (guide == null) guide = GetComponentInParent<CampusTourGuide>();
        if (guide == null) guide = GetComponent<CampusTourGuide>();
        if (guide != null && portrait == null) portrait = guide.portrait;
        if (library == null && guide != null) library = null; // 由流程/主任指派
        EnsureScreen();
        EnsurePlayer();
        SetScreenVisible(false, true);
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (player != null) player.Stop();
        ReleaseTexture();
    }

    // ---------------------------------------------------------------- 播放控制

    /// <summary>按视频库 id 播放。返回 false 表示没有可播放的素材（流程请继续走字幕）。</summary>
    public bool Play(string videoId, bool loop = false)
    {
        if (library == null)
        {
            if (logMissingVideo) Debug.LogWarning("[GuideVideo] 没有指定视频库，无法播放 id=" + videoId, this);
            return false;
        }

        VideoClip clip = library.Find(videoId);
        if (clip == null)
        {
            if (logMissingVideo) Debug.LogWarning("[GuideVideo] " + library.Explain(videoId), this);
            return false;
        }

        return Play(clip, loop);
    }

    /// <summary>直接播放一个 VideoClip。</summary>
    public bool Play(VideoClip clip, bool loop = false)
    {
        if (clip == null) return false;
        EnsureScreen();
        EnsurePlayer();
        if (player == null) return false;

        currentClip = clip;
        player.Stop();
        PrepareTexture(clip);
        ApplyScreenSize(clip);
        SetScreenVisible(true, false);

        if (hidePortraitWhilePlaying && portrait != null && !portraitHidden)
        {
            portrait.enabled = false;
            portraitHidden = true;
        }

        player.clip = clip;
        player.isLooping = loop;
        player.Play();
        IsPlaying = true;
        return true;
    }

    /// <summary>停止播放并恢复导游立绘。</summary>
    public void Stop()
    {
        if (player != null) player.Stop();
        Finish();
    }

    private void Finish()
    {
        if (!IsPlaying && !portraitHidden && !ScreenVisible) return;
        IsPlaying = false;
        if (portraitHidden && portrait != null)
        {
            portrait.enabled = true;
            portraitHidden = false;
        }
        if (hideWhenStopped) SetScreenVisible(false, false);
        if (Finished != null) Finished();
    }

    // ---------------------------------------------------------------- 内部搭建

    private bool ScreenVisible
    {
        get { return screen != null && screen.gameObject.activeSelf; }
    }

    private void EnsureScreen()
    {
        if (screen != null) return;

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "GuideVideoScreen";
        Collider col = quad.GetComponent<Collider>();
        if (col != null) Destroy(col);
        quad.transform.SetParent(transform, false);
        quad.transform.localPosition = screenOffset;
        quad.transform.localRotation = Quaternion.identity;
        quad.transform.localScale = new Vector3(screenHeight * 9f / 16f, screenHeight, 1f);

        screenRenderer = quad.GetComponent<MeshRenderer>();
        if (screenRenderer != null)
        {
            screenRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            screenRenderer.receiveShadows = false;
            screenRenderer.sharedMaterial = ResolveMaterial();
        }
        screen = quad.transform;
    }

    private void EnsurePlayer()
    {
        if (player != null)
        {
            ConfigurePlayer();
            return;
        }

        GameObject host = screen != null ? screen.gameObject : gameObject;
        player = host.GetComponent<VideoPlayer>();
        if (player == null) player = host.AddComponent<VideoPlayer>();
        ConfigurePlayer();
    }

    private void ConfigurePlayer()
    {
        player.playOnAwake = false;
        player.source = VideoSource.VideoClip;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.audioOutputMode = VideoAudioOutputMode.AudioSource;
        player.skipOnDrop = true;
        player.isLooping = false;
        player.waitForFirstFrame = !lowLatency;

        if (screen != null && player.targetTexture == null)
        {
            // 目标贴图在 PrepareTexture 里按视频尺寸创建
        }

        if (audioSource == null)
        {
            // 视频声音用面板自己的 AudioSource，不要和导游语音（CampusTourGuide.voice）抢同一个
            Transform host = screen != null ? screen : transform;
            audioSource = host.GetComponent<AudioSource>();
            if (audioSource == null) audioSource = host.gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.8f;
            audioSource.minDistance = 1f;
            audioSource.maxDistance = 20f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.dopplerLevel = 0f;
        }

        player.controlledAudioTrackCount = 1;
        if (player.audioTrackCount > 0) player.EnableAudioTrack(0, true);
        player.SetTargetAudioSource(0, audioSource);

        if (!subscribed)
        {
            player.loopPointReached += OnLoopPointReached;
            player.errorReceived += OnErrorReceived;
            subscribed = true;
        }
    }

    private void Unsubscribe()
    {
        if (player == null || !subscribed) return;
        player.loopPointReached -= OnLoopPointReached;
        player.errorReceived -= OnErrorReceived;
        subscribed = false;
    }

    private void OnLoopPointReached(VideoPlayer source)
    {
        // 循环播放时 loopPointReached 也会触发：只有非循环才结束
        if (source != null && source.isLooping) return;
        Finish();
    }

    private void OnErrorReceived(VideoPlayer source, string message)
    {
        Debug.LogWarning("[GuideVideo] 视频播放失败：" + message, this);
        Finish();
    }

    private Material ResolveMaterial()
    {
        if (screenMaterial != null) return screenMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Texture");
        Material mat = new Material(shader);
        mat.name = "Campus_GuideVideo (Runtime)";
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.06f, 0.07f, 0.08f, 1f));
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.06f, 0.07f, 0.08f, 1f));
        screenMaterial = mat;
        return mat;
    }

    private void PrepareTexture(VideoClip clip)
    {
        int height = textureHeight > 0 ? textureHeight : (int)clip.height;
        if (height <= 0) height = 960;
        float aspect = clip.width > 0 && clip.height > 0
            ? (float)clip.width / clip.height
            : 9f / 16f;
        int width = Mathf.Max(16, Mathf.RoundToInt(height * aspect));

        if (texture != null && (texture.height != height || texture.width != width))
            ReleaseTexture();

        if (texture == null)
        {
            texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
            texture.name = "GuideVideoRT";
            texture.Create();
        }

        if (player != null) player.targetTexture = texture;
        if (screenRenderer == null && screen != null) screenRenderer = screen.GetComponent<MeshRenderer>();
        if (screenRenderer != null)
        {
            Material mat = screenRenderer.sharedMaterial;
            if (mat == null) mat = ResolveMaterial();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", texture);
        }
    }

    private void ApplyScreenSize(VideoClip clip)
    {
        if (screen == null) return;
        float aspect = clip.width > 0 && clip.height > 0 ? (float)clip.width / clip.height : 9f / 16f;
        screen.localPosition = screenOffset;
        screen.localScale = new Vector3(screenHeight * aspect, screenHeight, 1f);
    }

    private void SetScreenVisible(bool visible, bool instant)
    {
        if (screen == null) return;
        if (!instant && showRoutine != null) StopCoroutine(showRoutine);
        showRoutine = null;

        if (visible)
        {
            screen.gameObject.SetActive(true);
            Vector3 target = new Vector3(screen.localScale.x, screen.localScale.y, 1f);
            if (instant) screen.localScale = target;
            else showRoutine = StartCoroutine(ScaleIn(target));
        }
        else if (instant || !gameObject.activeInHierarchy)
        {
            screen.gameObject.SetActive(false);
        }
        else
        {
            showRoutine = StartCoroutine(ScaleOut());
        }
    }

    private IEnumerator ScaleIn(Vector3 target)
    {
        float t = 0f;
        while (t < 0.18f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.18f);
            screen.localScale = new Vector3(target.x, target.y * Mathf.Lerp(0.2f, 1f, k), 1f);
            yield return null;
        }
        screen.localScale = target;
        showRoutine = null;
    }

    private IEnumerator ScaleOut()
    {
        Vector3 start = screen.localScale;
        float t = 0f;
        while (t < 0.12f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.12f);
            screen.localScale = new Vector3(start.x, start.y * Mathf.Lerp(1f, 0.2f, k), 1f);
            yield return null;
        }
        screen.gameObject.SetActive(false);
        showRoutine = null;
    }

    private void ReleaseTexture()
    {
        if (texture == null) return;
        if (player != null) player.targetTexture = null;
        texture.Release();
        if (Application.isPlaying) Destroy(texture); else DestroyImmediate(texture);
        texture = null;
    }

    // ---------------------------------------------------------------- 朝向

    private void LateUpdate()
    {
        if (!autoFaceViewer || screen == null || !screen.gameObject.activeSelf) return;
        Transform viewer = CampusVRCoreBootstrap.Viewer;
        if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
        if (viewer == null) return;

        Vector3 away = screen.position - viewer.position;
        if (away.sqrMagnitude < 0.0001f) return;
        screen.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
    }
}

using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// 全景照片场景的一键装配（`Tools > CampusVR > 全景`）。
///
/// 生成的东西：
///   ① `Config/CampusPanoLibrary.asset`  —— 扫描 `Art/Panoramas/Pano_*.jpg`
///   ② `Art/Architecture/Materials/Campus_PanoSkybox.mat`  —— Skybox/Panoramic（经纬度 360）
///   ③ `Art/Architecture/Materials/Campus_PanoButton.mat`  —— URP Unlit 白（缩略图/按钮底）
///   ④ `Scenes/Scene_Panorama.unity`    —— 灯 + XR Interaction Manager + rig + 出生点 + 控制条
///   ⑤ 把新场景加进 Build Settings
///
/// 为什么场景里几乎没有内容：缩略图/按钮/标题都是 <see cref="CampusPanoGallery"/> 运行时按库生成的，
/// 想调布局改组件上的参数即可，不用在场景里摆一堆方块。
/// </summary>
public static class CampusPanoSetup
{
    private const string ScenesDir = "Assets/CampusVR/Scenes";
    private const string ScenePath = ScenesDir + "/Scene_Panorama.unity";

    private const string PanoDir = "Assets/CampusVR/Art/Panoramas";
    private const string MatDir = "Assets/CampusVR/Art/Architecture/Materials";
    private const string SkyMatPath = MatDir + "/Campus_PanoSkybox.mat";
    private const string ButtonMatPath = MatDir + "/Campus_PanoButton.mat";

    private const string ConfigDir = "Assets/CampusVR/Config";
    private const string LibraryPath = ConfigDir + "/CampusPanoLibrary.asset";

    private const string RigPrefabPath = "Assets/CampusVR/Resources/Core/Complete XR Origin Set Up Variant.prefab";

    /// <summary>自动化（MCP / 批处理）时置 true：不弹模态框。</summary>
    public static bool SuppressDialogs;

    [MenuItem("Tools/CampusVR/全景/① 生成全景场景（库 + 材质 + 场景）", false, 40)]
    public static void BuildScene()
    {
        if (SuppressDialogs)
            EditorSceneManager.SaveOpenScenes();
        else if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EnsureFolder(ConfigDir);

        Material skyMat = EnsureSkyMaterial();
        Material buttonMat = EnsureButtonMaterial();
        CampusPanoLibrary library = EnsureLibrary(skyMat);
        if (library == null || library.Count == 0)
        {
            Info("没找到全景照片：需要在 " + PanoDir + " 下有 Pano_*.jpg");
            return;
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 灯 + 天光（天空盒就是全景，环境光会跟着照片颜色走）
        GameObject lightRoot = new GameObject("灯光与天空");
        GameObject lightGo = new GameObject("Directional Light");
        lightGo.transform.SetParent(lightRoot.transform, false);
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 0.6f;
        light.color = new Color(1f, 0.97f, 0.92f);

        RenderSettings.skybox = skyMat;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;

        // XR：管理器 + rig（rig 缺了 Bootstrap 也会自己装，这里显式放一份便于调）
        GameObject xrRoot = new GameObject("XR 与系统");
        GameObject managerGo = new GameObject("XR Interaction Manager");
        managerGo.transform.SetParent(xrRoot.transform, false);
        managerGo.AddComponent<XRInteractionManager>();

        GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);
        if (rigPrefab != null)
        {
            GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
            rig.name = "Campus VR Core XR Origin";
            rig.transform.position = Vector3.zero;
        }
        else
        {
            Debug.LogWarning("[CampusPano] 找不到 rig 预制体（" + RigPrefabPath + "），运行时由 Bootstrap 兜底装载。");
        }

        // 出生点
        GameObject spawnRoot = new GameObject("出生点");
        GameObject spawn = new GameObject("PlayerSpawn");
        spawn.transform.SetParent(spawnRoot.transform, false);
        spawn.transform.position = Vector3.zero;
        spawn.transform.rotation = Quaternion.identity;

        // 隐形地面：全景场景本身就是"虚空 + 天空盒"，没有地面的话
        // XR Origin 上的 CharacterController 会一直往下掉（曾经掉到 y=-4500）。
        // 不加 Renderer，看不见；只为了让玩家站得住。
        GameObject groundGo = new GameObject("PanoGround");
        groundGo.transform.position = new Vector3(0f, -0.05f, 0f);
        BoxCollider groundBox = groundGo.AddComponent<BoxCollider>();
        groundBox.size = new Vector3(400f, 0.1f, 400f);

        // 控制条
        GameObject panoRoot = new GameObject("全景");
        GameObject galleryGo = new GameObject("CampusPanoGallery");
        galleryGo.transform.SetParent(panoRoot.transform, false);
        CampusPanoGallery gallery = galleryGo.AddComponent<CampusPanoGallery>();
        gallery.library = library;
        gallery.skyboxTemplate = skyMat;
        gallery.buttonTemplate = buttonMat;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);

        AddToBuildSettings(ScenePath);

        Debug.Log("[CampusPano] 全景场景已生成：" + ScenePath + "（照片 " + library.Count + " 张）");
        Info("全景场景已生成：\n" + ScenePath + "\n照片 " + library.Count + " 张\n已加进 Build Settings。");
    }

    [MenuItem("Tools/CampusVR/全景/② 校验全景库与场景", false, 41)]
    public static void Validate()
    {
        CampusPanoLibrary library = AssetDatabase.LoadAssetAtPath<CampusPanoLibrary>(LibraryPath);
        if (library == null)
        {
            Debug.LogError("[CampusPano][校验] 找不到全景库：" + LibraryPath + "（先跑 ①）");
            return;
        }

        int missing = 0;
        for (int i = 0; i < library.Count; i++)
        {
            CampusPanoLibrary.Entry e = library.Get(i);
            if (e == null || e.photo == null)
            {
                Debug.LogError("[CampusPano][校验] 第 " + (i + 1) + " 张为空");
                missing++;
            }
        }

        bool sceneExists = File.Exists(ScenePath);
        bool inBuild = false;
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
            if (string.Equals(scenes[i].path, ScenePath, System.StringComparison.OrdinalIgnoreCase)) inBuild = scenes[i].enabled;

        Material sky = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
        if (!sceneExists) Debug.LogError("[CampusPano][校验] 场景不存在：" + ScenePath);
        if (!inBuild) Debug.LogError("[CampusPano][校验] 场景没在 Build Settings 里：" + ScenePath);
        if (sky == null) Debug.LogError("[CampusPano][校验] 缺少天空盒材质：" + SkyMatPath);

        Debug.Log(string.Format("[CampusPano][校验] 照片 {0} 张，缺失 {1}；场景={2}，Build={3}，天空盒材质={4}",
            library.Count, missing, sceneExists, inBuild, sky != null));

        Info("校验完成：照片 " + library.Count + " 张、缺失 " + missing +
             "\n场景=" + (sceneExists ? "有" : "缺") + "，Build=" + (inBuild ? "在" : "不在") +
             "\n详见 Console。");
    }

    // =====================================================================
    // 资源
    // =====================================================================

    private static Material EnsureSkyMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
        if (mat != null) return mat;

        Shader shader = Shader.Find("Skybox/Panoramic");
        if (shader == null)
        {
            Debug.LogError("[CampusPano] 找不到 Skybox/Panoramic 着色器。");
            return null;
        }

        mat = new Material(shader);
        mat.name = "Campus_PanoSkybox";
        mat.SetFloat("_Mapping", 1f);     // 1 = Latitude Longitude（经纬度展开）
        mat.SetFloat("_ImageType", 0f);   // 0 = 360
        mat.SetFloat("_MirrorOnBack", 0f);
        mat.SetFloat("_Layout", 0f);
        mat.SetFloat("_Exposure", 1f);
        mat.SetFloat("_Rotation", 0f);
        mat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        AssetDatabase.CreateAsset(mat, SkyMatPath);
        return mat;
    }

    private static Material EnsureButtonMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(ButtonMatPath);
        if (mat != null) return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Texture");

        mat = new Material(shader);
        mat.name = "Campus_PanoButton";
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetFloat("_Cull", 0f);       // 双面，万一被转了 180° 也看得见
        mat.SetFloat("_Surface", 0f);
        AssetDatabase.CreateAsset(mat, ButtonMatPath);
        return mat;
    }

    private static CampusPanoLibrary EnsureLibrary(Material skyMat)
    {
        CampusPanoLibrary library = AssetDatabase.LoadAssetAtPath<CampusPanoLibrary>(LibraryPath);
        bool created = false;
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<CampusPanoLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
            created = true;
        }

        // 扫描照片：`Art/Panoramas/` 下除教室全景（Pano_Classroom）以外的全部 jpg。
        // 现在的命名是中文地名（图书馆内部 / 一食堂二楼…），显示名直接用文件名。
        List<string> paths = new List<string>();
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { PanoDir });
        for (int i = 0; i < guids.Length; i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(guids[i]);
            string file = Path.GetFileNameWithoutExtension(p);
            if (file.StartsWith("Pano_Classroom", System.StringComparison.OrdinalIgnoreCase)) continue;
            paths.Add(p);
        }
        paths.Sort(CompareByTourOrder);

        // 增量同步：新照片追加，已有条目（含手改过的显示名、以及手调过的顺序）保留
        int added = 0;
        for (int i = 0; i < paths.Count; i++)
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(paths[i]);
            if (tex == null) continue;

            CampusPanoLibrary.Entry existing = FindEntry(library, tex);
            if (existing != null) continue;

            CampusPanoLibrary.Entry e = new CampusPanoLibrary.Entry();
            e.photo = tex;
            e.displayName = tex.name;
            library.entries.Add(e);
            added++;
        }

        if (created || added > 0)
        {
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[CampusPano] 全景库" + (created ? "已创建" : "已更新") + "：" + LibraryPath +
                      "（新增 " + added + " 张，已有条目不动）");
        }

        if (skyMat != null && library.Count > 0)
        {
            CampusPanoLibrary.Entry first = library.Get(0);
            if (first != null && first.photo != null && skyMat.GetTexture("_MainTex") == null)
            {
                skyMat.SetTexture("_MainTex", first.photo);
                EditorUtility.SetDirty(skyMat);
            }
        }

        // 刚 CreateAsset 的实例在 SaveAssets 之后可能已经"过时"（Unity 会换成资产数据库里的那份），
        // 重新取一次，免得紧接着赋给场景组件时拿到空引用。
        CampusPanoLibrary fresh = AssetDatabase.LoadAssetAtPath<CampusPanoLibrary>(LibraryPath);
        return fresh != null ? fresh : library;
    }

    private static CampusPanoLibrary.Entry FindEntry(CampusPanoLibrary library, Texture2D tex)
    {
        for (int i = 0; i < library.entries.Count; i++)
        {
            CampusPanoLibrary.Entry e = library.entries[i];
            if (e != null && e.photo == tex) return e;
        }
        return null;
    }

    /// <summary>
    /// 参观动线顺序（库里按这个排；不在表里的按文件名排到后面）。
    /// 想调整展厅顺序，改这个数组后重跑 ① 即可（已有条目不会被重排，需要手动拖）。
    /// </summary>
    private static readonly string[] TourOrder =
    {
        "教学楼C", "实验室",
        "图书馆1楼", "图书馆内部", "图书馆内部2", "图书馆内部3", "图书馆内部4", "图书馆内部5",
        "一食堂1楼", "一食堂二楼", "一食堂二楼1", "一食堂二楼2", "一食堂3楼", "一食堂3楼2",
        "大学生活动室", "大学生活动室2", "机房", "机房2",
        "室内体育馆", "室内篮球场", "室内篮球场2", "室内羽毛球场", "篮球场",
        "室外体育场 早上", "室外足球场 晚上", "围合4 晚上"
    };

    private static int TourIndex(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        for (int i = 0; i < TourOrder.Length; i++)
            if (string.Equals(TourOrder[i], name, System.StringComparison.Ordinal)) return i;
        return int.MaxValue;
    }

    private static int CompareByTourOrder(string a, string b)
    {
        int ia = TourIndex(a);
        int ib = TourIndex(b);
        if (ia != ib) return ia.CompareTo(ib);
        return string.CompareOrdinal(a, b);
    }

    private static string SuggestName(string textureName)
    {
        Match m = Regex.Match(textureName, @"(\d+)$");
        if (m.Success) return "校园全景 " + m.Groups[1].Value;
        return textureName;
    }

    // =====================================================================
    // 小工具
    // =====================================================================

    private static void AddToBuildSettings(string scenePath)
    {
        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i].path, scenePath, System.StringComparison.OrdinalIgnoreCase))
            {
                list[i] = new EditorBuildSettingsScene(scenePath, true);
                EditorBuildSettings.scenes = list.ToArray();
                return;
            }
        }
        list.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log("[CampusPano] 已加入 Build Settings：" + scenePath);
    }

    private static void Info(string message)
    {
        if (SuppressDialogs)
        {
            Debug.Log("[CampusPano] " + message.Replace("\n", " / "));
            return;
        }
        EditorUtility.DisplayDialog("校园全景", message, "好");
    }

    private static void EnsureFolder(string path)
    {
        if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(parent)) return;
        parent = parent.Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}

using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 校园地图台的一键装配工具。
///
/// 菜单（Tools > CampusVR > 地图）：
///   ① 生成地图台预制体 —— 读 `Art/Models/CampusMap.fbx`，自动居中/缩放/竖向夸张，
///      给每栋楼补拾取碰撞体与 <see cref="CampusMapBuilding"/>，并生成配置表与三个材质；
///   ② 校验建筑-场景对应 —— 场景文件是否存在、是否在 Build Settings、回大厅落点是否存在；
///   ③ 归档旧大厅 + 生成"只剩地图台"的新大厅 —— 旧 Hall 挪到 Scenes/Archive 并从 Build 清单移除，
///      新 Hall 复制旧大厅、删掉两个传送门、摆上地图台与 MapReturn 出生点；
///   ④ 把地图台放进当前场景 —— 手动调位置时用。
///
/// 注意：① 会**覆盖** `Prefabs/Map/MapTable.prefab`（配置表里你手填的场景名不会丢，
/// 配置表是按节点名增量更新的）。场景里的实例需要重新摆一次或 Apply。
/// </summary>
public static class CampusMapSetup
{
    // ---- 路径常量 ----
    private const string ScenesDir = "Assets/CampusVR/Scenes";
    private const string HallPath = ScenesDir + "/Hall.unity";
    private const string ArchiveDir = ScenesDir + "/Archive";
    private const string ArchivePath = ArchiveDir + "/Hall_旧传送门版.unity";

    private const string FbxPath = "Assets/CampusVR/Art/Models/CampusMap.fbx";
    private const string LegacyFbxPath = "Assets/CampusVR/Resources/ditu mesh.fbx";

    private const string MatDir = "Assets/CampusVR/Art/Architecture/Materials";
    private const string MatBuildingPath = MatDir + "/Campus_Map_Building.mat";
    private const string MatGroundPath = MatDir + "/Campus_Map_Ground.mat";
    private const string MatFadePath = MatDir + "/Campus_Map_Fade.mat";
    private const string PanoTemplatePath = MatDir + "/Panoramas/Pano_Dormitory.mat";
    private const string ArcMaterialPath = "Assets/CampusVR/Resources/Core/CampusTeleportArc.mat";
    private const string TrimMaterialPath = MatDir + "/Campus_Trim_Dark.mat";

    private const string ConfigDir = "Assets/CampusVR/Config";
    private const string CatalogPath = ConfigDir + "/CampusMapCatalog.asset";
    /// <summary>全景照片库（由 CampusPanoSetup 生成；地图台用它给"建设中"的楼挑照片）。</summary>
    private const string CatalogPanoLibraryPath = ConfigDir + "/CampusPanoLibrary.asset";

    private const string PrefabDir = "Assets/CampusVR/Prefabs/Map";
    private const string TablePrefabPath = PrefabDir + "/MapTable.prefab";

    private const string PanoramaDir = "Assets/CampusVR/Art/Panoramas";

    /// <summary>台身正面的铭牌文案。</summary>
    private const string MapSignText =
        "校园地图\n" +
        "右手柄指向一栋楼，停留约 0.3 秒，按扳机进入\n" +
        "还没建好的楼：按扳机看全景照片";

    // ---- 尺寸预设（可在生成后于 Inspector 微调） ----
    private const float MapTargetWidth = 1.22f;   // 沙盘长边目标宽度（米）
    private const float MapSurfaceY = 0.95f;      // 台面（底座顶面）离地高度
    private const float HeightFactor = 2.0f;      // 建筑竖向夸张倍数
    private const float TablePositionZ = 0f;      // 大厅里地图台的位置（先放正中，之后手动调）

    /// <summary>
    /// 自动化入口（MCP 的 `execute_code`、命令行批处理）用：置 true 之后本工具**不弹任何模态框**，
    /// 全部改成写 Console，也不需要人工点确认。用完记得复位（域重载后自动回到 false）。
    /// </summary>
    public static bool SuppressDialogs;

    /// <summary>提示框（自动化模式下改成日志）。</summary>
    private static void Info(string message)
    {
        if (SuppressDialogs)
        {
            Debug.Log("[CampusMap] " + message.Replace("\n", " / "));
            return;
        }
        EditorUtility.DisplayDialog("校园地图", message, "好");
    }

    /// <summary>确认框（自动化模式下直接放行）。</summary>
    private static bool Confirm(string message)
    {
        if (SuppressDialogs)
        {
            Debug.Log("[CampusMap] 自动确认：" + message.Replace("\n", " / "));
            return true;
        }
        return EditorUtility.DisplayDialog("校园地图", message, "继续", "取消");
    }

    [MenuItem("Tools/CampusVR/地图/① 生成地图台预制体（含配置表与材质）", false, 20)]
    public static void BuildMapTable()
    {
        string fbx = EnsureFbxPath();
        if (fbx == null) return;

        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (modelAsset == null)
        {
            Info("加载失败：" + fbx + "\n请确认模型已在 Unity 里导入完成。");
            return;
        }

        Material matBuilding = EnsureBuildingMaterial();
        Material matGround = EnsureGroundMaterial();
        Material matFade = EnsureFadeMaterial();

        EnsureFolder(PrefabDir);
        EnsureFolder(ConfigDir);

        bool ok = false;
        GameObject root = new GameObject("MapTable");
        try
        {
            // ---------- 1. 搭骨架：MapTable / MapPlate / ModelRoot / (Ground, Buildings) ----------
            GameObject plate = CreateChild(root.transform, "MapPlate");
            GameObject modelRoot = CreateChild(plate.transform, "ModelRoot");

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            model.name = "Model";
            model.transform.SetParent(modelRoot.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            GameObject ground = CreateChild(modelRoot.transform, "Ground");
            GameObject buildings = CreateChild(modelRoot.transform, "Buildings");

            List<Transform> children = new List<Transform>();
            for (int i = 0; i < model.transform.childCount; i++) children.Add(model.transform.GetChild(i));

            List<string> buildingNames = new List<string>();
            if (children.Count == 0)
            {
                // 极端情况：FBX 只有一个网格，把根当作唯一一栋楼
                model.transform.SetParent(buildings.transform, true);
                buildingNames.Add(model.name);
            }
            else
            {
                for (int i = 0; i < children.Count; i++)
                {
                    Transform kid = children[i];
                    string key = CampusMapCatalog.Normalize(kid.name);
                    bool isGround = key.StartsWith("baseu") || key.StartsWith("road");
                    kid.SetParent(isGround ? ground.transform : buildings.transform, true);
                    if (!isGround) buildingNames.Add(kid.name);
                }
                Object.DestroyImmediate(model);
            }

            // ---------- 2. 量尺寸（此时所有变换都还是"导入原样"） ----------
            Bounds bounds = ComputeBounds(modelRoot.transform);
            Bounds groundBounds = ComputeBounds(ground.transform);
            if (bounds.size.x < 0.0001f || bounds.size.z < 0.0001f)
            {
                Debug.LogError("[CampusMap] 模型包围盒是空的，生成中止。请检查 FBX 是否导入成功。");
                return;
            }

            float scale = MapTargetWidth / Mathf.Max(0.0001f, bounds.size.x);
            float groundTopY = groundBounds.size.y > 0.0001f ? groundBounds.max.y : bounds.max.y;
            float baseBottomY = groundBounds.size.y > 0.0001f ? groundBounds.min.y : bounds.min.y;
            float baseThickness = Mathf.Max(0f, (groundTopY - baseBottomY) * scale);
            float pedestalTop = MapSurfaceY - baseThickness;

            // ---------- 3. 摆位：居中 + 底座顶面 = 台面 ----------
            modelRoot.transform.localScale = Vector3.one * scale;
            modelRoot.transform.localPosition = new Vector3(
                -bounds.center.x * scale,
                MapSurfaceY - groundTopY * scale,
                -bounds.center.z * scale);

            // 建筑竖向夸张：以"地面"为原点缩放 Y，底座不变形
            buildings.transform.localScale = new Vector3(1f, HeightFactor, 1f);
            buildings.transform.localPosition = new Vector3(0f, groundTopY * (1f - HeightFactor), 0f);

            // 后面要按世界包围盒做拾取体，先强制同步一次变换
            Physics.SyncTransforms();

            // ---------- 4. 台身 ----------
            float plateWidth = bounds.size.x * scale;
            float plateDepth = bounds.size.z * scale;
            if (pedestalTop > 0.06f)
            {
                GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pedestal.name = "Pedestal";
                // 台身保留**实心**碰撞体：既挡住人不让人走进桌子里，
                // 也让"摇杆传送"的前向射线能命中它（落点会被 UpdateAim 过滤掉，不会站到桌上）
                pedestal.transform.SetParent(root.transform, false);
                pedestal.transform.localPosition = new Vector3(0f, pedestalTop * 0.5f, 0f);
                // 台身做成正方形：盘面会自动转向玩家（会转 90°），方形才不会有边悬空
                float pedestalSide = Mathf.Max(plateWidth, plateDepth) + 0.16f;
                pedestal.transform.localScale = new Vector3(pedestalSide, pedestalTop, pedestalSide);

                Material trim = AssetDatabase.LoadAssetAtPath<Material>(TrimMaterialPath);
                MeshRenderer pr = pedestal.GetComponent<MeshRenderer>();
                if (trim != null) pr.sharedMaterial = trim;
                else pr.sharedMaterial = matGround;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }

            // ---------- 5. 地面材质 / 配置表 / 每栋楼的组件与拾取体 ----------
            Renderer[] groundRenderers = ground.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < groundRenderers.Length; i++) groundRenderers[i].sharedMaterial = matGround;

            CampusMapCatalog catalog = EnsureCatalog(buildingNames);

            int pickCount = 0;
            for (int i = 0; i < buildings.transform.childCount; i++)
            {
                Transform b = buildings.transform.GetChild(i);
                Renderer[] rs = b.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < rs.Length; r++) rs[r].sharedMaterial = matBuilding;

                CampusMapBuilding comp = b.GetComponent<CampusMapBuilding>();
                if (comp == null) comp = b.gameObject.AddComponent<CampusMapBuilding>();
                comp.nodeName = b.name;

                CampusMapCatalog.Entry entry = catalog.Find(b.name);
                if (entry != null) comp.Configure(entry);
                else if (string.IsNullOrEmpty(comp.displayName)) comp.displayName = b.name;

                if (AddPickCollider(b)) pickCount++;
            }

            // ---------- 6. 指向视觉 / 名牌 / 全景预览 / 主控 ----------
            GameObject pointerGo = CreateChild(root.transform, "Pointer");
            CampusMapPointer pointer = pointerGo.AddComponent<CampusMapPointer>();
            pointer.lineMaterialTemplate = AssetDatabase.LoadAssetAtPath<Material>(ArcMaterialPath);

            GameObject labelGo = CreateChild(root.transform, "HoverLabel");
            TextMeshPro label = labelGo.AddComponent<TextMeshPro>();
            label.text = "建筑名";
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = false;
            label.fontSize = 24f;
            label.enableWordWrapping = false;
            label.rectTransform.sizeDelta = new Vector2(1.1f, 0.17f);
            if (label.font == null) label.font = TMP_Settings.defaultFontAsset;
            labelGo.SetActive(false);

            // 台身正面的"地图铭牌"（静态文字，按单字高度算缩放）
            CreateStaticLabel(root.transform, "MapSign", MapSignText,
                new Vector3(0f, 0.52f, -0.705f), 0.040f);

            Texture2D[] panoramas = LoadCampusPanoramas();

            CampusMapPanoPreview pano = root.AddComponent<CampusMapPanoPreview>();
            pano.sphereMaterialTemplate = AssetDatabase.LoadAssetAtPath<Material>(PanoTemplatePath);
            pano.defaultPhotos = panoramas;

            CampusMapTable table = root.AddComponent<CampusMapTable>();
            table.catalog = catalog;
            table.rotateRoot = plate.transform;
            table.pointer = pointer;
            table.hoverLabel = label;
            table.fadeMaterial = matFade;
            table.panoPreview = pano;
            table.fallbackPhotos = panoramas;
            table.panoLibrary = AssetDatabase.LoadAssetAtPath<CampusPanoLibrary>(CatalogPanoLibraryPath);

            // ---------- 7. 保存预制体 ----------
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, TablePrefabPath);
            ok = saved != null;

            Debug.Log(string.Format(
                "[CampusMap] 地图台已生成：{0}\n  模型尺度 {1:F1}×{2:F1}×{3:F1} cm（导入原样）→ 台面 {4:F2}×{5:F2} m\n" +
                "  缩放 {6:F4}，建筑竖向夸张 ×{7:F1}，底座厚 {8:F2} m，台身高 {9:F2} m\n" +
                "  建筑 {10} 栋（拾取体 {11} 个），校园全景照片 {12} 张",
                TablePrefabPath,
                bounds.size.x * 100f, bounds.size.y * 100f, bounds.size.z * 100f,
                plateWidth, plateDepth,
                scale, HeightFactor, baseThickness, Mathf.Max(0f, pedestalTop),
                buildings.transform.childCount, pickCount, panoramas != null ? panoramas.Length : 0));

            if (ok)
            {
                Selection.activeObject = saved;
                EditorGUIUtility.PingObject(saved);
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        if (ok)
            Info("地图台预制体已生成：\n" + TablePrefabPath +
                 "\n\n下一步：② 校验配置 → ③ 归档旧大厅并生成新大厅" +
                 "\n（配置表在 " + CatalogPath + "，把每栋楼的场景名填上就是「可进入」）");
    }

    [MenuItem("Tools/CampusVR/地图/② 校验建筑-场景对应", false, 21)]
    public static void ValidateCatalog()
    {
        CampusMapCatalog catalog = AssetDatabase.LoadAssetAtPath<CampusMapCatalog>(CatalogPath);
        if (catalog == null)
        {
            Debug.LogError("[CampusMap][校验] 找不到配置表：" + CatalogPath + "（先跑 ①）");
            return;
        }

        List<string> buildScenes = new List<string>();
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
            if (scenes[i].enabled) buildScenes.Add(scenes[i].path);

        string hallText = File.Exists(HallPath) ? File.ReadAllText(HallPath) : string.Empty;

        int available = 0;
        int unbuilt = 0;
        int problems = 0;
        for (int i = 0; i < catalog.entries.Count; i++)
        {
            CampusMapCatalog.Entry e = catalog.entries[i];
            if (e == null || string.IsNullOrEmpty(e.nodeName)) continue;

            if (!e.IsAvailable)
            {
                unbuilt++;
                continue;
            }

            available++;
            string scenePath = ScenesDir + "/" + e.sceneName + ".unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogError("[CampusMap][校验] " + e.nodeName + " 的目标场景不存在：" + scenePath);
                problems++;
            }
            else if (!buildScenes.Contains(scenePath))
            {
                Debug.LogError("[CampusMap][校验] " + e.nodeName + " 的场景没加进 Build Settings：" + scenePath);
                problems++;
            }

            if (!string.IsNullOrEmpty(e.returnSpawn) && !string.IsNullOrEmpty(hallText) &&
                hallText.IndexOf("m_Name: " + e.returnSpawn, System.StringComparison.Ordinal) < 0)
            {
                Debug.LogWarning("[CampusMap][校验] " + e.nodeName + " 的回大厅落点在大厅里不存在：" + e.returnSpawn);
            }
        }

        Debug.Log(string.Format("[CampusMap][校验] 配置表共 {0} 栋楼：{1} 栋可进入、{2} 栋建设中、{3} 个问题。",
            catalog.entries.Count, available, unbuilt, problems));

        if (problems == 0)
            Info("校验通过：" + available + " 栋可进入，" + unbuilt + " 栋建设中。");
        else
            Info("有 " + problems + " 个问题，详见 Console。");
    }

    [MenuItem("Tools/CampusVR/地图/③ 归档旧大厅并生成“只剩地图台”的新大厅", false, 22)]
    public static void ArchiveAndBuildHall()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(TablePrefabPath) == null)
        {
            Info("还没有地图台预制体，先跑 ①。");
            return;
        }
        if (!File.Exists(HallPath))
        {
            Info("找不到大厅场景：" + HallPath);
            return;
        }
        if (!Confirm(
                "会做这几件事：\n" +
                "1) 把现在的 Hall.unity 归档到 Scenes/Archive/（并从 Build 清单移除）\n" +
                "2) 复制出新的 Hall.unity，删掉两个旧传送门\n" +
                "3) 在新大厅中央摆上地图台，并加 MapReturn 出生点\n\n" +
                "（旧大厅不会丢，随时能在 Archive 里翻出来）"))
            return;

        if (SuppressDialogs)
        {
            // 自动化模式：直接保存当前打开的场景，不弹"是否保存"的模态框
            EditorSceneManager.SaveOpenScenes();
        }
        else if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        // 先关掉已经打开的大厅，避免移动资产时场景还开着
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (string.Equals(s.path, HallPath, System.StringComparison.OrdinalIgnoreCase))
                EditorSceneManager.CloseScene(s, true);
        }

        EnsureFolder(ArchiveDir);

        bool alreadyArchived = AssetDatabase.LoadAssetAtPath<SceneAsset>(ArchivePath) != null;
        if (!alreadyArchived)
        {
            string err = AssetDatabase.MoveAsset(HallPath, ArchivePath);
            if (!string.IsNullOrEmpty(err))
            {
                Debug.LogError("[CampusMap] 归档旧大厅失败：" + err);
                return;
            }
            AssetDatabase.Refresh();

            if (!AssetDatabase.CopyAsset(ArchivePath, HallPath))
            {
                Debug.LogError("[CampusMap] 从归档复制新大厅失败，请手动把 " + ArchivePath + " 复制成 " + HallPath);
                return;
            }
            AssetDatabase.Refresh();
            Debug.Log("[CampusMap] 旧大厅已归档：" + ArchivePath + "，新的 " + HallPath + " 已生成。");
        }
        else
        {
            Debug.Log("[CampusMap] 已存在归档大厅，跳过归档步骤，直接整理当前 Hall。");
        }

        Scene scene = EditorSceneManager.OpenScene(HallPath, OpenSceneMode.Single);

        // 1) 旧传送门分组整个删掉（新大厅只保留地图台传送）
        GameObject portalGroup = FindRoot(scene, "传送门");
        if (portalGroup != null)
        {
            Object.DestroyImmediate(portalGroup);
            Debug.Log("[CampusMap] 已删除旧传送门分组。");
        }

        // 2) 地图分组 + 地图台
        GameObject mapGroup = FindRoot(scene, "地图");
        if (mapGroup == null) mapGroup = new GameObject("地图");

        GameObject table = FindChild(mapGroup.transform, "MapTable");
        if (table == null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TablePrefabPath);
            table = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            table.name = "MapTable";
            table.transform.SetParent(mapGroup.transform, false);
            table.transform.position = new Vector3(0f, 0f, TablePositionZ);
            table.transform.rotation = Quaternion.identity;
            Debug.Log("[CampusMap] 地图台已放入大厅中心，位置可在场景里手动微调。");
        }

        // 3) 地图台前的回程落点
        GameObject spawnGroup = FindRoot(scene, "出生点");
        if (spawnGroup != null && FindChild(spawnGroup.transform, CampusSceneRouter.DefaultHallReturn) == null)
        {
            GameObject spawn = new GameObject(CampusSceneRouter.DefaultHallReturn);
            spawn.transform.SetParent(spawnGroup.transform, false);
            spawn.transform.position = new Vector3(0f, 0f, TablePositionZ - 2.4f);
            spawn.transform.rotation = Quaternion.identity;
            Debug.Log("[CampusMap] 已添加回程落点：" + CampusSceneRouter.DefaultHallReturn);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        SyncBuildSettings();

        Info("搞定。新大厅已保存：\n" + HallPath +
             "\n旧大厅归档：" + ArchivePath +
             "\n\n接下来在场景里微调地图台位置，然后 Play 验收：\n" +
             "站到台前 → 指向一栋楼 → 悬停约 0.3 秒 → 按 A（键盘 M）进入。");
    }

    [MenuItem("Tools/CampusVR/地图/④ 把地图台放进当前场景", false, 23)]
    public static void DropTableIntoCurrentScene()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TablePrefabPath);
        if (prefab == null)
        {
            Info("还没有地图台预制体，先跑 ①。");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        GameObject group = FindRoot(scene, "地图");
        if (group == null) group = new GameObject("地图");

        GameObject table = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        table.transform.SetParent(group.transform, false);

        Vector3 forward = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        forward.y = 0f;
        table.transform.position = new Vector3(forward.x, 0f, forward.z);

        Undo.RegisterCreatedObjectUndo(table, "放入地图台");
        Selection.activeGameObject = table;
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[CampusMap] 地图台已放入当前场景：" + table.transform.position);
    }

    // =====================================================================
    // 资源准备
    // =====================================================================

    private static string EnsureFbxPath()
    {
        if (!File.Exists(FbxPath) && File.Exists(LegacyFbxPath))
        {
            // 模型还在 Resources/ 下：挪到 Art/Models 并改名。
            // MoveAsset 会连 .meta 一起搬，GUID 不变，所以已有引用不会断。
            EnsureFolder("Assets/CampusVR/Art/Models");
            string err = AssetDatabase.MoveAsset(LegacyFbxPath, FbxPath);
            if (!string.IsNullOrEmpty(err))
            {
                Debug.LogError("[CampusMap] 移动模型失败：" + err +
                               "\n可以手动把 " + LegacyFbxPath + "（连 .meta）挪到 " + FbxPath + " 再重试。");
                return null;
            }
            AssetDatabase.Refresh();
            Debug.Log("[CampusMap] 模型已从 Resources 挪到：" + FbxPath);
        }

        if (!File.Exists(FbxPath))
        {
            Info("找不到模型文件：\n" + FbxPath + "\n\n" + LegacyFbxPath + "\n\n" +
                 "请把 ditu mesh.fbx 放到 Assets/CampusVR/Art/Models/ 并命名为 CampusMap.fbx。");
            return null;
        }

        // 刚移动过的资产，补一次同步导入，避免紧接的 LoadAssetAtPath 拿到 null
        if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath) == null)
            AssetDatabase.ImportAsset(FbxPath, ImportAssetOptions.ForceSynchronousImport);

        return FbxPath;
    }

    private static Material EnsureBuildingMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatBuildingPath);
        if (mat != null) return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");

        mat = new Material(shader);
        mat.name = "Campus_Map_Building";
        Color c = new Color(0.78f, 0.82f, 0.87f, 1f);
        mat.SetColor("_BaseColor", c);
        mat.SetColor("_Color", c);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
        // 悬停高亮靠 MPB 改 _EmissionColor，材质这边先把发光关键字打开
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", Color.black);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

        AssetDatabase.CreateAsset(mat, MatBuildingPath);
        return mat;
    }

    private static Material EnsureGroundMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatGroundPath);
        if (mat != null) return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");

        mat = new Material(shader);
        mat.name = "Campus_Map_Ground";
        Color c = new Color(0.34f, 0.37f, 0.42f, 1f);
        mat.SetColor("_BaseColor", c);
        mat.SetColor("_Color", c);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

        AssetDatabase.CreateAsset(mat, MatGroundPath);
        return mat;
    }

    private static Material EnsureFadeMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatFadePath);
        if (mat != null) return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            Debug.LogError("[CampusMap] 找不到 URP Unlit 着色器，黑场过渡将退化为硬切。");
            return null;
        }

        mat = new Material(shader);
        mat.name = "Campus_Map_Fade";
        mat.SetColor("_BaseColor", Color.black);
        mat.SetColor("_Color", Color.black);

        // URP Unlit 的透明表面参数
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        AssetDatabase.CreateAsset(mat, MatFadePath);
        return mat;
    }

    private static CampusMapCatalog EnsureCatalog(List<string> nodeNames)
    {
        EnsureFolder(ConfigDir);

        CampusMapCatalog catalog = AssetDatabase.LoadAssetAtPath<CampusMapCatalog>(CatalogPath);
        bool created = false;
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<CampusMapCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            created = true;
        }

        int added = 0;
        if (nodeNames != null)
        {
            for (int i = 0; i < nodeNames.Count; i++)
            {
                string node = nodeNames[i];
                if (FindEntryExact(catalog, node) != null) continue;

                CampusMapCatalog.Entry entry = new CampusMapCatalog.Entry();
                entry.nodeName = node;
                entry.displayName = SuggestDisplayName(node);
                entry.sceneName = string.Empty;
                entry.returnSpawn = CampusSceneRouter.DefaultHallReturn;
                catalog.entries.Add(entry);
                added++;
            }
        }

        if (created || added > 0)
        {
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("[CampusMap] 配置表" + (created ? "已创建" : "已更新") + "：" + CatalogPath +
                      "（新增 " + added + " 行，已有行的场景名不会被覆盖）");
        }
        return catalog;
    }

    private static CampusMapCatalog.Entry FindEntryExact(CampusMapCatalog catalog, string nodeName)
    {
        string key = CampusMapCatalog.Normalize(nodeName);
        for (int i = 0; i < catalog.entries.Count; i++)
        {
            CampusMapCatalog.Entry e = catalog.entries[i];
            if (e == null) continue;
            if (CampusMapCatalog.Normalize(e.nodeName) == key) return e;
        }
        return null;
    }

    /// <summary>
    /// 收集 `Art/Panoramas/` 下的全景照片（排除教室全景 Pano_Classroom，那张另有用途）。
    /// 现在的命名是中文地名（图书馆内部 / 一食堂二楼…），不再有 Pano_Campus_XX 前缀。
    /// </summary>
    private static Texture2D[] LoadCampusPanoramas()
    {
        List<Texture2D> list = new List<Texture2D>();
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { PanoramaDir });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            string file = Path.GetFileNameWithoutExtension(path);
            if (file.StartsWith("Pano_Classroom", System.StringComparison.OrdinalIgnoreCase)) continue;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) list.Add(tex);
        }
        list.Sort(delegate (Texture2D a, Texture2D b) { return string.CompareOrdinal(a.name, b.name); });
        return list.ToArray();
    }

    private static string SuggestDisplayName(string nodeName)
    {
        string key = CampusMapCatalog.Normalize(nodeName);
        switch (key)
        {
            case "a_library": return "图书馆";
            case "a_abcd": return "教学楼 A/B/C/D";
            case "a_e": return "E 教";
            case "a_shiyan1": return "实验一楼";
            case "a_shiyan2345": return "实验楼 2-5";
            case "a_shiyan678": return "实验楼 6-8";
            case "a_shitang1": return "一食堂";
            case "a_shitang2": return "二食堂";
            case "a_dahuo": return "大学生活动中心";
            case "a_tiyuchang": return "体育场";
            case "a_tiyuguan": return "体育馆";
            case "a_weihe1": return "围合楼 1";
            case "a_weihe2": return "围合楼 2";
            case "a_weihe3": return "围合楼 3";
            case "a_weihe4": return "围合楼 4";
            case "a_weihe5": return "围合楼 5";
            case "a_weihe6": return "围合楼 6";
            case "a_kuaidi": return "快递中心";
            case "a_jiaoshisushe": return "教师宿舍";
            case "gongneng": return "功能楼";
        }
        return nodeName;
    }

    // =====================================================================
    // 小工具
    // =====================================================================

    private static bool AddPickCollider(Transform building)
    {
        Bounds bounds = ComputeBounds(building);
        if (bounds.size.sqrMagnitude < 1e-8f) return false;

        Vector3 lossy = building.lossyScale;
        float lx = Mathf.Max(0.0001f, Mathf.Abs(lossy.x));
        float ly = Mathf.Max(0.0001f, Mathf.Abs(lossy.y));
        float lz = Mathf.Max(0.0001f, Mathf.Abs(lossy.z));

        BoxCollider box = building.GetComponent<BoxCollider>();
        if (box == null) box = building.gameObject.AddComponent<BoxCollider>();

        box.center = building.InverseTransformPoint(bounds.center);
        // 世界尺度 +3mm 水平余量 / +8mm 高度余量，换算成局部尺寸（楼体只有 1cm 级，靠余量好点中）
        box.size = new Vector3(
            bounds.size.x / lx + 0.006f / lx,
            bounds.size.y / ly + 0.008f / ly,
            bounds.size.z / lz + 0.006f / lz);
        // 必须是 trigger：瞬移弧线用 QueryTriggerInteraction.Ignore 做射线，
        // 这样玩家不会把"瞬移落点"打到沙盘顶上；地图自己的指针射线用 Collide 才认它。
        box.isTrigger = true;
        return true;
    }

    private static Bounds ComputeBounds(Transform root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bool any = false;
        Bounds bounds = new Bounds(root.position, Vector3.zero);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || !r.enabled) continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return bounds;
    }

    /// <summary>
    /// 造一块世界空间文字牌（例如台身正面的地图铭牌）。
    /// TMP 世界空间的字号单位不是米，直接给 fontSize 会大得离谱；
    /// 做法与 <c>CampusPanelFitter</c> 一致：先量首选尺寸，再按"目标单字高度"算缩放。
    /// </summary>
    private static TextMeshPro CreateStaticLabel(Transform parent, string name, string text,
        Vector3 localPosition, float charHeight)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.identity;

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.color = new Color(0.93f, 0.96f, 1f, 1f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = false;
        tmp.fontSize = 24f;
        tmp.enableWordWrapping = false;
        if (tmp.font == null) tmp.font = TMP_Settings.defaultFontAsset;

        tmp.ForceMeshUpdate();
        Vector2 pref = tmp.GetPreferredValues(text);
        int lines = 1;
        for (int i = 0; i < text.Length; i++) if (text[i] == '\n') lines++;
        float lineHeight = pref.y / Mathf.Max(1, lines);
        float scale = charHeight / Mathf.Max(0.0001f, lineHeight);

        tmp.rectTransform.sizeDelta = new Vector2(pref.x + 2f, pref.y + 2f);
        go.transform.localScale = Vector3.one * scale;
        return tmp;
    }

    private static GameObject CreateChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go;
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name == name) return roots[i];
        }
        return null;
    }

    private static GameObject FindChild(Transform parent, string name)
    {
        if (parent == null) return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform t = parent.GetChild(i);
            if (t != null && t.name == name) return t.gameObject;
        }
        return null;
    }

    private static void SyncBuildSettings()
    {
        string[] required =
        {
            HallPath,
            ScenesDir + "/Model_Dormitory.unity",
            ScenesDir + "/Model_Classroom.unity"
        };

        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>();
        for (int i = 0; i < required.Length; i++)
        {
            if (File.Exists(required[i])) list.Add(new EditorBuildSettingsScene(required[i], true));
        }

        EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
        for (int i = 0; i < existing.Length; i++)
        {
            string path = existing[i].path;
            if (string.IsNullOrEmpty(path)) continue;
            if (path.IndexOf("/Archive/", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
            bool dup = false;
            for (int j = 0; j < list.Count; j++)
                if (string.Equals(list[j].path, path, System.StringComparison.OrdinalIgnoreCase)) { dup = true; break; }
            if (!dup) list.Add(existing[i]);
        }

        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log("[CampusMap] Build Settings 已同步，共 " + list.Count + " 个场景（归档场景已排除）。");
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

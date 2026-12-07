#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 修复"编辑器里正常、PICO 真机上黑屏/不可见"的运行时材质问题。
///
/// 根因：<c>GuideVideoPresenter</c> 和 <c>CampusTeleportLocomotion</c> 都用
/// <c>Shader.Find("Universal Render Pipeline/Unlit")</c> 在运行时 new 材质。
/// 但项目里没有任何材质引用 URP/Unlit、它也不在 Always Included Shaders 里，
/// 所以**打包后该 shader 被裁剪，Shader.Find 返回 null** → 视频屏和瞬移弧线变成黑的/看不见。
///
/// 这里做三件事：
/// 1) 在 Assets/CampusVR/Resources/Core 下生成真正的材质资产（Resources 里的东西一定会进包）；
/// 2) 把 URP/Unlit 加进 GraphicsSettings 的 Always Included Shaders；
/// 3) 把这些材质挂到 GuideVideoPresenter.screenMaterial（预制体 + 各场景实例）。
///
/// 用法：菜单 CampusVR/修复运行时材质与 shader 裁剪，或由 MCP 调 <see cref="Apply"/>。
/// </summary>
public static class CampusRenderFix
{
    private const string VideoMatPath = "Assets/CampusVR/Resources/Core/CampusVideoScreen.mat";
    private const string ArcMatPath = "Assets/CampusVR/Resources/Core/CampusTeleportArc.mat";
    private const string UrpUnlitShader = "Universal Render Pipeline/Unlit";
    private const string GuidePrefabPath = "Assets/CampusVR/Prefabs/TourGuide/Guide_Presenter.prefab";

    private static readonly string[] Scenes =
    {
        "Assets/CampusVR/Scenes/Hall.unity",
        "Assets/CampusVR/Scenes/Model_Dormitory.unity",
        "Assets/CampusVR/Scenes/Model_Classroom.unity",
        "Assets/CampusVR/Scenes/Dev/Dev_TourSample.unity"
    };

    [MenuItem("CampusVR/修复运行时材质与 shader 裁剪")]
    public static void Apply()
    {
        Shader shader = Shader.Find(UrpUnlitShader);
        if (shader == null)
        {
            Debug.LogError("[CampusRenderFix] 找不到 " + UrpUnlitShader + "，URP 包是否安装？");
            return;
        }

        Material videoMat = EnsureMaterial(VideoMatPath, shader, new Color(0.06f, 0.07f, 0.08f, 1f), true);
        EnsureMaterial(ArcMatPath, shader, new Color(0.30f, 0.85f, 1f, 1f), false);
        EnsureAlwaysIncluded(shader);

        int prefabs = AssignOnPrefab(videoMat);
        int scenes = AssignInScenes(videoMat);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[CampusRenderFix] 材质已生成（视频屏 + 瞬移弧线），URP/Unlit 已加入 Always Included Shaders；" +
                  "预制体挂载 " + prefabs + " 处，场景挂载 " + scenes + " 处。");
    }

    private static Material EnsureMaterial(string path, Shader shader, Color baseColor, bool doubleSided)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            mat.name = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(mat, path);
        }

        if (mat.shader != shader) mat.shader = shader;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);   // Opaque
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 1f);
        // _Cull: 0=Off 1=Front 2=Back。视频屏做成双面，避免 Quad 朝向导致整块看不见。
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", doubleSided ? 0f : 2f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsureAlwaysIncluded(Shader shader)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (assets == null || assets.Length == 0)
        {
            Debug.LogWarning("[CampusRenderFix] 读不到 GraphicsSettings.asset");
            return;
        }

        SerializedObject so = new SerializedObject(assets[0]);
        SerializedProperty list = so.FindProperty("m_AlwaysIncludedShaders");
        if (list == null)
        {
            Debug.LogWarning("[CampusRenderFix] 找不到 m_AlwaysIncludedShaders");
            return;
        }

        for (int i = 0; i < list.arraySize; i++)
        {
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) return; // 已在列表里
        }

        list.InsertArrayElementAtIndex(list.arraySize);
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
        so.ApplyModifiedProperties();
        Debug.Log("[CampusRenderFix] 已把 " + UrpUnlitShader + " 加入 Always Included Shaders。");
    }

    private static int AssignOnPrefab(Material videoMat)
    {
        if (System.IO.File.Exists(GuidePrefabPath) == false) return 0;

        GameObject root = PrefabUtility.LoadPrefabContents(GuidePrefabPath);
        int changed = 0;
        try
        {
            foreach (GuideVideoPresenter presenter in root.GetComponentsInChildren<GuideVideoPresenter>(true))
            {
                if (presenter == null || presenter.screenMaterial == videoMat) continue;
                presenter.screenMaterial = videoMat;
                EditorUtility.SetDirty(presenter);
                changed++;
            }
            if (changed > 0) PrefabUtility.SaveAsPrefabAsset(root, GuidePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return changed;
    }

    private static int AssignInScenes(Material videoMat)
    {
        int changed = 0;
        foreach (string path in Scenes)
        {
            if (!System.IO.File.Exists(path)) continue;
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            bool dirty = false;

            foreach (GuideVideoPresenter presenter in Object.FindObjectsOfType<GuideVideoPresenter>(true))
            {
                if (presenter == null || presenter.screenMaterial == videoMat) continue;
                Undo.RecordObject(presenter, "挂载视频屏材质");
                presenter.screenMaterial = videoMat;
                EditorUtility.SetDirty(presenter);
                if (PrefabUtility.IsPartOfPrefabInstance(presenter))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(presenter);
                changed++;
                dirty = true;
            }

            if (dirty) EditorSceneManager.SaveScene(scene);
        }
        return changed;
    }
}
#endif

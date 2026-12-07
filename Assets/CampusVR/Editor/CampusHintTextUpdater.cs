#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 把场景里"展示框/标牌/导游词"上的键盘操作提示统一改成 PICO 手柄文案。
///
/// 实现要点：这些面板文案是多行字符串（YAML 里会被折行），逐字精确匹配很容易失手，
/// 所以按**首行前缀**识别整块，再整段重写。重复执行是幂等的。
///
/// 用法：菜单 CampusVR/更新操作提示为 VR 文案，或由 MCP 调 <see cref="ApplyAll"/>。
/// </summary>
public static class CampusHintTextUpdater
{
    private const string GuideOpening = "你好，欢迎来到校园导览！右手弧线瞄准地面、按握把即可瞬移。";

    /// <summary>首行前缀 → 整块新文案。</summary>
    private static readonly Dictionary<string, string> PanelByFirstLine = new Dictionary<string, string>
    {
        {
            "校园沉浸式导览",
            "校园沉浸式导览\n" +
            "瞬移 右手弧线瞄准地面 · 按握把落地\n" +
            "转身 右摇杆\n" +
            "A 键 进入传送门 / 锁定全景\n" +
            "B 键 返回大厅 / 退出全景\n" +
            "扳机 切换照片\n" +
            "靠近检查点自动讲解"
        },
        {
            "照片浏览",
            "照片浏览\n" +
            "A 键 锁定全景\n" +
            "扳机 换图 · B 键 退出"
        },
        {
            "宿舍 全景建模",
            "宿舍 全景建模\n" +
            "瞬移 右手瞄准地面 · 按握把落地\n" +
            "B 键 返回大厅"
        },
        {
            "教室 全景建模",
            "教室 全景建模\n" +
            "瞬移 右手瞄准地面 · 按握把落地\n" +
            "B 键 返回大厅"
        }
    };

    /// <summary>短文案精确替换（不折行的那些）。</summary>
    private static readonly Dictionary<string, string> ExactMap = new Dictionary<string, string>
    {
        { "宿舍展区\n按 M 进入建模", "宿舍展区\n按 A 键进入建模" },
        { "教室展区\n按 M 进入建模", "教室展区\n按 A 键进入建模" },
        { "宿舍 全景建模\n按 R 返回大厅", "宿舍 全景建模\n按 B 键返回大厅" },
        { "教室 全景建模\n按 R 返回大厅", "教室 全景建模\n按 B 键返回大厅" },
        { "返回大厅(R 亦可)", "返回大厅(按 B 键)" },
        { "进入展区", "按 A 键进入展区" }
    };

    private static readonly string[] TargetScenes =
    {
        "Assets/CampusVR/Scenes/Hall.unity",
        "Assets/CampusVR/Scenes/Model_Dormitory.unity",
        "Assets/CampusVR/Scenes/Model_Classroom.unity",
        "Assets/CampusVR/Scenes/Dev/Dev_TourSample.unity"
    };

    private const string GuidePrefabPath = "Assets/CampusVR/Prefabs/TourGuide/Guide_Presenter.prefab";

    [MenuItem("CampusVR/更新操作提示为 VR 文案")]
    public static void ApplyAll()
    {
        int total = 0;
        foreach (string path in TargetScenes)
        {
            if (!System.IO.File.Exists(path)) continue;
            total += UpdateScene(path);
        }
        int prefabChanged = UpdateGuidePrefab();
        var reported = new List<string>();
        total += UpdateGuideFlowAssets(ref reported);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[CampusHints] 场景/预制体改动 " + total + " 处，导游开场白改动 " + prefabChanged +
                  " 处，GuideFlow 台词改动 " + reported.Count + " 处。");
    }

    private static int UpdateScene(string scenePath)
    {
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        int changed = 0;
        var reported = new List<string>();

        foreach (TMP_Text label in Object.FindObjectsOfType<TMP_Text>(true))
        {
            if (label == null) continue;
            string current = label.text;
            if (string.IsNullOrEmpty(current)) continue;

            string updated = Rewrite(current);
            if (updated == current) continue;

            Undo.RecordObject(label, "更新 VR 操作文案");
            label.text = updated;
            EditorUtility.SetDirty(label);
            // 关键：这些文本大多在 prefab 实例上，不显式记录实例属性修改的话磁盘上不会落 override，
            // 表现就是"同一场景里两个相同文案只有一处被改了"。
            if (PrefabUtility.IsPartOfPrefabInstance(label))
                PrefabUtility.RecordPrefabInstancePropertyModifications(label);
            changed++;
            reported.Add(label.gameObject.name);
        }

        foreach (CampusTourGuide guide in Object.FindObjectsOfType<CampusTourGuide>(true))
        {
            if (guide == null || guide.defaultLine == GuideOpening) continue;
            Undo.RecordObject(guide, "更新导游开场白");
            guide.defaultLine = GuideOpening;
            EditorUtility.SetDirty(guide);
            changed++;
        }

        // 检查点台词已改为 GuideFlow 数据驱动（Assets/CampusVR/GuideFlow/*.asset），
        // 场景里残留的 CampusTourCheckpoint.line override 属于死数据，这里不再处理。
        // GuideFlow 资产在 ApplyAll 里统一改一次。

        if (changed > 0) EditorSceneManager.SaveScene(scene);
        Debug.Log("[CampusHints] " + scenePath + " 改动 " + changed + " 处: " + string.Join(", ", reported.ToArray()));
        return changed;
    }

    private static int UpdateGuidePrefab()
    {
        if (!System.IO.File.Exists(GuidePrefabPath)) return 0;

        GameObject root = PrefabUtility.LoadPrefabContents(GuidePrefabPath);
        int changed = 0;
        try
        {
            foreach (CampusTourGuide guide in root.GetComponentsInChildren<CampusTourGuide>(true))
            {
                if (guide == null || guide.defaultLine == GuideOpening) continue;
                guide.defaultLine = GuideOpening;
                EditorUtility.SetDirty(guide);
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

    /// <summary>
    /// 改写 GuideFlow 资产里的台词（当前项目的话语内容都在这里）。
    /// 返回改动条数。
    /// </summary>
    private static int UpdateGuideFlowAssets(ref List<string> reported)
    {
        int changed = 0;
        string[] guids = AssetDatabase.FindAssets("t:GuideFlow", new[] { "Assets/CampusVR" });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GuideFlow flow = AssetDatabase.LoadAssetAtPath<GuideFlow>(path);
            if (flow == null || flow.events == null) continue;

            bool dirty = false;
            foreach (GuideFlowEvent evt in flow.events)
            {
                if (evt == null || evt.actions == null) continue;
                foreach (GuideFlowAction action in evt.actions)
                {
                    if (action == null || string.IsNullOrEmpty(action.text)) continue;
                    string rewritten = RewriteCheckpointLine(action.text);
                    if (rewritten == action.text) continue;
                    action.text = rewritten;
                    dirty = true;
                    changed++;
                    reported.Add(flow.name + "/" + evt.title);
                }
            }

            if (dirty)
            {
                EditorUtility.SetDirty(flow);
                AssetDatabase.SaveAssetIfDirty(flow);
            }
        }
        return changed;
    }

    /// <summary>检查点/导游词里的键位说明改写（保持叙述口吻）。</summary>
    private static string RewriteCheckpointLine(string line)
    {
        string result = line;
        result = result.Replace("按 M(或右手扳机)", "按 A 键");
        result = result.Replace("按 M（或右手扳机）", "按 A 键");
        result = result.Replace("按 N 切换照片", "扣扳机切换照片");
        result = result.Replace("按 R 退出", "按 B 键退出");
        result = result.Replace("按 R 返回", "按 B 键返回");
        result = result.Replace("W/A/S/D", "右手弧线瞬移");
        return Normalize(result);
    }

    /// <summary>
    /// 统一手柄按键写法：去掉"（桌面按 X 键）"这类冗余括注，并把
    /// "按A" / "按A 键" / "按 A 键键" 这类拼接产物规范成 "按 A 键"。
    /// </summary>
    private static string Normalize(string text)
    {
        string result = text;
        // 桌面提示括注整体删除（现在是纯 VR 文案）
        result = System.Text.RegularExpressions.Regex.Replace(result, "[（(]\\s*桌面[^）)]*[）)]", "");
        result = result.Replace("按A 键键", "按 A 键");
        result = System.Text.RegularExpressions.Regex.Replace(result, "按\\s*A\\s*键?", "按 A 键");
        result = System.Text.RegularExpressions.Regex.Replace(result, "按\\s*B\\s*键?", "按 B 键");
        result = System.Text.RegularExpressions.Regex.Replace(result, "按\\s*M\\s*键?", "按 A 键");
        result = System.Text.RegularExpressions.Regex.Replace(result, "按\\s*R\\s*键?", "按 B 键");
        result = System.Text.RegularExpressions.Regex.Replace(result, "按\\s*N\\s*键?", "扣扳机");
        result = result.Replace("按 A 键键", "按 A 键");
        result = result.Replace("按 B 键键", "按 B 键");
        result = result.Replace("（ ）", "");
        result = result.Replace("()", "");
        return result;
    }

    private static string Rewrite(string text)
    {
        // 1) 短文案精确替换必须排在前面：否则 "宿舍 全景建模\n按 R 返回大厅" 会被下面的
        //    前缀规则误判成整块面板而整段覆盖。
        string mapped;
        if (ExactMap.TryGetValue(text, out mapped)) return mapped;

        // 2) 整块面板：按首行前缀识别
        string firstLine = text.Split('\n')[0].Trim();
        foreach (var pair in PanelByFirstLine)
        {
            if (firstLine.StartsWith(pair.Key)) return pair.Value;
        }

        // 3) 兜底：清理残留的键盘键位说法
        string result = text;
        result = result.Replace("主键(M/扳机)", "A 键");
        result = result.Replace("右手主键", "A 键");
        result = result.Replace("右手次键", "B 键");
        result = result.Replace("按 M", "按 A 键");
        result = result.Replace("按 R", "按 B 键");
        result = result.Replace("按 N", "扣扳机");
        result = result.Replace("移动 W/A/S/D", "瞬移 右手弧线瞄准地面 · 按握把落地");
        result = result.Replace("升降 Q/E", "转身 右摇杆");
        result = result.Replace("转向 按住鼠标右键", "视角 转头环视");
        return Normalize(result);
    }
}
#endif

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 校园地图的"建筑 ↔ 场景"配置表（唯一数据源，改这里不用改代码）。
///
/// 资产路径：`Assets/CampusVR/Config/CampusMapCatalog.asset`
/// （编辑器菜单 `Tools > CampusVR > 地图 > ① 生成地图台预制体` 会在缺省时自动建好，
///   并按 FBX 里的 20 个建筑节点预填中文名；之后随便改，重新生成预制体不会覆盖你改过的行。）
///
/// 一个 entry 对应地图上的一栋楼：
/// - <see cref="Entry.sceneName"/> 留空 = 该楼"未开放"，名牌显示"建设中"，
///   按主键会打开它的全景照片（如果配置了照片或地图台上有总照片表）。
/// - 填了场景名 = 可进入，必须同时满足：场景文件在 `Scenes/` 下 + 在 Build Settings 里。
/// </summary>
[CreateAssetMenu(fileName = "CampusMapCatalog", menuName = "CampusVR/校园地图目录", order = 20)]
public sealed class CampusMapCatalog : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        [Tooltip("地图里那栋楼的节点名（FBX 子物体名，如 A_library）。生成工具会自动填")]
        public string nodeName = "";

        [Tooltip("名牌上显示的中文名")]
        public string displayName = "";

        [Tooltip("目标场景名（与 Scenes/ 下文件名一致，且必须在 Build Settings 里）；留空 = 未开放")]
        public string sceneName = "";

        [Tooltip("从这栋楼回大厅时的落点（大厅场景里的空物体名，建议统一 MapReturn）")]
        public string returnSpawn = "MapReturn";

        [Tooltip("名牌第二行的备注；留空按状态自动生成（建设中 / 可进入）")]
        public string note = "";

        [Tooltip("可进入时的强调色")]
        public Color accent = new Color(0.30f, 0.85f, 0.65f, 1f);

        [Tooltip("可选：这栋楼自己的全景照片（未开放时点开看）。留空 = 用地图台上的总照片表")]
        public Texture2D[] photos;

        /// <summary>是否已接上场景（可传送）。</summary>
        public bool IsAvailable { get { return !string.IsNullOrEmpty(sceneName); } }

        /// <summary>名牌副标题（没手填就按状态给）。</summary>
        public string ResolvedNote
        {
            get
            {
                if (!string.IsNullOrEmpty(note)) return note;
                return IsAvailable ? "可进入" : "建设中";
            }
        }
    }

    [Tooltip("每栋楼一行；顺序无关，按 nodeName 匹配")]
    public List<Entry> entries = new List<Entry>();

    /// <summary>按节点名查表；先精确匹配，再退化为"包含"匹配（防 Unity 加后缀）。</summary>
    public Entry Find(string nodeName)
    {
        if (string.IsNullOrEmpty(nodeName) || entries == null) return null;
        string key = Normalize(nodeName);
        if (key.Length == 0) return null;

        for (int i = 0; i < entries.Count; i++)
        {
            Entry e = entries[i];
            if (e == null) continue;
            if (Normalize(e.nodeName) == key) return e;
        }
        for (int i = 0; i < entries.Count; i++)
        {
            Entry e = entries[i];
            if (e == null) continue;
            string k = Normalize(e.nodeName);
            if (k.Length == 0) continue;
            if (key.StartsWith(k, StringComparison.Ordinal) || k.StartsWith(key, StringComparison.Ordinal)) return e;
        }
        return null;
    }

    /// <summary>
    /// 统一的节点名规整：截掉 FBX 的隐藏分隔符（`\x00\x01Model`）、去掉 Unity 的 `(Clone)`/`(1)` 后缀、
    /// 去空格、转小写。地图节点名和配置表名两边都用它，避免"看起来一样却匹配不上"。
    /// </summary>
    public static string Normalize(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;

        int cut = raw.IndexOf('\0');
        if (cut >= 0) raw = raw.Substring(0, cut);
        raw = raw.Trim();

        int paren = raw.IndexOf(" (", StringComparison.Ordinal);
        if (paren > 0) raw = raw.Substring(0, paren);

        return raw.Replace(" ", string.Empty).ToLowerInvariant();
    }
}

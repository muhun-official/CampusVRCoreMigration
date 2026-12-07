using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// 全景照片库（哪一个场景放哪些照片，都在这个资产里配）。
///
/// 资产路径：`Assets/CampusVR/Config/CampusPanoLibrary.asset`
/// 由 `Tools > CampusVR > 全景 > ① 生成全景场景` 自动扫描 `Art/Panoramas/` 建好。
///
/// 为什么要单独一个库：原来 37 张全景是**序列化在大厅的球体预制体里**的
/// （见 ARCHITECTURE 的待办），进大厅就全部常驻。现在大厅只留地图台，
/// 全景照片只在 Scene_Panorama 里被引用 —— 只在进那个场景时才加载。
/// </summary>
[CreateAssetMenu(fileName = "CampusPanoLibrary", menuName = "CampusVR/全景照片库", order = 21)]
public sealed class CampusPanoLibrary : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        [Tooltip("显示名（留空则用文件名）")]
        public string displayName = "";

        [Tooltip("等距圆柱（2:1）全景贴图")]
        public Texture2D photo;

        public string ResolvedName
        {
            get
            {
                if (!string.IsNullOrEmpty(displayName)) return displayName;
                return photo != null ? photo.name : "未命名";
            }
        }
    }

    public List<Entry> entries = new List<Entry>();

    public int Count { get { return entries != null ? entries.Count : 0; } }

    public Entry Get(int index)
    {
        if (entries == null || entries.Count == 0) return null;
        int i = ((index % entries.Count) + entries.Count) % entries.Count; // 负数也安全
        return entries[i];
    }

    public int Wrap(int index)
    {
        if (entries == null || entries.Count == 0) return 0;
        return ((index % entries.Count) + entries.Count) % entries.Count;
    }

    /// <summary>全部照片（给"随便看看"的入口用）。</summary>
    public Texture2D[] CollectPhotos()
    {
        List<Texture2D> list = new List<Texture2D>();
        for (int i = 0; i < Count; i++)
        {
            Entry e = Get(i);
            if (e != null && e.photo != null) list.Add(e.photo);
        }
        return list.ToArray();
    }

    /// <summary>
    /// 按名字找跟某个地点相关的照片：楼叫"图书馆" → 命中"图书馆1楼 / 图书馆内部…"；
    /// 楼叫"体育馆" → 命中"室内体育馆"。找不到就返回空数组（调用方再退回全部照片）。
    /// </summary>
    public Texture2D[] CollectMatching(string placeName)
    {
        if (string.IsNullOrEmpty(placeName)) return new Texture2D[0];

        string full = NormalizeName(placeName);
        string core = CoreName(full);
        // 宽松层：去掉"楼/馆/场/厅"后缀（"围合楼4" → "围合"），
        // 让"围合楼 4"能匹配到"围合4 晚上"、"实验楼"能匹配到"实验室"
        string bare = core;
        if (bare.Length > 2)
        {
            char last = bare[bare.Length - 1];
            if (last == '楼' || last == '馆' || last == '场' || last == '厅')
                bare = bare.Substring(0, bare.Length - 1);
        }

        // 分层：先严格（full/core），严格层有结果就不再用宽松层，
        // 否则"体育馆"会因为"体育"这两个字把"室外体育场"也捞进来。
        Texture2D[] strict = Collect(full, core);
        if (strict.Length > 0) return strict;
        return Collect(bare);
    }

    private Texture2D[] Collect(params string[] keys)
    {
        List<Texture2D> list = new List<Texture2D>();
        for (int i = 0; i < Count; i++)
        {
            Entry e = Get(i);
            if (e == null || e.photo == null) continue;
            string entry = NormalizeName(e.ResolvedName);
            if (entry.Length == 0) continue;

            bool hit = false;
            for (int c = 0; c < keys.Length && !hit; c++)
            {
                string key = keys[c];
                if (string.IsNullOrEmpty(key) || key.Length < 2) continue;
                if (entry.IndexOf(key, StringComparison.Ordinal) >= 0) hit = true;
                else if (key.IndexOf(entry, StringComparison.Ordinal) >= 0) hit = true;
            }
            if (hit) list.Add(e.photo);
        }
        return list.ToArray();
    }

    /// <summary>去空格、去标点，方便做包含匹配。</summary>
    public static string NormalizeName(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        StringBuilder sb = new StringBuilder(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (char.IsWhiteSpace(c)) continue;
            if (c == '/' || c == '、' || c == '-' || c == '_' || c == '(' || c == ')' || c == '（' || c == '）') continue;
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>取名字里第一个"/ 空格"之前的部分（"教学楼 A/B/C/D" → "教学楼"）。</summary>
    private static string CoreName(string normalized)
    {
        if (string.IsNullOrEmpty(normalized)) return string.Empty;
        int end = 0;
        while (end < normalized.Length && IsCjk(normalized[end])) end++;
        return end >= 2 ? normalized.Substring(0, end) : normalized;
    }

    private static bool IsCjk(char c)
    {
        return c >= 0x3400 && c <= 0x9FFF;
    }
}

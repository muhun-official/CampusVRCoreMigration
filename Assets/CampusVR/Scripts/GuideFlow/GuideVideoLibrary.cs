using System;
using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// 引导视频库：把"引导员讲解视频"集中登记成 id -> VideoClip。
/// 事件系统里只写 id（如 classroom），换素材时不用改流程资产。
///
/// 约定：
/// - 视频本体放在 Assets/CampusVR/Art/Videos/（大体积二进制按工程约定不入 git，只留 .meta）。
/// - 还没做出来的场景对应的视频，勾上 reservedForLater：流程引用它会自动跳过，
///   等场景做好后取消勾选即可启用。
/// </summary>
[CreateAssetMenu(fileName = "GuideVideoLibrary", menuName = "CampusVR/引导视频库", order = 11)]
public sealed class GuideVideoLibrary : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        [Tooltip("流程里引用的 id（小写英文，如 classroom / canteen）")]
        public string id;

        [Tooltip("显示名（给人看）")]
        public string title;

        [Tooltip("视频片段")]
        public VideoClip clip;

        [Tooltip("备注：这段视频讲什么、对应哪个场景")]
        [TextArea(1, 3)]
        public string note;

        [Tooltip("预留给尚未建成的场景：勾上后流程引用它会被跳过")]
        public bool reservedForLater;

        public bool IsAvailable { get { return clip != null && !reservedForLater; } }
    }

    [Tooltip("全部引导视频")]
    public Entry[] entries = new Entry[0];

    /// <summary>按 id 找可播放的片段；预留或缺失都返回 null。</summary>
    public VideoClip Find(string id)
    {
        Entry e = FindEntry(id);
        return e != null && e.IsAvailable ? e.clip : null;
    }

    public Entry FindEntry(string id)
    {
        if (string.IsNullOrEmpty(id) || entries == null) return null;
        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i] != null && string.Equals(entries[i].id, id, StringComparison.OrdinalIgnoreCase))
                return entries[i];
        }
        return null;
    }

    /// <summary>给调试/提示用：返回不可播放的原因。</summary>
    public string Explain(string id)
    {
        Entry e = FindEntry(id);
        if (e == null) return "视频库里没有 id=" + id;
        if (e.reservedForLater) return "id=" + id + "（" + e.title + "）是预留素材，场景还没做";
        if (e.clip == null) return "id=" + id + " 还没有绑定视频片段";
        return null;
    }
}

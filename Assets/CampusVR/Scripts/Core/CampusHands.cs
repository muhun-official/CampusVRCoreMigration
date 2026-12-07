using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// 找"玩家视角 / 左右手柄"的小工具（瞬移、地图台、以后的手持面板都用它）。
///
/// 改造前这段逻辑散在 <c>CampusTeleportLocomotion.ResolveHand</c> 和
/// <c>CampusVRCoreBootstrap</c> 里各写一遍，命名规则不一致就会"某个功能突然找不到手柄"。
/// 现在统一到一处：按名字关键词在 XR Origin 子树里找，找不到就退回头显相机（编辑器里也能用）。
///
/// PICO 真机上 rig 来自 `Resources/Core/Complete XR Origin Set Up Variant`，
/// 控制器节点名形如 `[Building Block] Right Controller`，所以匹配用"包含关键词"而不是等号。
/// </summary>
public static class CampusHands
{
    private static readonly string[] RightKeywords =
    {
        "Right Controller", "RightHand", "Right Hand", "RightController", "RightHandController"
    };

    private static readonly string[] LeftKeywords =
    {
        "Left Controller", "LeftHand", "Left Hand", "LeftController", "LeftHandController"
    };

    private static Transform right;
    private static Transform left;
    private static float nextSearchTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        right = null;
        left = null;
        nextSearchTime = 0f;
    }

    /// <summary>右手柄（找不到就退回相机，保证编辑器里也能指）。</summary>
    public static Transform Right
    {
        get
        {
            if (IsUsable(right)) return right;
            right = FindHandThrottled(RightKeywords);
            return IsUsable(right) ? right : Head;
        }
    }

    /// <summary>左手柄（找不到就退回相机）。</summary>
    public static Transform Left
    {
        get
        {
            if (IsUsable(left)) return left;
            left = FindHandThrottled(LeftKeywords);
            return IsUsable(left) ? left : Head;
        }
    }

    /// <summary>头显相机（等价于 CampusVRCoreBootstrap.Viewer）。</summary>
    public static Transform Head
    {
        get { return CampusVRCoreBootstrap.Viewer; }
    }

    private static bool IsUsable(Transform t)
    {
        return t != null && t.gameObject != null && t.gameObject.activeInHierarchy;
    }

    /// <summary>
    /// 手柄查找带节流：控件没被识别时不要每帧扫一遍 XR Origin 子树
    /// （GetComponentsInChildren 会分配数组，逐帧调用就是白送的 GC）。
    /// </summary>
    private static Transform FindHandThrottled(string[] keywords)
    {
        if (Time.unscaledTime < nextSearchTime) return null;
        nextSearchTime = Time.unscaledTime + 1f;
        return FindHand(keywords);
    }

    private static Transform FindHand(string[] keywords)
    {
        XROrigin origin = Object.FindObjectOfType<XROrigin>();
        if (origin == null) return null;

        Transform[] all = origin.GetComponentsInChildren<Transform>(true);
        for (int k = 0; k < keywords.Length; k++)
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                if (all[i].name.IndexOf(keywords[k], System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return all[i];
            }
        }
        return null;
    }
}

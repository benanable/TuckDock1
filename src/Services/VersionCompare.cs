using System;
using System.Linq;

namespace TuckDock.Services;

/// <summary>
/// 语义化版本比较（含预发布）：preview.10 &gt; preview.9；正式版高于同号预发布。
/// 仅接受 主.次.修订[-预发布] 形式；预发布按点分段，数字段按数值比较。
/// </summary>
internal static class VersionCompare
{
    internal static bool TryParse(string text, out int[] core, out string[] pre)
    {
        core = Array.Empty<int>();
        pre = Array.Empty<string>();
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim().TrimStart('v', 'V');
        string[] parts = text.Split(new[] { '-' }, 2);
        string[] nums = parts[0].Split('.');
        if (nums.Length is < 2 or > 3) return false;
        core = new int[3];
        for (int i = 0; i < nums.Length; i++)
        {
            if (!int.TryParse(nums[i], out int n) || n < 0) return false;
            core[i] = n;
        }
        if (parts.Length == 2)
        {
            if (parts[1].Length == 0) return false;
            pre = parts[1].Split('.');
            if (pre.Any(s => s.Length == 0)) return false;
        }
        return true;
    }

    /// <summary>a 相对 b：负数更旧，0 相同，正数更新。解析失败视为最旧。</summary>
    internal static int Compare(string a, string b)
    {
        bool okA = TryParse(a, out int[] ca, out string[] pa);
        bool okB = TryParse(b, out int[] cb, out string[] pb);
        if (!okA && !okB) return 0;
        if (!okA) return -1;
        if (!okB) return 1;
        for (int i = 0; i < 3; i++)
        {
            if (ca[i] != cb[i]) return ca[i].CompareTo(cb[i]);
        }
        if (pa.Length == 0 && pb.Length == 0) return 0;
        if (pa.Length == 0) return 1;   // 正式版 > 预发布
        if (pb.Length == 0) return -1;
        int len = Math.Min(pa.Length, pb.Length);
        for (int i = 0; i < len; i++)
        {
            bool na = int.TryParse(pa[i], out int ia);
            bool nb = int.TryParse(pb[i], out int ib);
            if (na && nb) { if (ia != ib) return ia.CompareTo(ib); }
            else if (na) return -1;      // 数字段 < 字母段
            else if (nb) return 1;
            else { int c = string.CompareOrdinal(pa[i], pb[i]); if (c != 0) return c; }
        }
        return pa.Length.CompareTo(pb.Length);
    }

    internal static bool IsPrerelease(string text) => TryParse(text, out _, out string[] pre) && pre.Length > 0;
}

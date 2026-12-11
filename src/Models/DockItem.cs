using System.IO;

namespace TuckDock.Models;

/// <summary>
/// Dock 上的一个入口：应用 / 文件夹 / 文件。
/// </summary>
public class DockItem
{
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 目标的绝对路径；也允许是系统命令名（如 explorer.exe），此时不做存在性检查。
    /// </summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>图标占位字符，仅在无法从文件提取图标时使用。</summary>
    public string? Icon { get; set; }

    /// <summary>
    /// 目标当前不可用（U 盘未挂载、网络盘断开、文件被移走）。
    /// 这类条目必须保留在配置里，只做标记，绝不能静默删除。
    /// </summary>
    public bool IsMissing { get; set; }

    /// <summary>是否为真实文件夹（不可用的条目不参与判断）。</summary>
    public bool IsFolder => !IsMissing && IsPathLike && Directory.Exists(Path);

    /// <summary>路径形态（含分隔符）才做存在性检查；纯命令名跳过。</summary>
    public bool IsPathLike =>
        !string.IsNullOrWhiteSpace(Path)
        && (Path!.IndexOf('\\') >= 0 || Path.IndexOf('/') >= 0 || Path.IndexOf(':') >= 0);

    /// <summary>重新计算 <see cref="IsMissing"/>。</summary>
    public void RefreshAvailability()
    {
        if (string.IsNullOrWhiteSpace(Path))
        {
            IsMissing = true;
            return;
        }

        // 系统命令名（explorer.exe、notepad.exe 等）交由系统解析，不标记缺失。
        if (!IsPathLike)
        {
            IsMissing = false;
            return;
        }

        IsMissing = !File.Exists(Path) && !Directory.Exists(Path);
    }
}
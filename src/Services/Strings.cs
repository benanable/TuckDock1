using System.Collections.Generic;

namespace TuckDock.Services;

/// <summary>
/// 界面文案（c9 首版：设置窗口与托盘菜单）。
/// 通过 Settings 页切换 zh-CN / en-US，立即生效并持久化。
/// </summary>
public static class Strings
{
    public static string Language { get; set; } = "zh-CN";

    private static readonly Dictionary<string, (string Zh, string En)> Table = new()
    {
        ["settings.title"] = ("TuckDock 设置", "TuckDock Settings"),
        ["settings.general"] = ("通用", "General"),
        ["settings.appearance"] = ("外观", "Appearance"),
        ["settings.behavior"] = ("行为", "Behavior"),
        ["settings.about"] = ("关于", "About"),
        ["settings.autostart"] = ("开机自启", "Start with Windows"),
        ["settings.autostart.hint"] = ("默认关闭。勾选后写入当前用户的自启项，随时可取消。", "Off by default. Writes a per-user startup entry, reversible anytime."),
        ["settings.language"] = ("界面语言", "Language"),
        ["settings.autohide"] = ("自动隐藏 Dock（触底弹出，1 分钟无接触收回）", "Auto-hide Dock (pop up at bottom edge, retract after 1 min idle)"),
        ["settings.openlogs"] = ("打开日志文件夹", "Open log folder"),
        ["settings.close"] = ("关闭", "Close"),
        ["settings.version"] = ("版本", "Version"),
        ["settings.repo"] = ("项目主页", "Repository"),
        ["settings.license"] = ("协议", "License"),
        ["tray.showHide"] = ("显示 / 隐藏 Dock", "Show / Hide Dock"),
        ["tray.autohide"] = ("自动隐藏 Dock", "Auto-hide Dock"),
        ["tray.icons"] = ("隐藏 / 显示桌面图标", "Hide / Show desktop icons"),
        ["tray.taskbar"] = ("隐藏 / 显示系统任务栏", "Hide / Show system taskbar"),
        ["tray.settings"] = ("设置…", "Settings…"),
        ["tray.exit"] = ("退出 TuckDock", "Exit TuckDock"),
        ["search.title"] = ("搜索桌面 Office 文件", "Search desktop Office files"),
        ["search.empty"] = ("没有匹配的 Office 文件（只搜索桌面及子目录）", "No matching Office files (desktop and subfolders only)"),
        ["dock.icons.hide"] = ("隐藏桌面图标", "Hide desktop icons"),
        ["dock.icons.show"] = ("显示桌面图标", "Show desktop icons"),
        ["dock.taskbar.hide"] = ("隐藏系统任务栏", "Hide system taskbar"),
        ["dock.taskbar.show"] = ("显示系统任务栏", "Show system taskbar"),
        ["dock.search"] = ("搜索桌面 Office 文件", "Search desktop Office files"),
        ["dock.remove.confirm"] = ("确定从 Dock 移除「{0}」吗？", "Remove \"{0}\" from the dock?"),
        ["dock.group.tip"] = ("{0}（{1} 项，可把文件拖进来归类）", "{0} ({1} items, drop files here to group)"),
        ["dock.group.empty"] = ("{0}（空文件夹）", "{0} (empty group)"),
        ["folder.moveout.confirm"] = ("把「{0}」移出到 Dock？", "Move \"{0}\" out to the dock?"),
        ["group.default"] = ("文件夹", "Group"),
    };

    public static string L(string zh, string en) => Language == "en-US" ? en : zh;

    public static string T(string key)
    {
        if (Table.TryGetValue(key, out var pair))
        {
            return Language == "en-US" ? pair.En : pair.Zh;
        }
        return key;
    }
}

using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace TuckDock.Services;

// Explorer 隐藏任务栏后不再暴露按钮树。隐藏前只保存系统箭头的 Invoke 能力。
internal sealed class NativeTray
{
    private Task<InvokePattern?>? _button;
    private static readonly string[] Labels = { "显示隐藏的图标", "显示隐藏图标", "Show hidden icons", "顯示隱藏的圖示" };

    internal void Prepare()
    {
        // 只启动后台查找，不在调用线程（UI）同步等待；Toggle 按任务状态判断就绪。
        _button = Task.Run(Find);
    }

    private static InvokePattern? Find()
    {
        try
        {
            if (!TaskbarService.TryFindTaskbar(out var tray)) return null;
            var root = AutomationElement.FromHandle(tray);
            var names = Array.ConvertAll(Labels, label => (Condition)new PropertyCondition(AutomationElement.NameProperty, label));
            var match = new AndCondition(new OrCondition(names),
                new OrCondition(new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.NormalButton"),
                                new PropertyCondition(AutomationElement.ClassNameProperty, "Button")));
            var arrow = root.FindFirst(TreeScope.Descendants, match);
            if (arrow != null && arrow.TryGetCurrentPattern(InvokePattern.Pattern, out var pattern))
                return (InvokePattern)pattern;
        }
        catch (Exception ex) { LogService.Warn("原生托盘无法定位：" + ex.Message); }
        return null;
    }

    internal bool Toggle()
    {
        if (TaskbarService.TryGetVisible(out bool visible) && visible) Prepare();
        // 按需等待：启动/隐藏前的预准备通常已完成；未完成时给用户点击一次短暂等待，避免误报未找到。
        if (_button != null && !_button.IsCompleted) _button.Wait(600);
        if (_button?.Status != TaskStatus.RanToCompletion || _button.Result is not { } arrow) return false;
        try
        {
            arrow.Invoke();
            return true;
        }
        catch (Exception ex) { LogService.Warn("原生托盘无法打开：" + ex.Message); return false; }
    }

    internal static bool IsOpen => IsWindowVisible(FindWindow("TopLevelWindowForOverflowXamlIsland", null)) ||
        IsWindowVisible(FindWindow("NotifyIconOverflowWindow", null));

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string cls, string? title);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
}

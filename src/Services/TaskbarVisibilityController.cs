namespace TuckDock.Services;

/// <summary>
/// 任务栏可见性控制器（c11）。与桌面图标共用 <see cref="VisibilityController"/> 的三层保障，
/// 只是目标换成任务栏、标记文件名独立（taskbar-hidden.flag）。
/// </summary>
public class TaskbarVisibilityController
{
    internal const string FlagFileName = "taskbar-hidden.flag";
    private readonly VisibilityController _core;

    public TaskbarVisibilityController(string stateDirectory) : this(stateDirectory, null) { }

    internal TaskbarVisibilityController(string stateDirectory, System.Action? beforeHide)
        => _core = new VisibilityController(stateDirectory, FlagFileName, new TaskbarTarget(stateDirectory) { BeforeHide = beforeHide });

    /// <summary>当前期望的任务栏可见性。</summary>
    public bool DesiredVisible => _core.DesiredVisible;

    internal void HideAtStartup() => _core.HideAtStartup();
    internal void CancelStartupHide() => _core.CancelStartupHide();

    /// <summary>设置并立即应用任务栏可见性；成功后同步标记文件。</summary>
    public bool SetVisible(bool visible, out string error) => _core.SetVisible(visible, out error);

    /// <summary>按期望状态校正实际状态（explorer 重启后重新隐藏）。</summary>
    public void SyncToDesired() => _core.SyncToDesired();

    /// <summary>恢复任务栏并清除标记。退出路径统一调用这里。</summary>
    public void RestoreOnExit() => _core.RestoreOnExit();

    /// <summary>启动时兜底：上次若崩溃/被强杀，任务栏可能仍处于隐藏状态。</summary>
    public static void RecoverStaleState(string stateDirectory)
        => VisibilityController.RecoverStaleState(stateDirectory, FlagFileName, new TaskbarTarget(stateDirectory));
}

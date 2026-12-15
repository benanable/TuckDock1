using System.IO;

namespace TuckDock.Services;

/// <summary>
/// 桌面图标可见性控制器（c3）。三层保障逻辑见共用的 <see cref="VisibilityController"/>，
/// 本类只固定「桌面图标」这个目标与标记文件名，保持原有公开接口不变。
/// </summary>
public class IconVisibilityController
{
    internal const string FlagFileName = "icons-hidden.flag";
    private readonly VisibilityController _core;

    public IconVisibilityController(string stateDirectory)
        => _core = new VisibilityController(stateDirectory, FlagFileName, new DesktopIconTarget());

    /// <summary>当前期望的图标可见性。</summary>
    public bool DesiredVisible => _core.DesiredVisible;

    internal void HideAtStartup() => _core.HideAtStartup();
    internal void CancelStartupHide() => _core.CancelStartupHide();

    /// <summary>设置并立即应用图标可见性；成功后同步标记文件。</summary>
    public bool SetVisible(bool visible, out string error) => _core.SetVisible(visible, out error);

    /// <summary>按期望状态校正实际状态（explorer 重启后重新隐藏）。</summary>
    public void SyncToDesired() => _core.SyncToDesired();

    /// <summary>恢复桌面图标并清除标记。退出路径统一调用这里。</summary>
    public void RestoreOnExit() => _core.RestoreOnExit();

    /// <summary>启动时兜底：上次若崩溃/被强杀，桌面图标可能仍处于隐藏状态。</summary>
    public static void RecoverStaleState(string stateDirectory)
        => VisibilityController.RecoverStaleState(stateDirectory, FlagFileName, new DesktopIconTarget());
}

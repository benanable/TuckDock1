using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TuckDock.Models;
using TuckDock.Services;
using static TuckDock.Services.Strings;

namespace TuckDock.Views;

public partial class DockWindow
{
    private AppCenterWindow? _appCenter;
    private DockItem? _catalogDrag;
    internal List<DockItem> Catalog => _config.Catalog;

    private void ToggleCenter()
    {
        if (_appCenter != null) { _appCenter.Close(); return; }
        _folder?.Close();
        ClosePreview();
        _panel.ClearPointer();
        _appCenter = new AppCenterWindow(this);
        _appCenter.Closed += (_, _) => _appCenter = null;
        _appCenter.Show();
    }

    internal void LaunchFromCatalog(DockItem item)
    {
        _appCenter?.Close();
        OpenApp(item, _frame);
    }

    internal void ChangeCatalog(Action update) => Edit(update);

    internal void PickCatalogApps(Window owner, List<DockItem> target)
    {
        var picker = FilePicker(true);
        picker.Filter = L("程序和快捷方式|*.exe;*.lnk;*.url", "Apps and shortcuts|*.exe;*.lnk;*.url");
        if (picker.ShowDialog(owner) != true) return;
        var apps = picker.FileNames.Select(path => new DockItem {
            Path = path, Name = System.IO.Path.GetFileNameWithoutExtension(path)
        });
        AddToCatalog(target, apps);
    }

    internal int AddToCatalog(List<DockItem> target, IEnumerable<DockItem> incoming)
    {
        var known = new HashSet<string>(DockTree.Leaves(Catalog).Select(i => i.Path), StringComparer.OrdinalIgnoreCase);
        var fresh = incoming.Where(i => AppCatalog.IsApp(i.Path) && known.Add(i.Path)).ToList();
        if (fresh.Count == 0) return 0;
        Edit(() => target.AddRange(fresh));
        return AppCatalog.Parent(Catalog, fresh[0]) != null ? fresh.Count : 0;
    }

    internal void PinFromCatalog(DockItem item, List<DockItem>? target = null, int index = 0, DockItem? merge = null)
    {
        var copy = AppCatalog.ForPin(item, _items, ShortcutExport.Resolve);
        if (copy == null) return;
        foreach (var leaf in DockTree.Leaves(new[] { copy })) leaf.RefreshAvailability();
        // 只移动独立副本，清单内的位置、参数和快捷方式文件不受主栏拖放影响。
        Edit(() => {
            if (!DockTree.Move(new List<DockItem> { copy }, copy, target ?? _items, index, merge, T("group.default")))
                throw new InvalidOperationException(L("固定位置已变化，请重试。", "The destination changed. Try again."));
            foreach (var leaf in DockTree.Leaves(new[] { copy })) ForgetPin(leaf.Path);
        });
    }

    internal void DragCatalogItem(Border tile, DockItem item)
    {
        _catalogDrag = item;
        try { DragDrop.DoDragDrop(tile, new DataObject("TuckDock.Catalog", "entry"), DragDropEffects.Copy); }
        finally { _catalogDrag = null; ClearHint(); }
    }

    internal bool IsCatalogDrag => _catalogDrag != null;
}

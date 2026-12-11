using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TuckDock.Models;

namespace TuckDock.Services
{
    /// <summary>Dock 配置：每行 name TAB path，存于 %APPDATA%\TuckDock\dock.txt。</summary>
    public class DockConfigService
    {
        private readonly string _dir;
        private readonly string _file;

        public DockConfigService() : this(null)
        {
        }

        public DockConfigService(string baseDir)
        {
            _dir = string.IsNullOrEmpty(baseDir)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TuckDock")
                : baseDir;
            _file = Path.Combine(_dir, "dock.txt");
        }

        public string FilePath
        {
            get { return _file; }
        }

        public List<DockItem> Load()
        {
            var items = new List<DockItem>();
            if (!File.Exists(_file))
            {
                return Defaults();
            }
            try
            {
                foreach (string line in File.ReadAllLines(_file, Encoding.UTF8))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length < 2) continue;
                    if (!File.Exists(parts[1]) && !Directory.Exists(parts[1])) continue;
                    items.Add(new DockItem { Name = parts[0], Path = parts[1] });
                }
            }
            catch
            {
                // 配置文件损坏时退回默认。
                return Defaults();
            }
            return items.Count > 0 ? items : Defaults();
        }

        public void Save(IEnumerable<DockItem> items)
        {
            Directory.CreateDirectory(_dir);
            var lines = new List<string>();
            foreach (DockItem item in items)
            {
                lines.Add(item.Name + "\t" + item.Path);
            }
            File.WriteAllLines(_file, lines, Encoding.UTF8);
        }

        private List<DockItem> Defaults()
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            var list = new List<DockItem>();
            list.Add(new DockItem { Name = "资源管理器", Path = "explorer.exe", Icon = "\uD83D\uDCC1" });
            list.Add(new DockItem { Name = "浏览器", Path = "msedge.exe", Icon = "\uD83C\uDF10" });
            list.Add(new DockItem { Name = "记事本", Path = "notepad.exe", Icon = "\uD83D\uDCDD" });
            if (Directory.Exists(desktop))
            {
                list.Add(new DockItem { Name = "桌面", Path = desktop, Icon = "\uD83D\uDCC1" });
            }
            return list;
        }
    }
}

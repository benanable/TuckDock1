using System;

namespace TuckDock.Models
{
    /// <summary>Dock 上的一个入口：应用 / 文件夹 / 文件。</summary>
    public class DockItem
    {
        public string Name { get; set; }

        public string Path { get; set; }

        /// <summary>暂存图标字符（真实图标提取成功后不再使用）。</summary>
        public string Icon { get; set; }

        public bool IsFolder
        {
            get { return !string.IsNullOrEmpty(Path) && System.IO.Directory.Exists(Path); }
        }
    }
}

using System;
using System.IO;
using System.Text;

namespace TuckDock.Services;

/// <summary>
/// 应用设置（c9）。存于配置目录的 settings.txt，格式 <c>key=value</c>。
/// 目前包含：开机自启、语言、自动隐藏。
/// </summary>
public class AppSettings
{
    private const string FileName = "settings.txt";

    private readonly string _path;

    public AppSettings(string dataDirectory)
    {
        _path = Path.Combine(dataDirectory, FileName);
    }

    /// <summary>开机自启（默认关闭，由用户在设置里主动开启）。</summary>
    public bool AutoStart { get; set; }

    /// <summary>界面语言：zh-CN / en-US。</summary>
    public string Language { get; set; } = "zh-CN";

    /// <summary>Dock 自动隐藏（默认开启）。</summary>
    public bool AutoHide { get; set; } = true;

    public string FilePath => _path;

    public void Load()
    {
        if (!File.Exists(_path))
        {
            return;
        }

        try
        {
            foreach (string line in File.ReadAllLines(_path, Encoding.UTF8))
            {
                int split = line.IndexOf('=');
                if (split <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, split).Trim();
                string value = line.Substring(split + 1).Trim();

                switch (key)
                {
                    case "AutoStart":
                        AutoStart = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
                        break;
                    case "Language":
                        Language = value.Length > 0 ? value : "zh-CN";
                        break;
                    case "AutoHide":
                        AutoHide = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            LogService.Warn("读取设置失败，使用默认值：" + ex.Message);
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path) ?? ".");
            string temp = _path + ".tmp";

            var sb = new StringBuilder();
            sb.AppendLine("AutoStart=" + (AutoStart ? "1" : "0"));
            sb.AppendLine("Language=" + Language);
            sb.AppendLine("AutoHide=" + (AutoHide ? "1" : "0"));

            File.WriteAllText(temp, sb.ToString(), Encoding.UTF8);
            File.Copy(temp, _path, overwrite: true);
            File.Delete(temp);
        }
        catch (Exception ex)
        {
            LogService.Error("保存设置失败", ex);
        }
    }
}

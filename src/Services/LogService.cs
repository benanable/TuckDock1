using System;
using System.IO;
using System.Text;

namespace TuckDock.Services;

/// <summary>
/// 简易滚动日志。异常不再被静默吞掉，出问题可以直接看日志。
/// 单个文件超过 2MB 时轮转为 .1 备份，只保留一份历史。
/// </summary>
public static class LogService
{
    private const long MaxBytes = 2 * 1024 * 1024;

    private static readonly object Gate = new();
    private static string? _filePath;

    public static string? FilePath => _filePath;

    /// <summary>初始化日志目录，默认 %APPDATA%\TuckDock\logs；失败时回退到程序目录。</summary>
    public static void Initialize(string? directory = null)
    {
        string dir = string.IsNullOrEmpty(directory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "TuckDock",
                "logs")
            : directory!;

        if (TrySetPath(dir))
        {
            return;
        }

        // 回退：程序目录，保证任何情况下都有日志可查。
        string fallback = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "logs");
        if (!TrySetPath(fallback))
        {
            _filePath = null;
        }
    }

    private static bool TrySetPath(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            _filePath = Path.Combine(dir, "tuckdock.log");

            // 立刻写一行，确认目录真的可写（有些位置能建目录却不能建文件）。
            File.AppendAllText(_filePath, string.Empty, Encoding.UTF8);
            return true;
        }
        catch
        {
            _filePath = null;
            return false;
        }
    }

    public static void Info(string message) => Write("INFO", message, null);

    public static void Warn(string message) => Write("WARN", message, null);

    public static void Error(string message, Exception? ex = null) => Write("ERROR", message, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        if (_filePath is null)
        {
            return;
        }

        try
        {
            lock (Gate)
            {
                RotateIfNeeded();

                var sb = new StringBuilder();
                sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"))
                  .Append(" [").Append(level).Append("] ")
                  .Append(message);

                if (ex is not null)
                {
                    sb.AppendLine().Append(ex);
                }

                File.AppendAllText(_filePath, sb.AppendLine().ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // 写日志失败不能让程序崩。
        }
    }

    private static void RotateIfNeeded()
    {
        if (_filePath is null || !File.Exists(_filePath))
        {
            return;
        }

        var info = new FileInfo(_filePath);
        if (info.Length < MaxBytes)
        {
            return;
        }

        string backup = _filePath + ".1";
        try
        {
            if (File.Exists(backup))
            {
                File.Delete(backup);
            }
            File.Move(_filePath, backup);
        }
        catch
        {
            // 轮转失败就继续往原文件追加。
        }
    }
}
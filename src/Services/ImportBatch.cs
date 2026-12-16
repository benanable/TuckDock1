using System;
using System.Collections.Generic;
using System.IO;

namespace TuckDock.Services;

/// <summary>一次开始菜单导入的批次记录：实际新增路径与本批新建的分组。</summary>
internal sealed class ImportBatch
{
    internal DateTime TimeUtc;
    internal List<string> Paths = new();
    internal List<string> Groups = new();
}

/// <summary>
/// 批次记录独立存放在 imports.txt：旧版本不读该文件，dock.txt 格式保持不变，
/// 因此旧版读取新数据目录不会把批次行误认为入口。
/// </summary>
internal static class ImportBatchStore
{
    private static string PathFor(string dataDir) => Path.Combine(dataDir, "imports.txt");

    internal static ImportBatch? Load(string dataDir)
    {
        try
        {
            string file = PathFor(dataDir);
            if (!File.Exists(file)) return null;
            var lines = File.ReadAllLines(file);
            if (lines.Length == 0 || !long.TryParse(lines[0], out long ticks)) return null;
            var batch = new ImportBatch { TimeUtc = new DateTime(ticks, DateTimeKind.Utc) };
            foreach (var line in lines)
            {
                if (line.StartsWith("P\t", StringComparison.Ordinal)) batch.Paths.Add(line.Substring(2));
                else if (line.StartsWith("G\t", StringComparison.Ordinal)) batch.Groups.Add(line.Substring(2));
            }
            return batch.Paths.Count == 0 ? null : batch;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            LogService.Warn("读取导入批次失败：" + ex.Message);
            return null;
        }
    }

    internal static void Save(string dataDir, ImportBatch batch)
    {
        try
        {
            Directory.CreateDirectory(dataDir);
            var lines = new List<string> { batch.TimeUtc.Ticks.ToString() };
            lines.AddRange(batch.Paths.ConvertAll(p => "P\t" + p));
            lines.AddRange(batch.Groups.ConvertAll(g => "G\t" + g));
            File.WriteAllLines(PathFor(dataDir), lines);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { LogService.Warn("保存导入批次失败：" + ex.Message); }
    }

    internal static void Clear(string dataDir)
    {
        try { if (File.Exists(PathFor(dataDir))) File.Delete(PathFor(dataDir)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { LogService.Warn("清除导入批次失败：" + ex.Message); }
    }
}
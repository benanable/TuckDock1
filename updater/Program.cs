using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;
using TuckDock.Services;

namespace TuckDock.Updater;

/// <summary>
/// 独立更新器：等主进程退出 → 备份白名单文件 → 替换/静默安装 → 拉起新版并等就绪握手；
/// 失败则恢复备份、拉起旧版、记录失败版本。绝不删除用户数据目录。
/// </summary>
internal static class Program
{
    private static string _log = "";

    private static void Log(string message)
    {
        try { File.AppendAllText(_log, DateTime.Now.ToString("HH:mm:ss ") + message + Environment.NewLine); } catch { }
    }

    private static int Main(string[] args)
    {
        if (args.Length < 1) return 2;
        Dictionary<string, object> a;
        try { a = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(args[0])); }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 2; }
        string staged = (string)a["stagedDir"];
        _log = Path.Combine(staged, "updater.log");
        string target = (string)a["targetDir"];
        string package = (string)a["packagePath"];
        string ready = (string)a["readyFile"];
        string tag = (string)a["tag"];
        int pid = Convert.ToInt32(a["pid"]);
        string mode = (string)a["mode"];
        string backup = Path.Combine(staged, "backup");
        Log("更新开始 " + tag + " mode=" + mode);
        for (int i = 0; i < 60; i++)
        {
            try { Process.GetProcessById(pid); Thread.Sleep(500); }
            catch (ArgumentException) { break; }
        }
        Directory.CreateDirectory(backup);
        foreach (var file in Directory.GetFiles(target))
        {
            if (UpdateFiles.IsProgramFile(Path.GetFileName(file)))
                File.Copy(file, Path.Combine(backup, Path.GetFileName(file)), true);
        }
        Process? newProcess = null;
        try
        {
            if (mode == "portable")
            {
                string extract = Path.Combine(staged, "extract");
                if (Directory.Exists(extract)) Directory.Delete(extract, true);
                ZipFile.ExtractToDirectory(package, extract);
                foreach (var file in Directory.GetFiles(extract))
                {
                    if (UpdateFiles.IsProgramFile(Path.GetFileName(file)))
                        File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
                }
            }
            else
            {
                var setup = Process.Start(package, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-");
                if (setup == null || !setup.WaitForExit(180000) || setup.ExitCode != 0)
                    throw new IOException("安装程序未成功退出");
            }
            string exe = Path.Combine(target, "TuckDock.exe");
            newProcess = Process.Start(exe, "--update-ready=\"" + ready + "\"");
            for (int i = 0; i < 60 && !File.Exists(ready); i++) Thread.Sleep(500);
            if (File.Exists(ready))
            {
                Log("新版就绪，清理备份");
                try { Directory.Delete(backup, true); } catch { }
                return 0;
            }
            throw new IOException("新版未在限时内就绪");
        }
        catch (Exception ex)
        {
            Log("更新失败：" + ex.Message + "；回退旧版");
            try { newProcess?.Kill(); } catch { }
            foreach (var file in Directory.GetFiles(backup))
            {
                try { File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true); } catch { }
            }
            try { File.WriteAllText(Path.Combine(staged, "failed.txt"), tag); } catch { }
            try { Process.Start(Path.Combine(target, "TuckDock.exe")); } catch { }
            return 1;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using TuckDock.Models;
using TuckDock.Services;

namespace TuckDock.Tests
{
    /// <summary>无 UI 的单元测试运行器：验证 DockItem 与 DockConfigService 的纯逻辑。</summary>
    static class TestRunner
    {
        private static int _passed;
        private static int _failed;

        static int Main()
        {
            Run("DockItem_IsFolder_true_for_directory", TestIsFolderTrue);
            Run("DockItem_IsFolder_false_for_file", TestIsFolderFalse);
            Run("DockConfig_roundtrip", TestRoundtrip);
            Run("DockConfig_filters_missing_paths", TestFiltersMissing);
            Run("DockConfig_defaults_when_empty", TestDefaultsWhenEmpty);

            Console.WriteLine();
            Console.WriteLine("PASSED: " + _passed + "  FAILED: " + _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("PASS  " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("FAIL  " + name + " -> " + ex.Message);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }

        private static string NewTempDir()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string dir = Path.Combine(baseDir, "test-tmp-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void Cleanup(string dir)
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch
            {
                // Cleanup failures must not fail the test run.
            }
        }

        private static void TestIsFolderTrue()
        {
            string dir = NewTempDir();
            var item = new DockItem { Name = "dir", Path = dir };
            Assert(item.IsFolder, "directory should be detected as folder");
            Cleanup(dir);
        }

        private static void TestIsFolderFalse()
        {
            string dir = NewTempDir();
            string file = Path.Combine(dir, "a.txt");
            File.WriteAllText(file, "x");
            var item = new DockItem { Name = "file", Path = file };
            Assert(!item.IsFolder, "file must not be detected as folder");
            Cleanup(dir);
        }

        private static void TestRoundtrip()
        {
            string dir = NewTempDir();
            string file = Path.Combine(dir, "b.txt");
            File.WriteAllText(file, "x");

            var service = new DockConfigService(dir);
            var items = new List<DockItem>();
            items.Add(new DockItem { Name = "b", Path = file });
            service.Save(items);

            var loaded = service.Load();
            Assert(loaded.Count == 1, "expected 1 item, got " + loaded.Count);
            Assert(loaded[0].Name == "b", "name mismatch");
            Assert(loaded[0].Path == file, "path mismatch");
            Cleanup(dir);
        }

        private static void TestFiltersMissing()
        {
            string dir = NewTempDir();
            File.WriteAllLines(Path.Combine(dir, "dock.txt"), new string[]
            {
                "gone\t" + Path.Combine(dir, "does-not-exist.txt"),
                "fine\t" + Path.Combine(dir, "fine.txt")
            });
            File.WriteAllText(Path.Combine(dir, "fine.txt"), "x");

            var service = new DockConfigService(dir);
            var loaded = service.Load();
            Assert(loaded.Count == 1, "missing path should be filtered, got " + loaded.Count);
            Assert(loaded[0].Name == "fine", "wrong item kept");
            Cleanup(dir);
        }

        private static void TestDefaultsWhenEmpty()
        {
            string dir = NewTempDir();
            var service = new DockConfigService(dir);
            var loaded = service.Load();
            Assert(loaded.Count > 0, "empty config should fall back to defaults");
            Cleanup(dir);
        }
    }
}

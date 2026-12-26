// Chronicon 工具箱 —— 极简测试框架（断言 + 用例注册 + 控制台运行器）
// 不引入任何第三方库：直接编译待测源码，在本进程内运行，返回非 0 表示有失败用例。
using System;
using System.Collections.Generic;

using ChroniconToolbox.Data;

namespace ChroniconToolbox.Tests
{
    internal sealed class AssertFailedException : Exception
    {
        public AssertFailedException(string message) : base(message)
        {
        }
    }

    // 用于「本机环境不满足前提」的用例（例如没有存档、游戏正在运行）
    internal sealed class SkipException : Exception
    {
        public SkipException(string message) : base(message)
        {
        }
    }

    internal static class Check
    {
        public static void True(bool condition, string message)
        {
            if (!condition) throw new AssertFailedException(message);
        }

        public static void False(bool condition, string message)
        {
            if (condition) throw new AssertFailedException(message);
        }

        public static void Equal(long expected, long actual, string message)
        {
            if (expected != actual)
                throw new AssertFailedException(message + "（期望 " + expected + "，实际 " + actual + "）");
        }

        public static void Equal(string expected, string actual, string message)
        {
            if (!string.Equals(expected, actual, StringComparison.Ordinal))
                throw new AssertFailedException(message + "（期望「" + Brief(expected) + "」，实际「" + Brief(actual) + "」）");
        }

        // 十六进制比较不区分大小写（游戏写出的字段值可能大写，工具重编码输出小写）
        public static void EqualHex(string expected, string actual, string message)
        {
            if (string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase)) return;
            string e = expected ?? "";
            string a = actual ?? "";
            int n = Math.Min(e.Length, a.Length);
            int diff = -1;
            for (int i = 0; i < n; i++)
            {
                if (char.ToLowerInvariant(e[i]) != char.ToLowerInvariant(a[i])) { diff = i; break; }
            }
            throw new AssertFailedException(message + "（十六进制不一致：长度 " + e.Length + " / " + a.Length +
                                            "，首个差异位置 " + (diff < 0 ? n : diff) + "）");
        }

        public static void EqualDouble(double expected, double actual, double tolerance, string message)
        {
            if (Math.Abs(expected - actual) > tolerance)
                throw new AssertFailedException(message + "（期望 " + expected + "，实际 " + actual + "）");
        }

        public static void InRange(double value, double min, double max, string message)
        {
            if (value < min || value > max)
                throw new AssertFailedException(message + "（" + value + " 不在 " + min + " ~ " + max + " 之间）");
        }

        public static void Contains(string text, string part, string message)
        {
            if (text == null || text.IndexOf(part, StringComparison.Ordinal) < 0)
                throw new AssertFailedException(message + "（文本中找不到「" + part + "」，文本长度 " +
                                                (text == null ? 0 : text.Length) + "）");
        }

        public static void Throws(Action action, string messagePart, string message)
        {
            try
            {
                action();
            }
            catch (SkipException)
            {
                throw;
            }
            catch (Exception ex)
            {
                if (ex.Message.IndexOf(messagePart, StringComparison.Ordinal) < 0)
                    throw new AssertFailedException(message +
                        "（异常信息为「" + ex.Message + "」，期望包含「" + messagePart + "」）");
                return;
            }
            throw new AssertFailedException(message + "（没有抛出异常）");
        }

        public static void Skip(string reason)
        {
            throw new SkipException(reason);
        }

        // 失败信息里不要贴完整存档数据，超过 60 字符就截断
        private static string Brief(string s)
        {
            if (s == null) return "null";
            if (s.Length <= 60) return s;
            return s.Substring(0, 60) + "...（共 " + s.Length + " 字符）";
        }
    }

    internal sealed class TestCase
    {
        public string Name;
        public Action Body;
    }

    internal static class TestRunner
    {
        private static readonly List<TestCase> Cases = new List<TestCase>();

        public static void Add(string name, Action body)
        {
            TestCase c = new TestCase();
            c.Name = name;
            c.Body = body;
            Cases.Add(c);
        }

        public static int Main(string[] args)
        {
            SaveModelTests.Register();
            ItemWriterTests.Register();
            SaveReaderTests.Register();
            ItemMetaTests.Register();
            StashUnlockTests.Register();
            InfiniteStashTests.Register();
            CharacterLevelsTests.Register();
            AutoPotionTests.Register();

            // 把数据目录指到空的临时目录：ItemMeta / ItemLibrary 会优先读取数据目录里的缓存，
            // 不隔离的话词条用例跑的是本机真实缓存，换一台机器结果就可能不同。
            string dataDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "ChroniconToolboxTests", Guid.NewGuid().ToString("n"));
            System.IO.Directory.CreateDirectory(dataDir);
            ToolSettings.DataDirOverride = dataDir;

            int exitCode;
            try
            {
                exitCode = RunAll();
            }
            finally
            {
                ToolSettings.DataDirOverride = null;
                try
                {
                    System.IO.Directory.Delete(dataDir, true);
                }
                catch
                {
                }
                try
                {
                    // 父目录为空时一并删除；非空（例如另有测试进程在跑）则保留
                    System.IO.Directory.Delete(System.IO.Path.GetDirectoryName(dataDir), false);
                }
                catch
                {
                }
            }
            return exitCode;
        }

        private static int RunAll()
        {
            int pass = 0;
            int fail = 0;
            int skip = 0;
            List<string> failures = new List<string>();
            for (int i = 0; i < Cases.Count; i++)
            {
                TestCase c = Cases[i];
                try
                {
                    c.Body();
                    pass++;
                    Console.WriteLine("[PASS] " + c.Name);
                }
                catch (SkipException ex)
                {
                    skip++;
                    Console.WriteLine("[SKIP] " + c.Name + " —— " + ex.Message);
                }
                catch (Exception ex)
                {
                    fail++;
                    string msg = ex is AssertFailedException
                        ? ex.Message
                        : ex.GetType().Name + "：" + ex.Message;
                    Console.WriteLine("[FAIL] " + c.Name + " —— " + msg);
                    failures.Add(c.Name + "：" + msg);
                }
            }

            Console.WriteLine();
            Console.WriteLine(string.Format("用例 {0} 个：通过 {1}，失败 {2}，跳过 {3}",
                Cases.Count, pass, fail, skip));
            if (fail > 0)
            {
                Console.WriteLine("失败明细：");
                for (int i = 0; i < failures.Count; i++) Console.WriteLine("  × " + failures[i]);
                return 1;
            }
            return 0;
        }
    }
}

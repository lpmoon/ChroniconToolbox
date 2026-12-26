// Chronicon 工具箱 —— 设置持久化与游戏目录探测
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace ChroniconToolbox.Data
{
    internal static class ToolSettings
    {
        public static string GameDirectory = "";
        public static string LocaleName = "CN";
        public static bool LightTheme = false;             // 亮色模式
        public static string UiLanguage = "zh";            // 界面语言：zh / en

        // 迷雾网格（ds_grid 注册表）的静态槽 RVA。游戏升级后该地址可能搬迁，
        // 工具在连接失败时自动重新定位并回写此值。1.4.0.0 默认 0x143aaae90。
        public static ulong FogSlotRva = 0x143aaae90UL;

        // 自动喝药配置（地址为运行时地址，仅在定位时的游戏进程内有效）
        public static bool AutoPotionEnabled = false;
        public static double AutoPotionThreshold = 50.0;   // 血量低于该百分比（0~100）时喝药
        public static string AutoPotionHpAddr = "";       // 当前血量运行时地址（十六进制）
        public static string AutoPotionMaxHpAddr = "";    // 最大血量运行时地址（十六进制）
        public static int AutoPotionPid;                  // 定位时的游戏进程 PID，PID 变化即失效
        public static double AutoPotionMaxHpValue;        // 上次检测到的总血量，供下次快速精确定位
        public static string AutoPotionKey = "";          // 喝药快捷键（单个字母或数字），为空则不可用

        private static string dataDirOverride;

        // 数据目录覆盖：仅供单元测试隔离本机的真实缓存；为空时使用默认目录
        public static string DataDirOverride
        {
            get { return dataDirOverride; }
            internal set { dataDirOverride = value; }
        }

        private static string saveDirOverride;

        // 存档目录覆盖：仅供单元测试隔离真实存档；为空时使用游戏默认目录
        public static string SaveDirOverride
        {
            get { return saveDirOverride; }
            internal set { saveDirOverride = value; }
        }

        public static string DataDir
        {
            get
            {
                string d = DataDirOverride;
                if (string.IsNullOrEmpty(d))
                    d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChroniconToolbox");
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                return d;
            }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(DataDir, "config.ini"); }
        }

        public static void Load()
        {
            try
            {
                if (!File.Exists(ConfigPath)) return;
                foreach (string raw in File.ReadAllLines(ConfigPath, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim().ToLowerInvariant();
                    string v = line.Substring(i + 1).Trim();
                    if (k == "gamedir") GameDirectory = v;
                    else if (k == "locale" && v.Length > 0) LocaleName = v;
                    else if (k == "theme") LightTheme = v.Equals("light", StringComparison.OrdinalIgnoreCase);
                    else if (k == "uilang" && v.Length > 0) UiLanguage = v;
                    else if (k == "autopotion") AutoPotionEnabled = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "autopotion_threshold")
                    {
                        double d;
                        if (double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) AutoPotionThreshold = d;
                    }
                    else if (k == "autopotion_hp") AutoPotionHpAddr = v;
                    else if (k == "autopotion_maxhp") AutoPotionMaxHpAddr = v;
                    else if (k == "autopotion_pid")
                    {
                        int pid;
                        if (int.TryParse(v, out pid)) AutoPotionPid = pid;
                    }
                    else if (k == "autopotion_maxhpvalue")
                    {
                        double mv;
                        if (double.TryParse(v, System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out mv))
                            AutoPotionMaxHpValue = mv;
                    }
                    else if (k == "autopotion_key") AutoPotionKey = v;
                    else if (k == "fog_slot")
                    {
                        string t = v.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? v.Substring(2) : v;
                        ulong sv;
                        if (ulong.TryParse(t, System.Globalization.NumberStyles.HexNumber,
                                System.Globalization.CultureInfo.InvariantCulture, out sv) && sv > 0)
                            FogSlotRva = sv;
                    }
                }
            }
            catch
            {
            }
        }

        public static void Save()
        {
            try
            {
                File.WriteAllText(ConfigPath,
                    "gamedir=" + GameDirectory + "\r\n" +
                    "locale=" + LocaleName + "\r\n" +
                    "theme=" + (LightTheme ? "light" : "dark") + "\r\n" +
                    "uilang=" + UiLanguage + "\r\n" +
                    "autopotion=" + (AutoPotionEnabled ? "1" : "0") + "\r\n" +
                    "autopotion_threshold=" + AutoPotionThreshold.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\r\n" +
                    "autopotion_hp=" + AutoPotionHpAddr + "\r\n" +
                    "autopotion_maxhp=" + AutoPotionMaxHpAddr + "\r\n" +
                    "autopotion_pid=" + AutoPotionPid + "\r\n" +
                    "autopotion_maxhpvalue=" + AutoPotionMaxHpValue.ToString("R",
                        System.Globalization.CultureInfo.InvariantCulture) + "\r\n" +
                    "autopotion_key=" + AutoPotionKey + "\r\n" +
                    "fog_slot=" + FogSlotRva.ToString("x") + "\r\n", Encoding.UTF8);
            }
            catch
            {
            }
        }

        // 解析十六进制地址字符串（支持 0x 前缀），失败返回 0
        public static ulong ParseAddress(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            s = s.Trim();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s.Substring(2);
            ulong v;
            return ulong.TryParse(s, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        public static bool IsValidGameDirectory(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;
            return File.Exists(Path.Combine(dir, "data.win")) || File.Exists(Path.Combine(dir, "Chronicon.exe"));
        }

        public static List<string> GetAvailableLocales(string dir)
        {
            List<string> r = new List<string>();
            try
            {
                string loc = Path.Combine(dir, "locale");
                if (!Directory.Exists(loc)) return r;
                foreach (string d in Directory.GetDirectories(loc))
                {
                    if (File.Exists(Path.Combine(d, "items"))) r.Add(Path.GetFileName(d));
                }
            }
            catch
            {
            }
            return r;
        }

        public static string GetLocaleDisplayName(string name)
        {
            switch (name.ToUpperInvariant())
            {
                case "CN": return "简体中文";
                case "TW": return "繁体中文";
                case "EN": return "English";
                case "JP": return "日本語";
                case "KR": return "한국어";
                case "DE": return "Deutsch";
                case "FR": return "Français";
                case "ES": return "Español";
                case "RU": return "Русский";
                case "PT": return "Português";
                default: return name;
            }
        }

        public static string DetectGameDirectory()
        {
            try
            {
                foreach (Process p in Process.GetProcessesByName("Chronicon"))
                {
                    try
                    {
                        string f = p.MainModule.FileName;
                        if (!string.IsNullOrEmpty(f))
                        {
                            string d = Path.GetDirectoryName(f);
                            if (IsValidGameDirectory(d)) return d;
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            List<string> bases = new List<string>();
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("SteamPath");
                        if (v is string && ((string)v).Length > 0) bases.Add((string)v);
                    }
                }
            }
            catch
            {
            }
            try
            {
                foreach (DriveInfo di in DriveInfo.GetDrives())
                {
                    if (di.DriveType != DriveType.Fixed) continue;
                    string root = di.RootDirectory.FullName;
                    bases.Add(Path.Combine(root, "SteamLibrary"));
                    bases.Add(Path.Combine(root, "Program Files (x86)\\Steam"));
                    bases.Add(Path.Combine(root, "Steam"));
                }
            }
            catch
            {
            }
            for (int i = 0; i < bases.Count; i++)
            {
                string cand = Path.Combine(Path.Combine(Path.Combine(bases[i], "steamapps"), "common"), "Chronicon");
                if (IsValidGameDirectory(cand)) return cand;
            }
            return "";
        }
    }
}

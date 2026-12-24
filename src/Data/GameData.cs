// Chronicon 工具箱 —— 从游戏目录生成离线数据
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

using ChroniconToolbox.Models;

namespace ChroniconToolbox.Data
{
    internal static class GameData
    {
        public static string ItemDatabasePath
        {
            get { return Path.Combine(ToolSettings.DataDir, "itemdb.tsv"); }
        }

        public static string EnchantTablePath
        {
            get { return Path.Combine(ToolSettings.DataDir, "enchants.tsv"); }
        }

        public static string IconAtlasPath
        {
            get { return Path.Combine(ToolSettings.DataDir, "itemicons.png"); }
        }

        public static bool HasInitializedData
        {
            get { return File.Exists(ItemDatabasePath); }
        }

        public static bool HasCachedIcons
        {
            get { return File.Exists(IconAtlasPath); }
        }

        public static void ClearCache()
        {
            try
            {
                if (File.Exists(ItemDatabasePath)) File.Delete(ItemDatabasePath);
            }
            catch
            {
            }
            try
            {
                if (File.Exists(EnchantTablePath)) File.Delete(EnchantTablePath);
            }
            catch
            {
            }
            try
            {
                if (File.Exists(IconAtlasPath)) File.Delete(IconAtlasPath);
            }
            catch
            {
            }
            InvalidateDataCache();
        }

        // 物品数据或附魔表的来源变化后，清空内存里的缓存，下次读取时重新加载
        public static void InvalidateDataCache()
        {
            ItemLibrary.InvalidateCache();
            ItemMeta.ResetEnchants();
        }

        // 物品图标图集随初始化一同写入数据目录；清除缓存后需要重新生成。
        public static bool EnsureCachedIcons()
        {
            if (File.Exists(IconAtlasPath)) return true;
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("itemicons.png"))
                {
                    if (s == null) return false;
                    using (FileStream fs = new FileStream(IconAtlasPath, FileMode.Create, FileAccess.Write))
                    {
                        byte[] buffer = new byte[81920];
                        int n;
                        while ((n = s.Read(buffer, 0, buffer.Length)) > 0) fs.Write(buffer, 0, n);
                    }
                }
                return File.Exists(IconAtlasPath);
            }
            catch
            {
                return false;
            }
        }

        private static string FindLocaleFile(string gameDir, string locale, string file)
        {
            try
            {
                string loc = Path.Combine(gameDir, "locale");
                if (!Directory.Exists(loc)) return null;
                foreach (string d in Directory.GetDirectories(loc))
                {
                    if (!string.Equals(Path.GetFileName(d), locale, StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (string f in Directory.GetFiles(d))
                    {
                        if (string.Equals(Path.GetFileName(f), file, StringComparison.OrdinalIgnoreCase)) return f;
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        private static string Unquote(string s)
        {
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"') s = s.Substring(1, s.Length - 2);
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char n = s[i + 1];
                    if (n == 'n') { sb.Append('\n'); i++; continue; }
                    if (n == 't') { sb.Append(' '); i++; continue; }
                    if (n == 'r') { i++; continue; }
                    if (n == '"') { sb.Append('"'); i++; continue; }
                    if (n == '\\') { sb.Append('\\'); i++; continue; }
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ").Trim();
        }

        private static Dictionary<int, string[]> LoadBaseline()
        {
            Dictionary<int, string[]> d = new Dictionary<int, string[]>();
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("itemdb.tsv"))
                {
                    if (s == null) return d;
                    using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                    {
                        string line;
                        while ((line = sr.ReadLine()) != null)
                        {
                            if (line.Length == 0 || line[0] == '#') continue;
                            string[] p = line.Split('\t');
                            if (p.Length < 5) continue;
                            int id;
                            if (!int.TryParse(p[0], out id)) continue;
                            d[id] = p;
                        }
                    }
                }
            }
            catch
            {
            }
            return d;
        }

        public static BuildResult BuildFromGameDirectory(string gameDir, string locale)
        {
            BuildResult res = new BuildResult();
            if (!ToolSettings.IsValidGameDirectory(gameDir))
            {
                res.Message = "游戏目录无效，请在设置中选择正确的 Chronicon 安装目录。";
                return res;
            }
            string itemsPath = FindLocaleFile(gameDir, locale, "items");
            if (itemsPath == null)
            {
                res.Message = "在游戏目录中找不到本地化文件：locale\\" + locale + "\\items";
                return res;
            }
            Dictionary<int, string> names = new Dictionary<int, string>();
            Dictionary<int, string> texts = new Dictionary<int, string>();
            Dictionary<int, string> flavors = new Dictionary<int, string>();
            Dictionary<string, string[]> setdefs = new Dictionary<string, string[]>(StringComparer.Ordinal);
            try
            {
                foreach (string raw in File.ReadAllLines(itemsPath, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '[' || line[0] == ';') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = Unquote(line.Substring(eq + 1).Trim());
                    int us = key.LastIndexOf('_');
                    if (us <= 0) continue;
                    string tail = key.Substring(us + 1).ToLowerInvariant();
                    if (key.StartsWith("item_", StringComparison.OrdinalIgnoreCase))
                    {
                        int us2 = key.IndexOf('_');
                        int us3 = key.IndexOf('_', us2 + 1);
                        if (us3 < 0) continue;
                        string idStr = key.Substring(us2 + 1, us3 - us2 - 1);
                        int id;
                        if (!int.TryParse(idStr, out id)) continue;
                        if (tail == "name") names[id] = Clean(val);
                        else if (tail == "txt") texts[id] = Clean(val);
                        else if (tail == "flavor") flavors[id] = Clean(val);
                        continue;
                    }
                    string head = key.Substring(0, us);
                    {
                        string[] arr;
                        if (!setdefs.TryGetValue(head, out arr))
                        {
                            arr = new string[] { "", "", "", "", "" };
                            setdefs[head] = arr;
                        }
                        if (tail == "name") arr[0] = Clean(val);
                        else if (tail == "title") arr[1] = Clean(val);
                        else if (tail == "2pbonus") arr[2] = Clean(val);
                        else if (tail == "3pbonus") arr[3] = Clean(val);
                        else if (tail == "4pbonus") arr[4] = Clean(val);
                    }
                }
            }
            catch (Exception ex)
            {
                res.Message = "读取本地化物品文本失败：" + ex.Message;
                return res;
            }

            Dictionary<string, string[]> bySetName = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string[]> kv in setdefs)
            {
                string nm = kv.Value[0];
                if (nm.Length == 0) continue;
                if (kv.Value[2].Length == 0 && kv.Value[3].Length == 0 && kv.Value[4].Length == 0) continue;
                if (!bySetName.ContainsKey(nm)) bySetName[nm] = kv.Value;
            }

            Dictionary<int, string[]> baseline = LoadBaseline();
            List<int> ids = new List<int>();
            foreach (int id in baseline.Keys) ids.Add(id);
            int added = 0;
            foreach (int id in names.Keys)
            {
                if (!baseline.ContainsKey(id))
                {
                    ids.Add(id);
                    added++;
                }
            }
            ids.Sort();

            StringBuilder sb = new StringBuilder();
            sb.Append("#id\tname\ttype\tquality\tlevel\tset\tbonus\tattrs\ttxt\tflavor\r\n");
            int setCount = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i];
                string[] b;
                bool hasBase = baseline.TryGetValue(id, out b);
                string name = names.ContainsKey(id) ? names[id] : "";
                if (name.Length == 0) name = hasBase ? b[1] : "未知物品 #" + id;
                string type = hasBase ? b[2] : "0";
                string quality = hasBase ? b[3] : "0";
                string level = hasBase ? b[4] : "0";
                string setName = hasBase && b.Length > 5 ? b[5] : "";
                string setBonus = hasBase && b.Length > 6 ? b[6] : "";
                string attrs = hasBase && b.Length > 7 ? b[7] : "";
                string txt = texts.ContainsKey(id) ? texts[id] : (hasBase && b.Length > 8 ? b[8] : "");
                string flavor = flavors.ContainsKey(id) ? flavors[id] : (hasBase && b.Length > 9 ? b[9] : "");

                if (setName.Length > 0)
                {
                    string[] sd;
                    if (bySetName.TryGetValue(setName, out sd))
                    {
                        List<string> parts = new List<string>();
                        if (sd[2].Length > 0) parts.Add("2件：" + sd[2]);
                        if (sd[3].Length > 0) parts.Add("3件：" + sd[3]);
                        if (sd[4].Length > 0) parts.Add("4件：" + sd[4]);
                        setBonus = string.Join(" || ", parts.ToArray());
                        setCount++;
                    }
                }
                sb.Append(id).Append('\t').Append(Clean(name)).Append('\t').Append(type).Append('\t')
                  .Append(quality).Append('\t').Append(level).Append('\t').Append(Clean(setName)).Append('\t')
                  .Append(Clean(setBonus)).Append('\t').Append(Clean(attrs)).Append('\t')
                  .Append(Clean(txt)).Append('\t').Append(Clean(flavor)).Append("\r\n");
            }
            try
            {
                File.WriteAllText(ItemDatabasePath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                res.Message = "写入数据缓存失败：" + ex.Message;
                return res;
            }

            int enchCount = 0;
            string enchPath = FindLocaleFile(gameDir, locale, "enchants");
            if (enchPath != null)
            {
                try
                {
                    Dictionary<int, string[]> ench = new Dictionary<int, string[]>();
                    foreach (string raw in File.ReadAllLines(enchPath, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line[0] == '[' || line[0] == ';') continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string key = line.Substring(0, eq).Trim();
                        if (!key.StartsWith("enchant_", StringComparison.OrdinalIgnoreCase)) continue;
                        int us = key.LastIndexOf('_');
                        if (us <= 8) continue;
                        string idStr = key.Substring(8, us - 8);
                        int id;
                        if (!int.TryParse(idStr, out id)) continue;
                        string tail = key.Substring(us + 1).ToLowerInvariant();
                        string[] arr;
                        if (!ench.TryGetValue(id, out arr))
                        {
                            arr = new string[] { "", "" };
                            ench[id] = arr;
                        }
                        if (tail == "name") arr[0] = Clean(Unquote(line.Substring(eq + 1).Trim()));
                        else if (tail == "txt") arr[1] = Clean(Unquote(line.Substring(eq + 1).Trim()));
                    }
                    List<int> eids = new List<int>(ench.Keys);
                    eids.Sort();
                    StringBuilder es = new StringBuilder();
                    es.Append("#id\tname\ttxt\r\n");
                    for (int i = 0; i < eids.Count; i++)
                    {
                        string[] v = ench[eids[i]];
                        if (v[0].Length == 0 && v[1].Length == 0) continue;
                        es.Append(eids[i]).Append('\t').Append(v[0]).Append('\t').Append(v[1]).Append("\r\n");
                        enchCount++;
                    }
                    File.WriteAllText(EnchantTablePath, es.ToString(), new UTF8Encoding(false));
                }
                catch
                {
                }
            }

            InvalidateDataCache();
            bool iconsOk = EnsureCachedIcons();

            res.Ok = true;
            res.Items = ids.Count;
            res.Enchants = enchCount;
            res.Sets = bySetName.Count;
            res.Added = added;
            res.Message = string.Format("初始化完成：物品 {0} 件（新增 {1}）、套装 {2} 组、附魔 {3} 条、图标 {4}。",
                res.Items, res.Added, res.Sets, enchCount, iconsOk ? "已缓存" : "写入失败");
            return res;
        }
    }
}

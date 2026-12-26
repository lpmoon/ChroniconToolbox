// Chronicon 工具箱 —— 从游戏目录生成离线数据（中文 / 英文双语缓存）
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

using ChroniconToolbox.Models;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.Data
{
    internal static class GameData
    {
        public static string ItemDatabasePath
        {
            get { return Path.Combine(ToolSettings.DataDir, "itemdb.tsv"); }
        }

        public static string ItemDatabasePathEn
        {
            get { return Path.Combine(ToolSettings.DataDir, "itemdb_en.tsv"); }
        }

        public static string EnchantTablePath
        {
            get { return Path.Combine(ToolSettings.DataDir, "enchants.tsv"); }
        }

        public static string EnchantTablePathEn
        {
            get { return Path.Combine(ToolSettings.DataDir, "enchants_en.tsv"); }
        }

        public static string IconAtlasPath
        {
            get { return Path.Combine(ToolSettings.DataDir, "itemicons.png"); }
        }

        public static bool HasInitializedData
        {
            get { return File.Exists(ItemDatabasePath) || File.Exists(ItemDatabasePathEn); }
        }

        public static bool HasCachedIcons
        {
            get { return File.Exists(IconAtlasPath); }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
            }
        }

        public static void ClearCache()
        {
            TryDelete(ItemDatabasePath);
            TryDelete(ItemDatabasePathEn);
            TryDelete(EnchantTablePath);
            TryDelete(EnchantTablePathEn);
            TryDelete(IconAtlasPath);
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

        private sealed class LocaleItems
        {
            public Dictionary<int, string> Names = new Dictionary<int, string>();
            public Dictionary<int, string> Texts = new Dictionary<int, string>();
            public Dictionary<int, string> Flavors = new Dictionary<int, string>();
            public Dictionary<string, string[]> SetDefs = new Dictionary<string, string[]>(StringComparer.Ordinal);
        }

        private static LocaleItems ParseItems(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            LocaleItems li = new LocaleItems();
            try
            {
                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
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
                        if (tail == "name") li.Names[id] = Clean(val);
                        else if (tail == "txt") li.Texts[id] = Clean(val);
                        else if (tail == "flavor") li.Flavors[id] = Clean(val);
                        continue;
                    }
                    string head = key.Substring(0, us);
                    string[] arr;
                    if (!li.SetDefs.TryGetValue(head, out arr))
                    {
                        arr = new string[] { "", "", "", "", "" };
                        li.SetDefs[head] = arr;
                    }
                    if (tail == "name") arr[0] = Clean(val);
                    else if (tail == "title") arr[1] = Clean(val);
                    else if (tail == "2pbonus") arr[2] = Clean(val);
                    else if (tail == "3pbonus") arr[3] = Clean(val);
                    else if (tail == "4pbonus") arr[4] = Clean(val);
                }
            }
            catch
            {
                return null;
            }
            return li;
        }

        private static Dictionary<int, string[]> ParseEnchants(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            Dictionary<int, string[]> ench = new Dictionary<int, string[]>();
            try
            {
                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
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
            }
            catch
            {
                return null;
            }
            return ench;
        }

        private static Dictionary<string, string[]> BuildSetLookup(LocaleItems li)
        {
            Dictionary<string, string[]> bySetName = new Dictionary<string, string[]>(StringComparer.Ordinal);
            if (li == null) return bySetName;
            foreach (KeyValuePair<string, string[]> kv in li.SetDefs)
            {
                string nm = kv.Value[0];
                if (nm.Length == 0) continue;
                if (kv.Value[2].Length == 0 && kv.Value[3].Length == 0 && kv.Value[4].Length == 0) continue;
                if (!bySetName.ContainsKey(nm)) bySetName[nm] = kv.Value;
            }
            return bySetName;
        }

        private static List<int> CollectIds(Dictionary<int, string[]> baseline, Dictionary<int, string> names)
        {
            List<int> ids = new List<int>();
            foreach (int id in baseline.Keys) ids.Add(id);
            foreach (int id in names.Keys)
            {
                if (!baseline.ContainsKey(id)) ids.Add(id);
            }
            ids.Sort();
            return ids;
        }

        private static string JoinSetBonus(string[] sd, bool english)
        {
            List<string> parts = new List<string>();
            if (sd[2].Length > 0) parts.Add((english ? "2 pieces: " : "2件：") + sd[2]);
            if (sd[3].Length > 0) parts.Add((english ? "3 pieces: " : "3件：") + sd[3]);
            if (sd[4].Length > 0) parts.Add((english ? "4 pieces: " : "4件：") + sd[4]);
            return string.Join(" || ", parts.ToArray());
        }

        // 中文缓存：名称/描述/背景故事来自 CN 本地化，固定属性保留中文词条名
        private static int BuildZhDatabase(Dictionary<int, string[]> baseline, LocaleItems li,
            Dictionary<string, string[]> bySetName, out int added, out int setCount)
        {
            List<int> ids = CollectIds(baseline, li.Names);
            added = 0;
            foreach (int id in li.Names.Keys)
            {
                if (!baseline.ContainsKey(id)) added++;
            }
            setCount = 0;
            StringBuilder sb = new StringBuilder();
            sb.Append("#id\tname\ttype\tquality\tlevel\tset\tbonus\tattrs\ttxt\tflavor\r\n");
            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i];
                string[] b;
                bool hasBase = baseline.TryGetValue(id, out b);
                string name = li.Names.ContainsKey(id) ? li.Names[id] : "";
                if (name.Length == 0) name = hasBase ? b[1] : "未知物品 #" + id;
                string type = hasBase ? b[2] : "0";
                string quality = hasBase ? b[3] : "0";
                string level = hasBase ? b[4] : "0";
                string setName = hasBase && b.Length > 5 ? b[5] : "";
                string setBonus = hasBase && b.Length > 6 ? b[6] : "";
                string attrs = hasBase && b.Length > 7 ? b[7] : "";
                string txt = li.Texts.ContainsKey(id) ? li.Texts[id] : (hasBase && b.Length > 8 ? b[8] : "");
                string flavor = li.Flavors.ContainsKey(id) ? li.Flavors[id] : (hasBase && b.Length > 9 ? b[9] : "");
                if (setName.Length > 0)
                {
                    string[] sd;
                    if (bySetName.TryGetValue(setName, out sd))
                    {
                        string bonus = JoinSetBonus(sd, false);
                        if (bonus.Length > 0)
                        {
                            setBonus = bonus;
                            setCount++;
                        }
                    }
                }
                sb.Append(id).Append('\t').Append(Clean(name)).Append('\t').Append(type).Append('\t')
                  .Append(quality).Append('\t').Append(level).Append('\t').Append(Clean(setName)).Append('\t')
                  .Append(Clean(setBonus)).Append('\t').Append(Clean(attrs)).Append('\t')
                  .Append(Clean(txt)).Append('\t').Append(Clean(flavor)).Append("\r\n");
            }
            File.WriteAllText(ItemDatabasePath, sb.ToString(), new UTF8Encoding(false));
            return ids.Count;
        }

        private static string TranslateAttr(string attr, Dictionary<string, int> cnIds, Dictionary<int, string[]> enEnch)
        {
            string a = (attr ?? "").Trim();
            if (a.Length == 0) return attr;
            string nm = a;
            string suffix = "";
            string parsedName;
            double val;
            if (ItemMeta.ParseAttribute(a, out parsedName, out val))
            {
                int sp = a.LastIndexOf(' ');
                if (sp > 0)
                {
                    nm = parsedName;
                    suffix = a.Substring(sp);
                }
            }
            int id;
            if (!cnIds.TryGetValue(nm, out id)) return attr;
            string[] ev;
            if (!enEnch.TryGetValue(id, out ev) || ev[0].Length == 0) return attr;
            return ev[0] + suffix;
        }

        private static string TranslateAttrs(string attrs, Dictionary<string, int> cnIds, Dictionary<int, string[]> enEnch)
        {
            string[] parts = attrs.Split(new char[] { '；' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++) parts[i] = TranslateAttr(parts[i], cnIds, enEnch).Trim();
            return string.Join("；", parts);
        }

        // 英文缓存：名称/描述/背景故事来自 EN 本地化；套装通过 CN/EN 相同的 head 键映射成英文，
        // 固定属性里的中文词条名通过附魔 id 翻译成英文词条名
        private static int BuildEnDatabase(Dictionary<int, string[]> baseline, LocaleItems enItems,
            LocaleItems zhItems, Dictionary<int, string[]> cnEnch, Dictionary<int, string[]> enEnch,
            out int added, out int setCount)
        {
            Dictionary<string, string[]> enByZhName = new Dictionary<string, string[]>(StringComparer.Ordinal);
            if (zhItems != null)
            {
                foreach (KeyValuePair<string, string[]> kv in zhItems.SetDefs)
                {
                    string zhName = kv.Value[0];
                    if (zhName.Length == 0) continue;
                    string[] enDef;
                    if (!enItems.SetDefs.TryGetValue(kv.Key, out enDef)) continue;
                    if (enDef[0].Length == 0) continue;
                    if (!enByZhName.ContainsKey(zhName)) enByZhName[zhName] = enDef;
                }
            }
            Dictionary<string, int> cnIds = new Dictionary<string, int>(StringComparer.Ordinal);
            if (cnEnch != null)
            {
                foreach (KeyValuePair<int, string[]> kv in cnEnch)
                {
                    string nm = kv.Value[0];
                    if (nm.Length > 0 && !cnIds.ContainsKey(nm)) cnIds[nm] = kv.Key;
                }
            }

            List<int> ids = CollectIds(baseline, enItems.Names);
            added = 0;
            foreach (int id in enItems.Names.Keys)
            {
                if (!baseline.ContainsKey(id)) added++;
            }
            setCount = 0;
            StringBuilder sb = new StringBuilder();
            sb.Append("#id\tname\ttype\tquality\tlevel\tset\tbonus\tattrs\ttxt\tflavor\r\n");
            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i];
                string[] b;
                bool hasBase = baseline.TryGetValue(id, out b);
                string name = enItems.Names.ContainsKey(id) ? enItems.Names[id] : "";
                if (name.Length == 0) name = hasBase ? b[1] : "Unknown item #" + id;
                string type = hasBase ? b[2] : "0";
                string quality = hasBase ? b[3] : "0";
                string level = hasBase ? b[4] : "0";
                string setName = hasBase && b.Length > 5 ? b[5] : "";
                string setBonus = hasBase && b.Length > 6 ? b[6] : "";
                string attrs = hasBase && b.Length > 7 ? b[7] : "";
                string txt = enItems.Texts.ContainsKey(id) ? enItems.Texts[id] : (hasBase && b.Length > 8 ? b[8] : "");
                string flavor = enItems.Flavors.ContainsKey(id) ? enItems.Flavors[id] : (hasBase && b.Length > 9 ? b[9] : "");
                if (setName.Length > 0)
                {
                    string[] sd;
                    if (enByZhName.TryGetValue(setName, out sd))
                    {
                        if (sd[0].Length > 0) setName = sd[0];
                        string bonus = JoinSetBonus(sd, true);
                        if (bonus.Length > 0)
                        {
                            setBonus = bonus;
                            setCount++;
                        }
                    }
                }
                if (attrs.Length > 0 && cnEnch != null && enEnch != null)
                    attrs = TranslateAttrs(attrs, cnIds, enEnch);
                sb.Append(id).Append('\t').Append(Clean(name)).Append('\t').Append(type).Append('\t')
                  .Append(quality).Append('\t').Append(level).Append('\t').Append(Clean(setName)).Append('\t')
                  .Append(Clean(setBonus)).Append('\t').Append(Clean(attrs)).Append('\t')
                  .Append(Clean(txt)).Append('\t').Append(Clean(flavor)).Append("\r\n");
            }
            File.WriteAllText(ItemDatabasePathEn, sb.ToString(), new UTF8Encoding(false));
            return ids.Count;
        }

        private static int WriteEnchantTable(string path, Dictionary<int, string[]> ench)
        {
            if (ench == null) return 0;
            List<int> eids = new List<int>(ench.Keys);
            eids.Sort();
            StringBuilder es = new StringBuilder();
            es.Append("#id\tname\ttxt\r\n");
            int count = 0;
            for (int i = 0; i < eids.Count; i++)
            {
                string[] v = ench[eids[i]];
                if (v[0].Length == 0 && v[1].Length == 0) continue;
                es.Append(eids[i]).Append('\t').Append(v[0]).Append('\t').Append(v[1]).Append("\r\n");
                count++;
            }
            File.WriteAllText(path, es.ToString(), new UTF8Encoding(false));
            return count;
        }

        public static BuildResult BuildFromGameDirectory(string gameDir, string locale)
        {
            BuildResult res = new BuildResult();
            if (!ToolSettings.IsValidGameDirectory(gameDir))
            {
                res.Message = Loc.T("游戏目录无效，请在设置中选择正确的 Chronicon 安装目录。",
                    "Invalid game directory. Select the correct Chronicon installation folder in Settings.");
                return res;
            }
            string itemsPath = FindLocaleFile(gameDir, "CN", "items");
            if (itemsPath == null) itemsPath = FindLocaleFile(gameDir, locale, "items");
            if (itemsPath == null)
            {
                res.Message = Loc.T("在游戏目录中找不到本地化文件：", "Localization file not found in game directory: ")
                    + "locale\\" + locale + "\\items";
                return res;
            }
            LocaleItems zhItems = ParseItems(itemsPath);
            if (zhItems == null)
            {
                res.Message = Loc.T("读取本地化物品文本失败。", "Failed to read localized item text.");
                return res;
            }
            string enItemsPath = FindLocaleFile(gameDir, "EN", "items");
            LocaleItems enItems = enItemsPath != null ? ParseItems(enItemsPath) : null;

            Dictionary<int, string[]> cnEnch = null;
            string cnEnchPath = FindLocaleFile(gameDir, "CN", "enchants");
            if (cnEnchPath == null) cnEnchPath = FindLocaleFile(gameDir, locale, "enchants");
            if (cnEnchPath != null) cnEnch = ParseEnchants(cnEnchPath);
            Dictionary<int, string[]> enEnch = null;
            string enEnchPath = FindLocaleFile(gameDir, "EN", "enchants");
            if (enEnchPath != null) enEnch = ParseEnchants(enEnchPath);

            Dictionary<int, string[]> baseline = LoadBaseline();
            Dictionary<string, string[]> bySetName = BuildSetLookup(zhItems);
            int itemCount, added, setCount, enchCount = 0;
            try
            {
                itemCount = BuildZhDatabase(baseline, zhItems, bySetName, out added, out setCount);
                if (cnEnch != null) enchCount = WriteEnchantTable(EnchantTablePath, cnEnch);
            }
            catch (Exception ex)
            {
                res.Message = Loc.T("写入数据缓存失败：", "Failed to write data cache: ") + ex.Message;
                return res;
            }
            if (enItems != null)
            {
                try
                {
                    int enAdded, enSets;
                    BuildEnDatabase(baseline, enItems, zhItems, cnEnch, enEnch, out enAdded, out enSets);
                    if (enEnch != null) WriteEnchantTable(EnchantTablePathEn, enEnch);
                }
                catch
                {
                }
            }

            InvalidateDataCache();
            bool iconsOk = EnsureCachedIcons();

            res.Ok = true;
            res.Items = itemCount;
            res.Enchants = enchCount;
            res.Sets = setCount;
            res.Added = added;
            res.Message = string.Format(Loc.T("初始化完成：物品 {0} 件（新增 {1}）、套装 {2} 组、附魔 {3} 条、图标 {4}。",
                "Initialization complete: {0} items (new {1}), {2} sets, {3} enchants, icons {4}."),
                res.Items, res.Added, res.Sets, enchCount,
                iconsOk ? Loc.T("已缓存", "cached") : Loc.T("写入失败", "write failed"));
            return res;
        }
    }
}

// Chronicon 工具箱 —— 物品库加载与缓存
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;

using ChroniconToolbox.Models;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.Data
{
    internal static class ItemLibrary
    {
        private const int MaxIconFrameId = 1006;
        private static List<ItemRecord> cached;
        private static Bitmap iconAtlas;
        private static bool iconsTried;
        public static string DataSource = "内置数据";

        public static string DataSourceLabel
        {
            get
            {
                if (DataSource == "游戏目录初始化数据") return Loc.T("游戏目录初始化数据", "Game folder data");
                if (DataSource == "未初始化") return Loc.T("未初始化", "Not initialized");
                return Loc.T("内置数据", "Built-in data");
            }
        }

        public static void InvalidateCache()
        {
            cached = null;
            byId = null;
            iconAtlas = null;
            iconsTried = false;
        }

        // 图标图集只从数据缓存目录读取：未初始化或已清除缓存时返回 null，界面不显示图标。
        public static Bitmap GetIcons()
        {
            if (iconsTried) return iconAtlas;
            iconsTried = true;
            try
            {
                if (!File.Exists(GameData.IconAtlasPath)) return iconAtlas;
                byte[] data = File.ReadAllBytes(GameData.IconAtlasPath);
                using (MemoryStream ms = new MemoryStream(data))
                using (Image img = Image.FromStream(ms))
                {
                    iconAtlas = new Bitmap(img);
                }
            }
            catch
            {
                iconAtlas = null;
            }
            return iconAtlas;
        }

        private static Dictionary<int, ItemRecord> byId;

        public static ItemRecord GetById(int id)
        {
            if (byId == null)
            {
                byId = new Dictionary<int, ItemRecord>();
                List<ItemRecord> list = LoadAll();
                for (int i = 0; i < list.Count; i++)
                {
                    if (!byId.ContainsKey(list[i].Id)) byId[list[i].Id] = list[i];
                }
            }
            ItemRecord r;
            return byId.TryGetValue(id, out r) ? r : null;
        }

        public static string GetNameById(int id)
        {
            ItemRecord r = GetById(id);
            return r != null ? r.Name : "";
        }

        // 写入存档时物品名称应跟随游戏语言（而非工具界面语言），避免中文游戏里出现英文名
        public static string GetWriteName(ItemRecord src)
        {
            if (src == null) return "";
            bool gameEn = !string.IsNullOrEmpty(ToolSettings.LocaleName) &&
                ToolSettings.LocaleName.StartsWith("EN", StringComparison.OrdinalIgnoreCase);
            if (gameEn == Loc.English) return src.Name;
            string nm = ReadNameFromTable(src.Id, gameEn);
            return nm.Length > 0 ? nm : src.Name;
        }

        private static string ReadNameFromTable(int id, bool english)
        {
            try
            {
                string path = english ? GameData.ItemDatabasePathEn : GameData.ItemDatabasePath;
                Stream s = null;
                if (File.Exists(path)) s = File.OpenRead(path);
                else
                {
                    Assembly asm = Assembly.GetExecutingAssembly();
                    s = asm.GetManifestResourceStream(english ? "itemdb_en.tsv" : "itemdb.tsv");
                }
                if (s == null) return "";
                using (s)
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        if (line.Length == 0 || line[0] == '#') continue;
                        int tab = line.IndexOf('\t');
                        if (tab <= 0) continue;
                        int rowId;
                        if (!int.TryParse(line.Substring(0, tab), out rowId) || rowId != id) continue;
                        int tab2 = line.IndexOf('\t', tab + 1);
                        if (tab2 < 0) return "";
                        return line.Substring(tab + 1, tab2 - tab - 1);
                    }
                }
            }
            catch
            {
            }
            return "";
        }

        public static List<ItemRecord> LoadAll()
        {
            if (cached != null) return cached;
            List<ItemRecord> list = new List<ItemRecord>();
            DataSource = "未初始化";
            try
            {
                bool english = Loc.English;
                string dbPath = english ? GameData.ItemDatabasePathEn : GameData.ItemDatabasePath;
                string resName = english ? "itemdb_en.tsv" : "itemdb.tsv";
                Stream resStream = null;
                if (File.Exists(dbPath))
                {
                    try
                    {
                        resStream = new MemoryStream(File.ReadAllBytes(dbPath));
                        DataSource = "游戏目录初始化数据";
                    }
                    catch
                    {
                        resStream = null;
                    }
                }
                if (resStream == null)
                {
                    // 缓存缺失时回退到嵌入的内置物品库，保证图鉴开箱可用
                    try
                    {
                        Stream emb = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName);
                        if (emb != null)
                        {
                            resStream = emb;
                            DataSource = "内置数据";
                        }
                    }
                    catch
                    {
                        resStream = null;
                    }
                }
                if (resStream == null)
                {
                    cached = list;
                    return list;
                }
                using (Stream s = resStream)
                {
                    if (s != null)
                    {
                        using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                        {
                            string line;
                            while ((line = sr.ReadLine()) != null)
                            {
                                if (line.Length == 0 || line[0] == '#') continue;
                                string[] p = line.Split('\t');
                                if (p.Length < 5) continue;
                                ItemRecord it = new ItemRecord();
                                it.Id = int.Parse(p[0]);
                                it.IconFrame = (it.Id >= 0 && it.Id <= MaxIconFrameId) ? it.Id : -1;
                                it.Name = p[1];
                                it.Type = int.Parse(p[2]);
                                it.IconType = it.Type;
                                it.Quality = int.Parse(p[3]);
                                it.Level = int.Parse(p[4]);
                                it.SetName = p.Length > 5 ? p[5] : "";
                                it.SetBonus = p.Length > 6 ? p[6] : "";
                                it.AttrText = p.Length > 7 ? p[7] : "";
                                it.Description = p.Length > 8 ? p[8] : "";
                                it.Flavor = p.Length > 9 ? p[9] : "";
                                it.TypeName = ItemMeta.GetTypeName(it.Type);
                                it.RarityName = ItemMeta.GetRarityName(it.Quality);
                                it.Source = it.TypeName;

                                string meta = it.RarityName + "  ·  " + it.TypeName;
                                if (it.Level > 0) meta += Loc.T("  ·  等级 ", "  ·  Lv ") + it.Level;
                                meta += "  ·  #" + it.Id;
                                it.MetaLine = meta;

                                string desc = it.Description;
                                string fl = it.Flavor;
                                string at = it.AttrText;
                                string sn = it.SetName;
                                string atLine = at.Replace("；", "  ·  ");

                                if (desc.Length > 0) it.StatsLine = desc;
                                else if (at.Length > 0) it.StatsLine = atLine;
                                else if (fl.Length > 0) it.StatsLine = "「" + fl + "」";
                                else it.StatsLine = "—";

                                string extra = "";
                                if (sn.Length > 0) extra = Loc.T("套装：", "Set: ") + sn;
                                if (at.Length > 0 && desc.Length > 0) extra += (extra.Length > 0 ? "  ·  " : "") + atLine;
                                if (fl.Length > 0 && (desc.Length > 0 || at.Length > 0))
                                    extra += (extra.Length > 0 ? "  ·  " : "") + "「" + fl + "」";
                                it.ExtraLine = extra;

                                it.SearchText = (it.Name + " " + it.Id + " " + it.TypeName + " " +
                                                 it.RarityName + " " + it.Level + " " + desc + " " + fl + " " +
                                                 sn + " " + it.SetBonus + " " + at).ToLowerInvariant();

                                StringBuilder dt = new StringBuilder();
                                dt.AppendLine(Loc.T("名称：", "Name: ") + it.Name);
                                dt.AppendLine(Loc.T("编号：#", "ID: #") + it.Id);
                                dt.AppendLine(Loc.T("类型：", "Type: ") + it.TypeName);
                                dt.AppendLine(Loc.T("品质：", "Rarity: ") + it.RarityName);
                                dt.AppendLine(Loc.T("等级：", "Level: ") + (it.Level > 0 ? it.Level.ToString() : "—"));
                                if (desc.Length > 0)
                                {
                                    dt.AppendLine();
                                    dt.AppendLine(Loc.T("【描述】", "[Description]"));
                                    dt.AppendLine(desc);
                                }
                                if (at.Length > 0)
                                {
                                    dt.AppendLine();
                                    dt.AppendLine(Loc.T("【固定属性】", "[Fixed stats]"));
                                    foreach (string attr in at.Split(new char[] { '；' }, StringSplitOptions.RemoveEmptyEntries))
                                        dt.AppendLine("· " + ItemMeta.DescribeAttribute(attr));
                                }
                                if (sn.Length > 0)
                                {
                                    dt.AppendLine();
                                    dt.AppendLine(Loc.T("【套装】", "[Set] ") + sn);
                                    if (it.SetBonus.Length > 0)
                                    {
                                        foreach (string bl in it.SetBonus.Split(new string[] { " || " }, StringSplitOptions.RemoveEmptyEntries))
                                            dt.AppendLine("· " + bl);
                                    }
                                }
                                if (fl.Length > 0)
                                {
                                    dt.AppendLine();
                                    dt.AppendLine(Loc.T("【背景故事】", "[Lore]"));
                                    dt.AppendLine(fl);
                                }
                                it.DetailText = dt.ToString().TrimEnd();
                                list.Add(it);
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            cached = list;
            return list;
        }
    }
}

// Chronicon 工具箱 —— 物品库加载与缓存
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;

using ChroniconToolbox.Models;

namespace ChroniconToolbox.Data
{
    internal static class ItemLibrary
    {
        private const int MaxIconFrameId = 1006;
        private static List<ItemRecord> cached;
        private static Bitmap iconAtlas;
        private static bool iconsTried;
        public static string DataSource = "内置数据";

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

        public static List<ItemRecord> LoadAll()
        {
            if (cached != null) return cached;
            List<ItemRecord> list = new List<ItemRecord>();
            DataSource = "未初始化";
            try
            {
                Stream resStream = null;
                if (File.Exists(GameData.ItemDatabasePath))
                {
                    try
                    {
                        resStream = new MemoryStream(File.ReadAllBytes(GameData.ItemDatabasePath));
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
                        Stream emb = Assembly.GetExecutingAssembly().GetManifestResourceStream("itemdb.tsv");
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
                                if (it.Level > 0) meta += "  ·  等级 " + it.Level;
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
                                if (sn.Length > 0) extra = "套装：" + sn;
                                if (at.Length > 0 && desc.Length > 0) extra += (extra.Length > 0 ? "  ·  " : "") + atLine;
                                if (fl.Length > 0 && (desc.Length > 0 || at.Length > 0))
                                    extra += (extra.Length > 0 ? "  ·  " : "") + "「" + fl + "」";
                                it.ExtraLine = extra;

                                it.SearchText = (it.Name + " " + it.Id + " " + it.TypeName + " " +
                                                 it.RarityName + " " + it.Level + " " + desc + " " + fl + " " +
                                                 sn + " " + it.SetBonus + " " + at).ToLowerInvariant();

                                StringBuilder dt = new StringBuilder();
                                dt.AppendLine("名称：" + it.Name);
                                dt.AppendLine("编号：#" + it.Id);
                                dt.AppendLine("类型：" + it.TypeName);
                                dt.AppendLine("品质：" + it.RarityName);
                                dt.AppendLine("等级：" + (it.Level > 0 ? it.Level.ToString() : "—"));
                                if (desc.Length > 0)
                                {
                                    dt.AppendLine();
                                    dt.AppendLine("【描述】");
                                    dt.AppendLine(desc);
                                }
                                if (at.Length > 0)
                                {
                                    dt.AppendLine();
                                    dt.AppendLine("【固定属性】");
                                    foreach (string attr in at.Split(new char[] { '；' }, StringSplitOptions.RemoveEmptyEntries))
                                        dt.AppendLine("· " + ItemMeta.DescribeAttribute(attr));
                                }
                                if (sn.Length > 0)
                                {
                                    dt.AppendLine();
                                    dt.AppendLine("【套装】" + sn);
                                    if (it.SetBonus.Length > 0)
                                    {
                                        foreach (string bl in it.SetBonus.Split(new string[] { " || " }, StringSplitOptions.RemoveEmptyEntries))
                                            dt.AppendLine("· " + bl);
                                    }
                                }
                                if (fl.Length > 0)
                                {
                                    dt.AppendLine();
                                    dt.AppendLine("【背景故事】");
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

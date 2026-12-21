// Chronicon 工具箱 —— 存档读取与反序列化
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using ChroniconToolbox.Models;

namespace ChroniconToolbox.Data
{
    internal static class SaveReader
    {
        private sealed class VariantReader
        {
            private readonly byte[] b;
            public int Pos;

            public VariantReader(byte[] data)
            {
                b = data;
                Pos = 0;
            }

            public uint U32()
            {
                if (Pos < 0 || Pos + 4 > b.Length) throw new Exception("数据越界");
                uint v = BitConverter.ToUInt32(b, Pos);
                Pos += 4;
                return v;
            }

            public double D64()
            {
                if (Pos < 0 || Pos + 8 > b.Length) throw new Exception("数据越界");
                double v = BitConverter.ToDouble(b, Pos);
                Pos += 8;
                return v;
            }

            public object Variant()
            {
                uint t = U32();
                if (t == 0 || t == 13) return D64();
                if (t == 1)
                {
                    int len = (int)U32();
                    if (len < 0 || Pos + len > b.Length) throw new Exception("字符串越界");
                    string s = Encoding.UTF8.GetString(b, Pos, len);
                    Pos += len;
                    return s;
                }
                if (t == 2) return null; // 特殊占位值（无负载）
                throw new Exception("未知数据类型 0x" + t.ToString("x"));
            }
        }

        private static byte[] HexToBytes(string hex)
        {
            if (hex == null || (hex.Length & 1) != 0) throw new Exception("十六进制长度异常");
            byte[] r = new byte[hex.Length / 2];
            for (int i = 0; i < r.Length; i++)
            {
                int hi = HexVal(hex[i * 2]);
                int lo = HexVal(hex[i * 2 + 1]);
                if (hi < 0 || lo < 0) throw new Exception("十六进制字符异常");
                r[i] = (byte)((hi << 4) | lo);
            }
            return r;
        }

        private static int HexVal(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        private static string ReadJsonString(string s, ref int pos)
        {
            StringBuilder sb = new StringBuilder();
            pos++; // skip opening quote
            while (pos < s.Length)
            {
                char ch = s[pos++];
                if (ch == '"') break;
                if (ch == '\\' && pos < s.Length)
                {
                    char e = s[pos++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (pos + 4 <= s.Length)
                            {
                                int code;
                                if (int.TryParse(s.Substring(pos, 4),
                                        System.Globalization.NumberStyles.HexNumber,
                                        System.Globalization.CultureInfo.InvariantCulture, out code))
                                    sb.Append((char)code);
                                pos += 4;
                            }
                            break;
                        default: sb.Append(e); break;
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }

        // 极简 JSON 顶层对象解析：只提取字符串类型的字段值
        private static Dictionary<string, string> ReadJsonStrings(string text)
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            int i = 0, n = text.Length;
            while (i < n)
            {
                int q = text.IndexOf('"', i);
                if (q < 0) break;
                string key = ReadJsonString(text, ref q);
                int c = text.IndexOf(':', q);
                if (c < 0) break;
                int p = c + 1;
                while (p < n && char.IsWhiteSpace(text[p])) p++;
                if (p < n && text[p] == '"')
                {
                    string val = ReadJsonString(text, ref p);
                    map[key] = val;
                    i = p;
                }
                else
                {
                    while (p < n && text[p] != ',' && text[p] != '}') p++;
                    i = p + 1;
                }
            }
            return map;
        }

        private static List<string> ParseContainer(string hex)
        {
            List<string> list = new List<string>();
            byte[] buf = HexToBytes(hex);
            VariantReader r = new VariantReader(buf);
            uint marker = r.U32();
            uint count = r.U32();
            if (marker != 0x25B) throw new Exception("容器标记异常");
            for (int i = 0; i < count; i++)
            {
                r.Variant(); // 槽位 key
                object val = r.Variant();
                string s = val as string;
                if (!string.IsNullOrEmpty(s)) list.Add(s);
            }
            return list;
        }

        private static double GetD(Dictionary<string, object> f, string key, double def)
        {
            object v;
            if (!f.TryGetValue(key, out v)) return def;
            if (v is double) return (double)v;
            return def;
        }

        private static ItemRecord BuildRecord(Dictionary<string, object> f, string source)
        {
            ItemRecord it = new ItemRecord();
            object nv;
            if (f.TryGetValue("name", out nv) && nv is string) it.Name = (string)nv;
            if (it.Name.Length == 0) it.Name = "(未命名物品)";
            it.Source = source;
            it.Id = (int)GetD(f, "id", 0);
            it.IconFrame = (it.Id >= 0 && it.Id <= 1006) ? it.Id : -1;
            it.Type = (int)GetD(f, "type", 0);
            it.IconType = it.Type;
            it.Quality = (int)GetD(f, "quality", 0);
            it.Level = (int)GetD(f, "level", 0);
            it.Qt = (int)GetD(f, "qt", 0);
            it.Slots = (int)GetD(f, "slots", 0);
            it.Reforges = (int)GetD(f, "reforges", 0);
            it.Score = GetD(f, "score", 0);
            it.Dmg = GetD(f, "dmg", 0);
            it.Hp = GetD(f, "hp", 0);
            it.Mp = GetD(f, "mp", 0);
            it.Stam = GetD(f, "stam", 0);
            it.Crit = GetD(f, "crit", 0);
            it.AttackSpeed = GetD(f, "attackspeed", 0);
            it.Crafted = GetD(f, "crafted", 0) != 0;
            it.Empowered = GetD(f, "empowered", 0) != 0;
            it.TypeName = ItemMeta.GetTypeName(it.Type);
            it.RarityName = ItemMeta.GetRarityName(it.Quality);

            for (int i = 0; i < 10; i++)
            {
                if (GetD(f, "enchant" + i, 0) != 0) it.EnchantCount++;
            }
            for (int i = 0; i < 6; i++)
            {
                if (GetD(f, "socket_gem" + i, -4) > 0) it.SocketCount++;
            }

            List<string> parts = new List<string>();
            if (it.Dmg > 0) parts.Add("伤害 " + ItemMeta.FormatNumber(it.Dmg));
            if (it.Hp > 0) parts.Add("生命 " + ItemMeta.FormatNumber(it.Hp));
            if (it.Mp > 0) parts.Add("魔法 " + ItemMeta.FormatNumber(it.Mp));
            if (it.Stam > 0) parts.Add("体力 " + ItemMeta.FormatNumber(it.Stam));
            if (it.Crit != 0) parts.Add("暴击 " + (it.Crit > 0 ? "+" : "") + ItemMeta.FormatNumber(it.Crit) + "%");
            if (it.AttackSpeed != 0) parts.Add("攻速 " + (it.AttackSpeed > 0 ? "+" : "") + ItemMeta.FormatNumber(it.AttackSpeed));
            if (it.Qt > 1) parts.Add("数量 ×" + it.Qt);
            if (it.Slots > 0) parts.Add("格数 " + it.Slots);
            it.StatsLine = string.Join("  ·  ", parts.ToArray());

            it.MetaLine = it.RarityName + "  ·  " + it.TypeName + "  ·  等级 " + it.Level;
            if (it.Score > 0) it.MetaLine += "  ·  评分 " + ItemMeta.FormatNumber(it.Score);

            List<string> extra = new List<string>();
            if (it.EnchantCount > 0) extra.Add("附魔 " + it.EnchantCount + " 条");
            if (it.SocketCount > 0) extra.Add("镶嵌 " + it.SocketCount + " 孔");
            if (it.Reforges > 0) extra.Add("重铸 " + it.Reforges + " 次");
            if (it.Crafted) extra.Add("手工制作");
            if (it.Empowered) extra.Add("已强化");
            it.ExtraLine = string.Join("  ·  ", extra.ToArray());

            StringBuilder sb = new StringBuilder();
            sb.Append(it.Name).Append(' ').Append(it.TypeName).Append(' ').Append(it.RarityName)
              .Append(' ').Append(it.Source).Append(" lv").Append(it.Level).Append(" id").Append(it.Id)
              .Append(' ').Append(it.StatsLine).Append(' ').Append(it.ExtraLine);

            ItemRecord libItem = ItemLibrary.GetById(it.Id);
            if (libItem != null)
            {
                it.SetName = libItem.SetName;
                it.SetBonus = libItem.SetBonus;
                it.AttrText = libItem.AttrText;
                sb.Append(' ').Append(libItem.Name).Append(' ').Append(libItem.AttrText)
                  .Append(' ').Append(libItem.SetName).Append(' ').Append(libItem.SetBonus);
            }

            List<string> enchLines = new List<string>();
            for (int i = 0; i < 10; i++)
            {
                double ev = GetD(f, "enchant" + i, 0);
                if (ev == 0) continue;
                int eid = (int)ev;
                string en = ItemMeta.GetEnchantName(eid);
                string et = ItemMeta.GetEnchantText(eid);
                double val = GetD(f, "enchant_value" + i, 0);
                sb.Append(" e").Append(ItemMeta.FormatNumber(ev)).Append(' ').Append(en).Append(' ').Append(et);
                string line = "· " + (en.Length > 0 ? en : "词条 #" + eid);
                if (val != 0) line += "  +" + ItemMeta.FormatNumber(val);
                if (et.Length > 0) line += "  —  " + et;
                enchLines.Add(line);
            }

            List<string> gemLines = new List<string>();
            for (int i = 0; i < 6; i++)
            {
                double sv = GetD(f, "socket_gem" + i, -4);
                if (sv <= 0) continue;
                string gn = ItemLibrary.GetNameById((int)sv);
                sb.Append(" g").Append(ItemMeta.FormatNumber(sv)).Append(' ').Append(gn);
                gemLines.Add("· " + (gn.Length > 0 ? gn : "宝石 #" + ItemMeta.FormatNumber(sv)));
            }
            it.SearchText = sb.ToString().ToLowerInvariant();

            StringBuilder dt = new StringBuilder();
            dt.AppendLine("名称：" + it.Name);
            dt.AppendLine("来源：" + it.Source);
            dt.AppendLine("类型：" + it.TypeName + " (" + it.Type + ")");
            dt.AppendLine("品质：" + it.RarityName + " (" + it.Quality + ")");
            dt.AppendLine("等级：" + it.Level + "    评分：" + ItemMeta.FormatNumber(it.Score));
            if (it.StatsLine.Length > 0) dt.AppendLine("属性：" + it.StatsLine);
            if (it.ExtraLine.Length > 0) dt.AppendLine("附加：" + it.ExtraLine);
            if (it.SetName.Length > 0)
            {
                dt.AppendLine();
                dt.AppendLine("【套装】" + it.SetName);
                if (it.SetBonus.Length > 0)
                {
                    foreach (string bl in it.SetBonus.Split(new string[] { " || " }, StringSplitOptions.RemoveEmptyEntries))
                        dt.AppendLine("· " + bl);
                }
            }
            if (enchLines.Count > 0)
            {
                dt.AppendLine();
                dt.AppendLine("【附魔】");
                for (int i = 0; i < enchLines.Count; i++) dt.AppendLine(enchLines[i]);
            }
            if (gemLines.Count > 0)
            {
                dt.AppendLine();
                dt.AppendLine("【镶嵌】");
                for (int i = 0; i < gemLines.Count; i++) dt.AppendLine(gemLines[i]);
            }
            dt.AppendLine();
            dt.AppendLine(new string('-', 42));
            List<string> keys = new List<string>(f.Keys);
            keys.Sort(StringComparer.Ordinal);
            foreach (string k in keys)
            {
                object v = f[k];
                string vs;
                if (v is double) vs = ItemMeta.FormatNumber((double)v);
                else if (v is string) vs = (string)v;
                else vs = "—";
                dt.AppendLine(k + " = " + vs);
            }
            it.DetailText = dt.ToString();
            return it;
        }

        private static void AddContainer(SaveLoadResult res, Dictionary<string, string> jm,
                                         string key, string label, ref int order)
        {
            string hex;
            if (!jm.TryGetValue(key, out hex) || string.IsNullOrEmpty(hex)) return;
            List<string> rawList;
            try
            {
                rawList = ParseContainer(hex);
            }
            catch
            {
                return;
            }
            foreach (string itemHex in rawList)
            {
                try
                {
                    Dictionary<string, object> f = ParseItemFields(itemHex);
                    ItemRecord it = BuildRecord(f, label);
                    res.Items.Add(it);
                }
                catch
                {
                    res.Skipped++;
                }
                order++;
            }
        }

        private static Dictionary<string, object> ParseItemFields(string hex)
        {
            byte[] raw = HexToBytes(hex);
            VariantReader r = new VariantReader(raw);
            uint marker = r.U32();
            uint count = r.U32();
            if (marker != 0x193) throw new Exception("物品标记异常");
            Dictionary<string, object> d = new Dictionary<string, object>();
            for (int i = 0; i < count; i++)
            {
                object k = r.Variant();
                object v = r.Variant();
                string ks = k as string;
                if (ks != null) d[ks] = v;
            }
            return d;
        }

        public static string GetSaveDirectory()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Chronicon\\save");
        }

        public static string FindActiveCharacterFile(out DateTime writeTime)
        {
            writeTime = DateTime.MinValue;
            string dir = GetSaveDirectory();
            if (!Directory.Exists(dir)) return null;
            string best = null;
            foreach (string f in Directory.GetFiles(dir, "*.char"))
            {
                DateTime t = File.GetLastWriteTime(f);
                if (t > writeTime)
                {
                    writeTime = t;
                    best = f;
                }
            }
            return best;
        }

        public sealed class CharFileInfo
        {
            public string Path;
            public string Name;
            public DateTime WriteTime;
        }

        public static List<CharFileInfo> ListCharacterFiles()
        {
            List<CharFileInfo> list = new List<CharFileInfo>();
            string dir = GetSaveDirectory();
            if (!Directory.Exists(dir)) return list;
            foreach (string f in Directory.GetFiles(dir, "*.char"))
            {
                CharFileInfo ci = new CharFileInfo();
                ci.Path = f;
                ci.Name = Path.GetFileNameWithoutExtension(f);
                ci.WriteTime = File.GetLastWriteTime(f);
                list.Add(ci);
            }
            list.Sort(delegate(CharFileInfo a, CharFileInfo b) { return b.WriteTime.CompareTo(a.WriteTime); });
            return list;
        }

        private static void AddCharacterContainers(SaveLoadResult res, string charFile, bool includeShared, ref int order)
        {
            string json = File.ReadAllText(charFile, Encoding.UTF8);
            Dictionary<string, string> jm = ReadJsonStrings(json);
            AddContainer(res, jm, "e", "已装备", ref order);
            AddContainer(res, jm, "i", "背包", ref order);
            AddContainer(res, jm, "e1inv", "预设背包", ref order);
            AddContainer(res, jm, "b", "无底包", ref order);
            if (includeShared) AddContainer(res, jm, "s", "个人仓库", ref order);
        }

        private static void AddStashContainer(SaveLoadResult res, ref int order)
        {
            string stashFile = Path.Combine(GetSaveDirectory(), "player.stash");
            if (File.Exists(stashFile))
            {
                Dictionary<string, string> sm = ReadJsonStrings(File.ReadAllText(stashFile, Encoding.UTF8));
                AddContainer(res, sm, "a", "共享仓库", ref order);
            }
        }

        public static SaveLoadResult LoadCharacter(string charFile)
        {
            SaveLoadResult res = new SaveLoadResult();
            try
            {
                if (string.IsNullOrEmpty(charFile) || !File.Exists(charFile))
                {
                    res.Error = "未找到角色存档（*.char）";
                    return res;
                }
                res.CharName = Path.GetFileNameWithoutExtension(charFile);
                res.SaveTime = File.GetLastWriteTime(charFile);
                int order = 0;
                AddCharacterContainers(res, charFile, true, ref order);
                AddStashContainer(res, ref order);
            }
            catch (Exception ex)
            {
                res.Error = ex.Message;
            }
            return res;
        }

        public static SaveLoadResult LoadAllCharacters()
        {
            SaveLoadResult res = new SaveLoadResult();
            try
            {
                List<CharFileInfo> files = ListCharacterFiles();
                if (files.Count == 0)
                {
                    res.Error = "未找到角色存档（*.char）";
                    return res;
                }
                res.CharName = "全部角色（" + files.Count + " 个）";
                res.SaveTime = files[0].WriteTime;
                int order = 0;
                bool sharedAdded = false;
                foreach (CharFileInfo ci in files)
                {
                    int before = res.Items.Count;
                    AddCharacterContainers(res, ci.Path, !sharedAdded, ref order);
                    sharedAdded = true;
                    for (int i = before; i < res.Items.Count; i++)
                    {
                        ItemRecord it = res.Items[i];
                        it.ExtraLine = ci.Name + (it.ExtraLine.Length > 0 ? "  ·  " + it.ExtraLine : "");
                        it.SearchText = ci.Name + " " + it.SearchText;
                    }
                    if (ci.WriteTime > res.SaveTime) res.SaveTime = ci.WriteTime;
                }
                AddStashContainer(res, ref order);
            }
            catch (Exception ex)
            {
                res.Error = ex.Message;
            }
            return res;
        }

        public static SaveLoadResult LoadActiveCharacter()
        {
            DateTime wt;
            string charFile = FindActiveCharacterFile(out wt);
            if (charFile == null)
            {
                SaveLoadResult res = new SaveLoadResult();
                res.Error = "未找到角色存档（*.char）";
                return res;
            }
            return LoadCharacter(charFile);
        }
    }
}

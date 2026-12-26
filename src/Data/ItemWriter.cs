// Chronicon 工具箱 —— 向角色存档写入物品
//
// 存档格式与二进制结构见 SaveModel。写入策略：以存档里已有的一件物品为字段模板
// （保证字段集合与游戏版本一致），只覆盖 id/名称/类型/品质/等级，并清空附魔与宝石。
// 落盘前做「解码→重编码」往返校验，与原字节不一致就中止，避免把存档写坏。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using ChroniconToolbox.Core;
using ChroniconToolbox.Models;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.Data
{
    // 生成物品时由用户指定的属性；为 null 时全部按类型上限随机
    public sealed class ItemRoll
    {
        public double Hp;
        public double Mp;
        public double Dmg;
        public double Aspd;   // 攻击速度（%），词条 5
        public double Critc;  // 暴击概率（%），词条 19
        public List<KeyValuePair<int, double>> Extras = new List<KeyValuePair<int, double>>();
    }

    internal static class ItemWriter
    {
        private const int NoSocket = -4;             // 空宝石孔 / 无镶嵌类型的约定值
        // 各类型在 100 级、最高品质下的属性上限，从存档内现有装备采样得到（见 docs/功能-物品放入仓库.md）。
        // 排列为 { 伤害, 生命, 魔法 }。没有战斗属性的类型（材料、宝石、药水等）不在表中。
        private static readonly Dictionary<int, double[]> StatBase = new Dictionary<int, double[]>
        {
            {  2, new double[] {  816, 3518, 352 } },   // 护甲
            {  3, new double[] {  703, 2334, 235 } },   // 头盔
            {  4, new double[] {  351,  940, 235 } },   // 饰品
            { 12, new double[] {  353,  822, 282 } },   // 项链
            { 13, new double[] {  350,  820, 282 } },   // 戒指
            { 14, new double[] {  279, 1753, 235 } },   // 靴子
            { 16, new double[] {  826,  580, 618 } },   // 书册（副手）
            { 18, new double[] {  934,  587, 276 } },   // 爪（副手）
            { 19, new double[] {  235, 2350, 470 } },   // 盾（副手）
            { 21, new double[] { 1885,  577, 245 } },   // 剑
            { 24, new double[] { 2314,  579, 303 } }    // 拳套
        };

        private static readonly Random Rnd = new Random();

        // 把图鉴里的类型归到有采样样本的代表类型上，返回 -1 表示该类型没有战斗属性
        private static int ResolveStatType(int type)
        {
            if (StatBase.ContainsKey(type)) return type;
            switch (type)
            {
                case 17:            // 魔法书（副手）
                case 20:            // 箭（副手）
                case 37:            // 火枪（副手）
                    return 16;
                case 22:            // 弓
                case 23:            // 法杖
                case 29:            // 法器
                case 36:            // 斧
                    return 21;
                default:
                    return -1;
            }
        }

        // 按代表类型的上限随机出满属性数值（取上限的 85%~100%，模拟真实掉落的高 roll）
        private static void RollStats(int type, out double dmg, out double hp, out double mp)
        {
            dmg = 0;
            hp = 0;
            mp = 0;
            int key = ResolveStatType(type);
            if (key < 0) return;
            double[] b = StatBase[key];
            dmg = Math.Round(b[0] * (0.85 + Rnd.NextDouble() * 0.15));
            hp = Math.Round(b[1] * (0.85 + Rnd.NextDouble() * 0.15));
            mp = Math.Round(b[2] * (0.85 + Rnd.NextDouble() * 0.15));
        }

        public sealed class InjectResult
        {
            public bool Ok;
            public string Message = "";
            public string BackupPath = "";
            public int Slot = -1;
        }

        // 一条字段覆盖规则：Value 是写入的数值
        private struct FieldRule
        {
            public string Key;      // 字段名
            public bool ByPrefix;    // true 按前缀匹配，false 要求完全相等
            public double Value;
        }

        private static FieldRule Rule(string key, double value)
        {
            return new FieldRule { Key = key, ByPrefix = false, Value = value };
        }

        private static FieldRule PrefixRule(string key, double value)
        {
            return new FieldRule { Key = key, ByPrefix = true, Value = value };
        }

        private static bool MatchRule(FieldRule[] rules, string key, out double value)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < rules.Length; i++)
                {
                    if (rules[i].ByPrefix != (pass == 1)) continue;
                    if (rules[i].ByPrefix ? key.StartsWith(rules[i].Key, StringComparison.Ordinal) : key == rules[i].Key)
                    {
                        value = rules[i].Value;
                        return true;
                    }
                }
            }
            value = 0;
            return false;
        }

        // 以模板物品的完整字段集合为基础生成物品。
        // 注意：不能省略字段。游戏在已实例化的物品上会按字段名做运算（如 GUIgetItemStats 中的
        // 乘法），缺字段会拿到 undefined 并直接报错，所以必须给出完整的键，默认值按游戏约定填写。
        public static string BuildItemHex(string templateHex, int id, string name, int type,
                                          int quality, int level, int qt, string attrText, ItemRoll roll)
        {
            ItemBlob blob = ItemBlob.Decode(templateHex);
            double dmg, hp, mp;
            if (roll != null && (roll.Dmg > 0 || roll.Hp > 0 || roll.Mp > 0))
            {
                dmg = roll.Dmg;
                hp = roll.Hp;
                mp = roll.Mp;
            }
            else
            {
                RollStats(type, out dmg, out hp, out mp);
            }

            // 字段覆盖规则。完全匹配的规则先于前缀匹配的规则生效。
            FieldRule[] rules = new FieldRule[]
            {
                Rule("id", id), Rule("type", type), Rule("quality", quality), Rule("level", level),
                Rule("qt", qt), Rule("dmg", dmg), Rule("hp", hp), Rule("mp", mp), Rule("seen", 1.0),
                Rule("score", 0.0), Rule("reforges", 0.0), Rule("crafted", 0.0),
                Rule("cursed", 0.0), Rule("purified", 0.0), Rule("tarot", 0.0),
                PrefixRule("enchant", 0.0),                                        // 清空附魔
                PrefixRule("socket_gem", NoSocket), PrefixRule("socket_type", NoSocket),
                PrefixRule("socket_val", 0.0), PrefixRule("socket_prismatic", 0.0),   // 清空宝石孔
            };
            for (int i = 0; i < blob.Count; i++)
            {
                string k = blob.KeyNameAt(i);
                if (k == null) continue;
                if (k == "name")
                {
                    blob.SetValueAt(i, SaveVariant.NewStr("<< " + name + " >>"));
                    continue;
                }
                double value;
                if (!MatchRule(rules, k, out value)) continue;
                blob.SetValueAt(i, SaveVariant.NewNum(value));
            }

            // 把固定词条映射成附魔槽：词条名能在附魔表里找到同名词条时，写入 enchantN / enchant_valueN。
            // 「格挡剑」这类纯说明型词条没有数值，参数按 0 写入。
            int slotIdx = 0;
            if (!string.IsNullOrEmpty(attrText))
            {
                string[] parts = attrText.Split(new char[] { '；' }, StringSplitOptions.RemoveEmptyEntries);
                int socketCount = 0;
                for (int i = 0; i < parts.Length && slotIdx < 10; i++)
                {
                    string an;
                    double av;
                    ItemMeta.ParseAttribute(parts[i], out an, out av);
                    // "符文槽 +N" 是结构属性：按数量开启空孔位，不写进附魔槽
                    // （写进附魔槽只会渲染成一条"可以镶嵌任何适合的符文"的说明）
                    if (an.IndexOf("符文槽", StringComparison.Ordinal) >= 0)
                    {
                        socketCount += (int)av;
                        continue;
                    }
                    int eid = ItemMeta.FindEnchantIdByName(an);
                    if (eid <= 0) continue;
                    double fixedVal = ItemMeta.GetEnchantFixedValue(eid);
                    if (ItemMeta.GetEnchantText(eid).IndexOf("AMOUNT", StringComparison.Ordinal) >= 0)
                    {
                        // 含可变数值的词条：没有实测值时跳过，宁可不显示也不写错百分比
                        if (fixedVal < 0) continue;
                        av = fixedVal;
                    }
                    else if (fixedVal >= 0)
                    {
                        av = fixedVal;
                    }
                    blob.SetNum("enchant" + slotIdx, (double)eid);
                    blob.SetNum("enchant_value" + slotIdx, av);
                    slotIdx++;
                }
                // 按"符文槽 +N"开启空孔位：type 非 -4 表示孔存在，gem 保持 -4 表示尚未镶嵌
                for (int i = 0; i < 6 && i < socketCount; i++)
                    blob.SetNum("socket_type" + i, 1.0);
            }

            // 基础攻速/暴击写 attackspeed / crit 字段（剑类模板才有），显示在提示顶部
            if (roll != null)
            {
                if (roll.Aspd > 0) blob.SetNum("attackspeed", roll.Aspd / 100.0);
                if (roll.Critc > 0) blob.SetNum("crit", roll.Critc);
            }

            // 附加词条依次占用附魔槽
            if (roll != null)
            {
                for (int i = 0; i < roll.Extras.Count && slotIdx < 10; i++)
                {
                    blob.SetNum("enchant" + slotIdx, (double)roll.Extras[i].Key);
                    blob.SetNum("enchant_value" + slotIdx, roll.Extras[i].Value);
                    slotIdx++;
                }
            }

            return blob.Encode();
        }

        // ---------- 对外入口 ----------

        public static bool IsGameRunning()
        {
            return GameProc.IsRunning();
        }

        // 把图鉴物品写入指定角色存档的个人仓库
        public static InjectResult AddToCharacterStash(ItemRecord src, string charFile, ItemRoll roll)
        {
            InjectResult res = new InjectResult();
            if (src == null || string.IsNullOrEmpty(charFile))
            {
                res.Message = Loc.T("参数无效。", "Invalid arguments.");
                return res;
            }
            if (IsGameRunning())
            {
                res.Message = Loc.T("游戏正在运行。请先完全退出游戏，否则改动会在退出时被覆盖。",
                    "The game is running. Exit the game completely first, otherwise the changes will be overwritten when it exits.");
                return res;
            }

            CharSaveFile save;
            try { save = CharSaveFile.Load(charFile); }
            catch (Exception ex) { res.Message = Loc.T("读取存档失败：", "Failed to read save: ") + ex.Message; return res; }

            string oldHex;
            if (!save.TryGetString("s", out oldHex))
            {
                res.Message = Loc.T("该存档没有个人仓库字段 s。", "This save has no personal stash field s.");
                return res;
            }
            if (oldHex == null)
            {
                res.Message = Loc.T("个人仓库字段解析失败。", "Failed to parse the personal stash field.");
                return res;
            }

            ItemContainer container;
            try { container = ItemContainer.Decode(oldHex, true); }
            catch (Exception ex) { res.Message = Loc.T("个人仓库结构解析失败：", "Failed to parse the personal stash structure: ") + ex.Message; return res; }

            // 往返校验：重新编码必须和原始十六进制一致，否则说明结构假设有误，立即中止
            string roundTrip;
            try { roundTrip = container.Encode(); }
            catch (Exception ex) { res.Message = Loc.T("容器重新编码失败：", "Failed to re-encode container: ") + ex.Message; return res; }
            if (!string.Equals(roundTrip, oldHex, StringComparison.OrdinalIgnoreCase))
            {
                res.Message = Loc.T("结构校验未通过（重新编码与原数据不一致），已中止以避免损坏存档。",
                    "Structure check failed (re-encoded data differs from the original). Aborted to avoid corrupting the save.");
                return res;
            }

            int slot = -1;
            string template = null;
            string fallback = null;
            for (int i = 0; i < container.Slots.Count; i++)
            {
                ItemContainer.Slot s = container.Slots[i];
                if (s.IsEmpty)
                {
                    if (slot < 0) slot = i;
                }
                else
                {
                    if (fallback == null) fallback = s.ItemHex;
                    if (template == null)
                    {
                        // 优先用同类型物品当模板，保证字段集一致（剑才有 attackspeed / crit）
                        try
                        {
                            if ((int)ItemBlob.Decode(s.ItemHex).GetNum("type", -1) == src.Type)
                                template = s.ItemHex;
                        }
                        catch
                        {
                        }
                    }
                }
            }
            if (template == null) template = fallback;
            if (template == null) template = FindTemplateInOtherSaves(charFile);
            if (template == null) { res.Message = Loc.T("存档中找不到可复制的物品模板，无法确定字段集合。", "No item template found in the save; cannot determine the field set."); return res; }
            if (slot < 0) { res.Message = Loc.T("个人仓库没有空槽位。", "The personal stash has no empty slots."); return res; }

            // 图鉴未标注品质时沿用模板品质，避免写入非法值
            int quality = src.Quality;
            if (quality < 0)
            {
                try { quality = (int)ItemBlob.Decode(template).GetNum("quality", 0); }
                catch { quality = 0; }
            }
            int level = src.Level > 0 ? src.Level : 1;

            string itemHex;
            try
            {
                itemHex = BuildItemHex(template, src.Id, ItemLibrary.GetWriteName(src), src.Type, quality, level, 1, src.AttrText, roll);
                ItemBlob.Decode(itemHex);   // 生成后立即回读一次，确认可被自身解析
            }
            catch (Exception ex) { res.Message = Loc.T("物品数据生成失败：", "Failed to build item data: ") + ex.Message; return res; }

            container.Slots[slot].ItemHex = itemHex;
            container.Slots[slot].Qt = 1;
            string newHex = container.Encode();

            string backup = charFile + ".itembak";
            try
            {
                File.Copy(charFile, backup, true);
                File.WriteAllText(charFile, save.ReplaceString("s", newHex), new UTF8Encoding(save.HasBom));
            }
            catch (Exception ex) { res.Message = Loc.T("写入存档失败：", "Failed to write save: ") + ex.Message; return res; }

            res.Ok = true;
            res.Slot = slot;
            res.BackupPath = backup;
            res.Message = Loc.T("已写入个人仓库第 ", "Written to personal stash slot ") + (slot + 1) + Loc.T(" 格。", ".");
            return res;
        }

        // 在其他角色存档的容器里找一件物品当模板
        private static string FindTemplateInOtherSaves(string exclude)
        {
            string[] keys = new string[] { "s", "i", "b", "e" };
            List<SaveReader.CharFileInfo> files = SaveReader.ListCharacterFiles();
            for (int i = 0; i < files.Count; i++)
            {
                if (string.Equals(files[i].Path, exclude, StringComparison.OrdinalIgnoreCase)) continue;
                CharSaveFile save;
                try { save = CharSaveFile.Load(files[i].Path); }
                catch { continue; }
                for (int k = 0; k < keys.Length; k++)
                {
                    string hex;
                    if (!save.TryGetString(keys[k], out hex) || string.IsNullOrEmpty(hex)) continue;
                    try
                    {
                        ItemContainer container = ItemContainer.Decode(hex);
                        for (int j = 0; j < container.Slots.Count; j++)
                            if (!container.Slots[j].IsEmpty) return container.Slots[j].ItemHex;
                    }
                    catch { }
                }
            }
            return null;
        }
    }
}

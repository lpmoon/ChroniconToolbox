// Chronicon 工具箱 —— 存档物品的界面文字
// SaveReader 只把存档字段读成数据；列表行、搜索文本、详情文本在这里统一生成。
using System;
using System.Collections.Generic;
using System.Text;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;

namespace ChroniconToolbox.UI
{
    internal static class ItemText
    {
        public static void FillDisplay(List<ItemRecord> items)
        {
            if (items == null) return;
            for (int i = 0; i < items.Count; i++) FillDisplay(items[i]);
        }

        public static void FillDisplay(ItemRecord it)
        {
            Dictionary<string, SaveVariant> f = it.Fields;
            // 名称按当前界面语言从物品库取（存档里只存了游戏写入时的语言），取不到再用存档内名称
            ItemRecord nameItem = ItemLibrary.GetById(it.Id);
            if (nameItem != null && nameItem.Name.Length > 0) it.Name = nameItem.Name;
            List<string> parts = new List<string>();
            if (it.Dmg > 0) parts.Add(Loc.T("伤害 ", "Damage ") + ItemMeta.FormatNumber(it.Dmg));
            if (it.Hp > 0) parts.Add(Loc.T("生命 ", "HP ") + ItemMeta.FormatNumber(it.Hp));
            if (it.Mp > 0) parts.Add(Loc.T("魔法 ", "MP ") + ItemMeta.FormatNumber(it.Mp));
            if (it.Stam > 0) parts.Add(Loc.T("体力 ", "Stamina ") + ItemMeta.FormatNumber(it.Stam));
            if (it.Crit != 0) parts.Add(Loc.T("暴击 ", "Crit ") + (it.Crit > 0 ? "+" : "") + ItemMeta.FormatNumber(it.Crit) + "%");
            if (it.AttackSpeed != 0) parts.Add(Loc.T("攻速 ", "Atk speed ") + (it.AttackSpeed > 0 ? "+" : "") + ItemMeta.FormatNumber(it.AttackSpeed));
            if (it.Qt > 1) parts.Add(Loc.T("数量 ×", "Qty ×") + it.Qt);
            if (it.Slots > 0) parts.Add(Loc.T("格数 ", "Slots ") + it.Slots);
            it.StatsLine = string.Join("  ·  ", parts.ToArray());

            it.MetaLine = it.RarityName + "  ·  " + it.TypeName + Loc.T("  ·  等级 ", "  ·  Lv ") + it.Level;
            if (it.Score > 0) it.MetaLine += Loc.T("  ·  评分 ", "  ·  Score ") + ItemMeta.FormatNumber(it.Score);

            List<string> extra = new List<string>();
            if (it.EnchantCount > 0) extra.Add(Loc.T("附魔 " + it.EnchantCount + " 条", it.EnchantCount + " enchants"));
            if (it.SocketCount > 0) extra.Add(Loc.T("镶嵌 " + it.SocketCount + " 孔", it.SocketCount + " sockets"));
            if (it.Reforges > 0) extra.Add(Loc.T("重铸 " + it.Reforges + " 次", "Reforged " + it.Reforges));
            if (it.Crafted) extra.Add(Loc.T("手工制作", "Crafted"));
            if (it.Empowered) extra.Add(Loc.T("已强化", "Empowered"));
            string extraLine = string.Join("  ·  ", extra.ToArray());
            // 「全部角色」视图里，行首标出物品所属的角色
            it.ExtraLine = it.Owner.Length > 0 ? it.Owner + (extraLine.Length > 0 ? "  ·  " + extraLine : "") : extraLine;

            List<string> enchLines = new List<string>();
            List<string> gemLines = new List<string>();
            StringBuilder sb = new StringBuilder();
            sb.Append(it.Name).Append(' ').Append(it.TypeName).Append(' ').Append(it.RarityName)
              .Append(' ').Append(it.Source).Append(" lv").Append(it.Level).Append(" id").Append(it.Id)
              .Append(' ').Append(it.StatsLine).Append(' ').Append(extraLine);

            ItemRecord libItem = ItemLibrary.GetById(it.Id);
            if (libItem != null)
            {
                sb.Append(' ').Append(libItem.Name).Append(' ').Append(libItem.AttrText)
                  .Append(' ').Append(libItem.SetName).Append(' ').Append(libItem.SetBonus);
            }

            for (int i = 0; i < 10; i++)
            {
                double ev = SaveReader.GetD(f, "enchant" + i, 0);
                if (ev == 0) continue;
                int eid = (int)ev;
                string en = ItemMeta.GetEnchantName(eid);
                string et = ItemMeta.GetEnchantText(eid);
                double val = SaveReader.GetD(f, "enchant_value" + i, 0);
                sb.Append(" e").Append(ItemMeta.FormatNumber(ev)).Append(' ').Append(en).Append(' ').Append(et);
                string line = "· " + (en.Length > 0 ? en : Loc.T("词条 #", "Enchant #") + eid);
                if (val != 0) line += "  +" + ItemMeta.FormatNumber(val);
                if (et.Length > 0) line += "  —  " + et;
                enchLines.Add(line);
            }
            for (int i = 0; i < 6; i++)
            {
                double sv = SaveReader.GetD(f, "socket_gem" + i, -4);
                if (sv <= 0) continue;
                string gn = ItemLibrary.GetNameById((int)sv);
                sb.Append(" g").Append(ItemMeta.FormatNumber(sv)).Append(' ').Append(gn);
                gemLines.Add("· " + (gn.Length > 0 ? gn : Loc.T("宝石 #", "Gem #") + ItemMeta.FormatNumber(sv)));
            }
            it.SearchText = (it.Owner.Length > 0 ? it.Owner + " " : "") + sb.ToString().ToLowerInvariant();

            StringBuilder dt = new StringBuilder();
            dt.AppendLine(Loc.T("名称：", "Name: ") + it.Name);
            dt.AppendLine(Loc.T("来源：", "Source: ") + ItemFilter.SourceLabel(it.Source));
            dt.AppendLine(Loc.T("类型：", "Type: ") + it.TypeName + " (" + it.Type + ")");
            dt.AppendLine(Loc.T("品质：", "Rarity: ") + it.RarityName + " (" + it.Quality + ")");
            dt.AppendLine(Loc.T("等级：", "Level: ") + it.Level + Loc.T("    评分：", "    Score: ") + ItemMeta.FormatNumber(it.Score));
            if (it.StatsLine.Length > 0) dt.AppendLine(Loc.T("属性：", "Stats: ") + it.StatsLine);
            if (it.AttrText.Length > 0)
            {
                dt.AppendLine(Loc.T("固定词条：", "Fixed stats:"));
                foreach (string a in it.AttrText.Split(new char[] { '；' }, StringSplitOptions.RemoveEmptyEntries))
                    dt.AppendLine("· " + ItemMeta.DescribeAttribute(a));
            }
            if (it.ExtraLine.Length > 0) dt.AppendLine(Loc.T("附加：", "Extra: ") + it.ExtraLine);
            if (it.SetName.Length > 0)
            {
                dt.AppendLine();
                dt.AppendLine(Loc.T("【套装】", "[Set] ") + it.SetName);
                if (it.SetBonus.Length > 0)
                {
                    foreach (string bl in it.SetBonus.Split(new string[] { " || " }, StringSplitOptions.RemoveEmptyEntries))
                        dt.AppendLine("· " + bl);
                }
            }
            if (enchLines.Count > 0)
            {
                dt.AppendLine();
                dt.AppendLine(Loc.T("【附魔】", "[Enchants]"));
                for (int i = 0; i < enchLines.Count; i++) dt.AppendLine(enchLines[i]);
            }
            if (gemLines.Count > 0)
            {
                dt.AppendLine();
                dt.AppendLine(Loc.T("【镶嵌】", "[Sockets]"));
                for (int i = 0; i < gemLines.Count; i++) dt.AppendLine(gemLines[i]);
            }
            dt.AppendLine();
            dt.AppendLine(new string('-', 42));
            if (f != null)
            {
                List<string> keys = new List<string>(f.Keys);
                keys.Sort(StringComparer.Ordinal);
                foreach (string k in keys)
                {
                    SaveVariant v = f[k];
                    string vs;
                    if (v == null || v.IsNull) vs = "—";
                    else if (v.IsNum) vs = ItemMeta.FormatNumber(v.Num);
                    else vs = v.Str;
                    dt.AppendLine(k + " = " + vs);
                }
            }
            it.DetailText = dt.ToString();
        }
    }
}

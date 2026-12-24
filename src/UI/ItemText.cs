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
                string line = "· " + (en.Length > 0 ? en : "词条 #" + eid);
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
                gemLines.Add("· " + (gn.Length > 0 ? gn : "宝石 #" + ItemMeta.FormatNumber(sv)));
            }
            it.SearchText = (it.Owner.Length > 0 ? it.Owner + " " : "") + sb.ToString().ToLowerInvariant();

            StringBuilder dt = new StringBuilder();
            dt.AppendLine("名称：" + it.Name);
            dt.AppendLine("来源：" + it.Source);
            dt.AppendLine("类型：" + it.TypeName + " (" + it.Type + ")");
            dt.AppendLine("品质：" + it.RarityName + " (" + it.Quality + ")");
            dt.AppendLine("等级：" + it.Level + "    评分：" + ItemMeta.FormatNumber(it.Score));
            if (it.StatsLine.Length > 0) dt.AppendLine("属性：" + it.StatsLine);
            if (it.AttrText.Length > 0)
            {
                dt.AppendLine("固定词条：");
                foreach (string a in it.AttrText.Split(new char[] { '；' }, StringSplitOptions.RemoveEmptyEntries))
                    dt.AppendLine("· " + ItemMeta.DescribeAttribute(a));
            }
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

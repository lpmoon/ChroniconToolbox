// Chronicon 工具箱 —— 物品/套装详情弹窗
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;

namespace ChroniconToolbox.UI
{
    internal sealed class ItemDetailForm : Form
    {
        public ItemDetailForm(ItemRecord it)
        {
            bool isSet = it.SetMembers != null && it.SetMembers.Count > 0;
            Text = isSet ? "套装详情" : "物品详情";
            int clientH = isSet ? 600 : 540;
            ClientSize = new Size(460, clientH);
            BackColor = Color.FromArgb(0x16, 0x17, 0x1f);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Microsoft YaHei UI", 9f);

            Label title = new Label();
            title.Text = it.Name;
            title.Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
            title.ForeColor = ItemMeta.GetRarityColor(it.Quality);
            title.BackColor = BackColor;
            title.AutoSize = false;
            title.Location = new Point(16, 12);
            title.Size = new Size(428, 28);
            Controls.Add(title);

            int textTop = 48;
            if (isSet)
            {
                int listH = it.SetMembers.Count * 46 + 10;
                Panel pnl = new Panel();
                pnl.Location = new Point(16, 46);
                pnl.Size = new Size(428, listH);
                pnl.BackColor = Color.FromArgb(0x1c, 0x1e, 0x2b);
                List<ItemRecord> members = it.SetMembers;
                pnl.Paint += delegate(object s, PaintEventArgs pe)
                {
                    Graphics g = pe.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    using (Font fName = new Font("Microsoft YaHei UI", 9.8f, FontStyle.Bold))
                    using (Font fMeta = new Font("Microsoft YaHei UI", 8.2f))
                    using (StringFormat sfL = new StringFormat())
                    using (StringFormat sfM = new StringFormat())
                    {
                        sfL.Alignment = StringAlignment.Near;
                        sfL.LineAlignment = StringAlignment.Center;
                        sfL.Trimming = StringTrimming.EllipsisCharacter;
                        sfL.FormatFlags = StringFormatFlags.NoWrap;
                        sfM.Alignment = StringAlignment.Near;
                        sfM.LineAlignment = StringAlignment.Center;
                        sfM.Trimming = StringTrimming.EllipsisCharacter;
                        sfM.FormatFlags = StringFormatFlags.NoWrap;
                        for (int i = 0; i < members.Count; i++)
                        {
                            ItemRecord m = members[i];
                            int y = 5 + i * 46;
                            RectangleF ir = new RectangleF(8, y + 4, 34, 34);
                            if (m.IconFrame >= 0)
                                EquipmentList.DrawGameIcon(g, ir, m.IconFrame, ItemMeta.GetRarityColor(m.Quality));
                            else
                                EquipmentList.DrawTypeIcon(g, ir, m.IconType != -999 ? m.IconType : m.Type, ItemMeta.GetRarityColor(m.Quality));
                            using (SolidBrush nb = new SolidBrush(ItemMeta.GetRarityColor(m.Quality)))
                            {
                                g.DrawString(m.Name, fName, nb, new RectangleF(50, y + 1, 370, 20), sfL);
                            }
                            string meta = m.TypeName + "  ·  " + m.RarityName + (m.Level > 0 ? "  ·  等级 " + m.Level : "") + "  ·  #" + m.Id;
                            if (m.AttrText.Length > 0) meta += "  ·  " + m.AttrText.Replace("；", "  ·  ");
                            using (SolidBrush mb = new SolidBrush(UiTheme.ColSub))
                            {
                                g.DrawString(meta, fMeta, mb, new RectangleF(50, y + 21, 372, 18), sfM);
                            }
                        }
                    }
                };
                Controls.Add(pnl);
                textTop = 46 + listH + 8;
            }

            TextBox tb = new TextBox();
            tb.Multiline = true;
            tb.ReadOnly = true;
            tb.ScrollBars = ScrollBars.Vertical;
            tb.BorderStyle = BorderStyle.None;
            tb.BackColor = Color.FromArgb(0x1c, 0x1e, 0x2b);
            tb.ForeColor = Color.FromArgb(0xdd, 0xe1, 0xf4);
            tb.Font = new Font("Microsoft YaHei UI", 9f);
            string detailText;
            if (isSet)
            {
                StringBuilder bs = new StringBuilder();
                bs.AppendLine("【套装加成】");
                string[] lines = it.SetBonus.Split(new string[] { " || " }, StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length > 0)
                {
                    for (int i = 0; i < lines.Length; i++) bs.AppendLine("· " + lines[i]);
                }
                else
                {
                    bs.AppendLine("（无）");
                }
                detailText = bs.ToString();
            }
            else
            {
                detailText = it.DetailText;
            }
            tb.Text = detailText.Replace("\r\n", "\n").Replace("\n", "\r\n");
            tb.Location = new Point(16, textTop);
            tb.Size = new Size(428, clientH - textTop - 12);
            Controls.Add(tb);
        }
    }
}

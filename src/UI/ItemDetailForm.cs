// Chronicon 工具箱 —— 物品/套装详情弹窗
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;
using ChroniconToolbox.UI.Dialogs;

namespace ChroniconToolbox.UI
{
    internal sealed class ItemDetailForm : Form
    {
        // 点击“添加物品…”后置为 true，由调用方在弹窗关闭后跳转到添加物品页
        public bool AddRequested;

        public ItemDetailForm(ItemRecord it) : this(it, false)
        {
        }

        public ItemDetailForm(ItemRecord it, bool showAdd)
        {
            bool isSet = it.IsSetSummary;
            bool hasAdd = showAdd && !isSet;
            Text = isSet ? Loc.T("套装详情", "Set Details") : Loc.T("物品详情", "Item Details");
            // 套装成员列表高度随成员数变化，窗口高度必须跟着算，否则底部文本框会得到负高度而崩溃
            int setListH = isSet ? it.SetMembers.Count * 46 + 10 : 0;
            int clientH = isSet ? Math.Min(820, 46 + setListH + 8 + 150 + 16) : (500 + (hasAdd ? 46 : 0));
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(460, clientH);
            BackColor = UiTheme.BgColor;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = UiTheme.Ui(9f);

            Label title = new Label();
            title.Text = it.Name;
            title.Font = UiTheme.Ui(12f, FontStyle.Bold);
            title.ForeColor = UiTheme.RarityColor(it.Quality);
            title.BackColor = BackColor;
            title.AutoSize = false;
            title.Location = new Point(16, 12);
            title.Size = new Size(428, 28);
            Controls.Add(title);

            int textTop = 48;
            if (isSet)
            {
                int listH = setListH;
                Panel pnl = new Panel();
                pnl.Location = new Point(16, 46);
                pnl.Size = new Size(428, listH);
                pnl.BackColor = UiTheme.CardColor;
                List<ItemRecord> members = it.SetMembers;
                pnl.Paint += delegate(object s, PaintEventArgs pe)
                {
                    Graphics g = pe.Graphics;
                    g.ScaleTransform(UiTheme.DpiScale, UiTheme.DpiScale);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    using (Font fName = UiTheme.UiPx(9.8f, FontStyle.Bold))
                    using (Font fMeta = UiTheme.UiPx(8.2f))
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
                                EquipmentList.DrawGameIcon(g, ir, m.IconFrame, UiTheme.RarityColor(m.Quality));
                            else
                                EquipmentList.DrawTypeIcon(g, ir, m.IconType != -999 ? m.IconType : m.Type, UiTheme.RarityColor(m.Quality));
                            using (SolidBrush nb = new SolidBrush(UiTheme.RarityColor(m.Quality)))
                            {
                                g.DrawString(m.Name, fName, nb, new RectangleF(50, y + 1, 370, 20), sfL);
                            }
                            string meta = m.TypeName + "  ·  " + m.RarityName + (m.Level > 0 ? "  ·  " + Loc.T("等级 ", "Level ") + m.Level : "") + "  ·  #" + m.Id;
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
            tb.BackColor = UiTheme.CardColor;
            tb.ForeColor = UiTheme.ColInput;
            tb.Font = UiTheme.Ui(9f);
            string detailText;
            if (isSet)
            {
                StringBuilder bs = new StringBuilder();
                bs.AppendLine(Loc.T("【套装加成】", "[Set Bonuses]"));
                string[] lines = it.SetBonus.Split(new string[] { " || " }, StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length > 0)
                {
                    for (int i = 0; i < lines.Length; i++) bs.AppendLine("· " + lines[i]);
                }
                else
                {
                    bs.AppendLine(Loc.T("（无）", "(none)"));
                }
                detailText = bs.ToString();
            }
            else
            {
                detailText = it.DetailText;
            }
            tb.Text = detailText.Replace("\r\n", "\n").Replace("\n", "\r\n");
            tb.Location = new Point(16, textTop);
            tb.Size = new Size(428, Math.Max(60, clientH - textTop - 16 - (hasAdd ? 46 : 0)));
            Controls.Add(tb);

            if (hasAdd)
            {
                FlatButton btnAdd = new FlatButton();
                btnAdd.Text = Loc.T("添加物品…", "Add Item...");
                btnAdd.Accent = true;
                btnAdd.Location = new Point(16, clientH - 42);
                btnAdd.Size = new Size(140, 32);
                btnAdd.Click += delegate
                {
                    AddRequested = true;
                    Close();
                };
                Controls.Add(btnAdd);
            }
            if (UiTheme.DpiScale != 1f) Scale(new SizeF(UiTheme.DpiScale, UiTheme.DpiScale));
        }
    }
}

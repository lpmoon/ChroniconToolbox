// Chronicon 工具箱 —— 仓库解锁页面
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.UI.Pages
{
    internal sealed class StashPage : Panel
    {
        private Label stateLabel;

        public StashPage()
        {
            BackColor = UiTheme.BgColor;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            Label lblTitle = new Label();
            lblTitle.Text = "仓库解锁";
            lblTitle.Font = new Font("Microsoft YaHei UI", 18f, FontStyle.Bold);
            lblTitle.ForeColor = UiTheme.ColTxt;
            lblTitle.BackColor = UiTheme.BgColor;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(28, 20);
            Controls.Add(lblTitle);

            Label lblTag = new Label();
            lblTag.Text = "Chronicon";
            lblTag.Font = new Font("Microsoft YaHei UI", 10f);
            lblTag.ForeColor = UiTheme.ColSub;
            lblTag.BackColor = UiTheme.BgColor;
            lblTag.AutoSize = false;
            lblTag.TextAlign = ContentAlignment.MiddleRight;
            lblTag.Location = new Point(720, 28);
            lblTag.Size = new Size(118, 24);
            Controls.Add(lblTag);

            Label lblSection = MakeLabel("个人仓库", 30, 84);
            Controls.Add(lblSection);

            Label lblPersonalDesc = MakeDesc("每个角色独立，容量 " + StashUnlock.PersonalMaxSlots
                + " 格（" + (StashUnlock.PersonalMaxSlots / StashUnlock.Columns) + " 排 × " + StashUnlock.Columns
                + " 列）。解锁后该角色全部格子可用。", 30, 112);
            Controls.Add(lblPersonalDesc);

            FlatButton btnPersonal = new FlatButton();
            btnPersonal.Text = "解锁个人仓库";
            btnPersonal.Accent = true;
            btnPersonal.Location = new Point(30, 158);
            btnPersonal.Size = new Size(150, 38);
            btnPersonal.Click += delegate { Apply(StashUnlock.UnlockPersonal()); };
            Controls.Add(btnPersonal);

            Controls.Add(MakeLabel("共享仓库", 30, 220));

            Label lblSharedDesc = MakeDesc("所有角色、跨存档与多人共享，容量 " + StashUnlock.SharedMaxSlots
                + " 格（" + (StashUnlock.SharedMaxSlots / StashUnlock.Columns) + " 排 × " + StashUnlock.Columns
                + " 列），数据保存在 player.stash。", 30, 248);
            Controls.Add(lblSharedDesc);

            FlatButton btnShared = new FlatButton();
            btnShared.Text = "解锁共享仓库";
            btnShared.Accent = true;
            btnShared.Location = new Point(30, 294);
            btnShared.Size = new Size(150, 38);
            btnShared.Click += delegate { Apply(StashUnlock.UnlockShared()); };
            Controls.Add(btnShared);

            FlatButton btnRefresh = new FlatButton();
            btnRefresh.Text = "刷新状态";
            btnRefresh.Location = new Point(194, 294);
            btnRefresh.Size = new Size(110, 38);
            btnRefresh.Click += delegate { RefreshState(); };
            Controls.Add(btnRefresh);

            stateLabel = new Label();
            stateLabel.AutoSize = false;
            stateLabel.BackColor = UiTheme.BgColor;
            stateLabel.ForeColor = UiTheme.ColSub;
            stateLabel.Font = new Font("Microsoft YaHei UI", 9f);
            stateLabel.Location = new Point(30, 356);
            stateLabel.Size = new Size(800, 120);
            Controls.Add(stateLabel);

            Label lblHelp = new Label();
            lblHelp.AutoSize = false;
            lblHelp.BackColor = UiTheme.BgColor;
            lblHelp.ForeColor = UiTheme.ColDim;
            lblHelp.Font = new Font("Microsoft YaHei UI", 8.8f);
            lblHelp.Location = new Point(30, 492);
            lblHelp.Size = new Size(800, 150);
            lblHelp.Text = "说明：\r\n"
                + "· 解锁前请先退出 Chronicon，否则游戏退出时会用内存里的状态覆盖存档。\r\n"
                + "· 修改前会自动备份为 *.unlockbak（只保留第一次的原始备份）。\r\n"
                + "· 个人仓库改的是角色存档里的“已解锁格数”，共享仓库改的是 player.stash 的 sz 字段。\r\n"
                + "· 解锁只改变可用格数，不会移动或删除任何物品。";
            Controls.Add(lblHelp);

            RefreshState();
        }

        private static Label MakeLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
            l.ForeColor = UiTheme.ColTxt;
            l.BackColor = UiTheme.BgColor;
            l.AutoSize = true;
            l.Location = new Point(x, y);
            return l;
        }

        private static Label MakeDesc(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = new Font("Microsoft YaHei UI", 9f);
            l.ForeColor = UiTheme.ColSub;
            l.BackColor = UiTheme.BgColor;
            l.AutoSize = false;
            l.Location = new Point(x, y);
            l.Size = new Size(800, 22);
            return l;
        }

        private void Apply(StashUnlock.UnlockResult r)
        {
            stateLabel.ForeColor = r.Ok ? UiTheme.ColGreen : (r.NoChange ? UiTheme.ColSub : UiTheme.ColAmber);
            stateLabel.Text = r.Message + "\r\n" + Describe();
        }

        public void RefreshState()
        {
            stateLabel.ForeColor = UiTheme.ColSub;
            stateLabel.Text = Describe();
        }

        private static string Describe()
        {
            StringBuilder sb = new StringBuilder();
            List<SaveReader.CharFileInfo> files = SaveReader.ListCharacterFiles();
            if (files.Count == 0)
            {
                sb.AppendLine("个人仓库：未找到角色存档（*.char）。");
            }
            else
            {
                sb.Append("个人仓库：");
                for (int i = 0; i < files.Count; i++)
                {
                    int v = StashUnlock.GetPersonalUnlocked(files[i].Path);
                    if (i > 0) sb.Append("　·　");
                    sb.Append(files[i].Name).Append(" ");
                    sb.Append(v < 0 ? "未知" : (v + " / " + StashUnlock.PersonalMaxSlots + " 格"));
                }
                sb.AppendLine();
            }
            int shared = StashUnlock.GetSharedUnlocked();
            sb.Append("共享仓库：" + (shared < 0 ? "未找到 player.stash" : (shared + " / " + StashUnlock.SharedMaxSlots + " 格")));
            return sb.ToString();
        }
    }
}

// Chronicon 工具箱 —— 角色等级解锁页面
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.UI;

namespace ChroniconToolbox.UI.Pages
{
    internal sealed class LevelPage : Panel
    {
        private ComboBox characterCombo;
        private Label stateLabel;
        private TextBox masteryTargetBox;
        private readonly List<SaveReader.CharFileInfo> characterFiles = new List<SaveReader.CharFileInfo>();
        private string selectedPath;
        private bool rebuilding;

        public LevelPage()
        {
            BackColor = UiTheme.BgColor;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            Label lblTitle = new Label();
            lblTitle.Text = Loc.T("角色等级", "Character Level");
            lblTitle.Font = UiTheme.Ui(18f, FontStyle.Bold);
            lblTitle.ForeColor = UiTheme.ColTxt;
            lblTitle.BackColor = UiTheme.BgColor;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(28, 20);
            Controls.Add(lblTitle);

            Label lblTag = new Label();
            lblTag.Text = "Chronicon";
            lblTag.Font = UiTheme.Ui(10f);
            lblTag.ForeColor = UiTheme.ColSub;
            lblTag.BackColor = UiTheme.BgColor;
            lblTag.AutoSize = false;
            lblTag.TextAlign = ContentAlignment.MiddleRight;
            lblTag.Location = new Point(720, 28);
            lblTag.Size = new Size(118, 24);
            Controls.Add(lblTag);

            WarningBanner warn = new WarningBanner(
                Loc.T("警告 · 请谨慎使用", "WARNING · Use with caution"),
                Loc.T("使用后可能会让你觉得索然无味。", "Using this may make the game feel dull and boring."));
            warn.Location = new Point(28, 62);
            warn.Size = new Size(812, 52);
            Controls.Add(warn);

            Label lblPick = new Label();
            lblPick.Text = Loc.T("选择角色（只修改选中的角色）", "Select character (only the selected one is modified)");
            lblPick.Font = UiTheme.Ui(9.5f);
            lblPick.ForeColor = UiTheme.ColSub;
            lblPick.BackColor = UiTheme.BgColor;
            lblPick.AutoSize = true;
            lblPick.Location = new Point(30, 132);
            Controls.Add(lblPick);

            characterCombo = new ComboBox();
            characterCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            characterCombo.FlatStyle = FlatStyle.Flat;
            characterCombo.BackColor = UiTheme.InputColor;
            characterCombo.ForeColor = UiTheme.ColTxt;
            characterCombo.Font = UiTheme.Ui(9.5f);
            characterCombo.Location = new Point(30, 154);
            characterCombo.Width = 380;
            characterCombo.SelectedIndexChanged += delegate { OnCharacterChanged(); };
            Controls.Add(characterCombo);

            Controls.Add(MakeLabel(Loc.T("英雄等级", "Hero level"), 30, 196));

            Label lblHeroDesc = MakeDesc(Loc.T(
                "角色等级上限 " + CharacterLevels.HeroLevelMax
                + " 级。解锁后把选中角色提升到 " + CharacterLevels.HeroLevelMax
                + " 级，并按提升的级数补发技能点（每级 " + CharacterLevels.HeroSkillPointsPerLevel + " 点）。",
                "Max hero level is " + CharacterLevels.HeroLevelMax
                + ". Unlocking raises the selected character to " + CharacterLevels.HeroLevelMax
                + " and grants skill points for each level gained (" + CharacterLevels.HeroSkillPointsPerLevel + " per level)."), 30, 222);
            Controls.Add(lblHeroDesc);

            FlatButton btnHero = new FlatButton();
            btnHero.Text = Loc.T("解锁英雄等级", "Unlock hero level");
            btnHero.Accent = true;
            btnHero.Location = new Point(30, 252);
            btnHero.Size = new Size(150, 38);
            btnHero.Click += delegate { UnlockHero(); };
            Controls.Add(btnHero);

            Controls.Add(MakeLabel(Loc.T("专精等级", "Mastery level"), 30, 310));

            Label lblMasteryDesc = MakeDesc(Loc.T(
                "专精等级没有上限，每提升 1 级获得 " + CharacterLevels.MasteryPointsPerLevel
                + " 点专精点。解锁后把选中角色提升到目标等级，并按提升的级数补发专精点。",
                "Mastery level has no cap; each level grants " + CharacterLevels.MasteryPointsPerLevel
                + " mastery points. Unlocking raises the selected character to the target level and grants points for each level gained."), 30, 336);
            Controls.Add(lblMasteryDesc);

            Label lblTarget = new Label();
            lblTarget.Text = Loc.T("目标专精等级（", "Target mastery level (") + CharacterLevels.MasteryLevelMin + "~" + CharacterLevels.MasteryLevelMax + Loc.T("）", ")");
            lblTarget.Font = UiTheme.Ui(9.5f);
            lblTarget.ForeColor = UiTheme.ColSub;
            lblTarget.BackColor = UiTheme.BgColor;
            lblTarget.AutoSize = true;
            lblTarget.Location = new Point(30, 368);
            Controls.Add(lblTarget);

            masteryTargetBox = MakeInput(30, 392, 110);
            masteryTargetBox.TextAlign = HorizontalAlignment.Center;
            masteryTargetBox.Text = CharacterLevels.MasteryLevelDefault.ToString();
            Controls.Add(masteryTargetBox);

            FlatButton btnMastery = new FlatButton();
            btnMastery.Text = Loc.T("解锁专精等级", "Unlock mastery level");
            btnMastery.Accent = true;
            btnMastery.Location = new Point(152, 386);
            btnMastery.Size = new Size(150, 38);
            btnMastery.Click += delegate { UnlockMastery(); };
            Controls.Add(btnMastery);

            FlatButton btnRefresh = new FlatButton();
            btnRefresh.Text = Loc.T("刷新状态", "Refresh");
            btnRefresh.Location = new Point(316, 386);
            btnRefresh.Size = new Size(110, 38);
            btnRefresh.Click += delegate { RefreshState(); };
            Controls.Add(btnRefresh);

            stateLabel = new Label();
            stateLabel.AutoSize = false;
            stateLabel.BackColor = UiTheme.BgColor;
            stateLabel.ForeColor = UiTheme.ColSub;
            stateLabel.Font = UiTheme.Ui(9f);
            stateLabel.Location = new Point(30, 438);
            stateLabel.Size = new Size(800, 110);
            Controls.Add(stateLabel);

            Label lblHelp = new Label();
            lblHelp.AutoSize = false;
            lblHelp.BackColor = UiTheme.BgColor;
            lblHelp.ForeColor = UiTheme.ColDim;
            lblHelp.Font = UiTheme.Ui(8.8f);
            lblHelp.Location = new Point(30, 552);
            lblHelp.Size = new Size(800, 116);
            lblHelp.Text = Loc.T(
                "说明：\r\n"
                + "· 只修改下拉框中选中的那一个角色，其他角色不受影响。\r\n"
                + "· 解锁前请先退出 Chronicon，否则游戏退出时会用内存里的状态覆盖存档。\r\n"
                + "· 修改前会自动备份为 *.levelbak（只保留第一次的原始备份）。\r\n"
                + "· 只提升等级并补发点数，不会重置已分配的技能与专精。",
                "Notes:\r\n"
                + "· Only the character selected in the dropdown is modified; others are untouched.\r\n"
                + "· Exit Chronicon before unlocking, or the game may overwrite the save with in-memory state on exit.\r\n"
                + "· A backup is saved as *.levelbak before modification (only the first original backup is kept).\r\n"
                + "· Only levels are raised and points granted; allocated skills and masteries are not reset.");
            Controls.Add(lblHelp);

            RefreshState();
        }

        private static Label MakeLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = UiTheme.Ui(11f, FontStyle.Bold);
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
            l.Font = UiTheme.Ui(9f);
            l.ForeColor = UiTheme.ColSub;
            l.BackColor = UiTheme.BgColor;
            l.AutoSize = false;
            l.Location = new Point(x, y);
            l.Size = new Size(800, 22);
            return l;
        }

        private static TextBox MakeInput(int x, int y, int w)
        {
            TextBox t = new TextBox();
            t.BorderStyle = BorderStyle.FixedSingle;
            t.BackColor = UiTheme.InputColor;
            t.ForeColor = UiTheme.ColTxt;
            t.Font = UiTheme.Mono(10f);
            t.Location = new Point(x, y);
            t.Size = new Size(w, 26);
            return t;
        }

        // 重新读取角色列表并刷新下拉框，尽量保持原来选中的角色
        private void ReloadCharacters()
        {
            string keep = selectedPath;
            characterFiles.Clear();
            characterFiles.AddRange(SaveReader.ListCharacterFiles());
            rebuilding = true;
            characterCombo.Items.Clear();
            int sel = -1;
            for (int i = 0; i < characterFiles.Count; i++)
            {
                string p = characterFiles[i].Path;
                int h = CharacterLevels.GetHeroLevel(p);
                int m = CharacterLevels.GetMasteryLevel(p);
                characterCombo.Items.Add(string.Format(Loc.T("{0}（英雄 {1} / 专精 {2}）", "{0} (Hero {1} / Mastery {2})"), characterFiles[i].Name,
                    h < 0 ? Loc.T("未知", "Unknown") : h.ToString(), m < 0 ? Loc.T("未知", "Unknown") : m.ToString()));
                if (p == keep) sel = i;
            }
            if (sel < 0 && characterFiles.Count > 0) sel = 0;
            characterCombo.SelectedIndex = sel;
            rebuilding = false;
            selectedPath = sel >= 0 ? characterFiles[sel].Path : null;
        }

        private void OnCharacterChanged()
        {
            if (rebuilding) return;
            int i = characterCombo.SelectedIndex;
            selectedPath = (i >= 0 && i < characterFiles.Count) ? characterFiles[i].Path : null;
            RefreshState();
        }

        private void UnlockHero()
        {
            if (selectedPath == null)
            {
                stateLabel.ForeColor = UiTheme.ColAmber;
                stateLabel.Text = Loc.T("请先选择要解锁的角色。", "Please select a character to unlock first.");
                return;
            }
            Apply(CharacterLevels.UnlockHeroLevel(selectedPath));
        }

        private void UnlockMastery()
        {
            int target;
            if (!int.TryParse(masteryTargetBox.Text.Trim(), out target)
                || target < CharacterLevels.MasteryLevelMin
                || target > CharacterLevels.MasteryLevelMax)
            {
                stateLabel.ForeColor = UiTheme.ColAmber;
                stateLabel.Text = string.Format(Loc.T("目标专精等级需为 {0}~{1} 之间的整数。",
                    "Target mastery level must be an integer between {0} and {1}."),
                    CharacterLevels.MasteryLevelMin, CharacterLevels.MasteryLevelMax);
                return;
            }
            if (selectedPath == null)
            {
                stateLabel.ForeColor = UiTheme.ColAmber;
                stateLabel.Text = Loc.T("请先选择要解锁的角色。", "Please select a character to unlock first.");
                return;
            }
            Apply(CharacterLevels.UnlockMasteryLevel(selectedPath, target));
        }

        private void Apply(CharacterLevels.LevelResult r)
        {
            ReloadCharacters();
            stateLabel.ForeColor = r.Ok ? UiTheme.ColGreen : (r.NoChange ? UiTheme.ColSub : UiTheme.ColAmber);
            stateLabel.Text = r.Message + "\r\n" + Describe();
        }

        public void RefreshState()
        {
            ReloadCharacters();
            stateLabel.ForeColor = UiTheme.ColSub;
            stateLabel.Text = Describe();
        }

        private static string Describe()
        {
            StringBuilder sb = new StringBuilder();
            List<SaveReader.CharFileInfo> files = SaveReader.ListCharacterFiles();
            if (files.Count == 0)
            {
                sb.AppendLine(Loc.T("未找到角色存档（*.char）。", "No character saves (*.char) found."));
                return sb.ToString();
            }
            sb.Append(Loc.T("英雄等级：", "Hero levels: "));
            for (int i = 0; i < files.Count; i++)
            {
                int v = CharacterLevels.GetHeroLevel(files[i].Path);
                if (i > 0) sb.Append(Loc.T("　·　", "  ·  "));
                sb.Append(files[i].Name).Append(" ");
                sb.Append(v < 0 ? Loc.T("未知", "Unknown") : (v + " / " + CharacterLevels.HeroLevelMax + Loc.T(" 级", "")));
            }
            sb.AppendLine();
            sb.Append(Loc.T("专精等级：", "Mastery levels: "));
            for (int i = 0; i < files.Count; i++)
            {
                int v = CharacterLevels.GetMasteryLevel(files[i].Path);
                if (i > 0) sb.Append(Loc.T("　·　", "  ·  "));
                sb.Append(files[i].Name).Append(" ");
                sb.Append(v < 0 ? Loc.T("未知", "Unknown") : (v + Loc.T(" 级", "")));
            }
            return sb.ToString();
        }
    }
}

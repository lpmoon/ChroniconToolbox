// Chronicon 工具箱 —— 数据初始化交互流程（含对话框）
using System;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.Models;

namespace ChroniconToolbox.UI.Dialogs
{
    internal static class InitFlow
    {
        public static BuildResult RunInitialization(IWin32Window owner)
        {
            string dir = ToolSettings.GameDirectory;
            if (!ToolSettings.IsValidGameDirectory(dir))
            {
                string auto = ToolSettings.DetectGameDirectory();
                if (auto.Length > 0)
                {
                    ToolSettings.GameDirectory = auto;
                    ToolSettings.Save();
                    dir = auto;
                }
            }
            if (!ToolSettings.IsValidGameDirectory(dir))
            {
                DialogResult ans = MessageBox.Show(owner,
                    "尚未设置有效的游戏目录。\r\n是否现在选择 Chronicon 安装目录（含 Chronicon.exe 与 data.win）？",
                    "需要游戏目录", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (ans == DialogResult.Yes)
                {
                    using (FolderBrowserDialog fb = new FolderBrowserDialog())
                    {
                        fb.Description = "请选择 Chronicon 游戏安装目录";
                        if (fb.ShowDialog(owner) == DialogResult.OK) dir = fb.SelectedPath;
                    }
                }
                if (!ToolSettings.IsValidGameDirectory(dir))
                {
                    BuildResult bad = new BuildResult();
                    bad.Message = "未设置有效的游戏目录，已继续使用内置数据。";
                    return bad;
                }
                ToolSettings.GameDirectory = dir;
                ToolSettings.Save();
            }
            Cursor old = Cursor.Current;
            Cursor.Current = Cursors.WaitCursor;
            BuildResult res;
            try
            {
                res = GameData.BuildFromGameDirectory(dir, ToolSettings.LocaleName);
            }
            finally
            {
                Cursor.Current = old;
            }
            if (!res.Ok && !res.Message.StartsWith("未设置"))
            {
                MessageBox.Show(owner, res.Message, "初始化失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return res;
        }
    }
}

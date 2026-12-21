// Chronicon 工具箱 —— 主窗体与程序入口
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

using ChroniconToolbox.Data;
using ChroniconToolbox.UI;
using ChroniconToolbox.UI.Pages;

namespace ChroniconToolbox
{
    internal sealed class MainForm : Form
    {
        private const int SideW = 176;
        private const int ContentW = 864;
        private const int ContentH = 680;

        private Sidebar sidebar;
        private FogPage fogPage;
        private EquipmentPage equipPage;
        private LibraryPage libraryPage;
        private StashPage stashPage;
        private AutoPotionPage autoPotionPage;
        private SettingsPage settingsPage;

        private Timer pollingTimer;

        public MainForm()
        {
            ToolSettings.Load();
            if (!ToolSettings.IsValidGameDirectory(ToolSettings.GameDirectory))
            {
                string auto = ToolSettings.DetectGameDirectory();
                if (auto.Length > 0)
                {
                    ToolSettings.GameDirectory = auto;
                    ToolSettings.Save();
                }
            }
            // 图标缓存与物品数据一同属于初始化数据；旧版本只缓存过物品数据时补齐图标一次。
            if (GameData.HasInitializedData && !GameData.HasCachedIcons) GameData.EnsureCachedIcons();
            Text = "Chronicon 工具箱";
            ClientSize = new Size(SideW + ContentW, ContentH);
            BackColor = UiTheme.BgColor;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            DoubleBuffered = true;
            Font = new Font("Microsoft YaHei UI", 9f);

            sidebar = new Sidebar();
            sidebar.Location = new Point(0, 0);
            sidebar.Size = new Size(SideW, ContentH);
            sidebar.NavigationChanged += delegate { ShowSection(sidebar.SelectedIndex); };
            Controls.Add(sidebar);

            fogPage = new FogPage();
            fogPage.Location = new Point(SideW, 0);
            fogPage.Size = new Size(ContentW, ContentH);
            Controls.Add(fogPage);

            equipPage = new EquipmentPage();
            equipPage.Location = new Point(SideW, 0);
            equipPage.Size = new Size(ContentW, ContentH);
            equipPage.Visible = false;
            Controls.Add(equipPage);

            libraryPage = new LibraryPage();
            libraryPage.Location = new Point(SideW, 0);
            libraryPage.Size = new Size(ContentW, ContentH);
            libraryPage.Visible = false;
            Controls.Add(libraryPage);

            stashPage = new StashPage();
            stashPage.Location = new Point(SideW, 0);
            stashPage.Size = new Size(ContentW, ContentH);
            stashPage.Visible = false;
            Controls.Add(stashPage);

            autoPotionPage = new AutoPotionPage();
            autoPotionPage.Location = new Point(SideW, 0);
            autoPotionPage.Size = new Size(ContentW, ContentH);
            autoPotionPage.Visible = false;
            Controls.Add(autoPotionPage);

            settingsPage = new SettingsPage();
            settingsPage.Location = new Point(SideW, 0);
            settingsPage.Size = new Size(ContentW, ContentH);
            settingsPage.Visible = false;
            settingsPage.DataChanged += delegate
            {
                equipPage.ResumeData();
                equipPage.Reload(true);
                libraryPage.ReloadData();
            };
            settingsPage.DataCleared += delegate
            {
                equipPage.ClearData();
                libraryPage.ReloadData();
            };
            Controls.Add(settingsPage);

            ShowSection(0);

            pollingTimer = new Timer();
            pollingTimer.Interval = 450;
            pollingTimer.Tick += delegate { fogPage.Poll(); };
        }

        private void ShowSection(int index)
        {
            fogPage.Visible = (index == 0);
            equipPage.Visible = (index == 1);
            libraryPage.Visible = (index == 2);
            stashPage.Visible = (index == 3);
            autoPotionPage.Visible = (index == 4);
            settingsPage.Visible = (index == 5);
            if (index == 1)
            {
                equipPage.Reload(false);
                equipPage.StartAutoReload();
            }
            else
            {
                equipPage.StopAutoReload();
            }
            if (index == 2)
            {
                libraryPage.EnsureLoaded();
            }
            if (index == 3)
            {
                stashPage.RefreshState();
            }
            if (index == 4)
            {
                autoPotionPage.RefreshState();
            }
            if (index == 5)
            {
                settingsPage.RefreshState();
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            pollingTimer.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            pollingTimer.Stop();
            equipPage.StopAutoReload();
            fogPage.Shutdown();
            autoPotionPage.Shutdown();
            base.OnFormClosing(e);
        }

        private static void LogError(object ex)
        {
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + ex + "\r\n\r\n");
            }
            catch { }
        }

        [STAThread]
        private static void Main()
        {
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs ue)
            {
                LogError(ue.ExceptionObject);
            };
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs te)
            {
                LogError(te.Exception);
            };
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}

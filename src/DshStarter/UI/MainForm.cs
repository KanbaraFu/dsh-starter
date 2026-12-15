using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using DshStarter.Core;
using DshStarter.UI.Views;

namespace DshStarter.UI
{
    public sealed class MainForm : Form
    {
        private static readonly Dictionary<string, string> PageTitles = new Dictionary<string, string>
        {
            { "overview", "概览" },
            { "web", "Web 服务" },
            { "tasks", "运行任务" },
            { "plugins", "插件管理" },
            { "environment", "安装与环境" },
            { "tools", "数据与命令行" }
        };

        private readonly LauncherContext _context;
        private readonly Dictionary<string, PageView> _views = new Dictionary<string, PageView>();
        private readonly Dictionary<string, NavButton> _navButtons = new Dictionary<string, NavButton>();
        private Panel _host;
        private Label _pageTitle;
        private RButton _workDirButton;
        private Label _nodeMissingHint;
        private readonly ToolTip _toolTip = new ToolTip();

        private string _activeKey;
        private bool _closingConfirmed;

        public MainForm(LauncherContext context)
        {
            _context = context;
            Text = LauncherOptions.AppName + " - " + LauncherOptions.AppTitle;
            Font = Theme.Font(9f);
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1240, 800);
            MinimumSize = new Size(1060, 740);
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            DoubleBuffered = true;

            BuildViews();
            BuildLayout();

            _context.EnvironmentChanged += OnEnvironmentChanged;
            UpdateWorkDirButton();
            UpdateNodeHint();
            ShowPage("overview");
        }

        private void BuildViews()
        {
            _views["overview"] = new OverviewView(_context, NavigateTo);
            _views["web"] = new WebView(_context);
            _views["tasks"] = new TasksView(_context);
            _views["plugins"] = new PluginsView(_context);
            _views["environment"] = new EnvironmentView(_context);
            _views["tools"] = new ToolsView(_context);
        }

        private void BuildLayout()
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Theme.Background,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 212f));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.Controls.Add(BuildSidebar(), 0, 0);

            TableLayoutPanel main = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Theme.Background,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 72f));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            main.Controls.Add(BuildHeader(), 0, 0);

            _host = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Background,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            foreach (KeyValuePair<string, PageView> pair in _views)
            {
                PageView view = pair.Value;
                view.Visible = false;
                _host.Controls.Add(view);
            }
            main.Controls.Add(_host, 0, 1);
            root.Controls.Add(main, 1, 0);
            Controls.Add(root);
        }

        private Control BuildSidebar()
        {
            Panel sidebar = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Sidebar,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            BrandMark mark = new BrandMark { Location = new Point(18, 20) };
            sidebar.Controls.Add(mark);
            Label brand = new Label
            {
                Text = "DshStarter",
                Font = Theme.Font(12.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Theme.Sidebar,
                AutoSize = true,
                Location = new Point(66, 18),
                UseMnemonic = false
            };
            sidebar.Controls.Add(brand);
            Label caption = new Label
            {
                Text = "DeepSeek Harness",
                Font = Theme.Font(8f),
                ForeColor = Color.FromArgb(148, 163, 184),
                BackColor = Theme.Sidebar,
                AutoSize = true,
                Location = new Point(67, 42),
                UseMnemonic = false
            };
            sidebar.Controls.Add(caption);

            FlowLayoutPanel nav = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Theme.Sidebar,
                Location = new Point(12, 88),
                Width = 188,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            string[] keys = { "overview", "web", "tasks", "plugins", "environment", "tools" };
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                NavButton button = new NavButton(PageTitles[key]);
                button.Width = 188;
                button.Margin = new Padding(0, 0, 0, 4);
                button.Click += delegate { NavigateTo(key); };
                nav.Controls.Add(button);
                _navButtons[key] = button;
            }
            sidebar.Controls.Add(nav);

            RButton settings = Ui.Button("设置", ButtonKind.Sidebar, 188, Theme.Sidebar, 38);
            settings.TextAlign = ContentAlignment.MiddleLeft;
            settings.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            settings.Location = new Point(12, 0);
            settings.Click += OnSettingsClick;
            sidebar.Controls.Add(settings);

            _nodeMissingHint = new Label
            {
                Text = "未检测到 Node.js\r\n若已安装，请在“设置”中\r\n配置 Node.js 路径。",
                Font = Theme.Font(8.5f),
                ForeColor = Color.FromArgb(253, 230, 138),
                BackColor = Color.FromArgb(30, 41, 59),
                AutoSize = false,
                Width = 188,
                Height = 88,
                Padding = new Padding(8, 5, 8, 5),
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                Anchor = AnchorStyles.Left | AnchorStyles.Bottom,
                Location = new Point(12, 0),
                Visible = false
            };
            sidebar.Controls.Add(_nodeMissingHint);

            sidebar.Resize += delegate
            {
                int settingsTop = sidebar.ClientSize.Height - 84;
                settings.Location = new Point(12, settingsTop);
                _nodeMissingHint.Location = new Point(12, Math.Max(88, settingsTop - _nodeMissingHint.Height - 8));
            };

            Label version = new Label
            {
                Text = "v" + LauncherOptions.AppVersion + "  ·  profile: " + LauncherOptions.Profile,
                Font = Theme.Font(8f),
                ForeColor = Color.FromArgb(100, 116, 139),
                BackColor = Theme.Sidebar,
                AutoSize = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Bottom,
                Location = new Point(18, 0),
                UseMnemonic = false
            };
            sidebar.Controls.Add(version);
            sidebar.Resize += delegate
            {
                version.Location = new Point(18, sidebar.ClientSize.Height - 36);
            };

            return sidebar;
        }

        private Control BuildHeader()
        {
            Panel header = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            header.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.Border))
                {
                    e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
                }
            };

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.White,
                Padding = new Padding(24, 8, 24, 8),
                Margin = new Padding(0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _pageTitle = new Label
            {
                Text = "概览",
                Font = Theme.Font(16f, FontStyle.Bold),
                ForeColor = Theme.Text,
                BackColor = Color.White,
                AutoSize = false,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0),
                UseMnemonic = false
            };
            layout.Controls.Add(_pageTitle, 0, 0);

            TableLayoutPanel right = new TableLayoutPanel
            {
                ColumnCount = 1,
                RowCount = 2,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.White,
                Margin = new Padding(16, 0, 0, 0),
                Padding = new Padding(0),
                Anchor = AnchorStyles.Right
            };
            right.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label dirCaption = new Label
            {
                Text = "当前工作目录",
                Font = Theme.Font(8f),
                ForeColor = Theme.Muted,
                BackColor = Color.White,
                AutoSize = false,
                Dock = DockStyle.Fill,
                Height = 16,
                TextAlign = ContentAlignment.MiddleRight,
                Margin = new Padding(0, 0, 0, 1),
                UseMnemonic = false
            };
            right.Controls.Add(dirCaption, 0, 0);

            _workDirButton = Ui.Button(" ", ButtonKind.Secondary, 500, Color.White, 28);
            _workDirButton.TextAlign = ContentAlignment.MiddleLeft;
            _workDirButton.Click += OnChooseWorkDirClick;
            right.Controls.Add(_workDirButton, 0, 1);
            layout.Controls.Add(right, 1, 0);

            header.Controls.Add(layout);
            return header;
        }

        public void NavigateTo(string key)
        {
            ShowPage(key);
        }

        private void ShowPage(string key)
        {
            PageView view;
            if (!_views.TryGetValue(key, out view)) return;
            foreach (KeyValuePair<string, PageView> pair in _views)
            {
                pair.Value.Visible = string.Equals(pair.Key, key, StringComparison.Ordinal);
            }
            view.BringToFront();
            _activeKey = key;
            foreach (KeyValuePair<string, NavButton> pair in _navButtons)
            {
                pair.Value.Active = string.Equals(pair.Key, key, StringComparison.Ordinal);
            }
            string title;
            if (PageTitles.TryGetValue(key, out title)) _pageTitle.Text = title;
            view.OnActivated();
        }

        private void RefreshActiveView()
        {
            if (_activeKey == null) return;
            PageView view;
            if (_views.TryGetValue(_activeKey, out view)) view.RefreshState();
        }

        private void UpdateWorkDirButton()
        {
            _workDirButton.Text = _context.WorkDir;
            _toolTip.SetToolTip(_workDirButton, "当前工作目录（点击更改）\r\n" + _context.WorkDir);
        }

        private void UpdateNodeHint()
        {
            if (_nodeMissingHint == null) return;
            _nodeMissingHint.Visible = _context.Node == null || !_context.Node.Found;
        }

        private void RefreshChrome()
        {
            UpdateWorkDirButton();
            UpdateNodeHint();
            RefreshActiveView();
        }

        private void OnChooseWorkDirClick(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择 dsh 的启动工作目录";
                dialog.ShowNewFolderButton = true;
                if (System.IO.Directory.Exists(_context.WorkDir)) dialog.SelectedPath = _context.WorkDir;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string error = _context.SetWorkDir(dialog.SelectedPath);
                UpdateWorkDirButton();
                RefreshActiveView();
                if (!string.IsNullOrEmpty(error))
                {
                    MessageBox.Show(this, error, LauncherOptions.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnSettingsClick(object sender, EventArgs e)
        {
            AppSettings updated = SettingsDialog.Show(this, _context.Settings, _context.SettingsError);
            if (updated == null) return;
            string error = _context.UpdateSettings(updated);
            UpdateWorkDirButton();
            RefreshActiveView();
            if (!string.IsNullOrEmpty(error))
            {
                MessageBox.Show(this, error, LauncherOptions.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnEnvironmentChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try
                {
                    if (IsHandleCreated) BeginInvoke(new Action(RefreshChrome));
                }
                catch (InvalidOperationException)
                {
                    // 句柄已销毁或尚未创建，忽略。
                }
                return;
            }
            RefreshChrome();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_closingConfirmed)
            {
                base.OnFormClosing(e);
                return;
            }

            bool webActive = _context.Web.HasActiveServices;
            int activeCount = ProcessRunner.ActiveCount;
            int webProcesses = _context.Web.ActiveProcessCount;
            bool otherActive = activeCount > webProcesses;

            if (webActive || activeCount > 0)
            {
                List<string> messages = new List<string>();
                if (webActive)
                {
                    int serviceCount = _context.Web.ActiveServiceCount;
                    messages.Add(serviceCount > 1
                        ? "Web 服务仍在运行（共 " + serviceCount + " 个），退出将停止由本程序启动的服务。"
                        : "Web 服务仍在运行，退出将停止由本程序启动的服务。");
                }
                if (otherActive) messages.Add("仍有命令或任务正在运行，退出将终止它们。");
                messages.Add("确定要退出 " + LauncherOptions.AppName + " 吗？");
                DialogResult result = MessageBox.Show(
                    this,
                    string.Join("\r\n\r\n", messages.ToArray()),
                    LauncherOptions.AppName,
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);
                if (result != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }

                e.Cancel = true;
                _closingConfirmed = true;
                CleanupAndCloseAsync();
                return;
            }

            _closingConfirmed = true;
            base.OnFormClosing(e);
        }

        private async void CleanupAndCloseAsync()
        {
            Enabled = false;
            try
            {
                if (_context.Web.HasActiveServices)
                {
                    await _context.Web.StopAllManagedAsync();
                }
                ProcessRunner.KillAllActive();
                await Task.Delay(250);
            }
            catch
            {
            }
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _context.EnvironmentChanged -= OnEnvironmentChanged;
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

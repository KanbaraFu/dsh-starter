using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using DshStarter.Core;

namespace DshStarter.UI.Views
{
    public sealed class ToolsView : PageView
    {
        private readonly ComboBox _dirCombo;
        private readonly RButton _browseDir;
        private readonly TextBox _commandInput;
        private readonly RButton _runButton;
        private readonly RButton _cancelButton;
        private readonly RButton _openCmdButton;
        private readonly RButton _clearLogButton;
        private readonly LogBox _log;

        private CancellationTokenSource _cts;
        private bool _running;
        private string _customDir;

        public ToolsView(LauncherContext context) : base(context)
        {
            _dirCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Theme.Font(9f),
                BackColor = Color.White,
                ForeColor = Theme.Text,
                Dock = DockStyle.Fill,
                DropDownWidth = 760,
                Margin = new Padding(0, 2, 8, 0),
                IntegralHeight = false,
                MaxDropDownItems = 10
            };
            _browseDir = Ui.Button("浏览...", ButtonKind.Secondary, 78);
            _browseDir.Click += OnBrowseDirectoryClick;

            _commandInput = new TextBox
            {
                Font = Theme.Font(9.5f),
                BackColor = Color.White,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 3, 8, 3)
            };
            _commandInput.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    OnRunClick(sender, EventArgs.Empty);
                }
            };

            _runButton = Ui.Button("运行", ButtonKind.Primary, 76);
            _runButton.Click += OnRunClick;
            _cancelButton = Ui.Button("取消", ButtonKind.Secondary, 72);
            _cancelButton.Enabled = false;
            _cancelButton.Click += delegate
            {
                if (_cts != null && _running)
                {
                    _log.AppendInfo("正在取消命令...");
                    try { _cts.Cancel(); } catch { }
                    _cancelButton.Enabled = false;
                }
            };
            _openCmdButton = Ui.Button("打开交互式 CMD", ButtonKind.Secondary, 132);
            _openCmdButton.Click += OnOpenCmdClick;
            _clearLogButton = Ui.Button("清空日志", ButtonKind.Quiet, 86);
            _clearLogButton.Click += delegate { _log.Clear(); };
            _log = new LogBox();

            BuildLayout();
            RefreshDirectories();
        }

        private void BuildLayout()
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Theme.Background,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.Controls.Add(BuildDirectoriesCard(), 0, 0);
            root.Controls.Add(BuildCommandCard(), 0, 1);
            root.Controls.Add(BuildLogCard(), 0, 2);
            Controls.Add(root);
        }

        private Control BuildDirectoriesCard()
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Height = 124,
                Padding = new Padding(16, 12, 16, 10),
                Margin = new Padding(0, 0, 0, 12)
            };
            TableLayoutPanel content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label title = Ui.Title("配置与数据目录");
            content.Controls.Add(title, 0, 0);
            Label subtitle = Ui.CardMuted("打开 dsh 数据目录、profile 目录、会话、工作目录、日志，或编辑 Web profile 的用户配置。");
            subtitle.Margin = new Padding(0, 2, 0, 4);
            content.Controls.Add(subtitle, 0, 1);

            FlowLayoutPanel buttons = Ui.Row();
            buttons.Dock = DockStyle.Fill;
            buttons.Margin = new Padding(0, 2, 0, 0);
            RButton openHome = Ui.Button("打开 DSH_HOME", ButtonKind.Secondary, 112);
            openHome.Click += delegate { OpenDirectory(Context.Options.DshHome, "dsh 数据目录"); };
            RButton openProfile = Ui.Button("打开 profile 目录", ButtonKind.Secondary, 118);
            openProfile.Click += delegate { OpenDirectory(Context.Options.ProfileDir, "Web profile 目录"); };
            RButton openSessions = Ui.Button("打开 sessions", ButtonKind.Secondary, 106);
            openSessions.Click += delegate { OpenDirectory(Context.Options.SessionsDir, "会话记录目录"); };
            RButton openWork = Ui.Button("打开工作目录", ButtonKind.Secondary, 106);
            openWork.Click += delegate { OpenDirectory(Context.WorkDir, "当前工作目录"); };
            RButton openLogs = Ui.Button("打开日志目录", ButtonKind.Secondary, 106);
            openLogs.Click += delegate { OpenDirectory(Context.Options.LogsDir, "启动器日志目录"); };
            RButton editConfig = Ui.Button("编辑 cordis.patch.yml", ButtonKind.Secondary, 142);
            editConfig.Click += delegate { EditProfileConfig(); };
            buttons.Controls.Add(openHome);
            buttons.Controls.Add(openProfile);
            buttons.Controls.Add(openSessions);
            buttons.Controls.Add(openWork);
            buttons.Controls.Add(openLogs);
            buttons.Controls.Add(editConfig);
            content.Controls.Add(buttons, 0, 2);
            card.Controls.Add(content);
            return card;
        }

        private Control BuildCommandCard()
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Height = 194,
                Padding = new Padding(16, 12, 16, 10),
                Margin = new Padding(0, 0, 0, 12)
            };
            TableLayoutPanel content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 5; i++) content.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label title = Ui.Title("命令行与快速命令");
            content.Controls.Add(title, 0, 0);
            Label subtitle = Ui.CardMuted("选择目录后打开独立的 CMD 窗口，或直接输入命令执行；快速命令与交互式 CMD 都可使用 node、npm、dsh 等命令。");
            subtitle.Margin = new Padding(0, 2, 0, 4);
            content.Controls.Add(subtitle, 0, 1);

            TableLayoutPanel dirRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.White,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 2, 0, 2),
                Padding = new Padding(0)
            };
            dirRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            dirRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            dirRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Label dirLabel = Ui.CardMuted("执行目录");
            dirLabel.Margin = new Padding(0, 7, 10, 0);
            dirRow.Controls.Add(dirLabel, 0, 0);
            dirRow.Controls.Add(_dirCombo, 1, 0);
            dirRow.Controls.Add(_browseDir, 2, 0);
            content.Controls.Add(dirRow, 0, 2);

            TableLayoutPanel commandRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Color.White,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 4, 0, 2),
                Padding = new Padding(0)
            };
            commandRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            commandRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            commandRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            commandRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Label cmdLabel = Ui.CardMuted("命令");
            cmdLabel.Margin = new Padding(0, 7, 22, 0);
            commandRow.Controls.Add(cmdLabel, 0, 0);
            commandRow.Controls.Add(_commandInput, 1, 0);
            commandRow.Controls.Add(_runButton, 2, 0);
            commandRow.Controls.Add(_cancelButton, 3, 0);
            content.Controls.Add(commandRow, 0, 3);

            FlowLayoutPanel actionRow = Ui.Row();
            actionRow.Dock = DockStyle.Fill;
            actionRow.Margin = new Padding(0, 4, 0, 0);
            Label cmdHint = Ui.CardMuted("交互式 CMD 在所选目录中打开，输入 exit 可关闭该窗口。");
            cmdHint.Margin = new Padding(8, 8, 0, 0);
            actionRow.Controls.Add(_openCmdButton);
            actionRow.Controls.Add(_clearLogButton);
            actionRow.Controls.Add(cmdHint);
            content.Controls.Add(actionRow, 0, 4);
            card.Controls.Add(content);
            return card;
        }

        private Control BuildLogCard()
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14, 10, 14, 12),
                Margin = new Padding(0)
            };
            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            Label title = Ui.Title("命令输出");
            title.Margin = new Padding(0, 0, 0, 6);
            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(Ui.LogHost(_log), 0, 1);
            card.Controls.Add(layout);
            return card;
        }

        public override void RefreshState()
        {
            RefreshDirectories();
            UpdateButtons();
        }

        private void RefreshDirectories()
        {
            int previous = _dirCombo.SelectedIndex;
            _dirCombo.BeginUpdate();
            try
            {
                _dirCombo.Items.Clear();
                _dirCombo.Items.Add("DSH 数据目录 — " + Context.Options.DshHome);
                _dirCombo.Items.Add("Web profile 目录 — " + Context.Options.ProfileDir);
                _dirCombo.Items.Add("会话记录目录 — " + Context.Options.SessionsDir);
                _dirCombo.Items.Add("当前工作目录 — " + Context.WorkDir);
                _dirCombo.Items.Add("启动器日志目录 — " + Context.Options.LogsDir);
                _dirCombo.Items.Add("程序所在目录 — " + Context.Options.AppDirectory);
                _dirCombo.Items.Add(string.IsNullOrEmpty(_customDir)
                    ? "自定义目录（点击“浏览”选择）"
                    : "自定义目录 — " + _customDir);
            }
            finally
            {
                _dirCombo.EndUpdate();
            }
            if (previous < 0 || previous >= _dirCombo.Items.Count)
            {
                _dirCombo.SelectedIndex = 3;
            }
            else
            {
                _dirCombo.SelectedIndex = previous;
            }
        }

        private string SelectedDirectory()
        {
            switch (_dirCombo.SelectedIndex)
            {
                case 0: return Context.Options.DshHome;
                case 1: return Context.Options.ProfileDir;
                case 2: return Context.Options.SessionsDir;
                case 3: return Context.WorkDir;
                case 4: return Context.Options.LogsDir;
                case 5: return Context.Options.AppDirectory;
                case 6: return _customDir;
                default: return null;
            }
        }

        private void UpdateButtons()
        {
            _runButton.Enabled = !_running;
            _commandInput.Enabled = !_running;
            _browseDir.Enabled = !_running;
            _dirCombo.Enabled = !_running;
            _openCmdButton.Enabled = !_running;
            _cancelButton.Enabled = _running && _cts != null && !_cts.IsCancellationRequested;
        }

        private void OnBrowseDirectoryClick(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择命令行执行目录";
                dialog.ShowNewFolderButton = true;
                string current = SelectedDirectory();
                if (!string.IsNullOrEmpty(current) && Directory.Exists(current)) dialog.SelectedPath = current;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                _customDir = dialog.SelectedPath;
                RefreshDirectories();
                _dirCombo.SelectedIndex = 6;
            }
        }

        private void OpenDirectory(string path, string label)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            {
                ShowInfo(label + "尚不存在：\r\n" + (path ?? string.Empty) + "\r\n\r\n可先启动一次 Web 界面或对应功能，让 dsh 创建该目录。");
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowError("无法打开目录：" + ex.Message);
            }
        }

        private void EditProfileConfig()
        {
            string path = Context.Options.ProfileConfigFile;
            if (!File.Exists(path))
            {
                ShowInfo("配置文件尚未生成，请先启动一次 Web 界面。\r\n\r\n预期路径：\r\n" + path);
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "notepad.exe",
                    Arguments = "\"" + path + "\"",
                    UseShellExecute = false
                });
            }
            catch (Exception ex)
            {
                ShowError("无法用记事本打开配置文件：" + ex.Message);
            }
        }

        private void OnOpenCmdClick(object sender, EventArgs e)
        {
            string directory = SelectedDirectory();
            if (string.IsNullOrWhiteSpace(directory))
            {
                ShowError("请先选择一个目录，或通过“浏览”指定自定义目录。");
                return;
            }
            if (!Directory.Exists(directory))
            {
                ShowError("目录不存在：" + directory);
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/K",
                    WorkingDirectory = directory,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                ShowError("无法打开命令行窗口：" + ex.Message);
            }
        }

        private async void OnRunClick(object sender, EventArgs e)
        {
            if (_running) return;
            string command = _commandInput.Text == null ? string.Empty : _commandInput.Text.Trim();
            if (command.Length == 0)
            {
                ShowError("请输入要执行的命令。");
                return;
            }
            string directory = SelectedDirectory();
            if (string.IsNullOrWhiteSpace(directory))
            {
                ShowError("请先选择一个目录，或通过“浏览”指定自定义目录。");
                return;
            }

            LaunchSpec spec;
            try
            {
                spec = Context.CreateShellLaunch(command, directory);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
                return;
            }

            CancellationTokenSource cts = new CancellationTokenSource();
            _cts = cts;
            _running = true;
            UpdateButtons();
            _log.AppendInfo("在目录 " + directory + " 中执行命令");
            _log.AppendMuted("> " + command);

            try
            {
                int exitCode = await ProcessRunner.RunAsync(
                    spec,
                    delegate(string line) { Post(delegate { _log.AppendOutput(line); }); },
                    delegate(string line) { Post(delegate { _log.AppendError(line); }); },
                    cts.Token);
                bool canceled = cts.IsCancellationRequested;
                if (canceled) _log.AppendInfo("命令已取消（退出码 " + exitCode + "）。");
                else if (exitCode == 0) _log.AppendSuccess("命令执行完成，退出码 0。");
                else _log.AppendError("命令执行结束，返回码 " + exitCode + "。");
            }
            catch (Exception ex)
            {
                _log.AppendError("无法执行命令：" + ex.Message);
            }
            finally
            {
                _running = false;
                _cts = null;
                UpdateButtons();
                cts.Dispose();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _cts != null)
            {
                try { _cts.Cancel(); } catch { }
            }
            base.Dispose(disposing);
        }
    }
}

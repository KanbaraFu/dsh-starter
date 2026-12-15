using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DshStarter.Core;

namespace DshStarter.UI.Views
{
    public sealed class TasksView : PageView
    {
        private readonly TextBox _taskInput;
        private readonly Label _workDirLabel;
        private readonly RButton _runButton;
        private readonly RButton _cancelButton;
        private readonly RButton _clearButton;
        private readonly LogBox _log;

        private CancellationTokenSource _cts;
        private bool _running;

        public TasksView(LauncherContext context) : base(context)
        {
            _taskInput = new TextBox
            {
                Multiline = true,
                AcceptsReturn = true,
                ScrollBars = ScrollBars.Vertical,
                Font = Theme.Font(10f),
                BackColor = Color.White,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 0, 8)
            };
            _workDirLabel = new Label
            {
                Font = Theme.Font(8.5f),
                ForeColor = Theme.Muted,
                BackColor = Color.White,
                AutoSize = false,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                Height = 20,
                UseMnemonic = false
            };

            _runButton = Ui.Button("运行任务", ButtonKind.Primary, 104);
            _runButton.Click += OnRunClick;
            _cancelButton = Ui.Button("取消", ButtonKind.Secondary, 80);
            _cancelButton.Enabled = false;
            _cancelButton.Click += OnCancelClick;
            _clearButton = Ui.Button("清空日志", ButtonKind.Quiet, 88);
            _clearButton.Click += delegate { _log.Clear(); };
            _log = new LogBox();

            BuildLayout();
        }

        private void BuildLayout()
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Theme.Background,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            CardPanel inputCard = new CardPanel
            {
                Dock = DockStyle.Fill,
                Height = 264,
                Padding = new Padding(16, 14, 16, 12),
                Margin = new Padding(0, 0, 0, 12)
            };
            TableLayoutPanel form = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            form.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            form.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            form.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            form.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            form.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            FlowLayoutPanel header = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                BackColor = Color.White,
                Margin = new Padding(0, 0, 0, 4),
                Padding = new Padding(0)
            };
            header.Controls.Add(Ui.Title("运行任务（headless）"));
            Label desc = Ui.CardMuted("无界面执行一次任务并输出结果；任务内容会作为一个完整参数交给 dsh，不经过 shell 拆分。");
            desc.Margin = new Padding(0, 2, 0, 0);
            header.Controls.Add(desc);
            form.Controls.Add(header, 0, 0);

            Label inputLabel = Ui.CardMuted("任务内容");
            inputLabel.Margin = new Padding(0, 4, 0, 0);
            form.Controls.Add(inputLabel, 0, 1);
            form.Controls.Add(_taskInput, 0, 2);

            FlowLayoutPanel buttons = Ui.Row();
            buttons.Dock = DockStyle.Fill;
            buttons.Margin = new Padding(0, 0, 0, 2);
            buttons.Controls.Add(_runButton);
            buttons.Controls.Add(_cancelButton);
            buttons.Controls.Add(_clearButton);
            form.Controls.Add(buttons, 0, 3);
            form.Controls.Add(_workDirLabel, 0, 4);

            inputCard.Controls.Add(form);
            root.Controls.Add(inputCard, 0, 0);

            CardPanel logCard = new CardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14, 12, 14, 12),
                Margin = new Padding(0)
            };
            TableLayoutPanel logLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            logLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            logLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            logLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            Label logTitle = Ui.Title("任务输出");
            logTitle.Margin = new Padding(0, 0, 0, 8);
            logLayout.Controls.Add(logTitle, 0, 0);
            logLayout.Controls.Add(Ui.LogHost(_log), 0, 1);
            logCard.Controls.Add(logLayout);
            root.Controls.Add(logCard, 0, 1);

            Controls.Add(root);
        }

        public override void RefreshState()
        {
            _workDirLabel.Text = "工作目录：" + Context.WorkDir;
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            _runButton.Enabled = !_running;
            _cancelButton.Enabled = _running && _cts != null && !_cts.IsCancellationRequested;
            _taskInput.Enabled = !_running;
        }

        private async void OnRunClick(object sender, EventArgs e)
        {
            if (_running) return;
            string task = _taskInput.Text == null ? string.Empty : _taskInput.Text.Trim();
            if (task.Length == 0)
            {
                ShowError("请输入要交给 Harness 的任务内容。");
                return;
            }

            LaunchSpec spec;
            try
            {
                spec = Context.CreateDshLaunch(new[] { "headless", task });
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

            _log.AppendInfo("开始执行 headless 任务");
            _log.AppendMuted("工作目录：" + Context.WorkDir);
            _log.AppendMuted("命令：" + spec.GetDisplayText());

            try
            {
                int exitCode = await ProcessRunner.RunAsync(
                    spec,
                    delegate(string line) { Post(delegate { _log.AppendOutput(line); }); },
                    delegate(string line) { Post(delegate { _log.AppendError(line); }); },
                    cts.Token);

                bool canceled = cts.IsCancellationRequested;
                _running = false;
                _cts = null;
                if (canceled)
                {
                    _log.AppendInfo("任务已取消（退出码 " + exitCode + "）。");
                }
                else if (exitCode == 0)
                {
                    _log.AppendSuccess("任务执行完成，退出码 0。");
                }
                else
                {
                    _log.AppendError("任务执行结束，返回码 " + exitCode + "。");
                }
                UpdateButtons();
                cts.Dispose();
            }
            catch (Exception ex)
            {
                if (ReferenceEquals(_cts, cts))
                {
                    _running = false;
                    _cts = null;
                }
                _log.AppendError("无法执行任务：" + ex.Message);
                UpdateButtons();
                cts.Dispose();
            }
        }

        private void OnCancelClick(object sender, EventArgs e)
        {
            if (_cts == null || !_running) return;
            _log.AppendInfo("正在取消任务...");
            try { _cts.Cancel(); } catch { }
            UpdateButtons();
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

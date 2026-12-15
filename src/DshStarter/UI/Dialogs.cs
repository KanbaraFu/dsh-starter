using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using DshStarter.Core;

namespace DshStarter.UI
{
    public sealed class PromptDialog : Form
    {
        private readonly TextBox _input;

        public string InputValue
        {
            get { return (_input.Text ?? string.Empty).Trim(); }
        }

        public PromptDialog(string title, string prompt, string initial, bool multiline)
        {
            Text = title;
            Font = Theme.Font(9f);
            BackColor = Color.White;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(520, multiline ? 300 : 200);
            Padding = new Padding(20);

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                BackColor = Color.White,
                Padding = new Padding(0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label titleLabel = new Label
            {
                Text = title,
                Font = Theme.Font(11.5f, FontStyle.Bold),
                ForeColor = Theme.Text,
                BackColor = Color.White,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 8)
            };
            layout.Controls.Add(titleLabel, 0, 0);

            Label promptLabel = new Label
            {
                Text = prompt,
                Font = Theme.Font(9f),
                ForeColor = Theme.Muted,
                BackColor = Color.White,
                AutoSize = true,
                MaximumSize = new Size(470, 0),
                Margin = new Padding(0, 0, 0, 10)
            };
            layout.Controls.Add(promptLabel, 0, 1);

            _input = new TextBox
            {
                Text = initial ?? string.Empty,
                Font = Theme.Font(10f),
                Dock = DockStyle.Fill,
                Multiline = multiline,
                ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None,
                Margin = new Padding(0, 0, 0, 6)
            };
            layout.Controls.Add(_input, 0, 2);

            FlowLayoutPanel buttons = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                Dock = DockStyle.Fill,
                AutoSize = true,
                BackColor = Color.White,
                Margin = new Padding(0, 8, 0, 0),
                Padding = new Padding(0)
            };
            RButton cancel = Ui.Button("取消", ButtonKind.Secondary, 88);
            cancel.DialogResult = DialogResult.Cancel;
            RButton ok = Ui.Button("确定", ButtonKind.Primary, 88);
            ok.DialogResult = DialogResult.OK;
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            layout.Controls.Add(buttons, 0, 3);

            Controls.Add(layout);
            AcceptButton = ok;
            CancelButton = cancel;
            Shown += delegate { _input.Focus(); _input.SelectAll(); };
        }

        public static string Show(IWin32Window owner, string title, string prompt, string initial, bool multiline)
        {
            using (PromptDialog dialog = new PromptDialog(title, prompt, initial, multiline))
            {
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.InputValue : null;
            }
        }
    }

    public sealed class TextViewerDialog : Form
    {
        private readonly string _text;

        public TextViewerDialog(string title, string text)
        {
            _text = text ?? string.Empty;
            Text = title;
            Font = Theme.Font(9f);
            BackColor = Theme.Background;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            ClientSize = new Size(920, 640);
            MinimumSize = new Size(720, 460);
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Padding = new Padding(16);

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                BackColor = Theme.Background,
                Padding = new Padding(0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            LogBox log = new LogBox();
            log.AppendOutput(_text);
            log.ScrollToHome();
            Panel host = Ui.LogHost(log);
            host.Margin = new Padding(0, 0, 0, 12);
            layout.Controls.Add(host, 0, 0);

            FlowLayoutPanel buttons = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                Dock = DockStyle.Fill,
                AutoSize = true,
                BackColor = Theme.Background,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            RButton close = Ui.Button("关闭", ButtonKind.Secondary, 88, Theme.Background);
            close.DialogResult = DialogResult.Cancel;
            RButton copy = Ui.Button("复制全部", ButtonKind.Primary, 104, Theme.Background);
            copy.Click += delegate
            {
                try
                {
                    Clipboard.SetText(_text);
                    copy.Text = "已复制";
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "复制失败: " + ex.Message, LauncherOptions.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            buttons.Controls.Add(close);
            buttons.Controls.Add(copy);
            layout.Controls.Add(buttons, 0, 1);

            Controls.Add(layout);
            CancelButton = close;
        }

        public static void ShowText(IWin32Window owner, string title, string text)
        {
            using (TextViewerDialog dialog = new TextViewerDialog(title, text))
            {
                dialog.ShowDialog(owner);
            }
        }
    }

    public sealed class SettingsDialog : Form
    {
        private readonly AppSettings _original;
        private readonly TextBox _dshPath;
        private readonly TextBox _nodePath;
        private readonly CheckBox _autoOpen;

        public AppSettings ResultSettings { get; private set; }

        public SettingsDialog(AppSettings current, string loadError)
        {
            _original = current ?? new AppSettings();
            Text = "设置";
            Font = Theme.Font(9f);
            BackColor = Color.White;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(640, 390);
            Padding = new Padding(22);

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                BackColor = Color.White,
                Padding = new Padding(0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 7; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label title = new Label
            {
                Text = "路径与启动选项",
                Font = Theme.Font(11.5f, FontStyle.Bold),
                ForeColor = Theme.Text,
                BackColor = Color.White,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            };
            layout.Controls.Add(title, 0, 0);

            Label hint = new Label
            {
                Text = "路径留空表示自动探测。dsh 路径可填写 dsh.cmd 或真实安装中的 lib\\bin.js；修改后立即生效。",
                Font = Theme.Font(8.5f),
                ForeColor = Theme.Muted,
                BackColor = Color.White,
                AutoSize = true,
                MaximumSize = new Size(590, 0),
                Margin = new Padding(0, 0, 0, 12)
            };
            layout.Controls.Add(hint, 0, 1);

            _dshPath = new TextBox { Text = _original.DshPathOverride ?? string.Empty, Font = Theme.Font(9.5f), Dock = DockStyle.Fill };
            layout.Controls.Add(BuildBrowseRow("dsh CLI 路径", _dshPath, true), 0, 2);

            _nodePath = new TextBox { Text = _original.NodePathOverride ?? string.Empty, Font = Theme.Font(9.5f), Dock = DockStyle.Fill };
            layout.Controls.Add(BuildBrowseRow("Node.js 路径（node.exe）", _nodePath, false), 0, 3);

            _autoOpen = new CheckBox
            {
                Text = "启动 Web 服务后自动打开浏览器",
                Checked = _original.AutoOpenBrowser,
                Font = Theme.Font(9f),
                ForeColor = Theme.Text,
                BackColor = Color.White,
                AutoSize = true,
                Margin = new Padding(0, 10, 0, 8)
            };
            layout.Controls.Add(_autoOpen, 0, 4);

            string note = "启动前的 Node.js 检查在下次启动程序时执行。工作目录可在主窗口右上角更改。";
            if (!string.IsNullOrEmpty(loadError)) note = loadError + "\r\n" + note;
            Label noteLabel = new Label
            {
                Text = note,
                Font = Theme.Font(8.5f),
                ForeColor = string.IsNullOrEmpty(loadError) ? Theme.Muted : Theme.Warning,
                BackColor = Color.White,
                AutoSize = true,
                MaximumSize = new Size(590, 0),
                Margin = new Padding(0, 0, 0, 8)
            };
            layout.Controls.Add(noteLabel, 0, 5);

            FlowLayoutPanel buttons = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                Dock = DockStyle.Fill,
                AutoSize = true,
                BackColor = Color.White,
                Margin = new Padding(0, 8, 0, 0),
                Padding = new Padding(0)
            };
            RButton cancel = Ui.Button("取消", ButtonKind.Secondary, 88);
            cancel.DialogResult = DialogResult.Cancel;
            RButton ok = Ui.Button("保存", ButtonKind.Primary, 88);
            ok.Click += OnSaveClick;
            RButton reset = Ui.Button("清空路径（恢复自动探测）", ButtonKind.Quiet, 0);
            reset.Click += delegate { _dshPath.Text = string.Empty; _nodePath.Text = string.Empty; };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            buttons.Controls.Add(reset);
            layout.Controls.Add(buttons, 0, 6);

            Controls.Add(layout);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private Control BuildBrowseRow(string labelText, TextBox textBox, bool dsh)
        {
            Panel row = new Panel { Dock = DockStyle.Fill, Height = 62, BackColor = Color.White, Margin = new Padding(0, 0, 0, 6) };
            Label label = new Label
            {
                Text = labelText,
                Font = Theme.Font(8.5f, FontStyle.Bold),
                ForeColor = Theme.Muted,
                BackColor = Color.White,
                AutoSize = true,
                Location = new Point(0, 0)
            };
            RButton browse = Ui.Button("浏览...", ButtonKind.Secondary, 78);
            browse.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            browse.Location = new Point(row.Width - 78, 22);
            textBox.Location = new Point(0, 24);
            textBox.Width = row.Width - 86;
            textBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            browse.Click += delegate
            {
                using (OpenFileDialog dialog = new OpenFileDialog())
                {
                    dialog.CheckFileExists = true;
                    if (dsh)
                    {
                        dialog.Title = "选择 dsh CLI（dsh.cmd 或 bin.js）";
                        dialog.Filter = "dsh CLI|dsh.cmd;bin.js|所有文件|*.*";
                        string current = textBox.Text.Trim();
                        if (current.Length > 0 && File.Exists(current)) dialog.FileName = current;
                    }
                    else
                    {
                        dialog.Title = "选择 node.exe";
                        dialog.Filter = "node.exe|node.exe|所有文件|*.*";
                        string current = textBox.Text.Trim();
                        if (current.Length > 0 && File.Exists(current)) dialog.FileName = current;
                    }
                    if (dialog.ShowDialog(this) == DialogResult.OK) textBox.Text = dialog.FileName;
                }
            };
            row.Controls.Add(label);
            row.Controls.Add(textBox);
            row.Controls.Add(browse);
            row.Resize += delegate { browse.Left = row.ClientSize.Width - browse.Width; textBox.Width = Math.Max(80, row.ClientSize.Width - browse.Width - 8); };
            return row;
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            string dsh = _dshPath.Text.Trim();
            string node = _nodePath.Text.Trim();
            if (dsh.Length > 0 && !File.Exists(dsh) && !Directory.Exists(dsh))
            {
                MessageBox.Show(this, "指定的 dsh CLI 路径不存在。", LauncherOptions.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (node.Length > 0 && !File.Exists(node) && !Directory.Exists(node))
            {
                MessageBox.Show(this, "指定的 Node.js 路径不存在。", LauncherOptions.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ResultSettings = new AppSettings
            {
                WorkDir = _original.WorkDir ?? string.Empty,
                DshPathOverride = dsh,
                NodePathOverride = node,
                AutoOpenBrowser = _autoOpen.Checked
            };
            DialogResult = DialogResult.OK;
            Close();
        }

        public static AppSettings Show(IWin32Window owner, AppSettings current, string loadError)
        {
            using (SettingsDialog dialog = new SettingsDialog(current, loadError))
            {
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.ResultSettings : null;
            }
        }
    }
}

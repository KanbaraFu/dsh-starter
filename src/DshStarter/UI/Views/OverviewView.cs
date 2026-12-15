using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using DshStarter.Core;

namespace DshStarter.UI.Views
{
    public sealed class OverviewView : PageView
    {
        private readonly Action<string> _navigate;
        private readonly PillLabel _webPill;
        private readonly Label _webDetail;
        private readonly RButton _startWeb;
        private readonly RButton _openWeb;
        private readonly WebServiceComboBox _openPortCombo;
        private readonly RButton _stopWeb;
        private readonly RButton _manageWeb;
        private readonly RButton _installDsh;
        private readonly Label _dshValue;
        private readonly Label _dshHint;
        private readonly Label _nodeValue;
        private readonly Label _nodeHint;
        private readonly Label _permValue;
        private readonly Label _permHint;
        private readonly Label _homeValue;
        private readonly Label _homeHint;
        private readonly Label _cliValue;
        private readonly Label _nodePathValue;
        private readonly Label _npmPathValue;
        private readonly Label _apiUrlValue;
        private readonly Label _dshHomeValue;
        private CardPanel _permissionNoticeCard;
        private Label _permissionNoticeText;

        private bool _starting;

        public OverviewView(LauncherContext context, Action<string> navigate) : base(context)
        {
            _navigate = navigate;

            _webPill = new PillLabel { SurfaceColor = Color.White };
            _webPill.SetStatus("未运行", Theme.Muted);
            _webDetail = new Label
            {
                Font = Theme.Font(9f),
                ForeColor = Theme.Muted,
                BackColor = Color.White,
                AutoSize = false,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                Height = 22,
                UseMnemonic = false
            };

            _startWeb = Ui.Button("启动 Web 服务（默认端口）", ButtonKind.Primary, 186);
            _startWeb.Click += OnStartWebClick;
            _openWeb = Ui.Button("打开 Web 界面", ButtonKind.Primary, 116);
            _openWeb.Click += OnOpenWebClick;
            _openPortCombo = new WebServiceComboBox();
            _openPortCombo.Margin = new Padding(0, 5, 8, 0);
            _openPortCombo.PortSelectionChanged += delegate { UpdateHero(); };
            _stopWeb = Ui.Button("停止服务", ButtonKind.Secondary, 92);
            _stopWeb.Click += OnStopWebClick;
            _manageWeb = Ui.Button("管理 Web 服务", ButtonKind.Secondary, 126);
            _manageWeb.Click += delegate { _navigate("web"); };
            _installDsh = Ui.Button("安装最新版 dsh", ButtonKind.Primary, 136);
            _installDsh.Click += delegate { _navigate("environment"); };

            _dshValue = CreateValueLabel();
            _dshHint = CreateHintLabel();
            _nodeValue = CreateValueLabel();
            _nodeHint = CreateHintLabel();
            _permValue = CreateValueLabel();
            _permHint = CreateHintLabel();
            _homeValue = CreateValueLabel();
            _homeHint = CreateHintLabel();

            _cliValue = CreateDetailValue();
            _nodePathValue = CreateDetailValue();
            _npmPathValue = CreateDetailValue();
            _apiUrlValue = CreateDetailValue();
            _dshHomeValue = CreateDetailValue();

            BuildLayout();
            context.Web.Changed += OnWebChanged;
        }

        private void OnWebChanged()
        {
            Post(UpdateHero);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Context.Web.Changed -= OnWebChanged;
            }
            base.Dispose(disposing);
        }

        private static Label CreateValueLabel()
        {
            return new Label
            {
                Font = Theme.Font(11.5f, FontStyle.Bold),
                ForeColor = Theme.Text,
                BackColor = Color.White,
                AutoSize = false,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                Height = 26,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
        }

        private static Label CreateHintLabel()
        {
            return new Label
            {
                Font = Theme.Font(8.5f),
                ForeColor = Theme.Muted,
                BackColor = Color.White,
                AutoSize = false,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                Height = 20,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
        }

        private static Label CreateDetailValue()
        {
            return new Label
            {
                Font = Theme.Font(9f),
                ForeColor = Theme.Text,
                BackColor = Color.White,
                AutoSize = false,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                Height = 22,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0),
                UseMnemonic = false
            };
        }

        private void BuildLayout()
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                BackColor = Theme.Background,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            root.Controls.Add(BuildHeroCard(), 0, 0);
            root.Controls.Add(BuildPermissionNotice(), 0, 1);
            root.Controls.Add(BuildStats(), 0, 2);
            root.Controls.Add(BuildDetailsCard(), 0, 3);
            Controls.Add(root);
        }

        private Control BuildPermissionNotice()
        {
            _permissionNoticeCard = new CardPanel
            {
                Dock = DockStyle.Fill,
                Height = 46,
                Padding = new Padding(14, 8, 14, 8),
                Margin = new Padding(0, 0, 0, 12),
                FillColor = Color.FromArgb(255, 251, 235),
                BorderColor = Color.FromArgb(253, 230, 138)
            };
            _permissionNoticeText = new Label
            {
                Text = string.Empty,
                Font = Theme.Font(9f),
                ForeColor = Color.FromArgb(146, 64, 14),
                BackColor = _permissionNoticeCard.FillColor,
                AutoSize = false,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            _permissionNoticeCard.Controls.Add(_permissionNoticeText);
            return _permissionNoticeCard;
        }

        private Control BuildHeroCard()
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Height = 142,
                Padding = new Padding(18, 14, 18, 12),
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
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            TableLayoutPanel titleRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.White,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Label title = Ui.Label("DeepSeek Harness Web 服务", 13f, true, Theme.Text, Color.White);
            titleRow.Controls.Add(title, 0, 0);
            _webPill.Margin = new Padding(8, 2, 0, 0);
            titleRow.Controls.Add(_webPill, 1, 0);
            content.Controls.Add(titleRow, 0, 0);

            _webDetail.Margin = new Padding(0, 4, 0, 4);
            content.Controls.Add(_webDetail, 0, 1);

            FlowLayoutPanel actions = Ui.Row();
            actions.Dock = DockStyle.Fill;
            actions.Margin = new Padding(0, 4, 0, 0);
            actions.Controls.Add(_startWeb);
            actions.Controls.Add(_openWeb);
            actions.Controls.Add(_openPortCombo);
            actions.Controls.Add(_stopWeb);
            actions.Controls.Add(_installDsh);
            actions.Controls.Add(_manageWeb);
            content.Controls.Add(actions, 0, 2);

            card.Controls.Add(content);
            return card;
        }

        private Control BuildStats()
        {
            TableLayoutPanel row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Height = 102,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Theme.Background,
                Margin = new Padding(0, 0, 0, 12),
                Padding = new Padding(0)
            };
            for (int i = 0; i < 4; i++) row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            row.Controls.Add(BuildStatCard("dsh", _dshValue, _dshHint), 0, 0);
            row.Controls.Add(BuildStatCard("Node.js", _nodeValue, _nodeHint), 1, 0);
            row.Controls.Add(BuildStatCard("权限与 API", _permValue, _permHint), 2, 0);
            row.Controls.Add(BuildStatCard("DSH_HOME", _homeValue, _homeHint), 3, 0);
            return row;
        }

        private static Control BuildStatCard(string title, Label value, Label hint)
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14, 10, 12, 10),
                Margin = new Padding(0, 0, 12, 0)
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
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label titleLabel = new Label
            {
                Text = title,
                Font = Theme.Font(8.5f, FontStyle.Bold),
                ForeColor = Theme.Muted,
                BackColor = Color.White,
                AutoSize = false,
                Dock = DockStyle.Fill,
                Height = 20,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            content.Controls.Add(titleLabel, 0, 0);
            value.Margin = new Padding(0);
            content.Controls.Add(value, 0, 1);
            hint.Margin = new Padding(0);
            content.Controls.Add(hint, 0, 2);
            card.Controls.Add(content);
            return card;
        }

        private Control BuildDetailsCard()
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Height = 214,
                Padding = new Padding(18, 12, 18, 12),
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
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label title = Ui.Title("环境摘要");
            title.Margin = new Padding(0, 0, 0, 6);
            content.Controls.Add(title, 0, 0);

            TableLayoutPanel grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 5,
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 5; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 20f));
            AddDetailRow(grid, 0, "dsh CLI", _cliValue);
            AddDetailRow(grid, 1, "Node.js", _nodePathValue);
            AddDetailRow(grid, 2, "npm", _npmPathValue);
            AddDetailRow(grid, 3, "API 地址", _apiUrlValue);
            AddDetailRow(grid, 4, "DSH_HOME", _dshHomeValue);
            content.Controls.Add(grid, 0, 1);

            FlowLayoutPanel actions = Ui.Row();
            actions.Dock = DockStyle.Fill;
            actions.Margin = new Padding(0, 8, 0, 0);
            RButton envButton = Ui.Button("查看环境与工具", ButtonKind.Secondary, 134);
            envButton.Click += delegate { _navigate("tools"); };
            RButton selfCheckButton = Ui.Button("完整环境自检", ButtonKind.Quiet, 112);
            selfCheckButton.Click += delegate { _navigate("environment"); };
            RButton taskButton = Ui.Button("运行 headless 任务", ButtonKind.Quiet, 134);
            taskButton.Click += delegate { _navigate("tasks"); };
            actions.Controls.Add(envButton);
            actions.Controls.Add(selfCheckButton);
            actions.Controls.Add(taskButton);
            content.Controls.Add(actions, 0, 2);

            card.Controls.Add(content);
            return card;
        }

        private static void AddDetailRow(TableLayoutPanel grid, int rowIndex, string label, Label value)
        {
            Label key = new Label
            {
                Text = label,
                Font = Theme.Font(8.5f, FontStyle.Bold),
                ForeColor = Theme.Muted,
                BackColor = Color.White,
                AutoSize = false,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0),
                UseMnemonic = false
            };
            grid.Controls.Add(key, 0, rowIndex);
            value.Margin = new Padding(0);
            grid.Controls.Add(value, 1, rowIndex);
        }

        public override void RefreshState()
        {
            UpdateHero();
            UpdateStats();
            UpdateDetails();
        }

        private void UpdateHero()
        {
            List<WebServiceInfo> services = Context.Web.Services;
            List<WebServiceInfo> running = new List<WebServiceInfo>();
            List<string> startingPorts = new List<string>();
            int startingCount = 0;
            int stoppingCount = 0;
            int failedCount = 0;
            for (int i = 0; i < services.Count; i++)
            {
                WebServiceInfo service = services[i];
                switch (service.State)
                {
                    case WebState.Running:
                        running.Add(service);
                        break;
                    case WebState.Starting:
                        startingCount++;
                        startingPorts.Add(service.Port.ToString());
                        break;
                    case WebState.Stopping:
                        stoppingCount++;
                        break;
                    case WebState.Failed:
                        failedCount++;
                        break;
                }
            }

            _openPortCombo.UpdateServices(running);
            WebServiceInfo selected = _openPortCombo.SelectedService;
            bool dshReady = Context.Dsh != null && Context.Dsh.Available;
            bool active = startingCount + running.Count + stoppingCount > 0;

            _startWeb.Visible = dshReady;
            _startWeb.Enabled = dshReady && !_starting;
            _installDsh.Visible = !dshReady;
            _installDsh.Enabled = !dshReady && !_starting;
            _openWeb.Visible = true;
            _openWeb.Enabled = selected != null;
            _stopWeb.Visible = active;
            _stopWeb.Enabled = active;
            _manageWeb.Visible = true;

            if (running.Count > 0)
            {
                _webPill.SetStatus(running.Count > 1 ? "运行中（" + running.Count + "）" : "运行中", Theme.Success);
                if (selected != null)
                {
                    _webDetail.Text = running.Count > 1
                        ? "当前选择：端口 " + selected.Port + "  ·  " + selected.Url + "（共 " + running.Count + " 个运行中）"
                        : "已在端口 " + selected.Port + " 运行：" + selected.Url;
                }
                else
                {
                    _webDetail.Text = "共有 " + running.Count + " 个 Web 服务运行中。";
                }
                if (startingCount > 0) _webDetail.Text += "；另有 " + startingCount + " 个正在启动";
                if (stoppingCount > 0) _webDetail.Text += "；" + stoppingCount + " 个正在停止";
            }
            else if (startingCount > 0)
            {
                _webPill.SetStatus("启动中", Theme.Warning);
                _webDetail.Text = "正在端口 " + string.Join("、", startingPorts.ToArray()) + " 启动 Web 服务，请稍候...";
                if (stoppingCount > 0) _webDetail.Text += "；" + stoppingCount + " 个正在停止";
            }
            else if (stoppingCount > 0)
            {
                _webPill.SetStatus("正在停止", Theme.Warning);
                _webDetail.Text = "正在结束 Web 服务进程...";
            }
            else if (failedCount > 0)
            {
                _webPill.SetStatus("启动失败", Theme.Danger);
                _webDetail.Text = "上次启动未能成功，请到“Web 服务”页面查看日志后重试。";
            }
            else
            {
                _webPill.SetStatus("未运行", Theme.Muted);
                _webDetail.Text = dshReady
                    ? "Web 服务尚未启动。默认端口 " + LauncherOptions.DefaultWebPort + "，可在“Web 服务”页面使用其他端口启动多个实例。"
                    : "尚未安装 dsh。安装 @deepseek-ai/dsh 后即可启动 Web 服务。";
            }
        }

        private void UpdateStats()
        {
            DshInstallation dsh = Context.Dsh;
            bool dshReady = dsh != null && dsh.Available;
            _dshValue.Text = dshReady
                ? (string.IsNullOrEmpty(dsh.Version) ? "已安装" : dsh.Version)
                : "未安装";
            _dshValue.ForeColor = dshReady ? Theme.Text : Theme.Danger;
            _dshHint.Text = dshReady
                ? "真实 CLI 已就绪"
                : (dsh != null && !string.IsNullOrEmpty(dsh.Error) ? "路径覆盖无效，请检查设置" : "尚未安装 @deepseek-ai/dsh");

            NodeInfo node = Context.Node;
            if (node != null && node.Found)
            {
                bool warning = !node.VersionParsed || Context.IsNodeBelowMinimum();
                _nodeValue.Text = node.VersionParsed ? node.DisplayVersion : "版本无法识别";
                _nodeValue.ForeColor = warning ? Theme.Warning : Theme.Text;
                if (node.Npm != null && node.Npm.Found)
                {
                    _nodeHint.Text = "npm " + (string.IsNullOrEmpty(node.Npm.Version) ? "已找到" : node.Npm.Version);
                }
                else
                {
                    _nodeHint.Text = "npm 未找到";
                }
            }
            else
            {
                _nodeValue.Text = "未找到";
                _nodeValue.ForeColor = Theme.Danger;
                _nodeHint.Text = "若已安装请在“设置”中配置";
            }

            bool isAdmin = Context.IsAdmin;
            _permValue.Text = isAdmin ? "管理员权限" : "普通权限";
            _permValue.ForeColor = Theme.Text;
            _permHint.Text = Context.Options.HasApiKey ? "API 密钥已配置" : "API 密钥未配置";
            _permHint.ForeColor = Context.Options.HasApiKey ? Theme.Success : Theme.Muted;

            if (isAdmin)
            {
                _permissionNoticeCard.FillColor = Color.FromArgb(240, 253, 244);
                _permissionNoticeCard.BorderColor = Color.FromArgb(187, 247, 208);
                _permissionNoticeText.BackColor = _permissionNoticeCard.FillColor;
                _permissionNoticeText.ForeColor = Color.FromArgb(22, 101, 52);
                _permissionNoticeText.Text = "权限提示：当前程序已获得管理员权限，所有功能均可使用。";
            }
            else
            {
                _permissionNoticeCard.FillColor = Color.FromArgb(255, 251, 235);
                _permissionNoticeCard.BorderColor = Color.FromArgb(253, 230, 138);
                _permissionNoticeText.BackColor = _permissionNoticeCard.FillColor;
                _permissionNoticeText.ForeColor = Color.FromArgb(146, 64, 14);
                _permissionNoticeText.Text = "权限提示：当前程序没有管理员权限，全局 npm 安装等操作可能受影响。";
            }
            _permissionNoticeCard.Invalidate();

            _homeValue.Text = Context.Options.DshHomeFromEnvironment ? "来自环境变量" : "默认位置";
            _homeValue.ForeColor = Theme.Text;
            _homeHint.Text = Context.Options.DshHome;
        }

        private void UpdateDetails()
        {
            DshInstallation dsh = Context.Dsh;
            if (dsh != null && dsh.Available)
            {
                _cliValue.Text = dsh.CanRunDirect ? dsh.BinJsPath : dsh.ShimPath;
                _cliValue.ForeColor = Theme.Text;
            }
            else
            {
                _cliValue.Text = dsh != null && !string.IsNullOrEmpty(dsh.Error) ? dsh.Error : "未安装";
                _cliValue.ForeColor = dsh != null && !string.IsNullOrEmpty(dsh.Error) ? Theme.Danger : Theme.Muted;
            }

            NodeInfo node = Context.Node;
            _nodePathValue.Text = node != null && node.Found ? node.Path : "未找到";
            if (node != null && node.Npm != null && node.Npm.Found)
            {
                _npmPathValue.Text = !string.IsNullOrEmpty(node.Npm.CliJsPath) ? node.Npm.CliJsPath :
                    (!string.IsNullOrEmpty(node.Npm.ExePath) ? node.Npm.ExePath : node.Npm.CmdPath);
            }
            else
            {
                _npmPathValue.Text = "未找到";
            }
            _apiUrlValue.Text = Context.Options.HasApiBaseUrl ? Context.Options.ApiBaseUrl : "未设置 DEEPSEEK_BASE_URL";
            _dshHomeValue.Text = Context.Options.DshHome;
        }

        private async void OnStartWebClick(object sender, EventArgs e)
        {
            if (_starting) return;
            _starting = true;
            UpdateHero();
            try
            {
                WebStartResult result = await Context.Web.StartAsync(
                    LauncherOptions.DefaultWebPort, false, Context.Settings.AutoOpenBrowser);
                if (!result.Success)
                {
                    ShowError(result.Message);
                }
                else
                {
                    _openPortCombo.SelectPort(LauncherOptions.DefaultWebPort);
                }
            }
            finally
            {
                _starting = false;
                UpdateHero();
            }
        }

        private void OnOpenWebClick(object sender, EventArgs e)
        {
            WebServiceInfo selected = _openPortCombo.SelectedService;
            if (selected == null) return;
            try
            {
                Process.Start(new ProcessStartInfo { FileName = selected.Url, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowError("无法打开浏览器：" + ex.Message);
            }
        }

        private WebServiceInfo SelectedActionService()
        {
            WebServiceInfo running = _openPortCombo.SelectedService;
            if (running != null) return running;
            List<WebServiceInfo> services = Context.Web.Services;
            WebServiceInfo fallback = null;
            for (int i = 0; i < services.Count; i++)
            {
                WebServiceInfo service = services[i];
                if (service.State == WebState.Running) return service;
                if (fallback == null && (service.State == WebState.Starting || service.State == WebState.Stopping)) fallback = service;
            }
            return fallback;
        }

        private async void OnStopWebClick(object sender, EventArgs e)
        {
            WebServiceInfo target = SelectedActionService();
            if (target == null || (target.State != WebState.Starting && target.State != WebState.Running)) return;
            string message = target.State == WebState.Starting
                ? "端口 " + target.Port + " 上的 Web 服务正在启动，确定取消启动并停止它吗？"
                : "确定停止由本程序启动的 Web 服务（端口 " + target.Port + "）吗？\r\n\r\n关闭后，正在使用该界面的页面与任务会被中断。";
            if (!Confirm(message, "停止 Web 服务")) return;
            await Context.Web.StopManagedAsync(target.Port);
            UpdateHero();
        }
    }
}

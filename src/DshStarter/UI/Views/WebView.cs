using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DshStarter.Core;

namespace DshStarter.UI.Views
{
    public sealed class WebView : PageView
    {
        private readonly PillLabel _statePill;
        private readonly Label _stateDetail;
        private readonly Label _workDirHint;
        private readonly RButton _openButton;
        private readonly WebServiceComboBox _openCombo;
        private readonly RButton _stopButton;
        private readonly RButton _startButton;
        private readonly NumericUpDown _portInput;
        private readonly CheckBox _autoOpen;
        private readonly ListView _portsList;
        private readonly Label _portsHint;
        private readonly RButton _refreshPorts;
        private readonly RButton _openSelected;
        private readonly RButton _stopSelected;
        private readonly LogBox _log;

        private CancellationTokenSource _scanCts;
        private bool _portsBusy;

        public WebView(LauncherContext context) : base(context)
        {
            _statePill = new PillLabel { SurfaceColor = Color.White, Anchor = AnchorStyles.Left };
            _statePill.SetStatus("未运行", Theme.Muted);
            _stateDetail = new Label
            {
                Text = string.Empty,
                Font = Theme.Font(9f),
                ForeColor = Theme.Text,
                BackColor = Color.White,
                AutoSize = false,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                Height = 22,
                UseMnemonic = false
            };

            _openButton = Ui.Button("打开界面", ButtonKind.Primary, 92);
            _openButton.Click += delegate { OpenCurrentUrl(); };
            _openCombo = new WebServiceComboBox();
            _openCombo.Margin = new Padding(0, 5, 8, 0);
            _openCombo.PortSelectionChanged += delegate { UpdateState(); };
            _stopButton = Ui.Button("停止服务", ButtonKind.Secondary, 92);
            _stopButton.Click += OnStopManagedClick;

            _portInput = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 65535,
                Value = LauncherOptions.DefaultWebPort,
                Width = 92,
                Font = Theme.Font(9.5f),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 4, 8, 0)
            };
            _startButton = Ui.Button("启动服务", ButtonKind.Primary, 96);
            _startButton.Click += OnStartClick;
            _autoOpen = new CheckBox
            {
                Text = "启动后自动打开浏览器",
                Font = Theme.Font(9f),
                ForeColor = Theme.Text,
                BackColor = Color.White,
                AutoSize = true,
                Checked = context.Settings.AutoOpenBrowser,
                Margin = new Padding(6, 8, 8, 0)
            };
            _workDirHint = new Label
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

            _portsList = new ListView
            {
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                MultiSelect = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                ForeColor = Theme.Text,
                Font = Theme.Font(9f),
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 0, 8)
            };
            _portsList.Columns.Add("端口", 64);
            _portsList.Columns.Add("PID", 64);
            _portsList.Columns.Add("类型", 130);
            _portsList.Columns.Add("来源", 130);
            _portsList.SelectedIndexChanged += delegate { UpdatePortButtons(); };

            _portsHint = new Label
            {
                Text = "点击刷新，扫描 node.exe 监听的端口并识别 Web 界面（返回 HTML 的页面，含需要令牌的 dsh 界面）。",
                Font = Theme.Font(8.5f),
                ForeColor = Theme.Muted,
                BackColor = Color.White,
                AutoSize = false,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                Height = 34,
                UseMnemonic = false
            };

            _refreshPorts = Ui.Button("刷新", ButtonKind.Secondary, 72);
            _refreshPorts.Click += async delegate { await RefreshPortsAsync(true); };
            _openSelected = Ui.Button("打开所选", ButtonKind.Secondary, 92);
            _openSelected.Click += OnOpenSelectedClick;
            _stopSelected = Ui.Button("停止所选", ButtonKind.Secondary, 92);
            _stopSelected.Click += OnStopSelectedClick;

            _log = new LogBox();

            BuildLayout();

            context.Web.LogReceived += OnWebLog;
            context.Web.Changed += OnWebChanged;
        }

        private void BuildLayout()
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Theme.Background,
                Padding = new Padding(0),
                Margin = new Padding(0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            root.Controls.Add(BuildStateCard(), 0, 0);
            root.Controls.Add(BuildStartCard(), 0, 1);
            root.Controls.Add(BuildBottom(), 0, 2);
            Controls.Add(root);
        }

        private Control BuildStateCard()
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Height = 78,
                Padding = new Padding(16, 12, 16, 12),
                Margin = new Padding(0, 0, 0, 12)
            };

            TableLayoutPanel grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            TableLayoutPanel left = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            FlowLayoutPanel pillRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                BackColor = Color.White,
                Margin = new Padding(0, 0, 0, 2),
                Padding = new Padding(0)
            };
            pillRow.Controls.Add(_statePill);
            left.Controls.Add(pillRow, 0, 0);
            left.Controls.Add(_stateDetail, 0, 1);
            grid.Controls.Add(left, 0, 0);

            FlowLayoutPanel actions = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                BackColor = Color.White,
                Margin = new Padding(12, 10, 0, 0),
                Padding = new Padding(0),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            actions.Controls.Add(_openButton);
            actions.Controls.Add(_openCombo);
            actions.Controls.Add(_stopButton);
            grid.Controls.Add(actions, 1, 0);

            card.Controls.Add(grid);
            return card;
        }

        private Control BuildStartCard()
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Height = 162,
                Padding = new Padding(16, 14, 16, 12),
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

            FlowLayoutPanel header = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                BackColor = Color.White,
                Margin = new Padding(0, 0, 0, 4),
                Padding = new Padding(0)
            };
            header.Controls.Add(Ui.Title("启动 Web 服务"));
            Label desc = Ui.CardMuted("按“端口”中填写的端口号启动，可修改端口同时运行多个 dsh 实例；启动成功后浏览器会按选项自动打开；本程序启动的服务会在退出时询问是否停止。");
            desc.Margin = new Padding(0, 2, 0, 0);
            header.Controls.Add(desc);
            content.Controls.Add(header, 0, 0);

            FlowLayoutPanel controls = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = true,
                BackColor = Color.White,
                Margin = new Padding(0, 4, 0, 4),
                Padding = new Padding(0),
                Dock = DockStyle.Fill
            };
            Label portLabel = Ui.CardLabel("端口");
            portLabel.Margin = new Padding(0, 7, 6, 0);
            controls.Controls.Add(portLabel);
            controls.Controls.Add(_portInput);
            controls.Controls.Add(_startButton);
            controls.Controls.Add(_autoOpen);
            content.Controls.Add(controls, 0, 1);
            content.Controls.Add(_workDirHint, 0, 2);

            card.Controls.Add(content);
            return card;
        }

        private Control BuildBottom()
        {
            TableLayoutPanel bottom = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Theme.Background,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
            bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            CardPanel portsCard = new CardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14, 12, 14, 12),
                Margin = new Padding(0, 0, 12, 0)
            };
            TableLayoutPanel portsLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            portsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            portsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            portsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            portsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            portsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            portsLayout.Controls.Add(Ui.Title("运行中的 Web 界面"), 0, 0);
            portsLayout.Controls.Add(_portsHint, 0, 1);
            portsLayout.Controls.Add(_portsList, 0, 2);
            FlowLayoutPanel portButtons = Ui.Row();
            portButtons.Dock = DockStyle.Fill;
            portButtons.Margin = new Padding(0, 2, 0, 0);
            portButtons.Controls.Add(_refreshPorts);
            portButtons.Controls.Add(_openSelected);
            portButtons.Controls.Add(_stopSelected);
            portsLayout.Controls.Add(portButtons, 0, 3);
            portsCard.Controls.Add(portsLayout);
            bottom.Controls.Add(portsCard, 0, 0);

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
            Label logTitle = Ui.Title("服务日志");
            logTitle.Margin = new Padding(0, 0, 0, 8);
            logLayout.Controls.Add(logTitle, 0, 0);
            logLayout.Controls.Add(Ui.LogHost(_log), 0, 1);
            logCard.Controls.Add(logLayout);
            bottom.Controls.Add(logCard, 1, 0);

            return bottom;
        }

        public override void OnActivated()
        {
            _autoOpen.Checked = Context.Settings.AutoOpenBrowser;
            UpdateState();
            _ = RefreshPortsAsync(false);
        }

        public override void RefreshState()
        {
            _autoOpen.Checked = Context.Settings.AutoOpenBrowser;
            UpdateState();
        }

        private void OnWebLog(WebLogEntry entry)
        {
            Post(delegate
            {
                if (entry == null) return;
                string text = entry.Port > 0 ? "[端口 " + entry.Port + "] " + entry.Text : entry.Text;
                switch (entry.Level)
                {
                    case WebLogLevel.Error:
                        _log.AppendError(text);
                        break;
                    case WebLogLevel.Success:
                        _log.AppendSuccess(text);
                        break;
                    case WebLogLevel.Output:
                        _log.AppendOutput(text);
                        break;
                    default:
                        _log.AppendInfo(text);
                        break;
                }
            });
        }

        private void OnWebChanged()
        {
            Post(UpdateState);
        }

        private void UpdateState()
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

            _openCombo.UpdateServices(running);
            WebServiceInfo selected = _openCombo.SelectedService;

            // 启动按钮始终保持可用：已有一个服务运行时仍可继续启动其他端口的实例。
            _startButton.Enabled = true;
            _portInput.Enabled = true;
            _autoOpen.Enabled = true;
            _openButton.Enabled = selected != null;
            _stopButton.Enabled = startingCount + running.Count + stoppingCount > 0;
            _workDirHint.Text = "工作目录：" + Context.WorkDir;

            if (running.Count > 0)
            {
                _statePill.SetStatus(running.Count > 1 ? "运行中（" + running.Count + "）" : "运行中", Theme.Success);
                if (selected != null)
                {
                    if (running.Count > 1)
                    {
                        _stateDetail.Text = "当前选择：端口 " + selected.Port + "  ·  " + selected.Url + "（共 " + running.Count + " 个运行中）";
                    }
                    else
                    {
                        _stateDetail.Text = "端口 " + selected.Port + "  ·  " + selected.Url;
                    }
                }
                else
                {
                    _stateDetail.Text = "共有 " + running.Count + " 个 Web 服务运行中。";
                }
                if (startingCount > 0) _stateDetail.Text += "；另有 " + startingCount + " 个正在启动";
                if (stoppingCount > 0) _stateDetail.Text += "；" + stoppingCount + " 个正在停止";
            }
            else if (startingCount > 0)
            {
                _statePill.SetStatus("启动中", Theme.Warning);
                _stateDetail.Text = "正在端口 " + string.Join("、", startingPorts.ToArray()) + " 启动 Web 服务，请稍候...";
                if (stoppingCount > 0) _stateDetail.Text += "；" + stoppingCount + " 个正在停止";
            }
            else if (stoppingCount > 0)
            {
                _statePill.SetStatus("正在停止", Theme.Warning);
                _stateDetail.Text = "正在结束 Web 服务进程...";
            }
            else if (failedCount > 0)
            {
                _statePill.SetStatus("启动失败", Theme.Danger);
                _stateDetail.Text = "上次启动未能成功，请查看右侧日志后重试。";
            }
            else
            {
                _statePill.SetStatus("未运行", Theme.Muted);
                _stateDetail.Text = "Web 服务未启动。默认端口 " + LauncherOptions.DefaultWebPort + "，可启动多个实例并使用不同端口。";
            }
        }

        private async void OnStartClick(object sender, EventArgs e)
        {
            int port = (int)_portInput.Value;
            if (!PortRules.IsValid(port))
            {
                ShowError("端口必须在 1-65535 之间。");
                return;
            }
            await StartWebAsync(port, port != LauncherOptions.DefaultWebPort);
        }

        private async Task StartWebAsync(int port, bool customPort)
        {
            try
            {
                WebStartResult result = await Context.Web.StartAsync(port, customPort, _autoOpen.Checked);
                if (!result.Success)
                {
                    _log.AppendError(result.Message);
                    ShowError(result.Message);
                }
                else
                {
                    _openCombo.SelectPort(port);
                }
                UpdateState();
                await RefreshPortsAsync(false);
            }
            catch (Exception ex)
            {
                _log.AppendError("启动 Web 服务失败: " + ex.Message);
                ShowError("启动 Web 服务失败: " + ex.Message);
                UpdateState();
            }
        }

        private async void OnStopManagedClick(object sender, EventArgs e)
        {
            await StopManagedWithConfirmAsync(null);
        }

        private WebServiceInfo SelectedActionService()
        {
            WebServiceInfo running = _openCombo.SelectedService;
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

        private async Task StopManagedWithConfirmAsync(int? port)
        {
            WebServiceInfo target = port.HasValue ? Context.Web.FindService(port.Value) : SelectedActionService();
            if (target == null || (target.State != WebState.Starting && target.State != WebState.Running)) return;
            string message = target.State == WebState.Starting
                ? "端口 " + target.Port + " 上的 Web 服务正在启动，确定取消启动并停止它吗？"
                : "确定停止由本程序启动的 Web 服务（端口 " + target.Port + "）吗？\r\n\r\n关闭后，正在使用该界面的页面与任务会被中断。";
            if (!Confirm(message, "停止 Web 服务")) return;
            await Context.Web.StopManagedAsync(target.Port);
            UpdateState();
            await RefreshPortsAsync(false);
        }

        private void OpenCurrentUrl()
        {
            WebServiceInfo selected = _openCombo.SelectedService;
            if (selected == null) return;
            OpenUrl(selected.Url);
        }

        private void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowError("无法打开浏览器: " + ex.Message);
            }
        }

        private async Task RefreshPortsAsync(bool userInitiated)
        {
            CancellationTokenSource previous = _scanCts;
            CancellationTokenSource current = new CancellationTokenSource();
            _scanCts = current;
            if (previous != null)
            {
                try { previous.Cancel(); } catch { }
            }

            _portsBusy = true;
            _portsHint.Text = "正在扫描 node.exe 监听的端口并探测 Web 界面...";
            UpdatePortButtons();
            if (userInitiated) _log.AppendInfo("正在扫描 node.exe 监听的端口并识别 Web 界面...");

            try
            {
                var listeners = await Context.Ports.ScanNodeListenersAsync(current.Token);
                if (!ReferenceEquals(_scanCts, current)) return;
                BindPorts(listeners);
                if (userInitiated)
                {
                    int webCount = 0;
                    for (int i = 0; i < listeners.Count; i++) if (listeners[i].IsWeb) webCount++;
                    _log.AppendSuccess("端口扫描完成：发现 " + listeners.Count + " 个 node.exe 监听，其中 " + webCount + " 个 Web 界面。");
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (ReferenceEquals(_scanCts, current))
                {
                    _portsHint.Text = "扫描失败：" + ex.Message;
                }
            }
            finally
            {
                if (ReferenceEquals(_scanCts, current))
                {
                    _scanCts = null;
                    _portsBusy = false;
                    UpdatePortButtons();
                }
                current.Dispose();
            }
        }

        private void BindPorts(System.Collections.Generic.List<NodeListener> listeners)
        {
            _portsList.BeginUpdate();
            try
            {
                _portsList.Items.Clear();
                int webCount = 0;
                int firstWebIndex = -1;
                for (int i = 0; i < listeners.Count; i++)
                {
                    NodeListener listener = listeners[i];
                    if (listener.IsWeb) webCount++;
                    string type = listener.IsWeb ? "Web 界面" : "非 Web node 进程";
                    string source;
                    if (Context.Web.IsManagedActive(listener.Port))
                    {
                        source = "本程序启动";
                    }
                    else if (listener.Port == LauncherOptions.DefaultWebPort)
                    {
                        source = "默认端口";
                    }
                    else
                    {
                        source = "外部";
                    }

                    ListViewItem item = new ListViewItem(listener.Port.ToString());
                    item.SubItems.Add(listener.Pid.ToString());
                    item.SubItems.Add(type);
                    item.SubItems.Add(source);
                    item.Tag = listener;
                    item.ForeColor = listener.IsWeb ? Theme.Text : Theme.Muted;
                    item.SubItems[2].ForeColor = listener.IsWeb ? Theme.Success : Theme.Muted;
                    _portsList.Items.Add(item);
                    if (listener.IsWeb && firstWebIndex < 0) firstWebIndex = item.Index;
                }

                if (firstWebIndex >= 0)
                {
                    _portsList.Items[firstWebIndex].Selected = true;
                    _portsList.Items[firstWebIndex].Focused = true;
                }

                if (listeners.Count == 0)
                {
                    _portsHint.Text = "未发现由 node.exe 监听的端口。";
                }
                else if (webCount == 0)
                {
                    _portsHint.Text = "发现 " + listeners.Count + " 个 node.exe 监听端口，但未识别到 Web 界面（仅返回 HTML 的端口才判定为 Web 界面）。";
                }
                else
                {
                    _portsHint.Text = "发现 " + listeners.Count + " 个 node.exe 监听端口，其中 " + webCount + " 个 Web 界面。选中后可打开或停止。";
                }
            }
            finally
            {
                _portsList.EndUpdate();
            }
            UpdatePortButtons();
        }

        private void UpdatePortButtons()
        {
            NodeListener selected = SelectedListener();
            _refreshPorts.Enabled = !_portsBusy;
            _openSelected.Enabled = !_portsBusy && selected != null && selected.IsWeb;
            _stopSelected.Enabled = !_portsBusy && selected != null;
        }

        private NodeListener SelectedListener()
        {
            if (_portsList.SelectedItems.Count == 0) return null;
            return _portsList.SelectedItems[0].Tag as NodeListener;
        }

        private void OnOpenSelectedClick(object sender, EventArgs e)
        {
            NodeListener listener = SelectedListener();
            if (listener == null || !listener.IsWeb) return;
            string url;
            if (!Context.Web.TryGetRunningUrl(listener.Port, out url))
            {
                url = "http://127.0.0.1:" + listener.Port;
            }
            OpenUrl(url);
        }

        private async void OnStopSelectedClick(object sender, EventArgs e)
        {
            NodeListener listener = SelectedListener();
            if (listener == null) return;

            if (Context.Web.IsManagedActive(listener.Port))
            {
                await StopManagedWithConfirmAsync(listener.Port);
                return;
            }

            string kind = listener.IsWeb ? "Web 界面" : "node.exe 监听进程（未识别为 Web 界面）";
            string message = "即将结束外部 " + kind + "：\r\n端口 " + listener.Port + "，PID " + listener.Pid + "\r\n\r\n" +
                             "停止后，正在使用该界面的页面与任务会被中断。确定继续吗？";
            if (!Confirm(message, "停止外部进程")) return;

            _portsBusy = true;
            UpdatePortButtons();
            _log.AppendInfo("正在结束端口 " + listener.Port + " 上的 node.exe 进程（PID " + listener.Pid + "）...");
            bool ok = await Context.Web.StopExternalAsync(listener.Pid, listener.Port);
            if (ok)
            {
                _log.AppendSuccess("已停止端口 " + listener.Port + " 上的 node.exe 进程。");
            }
            else
            {
                _log.AppendError("未能结束 PID " + listener.Pid + "，或端口 " + listener.Port + " 仍有 node.exe 监听。");
                ShowError("未能结束该进程，请稍后刷新端口列表检查，或使用任务管理器处理。");
            }
            _portsBusy = false;
            await RefreshPortsAsync(true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Context.Web.LogReceived -= OnWebLog;
                Context.Web.Changed -= OnWebChanged;
                if (_scanCts != null)
                {
                    try { _scanCts.Cancel(); } catch { }
                }
            }
            base.Dispose(disposing);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DshStarter.Core;

namespace DshStarter.UI.Views
{
    public sealed class PluginsView : PageView
    {
        private sealed class PluginRow
        {
            public string Name;
            public string Current;
            public string Latest;
            public string Status;
        }

        private readonly ListView _list;
        private readonly Label _emptyLabel;
        private readonly Label _summaryLabel;
        private readonly Label _webBanner;
        private readonly RButton _refresh;
        private readonly RButton _install;
        private readonly RButton _checkUpdates;
        private readonly RButton _updateAll;
        private readonly RButton _updateLatest;
        private readonly RButton _updateVersion;
        private readonly RButton _remove;
        private readonly RButton _cancelOp;
        private readonly LogBox _log;

        private CancellationTokenSource _cts;
        private bool _busy;
        private bool _loadedOnce;

        public PluginsView(LauncherContext context) : base(context)
        {
            _list = new ListView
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
                Margin = new Padding(0)
            };
            _list.Columns.Add("插件", 300);
            _list.Columns.Add("当前版本", 120);
            _list.Columns.Add("最新版本", 120);
            _list.Columns.Add("状态", 130);
            _list.SelectedIndexChanged += delegate { UpdateButtons(); };
            _list.Resize += delegate
            {
                if (_list.Columns.Count == 4 && _list.Width > 500)
                {
                    _list.Columns[0].Width = Math.Max(220, _list.Width - 64 - 120 - 120 - 130);
                }
            };

            _emptyLabel = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Theme.Muted,
                BackColor = Color.White,
                Font = Theme.Font(9f),
                Text = "点击“刷新列表”读取当前 profile 中已安装的插件。",
                Visible = false,
                UseMnemonic = false
            };
            _summaryLabel = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Theme.Muted,
                BackColor = Color.White,
                Font = Theme.Font(8.5f),
                AutoEllipsis = true,
                Text = "尚未加载",
                UseMnemonic = false
            };
            _webBanner = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Theme.Warning,
                BackColor = Color.White,
                Font = Theme.Font(8.5f, FontStyle.Bold),
                AutoSize = false,
                Height = 20,
                Visible = false,
                Text = string.Empty,
                UseMnemonic = false
            };

            _refresh = Ui.Button("刷新列表", ButtonKind.Secondary, 88);
            _refresh.Click += async delegate { await LoadPluginsAsync(true); };
            _install = Ui.Button("安装插件", ButtonKind.Primary, 88);
            _install.Click += OnInstallClick;
            _checkUpdates = Ui.Button("检查更新", ButtonKind.Secondary, 88);
            _checkUpdates.Click += async delegate { await CheckUpdatesAsync(); };
            _updateAll = Ui.Button("全部更新", ButtonKind.Secondary, 88);
            _updateAll.Click += OnUpdateAllClick;
            _cancelOp = Ui.Button("取消操作", ButtonKind.Secondary, 88);
            _cancelOp.Enabled = false;
            _cancelOp.Click += delegate
            {
                if (_cts != null && _busy)
                {
                    _log.AppendInfo("正在取消当前操作...");
                    try { _cts.Cancel(); } catch { }
                    _cancelOp.Enabled = false;
                }
            };

            _updateLatest = Ui.Button("更新到最新", ButtonKind.Secondary, 100);
            _updateLatest.Click += OnUpdateLatestClick;
            _updateVersion = Ui.Button("更新到指定版本...", ButtonKind.Secondary, 124);
            _updateVersion.Click += OnUpdateVersionClick;
            _remove = Ui.Button("卸载所选", ButtonKind.Secondary, 92);
            _remove.Click += OnRemoveClick;

            _log = new LogBox();
            BuildLayout();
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
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 56f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 44f));

            root.Controls.Add(BuildToolbarCard(), 0, 0);
            root.Controls.Add(BuildListCard(), 0, 1);
            root.Controls.Add(BuildLogCard(), 0, 2);
            Controls.Add(root);
        }

        private Control BuildToolbarCard()
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Height = 188,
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

            Label title = Ui.Title("插件管理（profile: " + LauncherOptions.Profile + "）");
            title.Margin = new Padding(0, 0, 0, 0);
            content.Controls.Add(title, 0, 0);

            Label subtitle = Ui.CardMuted("安装、卸载或更新插件前，建议先停止正在运行的 Web 服务。版本号可带 v 前缀或完整的 @deepseek-ai/dsh@ 前缀。");
            subtitle.AutoSize = true;
            subtitle.Margin = new Padding(0, 2, 0, 4);
            content.Controls.Add(subtitle, 0, 1);

            FlowLayoutPanel row1 = Ui.Row();
            row1.Dock = DockStyle.Fill;
            row1.Margin = new Padding(0, 2, 0, 0);
            row1.Controls.Add(_refresh);
            row1.Controls.Add(_install);
            row1.Controls.Add(_checkUpdates);
            row1.Controls.Add(_updateAll);
            row1.Controls.Add(_cancelOp);
            content.Controls.Add(row1, 0, 2);

            FlowLayoutPanel row2 = Ui.Row();
            row2.Dock = DockStyle.Fill;
            row2.Margin = new Padding(0, 4, 0, 0);
            row2.Controls.Add(_updateLatest);
            row2.Controls.Add(_updateVersion);
            row2.Controls.Add(_remove);
            content.Controls.Add(row2, 0, 3);

            _webBanner.Margin = new Padding(0, 4, 0, 0);
            content.Controls.Add(_webBanner, 0, 4);

            card.Controls.Add(content);
            return card;
        }

        private Control BuildListCard()
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14, 10, 14, 12),
                Margin = new Padding(0, 0, 0, 12)
            };
            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label title = Ui.Title("已安装插件");
            title.Margin = new Padding(0, 0, 0, 6);
            layout.Controls.Add(title, 0, 0);
            _summaryLabel.Margin = new Padding(0, 4, 0, 6);
            _summaryLabel.Width = 360;
            layout.Controls.Add(_summaryLabel, 1, 0);

            Panel host = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0) };
            host.Controls.Add(_emptyLabel);
            host.Controls.Add(_list);
            _emptyLabel.BringToFront();
            layout.Controls.Add(host, 0, 1);
            layout.SetColumnSpan(host, 2);
            card.Controls.Add(layout);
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
            Label title = Ui.Title("操作日志");
            title.Margin = new Padding(0, 0, 0, 6);
            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(Ui.LogHost(_log), 0, 1);
            card.Controls.Add(layout);
            return card;
        }

        public override void OnActivated()
        {
            base.OnActivated();
            if (!_loadedOnce && !_busy)
            {
                _ = LoadPluginsAsync(false);
            }
        }

        public override void RefreshState()
        {
            UpdateWebBanner();
            UpdateButtons();
        }

        private void UpdateWebBanner()
        {
            List<string> ports = ActiveWebPorts();
            bool active = ports.Count > 0;
            _webBanner.Visible = active;
            if (active)
            {
                _webBanner.Text = "提示：Web 服务正在运行（端口 " + string.Join("、", ports.ToArray()) + "），安装、卸载或更新插件前建议先停止服务。";
            }
        }

        private List<string> ActiveWebPorts()
        {
            List<string> ports = new List<string>();
            List<WebServiceInfo> services = Context.Web.Services;
            for (int i = 0; i < services.Count; i++)
            {
                WebServiceInfo service = services[i];
                if (service.State == WebState.Starting || service.State == WebState.Running)
                {
                    ports.Add(service.Port.ToString());
                }
            }
            return ports;
        }

        private ListViewItem SelectedItem()
        {
            return _list.SelectedItems.Count > 0 ? _list.SelectedItems[0] : null;
        }

        private PluginRow SelectedRow()
        {
            ListViewItem item = SelectedItem();
            return item == null ? null : item.Tag as PluginRow;
        }

        private void UpdateButtons()
        {
            bool idle = !_busy;
            bool hasSelection = SelectedItem() != null;
            bool hasItems = _list.Items.Count > 0;
            _refresh.Enabled = idle;
            _install.Enabled = idle;
            _checkUpdates.Enabled = idle && hasItems;
            _updateAll.Enabled = idle && hasItems;
            _updateLatest.Enabled = idle && hasSelection;
            _updateVersion.Enabled = idle && hasSelection;
            _remove.Enabled = idle && hasSelection;
            _cancelOp.Enabled = _busy && _cts != null && !_cts.IsCancellationRequested;
        }

        private async Task LoadPluginsAsync(bool userInitiated)
        {
            if (_busy) return;
            CancellationTokenSource cts = new CancellationTokenSource();
            _cts = cts;
            _busy = true;
            UpdateButtons();
            if (userInitiated) _log.AppendInfo("正在读取已安装插件列表...");

            try
            {
                PluginListResult result = await Context.Plugins.ListAsync(cts.Token);
                if (IsDisposed) return;
                if (result.Canceled)
                {
                    _log.AppendInfo("已取消读取插件列表。");
                    _summaryLabel.Text = "已取消";
                    return;
                }
                if (!result.Success)
                {
                    _list.Items.Clear();
                    _emptyLabel.Text = "读取插件列表失败：\r\n" + result.Error;
                    _emptyLabel.Visible = true;
                    _emptyLabel.BringToFront();
                    _summaryLabel.Text = "读取失败";
                    _log.AppendError("读取插件列表失败：" + result.Error);
                    return;
                }

                BindPlugins(result.Plugins);
                _loadedOnce = true;
                _log.AppendSuccess("插件列表已更新，共 " + result.Plugins.Count + " 个已安装插件。");
            }
            catch (Exception ex)
            {
                _log.AppendError("读取插件列表失败：" + ex.Message);
                _summaryLabel.Text = "读取失败";
            }
            finally
            {
                if (ReferenceEquals(_cts, cts))
                {
                    _busy = false;
                    _cts = null;
                    UpdateButtons();
                }
                cts.Dispose();
            }
        }

        private void BindPlugins(List<PluginInfo> plugins)
        {
            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                if (plugins != null)
                {
                    for (int i = 0; i < plugins.Count; i++)
                    {
                        PluginInfo plugin = plugins[i];
                        PluginRow row = new PluginRow
                        {
                            Name = plugin.Name,
                            Current = plugin.Version,
                            Latest = string.Empty,
                            Status = "未检查"
                        };
                        ListViewItem item = new ListViewItem(plugin.Name);
                        item.SubItems.Add(plugin.Version);
                        item.SubItems.Add("—");
                        item.SubItems.Add(row.Status);
                        item.SubItems[3].ForeColor = Theme.Muted;
                        item.Tag = row;
                        _list.Items.Add(item);
                    }
                }

                if (_list.Items.Count == 0)
                {
                    _emptyLabel.Text = "当前 profile 中没有已安装的插件。\r\n可使用“安装插件”添加插件。";
                    _emptyLabel.Visible = true;
                    _emptyLabel.BringToFront();
                }
                else
                {
                    _emptyLabel.Visible = false;
                }
            }
            finally
            {
                _list.EndUpdate();
            }
            UpdateSummary();
            UpdateButtons();
        }

        private void UpdateSummary()
        {
            int total = _list.Items.Count;
            int updatable = 0;
            int latest = 0;
            int failed = 0;
            for (int i = 0; i < _list.Items.Count; i++)
            {
                PluginRow row = _list.Items[i].Tag as PluginRow;
                if (row == null) continue;
                if (row.Status == "可更新") updatable++;
                else if (row.Status == "已是最新") latest++;
                else if (row.Status == "查询失败") failed++;
            }
            if (total == 0)
            {
                _summaryLabel.Text = "共 0 个插件";
            }
            else if (updatable == 0 && latest == 0 && failed == 0)
            {
                _summaryLabel.Text = "共 " + total + " 个插件";
            }
            else
            {
                _summaryLabel.Text = "共 " + total + " 个 · 可更新 " + updatable + " · 已是最新 " + latest + " · 查询失败 " + failed;
            }
        }

        private async Task CheckUpdatesAsync()
        {
            if (_busy) return;
            if (_list.Items.Count == 0)
            {
                ShowInfo("当前没有已安装的插件，无法检查更新。");
                return;
            }

            CancellationTokenSource cts = new CancellationTokenSource();
            _cts = cts;
            _busy = true;
            UpdateButtons();
            _log.AppendInfo("正在向 npm registry 查询已安装插件的最新版本...");

            SemaphoreSlim gate = new SemaphoreSlim(4, 4);
            try
            {
                List<Task> tasks = new List<Task>();
                for (int i = 0; i < _list.Items.Count; i++)
                {
                    ListViewItem item = _list.Items[i];
                    PluginRow row = item.Tag as PluginRow;
                    if (row == null) continue;
                    tasks.Add(CheckOneAsync(item, row, gate, cts.Token));
                }
                await Task.WhenAll(tasks);

                if (cts.IsCancellationRequested)
                {
                    _log.AppendInfo("已取消检查更新。");
                }
                else
                {
                    UpdateSummary();
                    int updatable = 0;
                    int latest = 0;
                    int failed = 0;
                    for (int i = 0; i < _list.Items.Count; i++)
                    {
                        PluginRow row = _list.Items[i].Tag as PluginRow;
                        if (row == null) continue;
                        if (row.Status == "可更新") updatable++;
                        else if (row.Status == "已是最新") latest++;
                        else if (row.Status == "查询失败") failed++;
                    }
                    string summary = "检查更新完成：共 " + _list.Items.Count + " 个，可更新 " + updatable +
                                     " 个，已是最新 " + latest + " 个，查询失败 " + failed + " 个。";
                    if (failed == _list.Items.Count) _log.AppendError(summary + " 请检查网络连接或稍后重试。");
                    else _log.AppendSuccess(summary);
                }
            }
            catch (Exception ex)
            {
                _log.AppendError("检查更新失败：" + ex.Message);
            }
            finally
            {
                gate.Dispose();
                if (ReferenceEquals(_cts, cts))
                {
                    _busy = false;
                    _cts = null;
                    UpdateButtons();
                }
                cts.Dispose();
            }
        }

        private async Task CheckOneAsync(ListViewItem item, PluginRow row, SemaphoreSlim gate, CancellationToken cancellationToken)
        {
            try
            {
                await gate.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                row.Status = "已取消";
                Post(delegate { ApplyRow(item, row); UpdateSummary(); });
                return;
            }

            try
            {
                string latest;
                try
                {
                    latest = await Context.GetPluginLatestVersionAsync(row.Name, true, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    row.Status = "已取消";
                    Post(delegate { ApplyRow(item, row); UpdateSummary(); });
                    return;
                }
                catch
                {
                    row.Latest = string.Empty;
                    row.Status = "查询失败";
                    Post(delegate { ApplyRow(item, row); UpdateSummary(); });
                    return;
                }

                row.Latest = latest;
                row.Status = IsNewer(latest, row.Current) ? "可更新" : "已是最新";
                Post(delegate { ApplyRow(item, row); UpdateSummary(); });
            }
            finally
            {
                gate.Release();
            }
        }

        private static bool IsNewer(string latest, string current)
        {
            if (string.IsNullOrWhiteSpace(latest)) return false;
            if (string.IsNullOrWhiteSpace(current) || current == "?") return true;
            SemVer latestVersion;
            SemVer currentVersion;
            if (SemVer.TryParse(latest.Trim(), out latestVersion) && SemVer.TryParse(current.Trim(), out currentVersion))
            {
                return latestVersion.CompareTo(currentVersion) > 0;
            }
            return !string.Equals(latest.Trim(), current.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static void ApplyRow(ListViewItem item, PluginRow row)
        {
            if (item == null || item.ListView == null) return;
            item.SubItems[1].Text = row.Current;
            item.SubItems[2].Text = string.IsNullOrEmpty(row.Latest) ? "—" : row.Latest;
            item.SubItems[3].Text = row.Status;
            if (row.Status == "可更新") item.SubItems[3].ForeColor = Theme.Warning;
            else if (row.Status == "已是最新") item.SubItems[3].ForeColor = Theme.Success;
            else if (row.Status == "查询失败") item.SubItems[3].ForeColor = Theme.Danger;
            else item.SubItems[3].ForeColor = Theme.Muted;
        }

        private void OnInstallClick(object sender, EventArgs e)
        {
            if (_busy) return;
            string input = PromptDialog.Show(FindForm(), "安装插件", "输入要安装到 profile " + LauncherOptions.Profile + " 的插件包名，可带版本号。\r\n例如：dsh-interview 或 pkg@1.2.3", string.Empty, false);
            if (input == null) return;
            input = input.Trim();
            if (!VersionRules.IsValidPackageSpec(input))
            {
                ShowError("插件包名格式无效。请填写包名，或“包名@版本号 / 标签”，例如 dsh-interview 或 pkg@1.2.3。");
                return;
            }
            _ = ExecutePluginCommandAsync(
                new[] { "plugin", "--profile", LauncherOptions.Profile, "add", input },
                "安装插件",
                "即将把插件“" + input + "”安装到 profile " + LauncherOptions.Profile + "。",
                true);
        }

        private void OnUpdateLatestClick(object sender, EventArgs e)
        {
            if (_busy) return;
            PluginRow row = SelectedRow();
            if (row == null)
            {
                ShowError("请先在列表中选择一个插件。");
                return;
            }
            _ = ExecutePluginCommandAsync(
                new[] { "plugin", "--profile", LauncherOptions.Profile, "update", row.Name, "--latest" },
                "更新插件到最新版本",
                "插件：" + row.Name + "\r\n当前版本：" + row.Current + "\r\n" + (string.IsNullOrEmpty(row.Latest) ? "最新版本将在执行时由包管理器解析。" : "最新版本：" + row.Latest),
                true);
        }

        private void OnUpdateVersionClick(object sender, EventArgs e)
        {
            if (_busy) return;
            PluginRow row = SelectedRow();
            if (row == null)
            {
                ShowError("请先在列表中选择一个插件。");
                return;
            }
            string input = PromptDialog.Show(FindForm(), "更新到指定版本", "插件：" + row.Name + "（当前版本 " + row.Current + "）\r\n输入目标版本号，例如 0.4.23 或 v0.4.23-rc.1。", string.Empty, false);
            if (input == null) return;
            string normalized;
            if (!VersionRules.TryNormalizeVersion(input, out normalized))
            {
                ShowError("版本号格式不合法。正确格式为 主版本.次版本.补丁版本，例如 0.4.23，可带预发布/构建标记（如 0.4.23-rc.1）。");
                return;
            }
            string extra = string.Equals(normalized, row.Current, StringComparison.OrdinalIgnoreCase)
                ? "\r\n\r\n提示：输入版本与当前版本相同，继续执行不会改变已安装版本。"
                : string.Empty;
            _ = ExecutePluginCommandAsync(
                new[] { "plugin", "--profile", LauncherOptions.Profile, "update", row.Name + "@" + normalized },
                "更新插件到指定版本",
                "插件：" + row.Name + "\r\n当前版本：" + row.Current + "\r\n目标版本：" + normalized + extra,
                true);
        }

        private void OnRemoveClick(object sender, EventArgs e)
        {
            if (_busy) return;
            PluginRow row = SelectedRow();
            if (row == null)
            {
                ShowError("请先在列表中选择一个插件。");
                return;
            }
            _ = ExecutePluginCommandAsync(
                new[] { "plugin", "--profile", LauncherOptions.Profile, "remove", row.Name },
                "卸载插件",
                "即将从 profile " + LauncherOptions.Profile + " 卸载插件“" + row.Name + "”（当前版本 " + row.Current + "）。",
                true);
        }

        private void OnUpdateAllClick(object sender, EventArgs e)
        {
            if (_busy) return;
            _ = ExecutePluginCommandAsync(
                new[] { "plugin", "--profile", LauncherOptions.Profile, "update" },
                "更新全部插件",
                "即将更新 profile " + LauncherOptions.Profile + " 中的全部插件依赖。",
                true);
        }

        private async Task<int> ExecutePluginCommandAsync(string[] arguments, string actionTitle, string confirmText, bool reloadAfter)
        {
            if (_busy) return -1;
            LaunchSpec spec;
            try
            {
                spec = Context.CreateDshLaunch(arguments);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
                return -1;
            }

            string message = confirmText + "\r\n\r\n将执行：\r\n" + FormatCommandForConfirm(spec.GetDisplayText()) + "\r\n\r\n";
            List<string> activeWebPorts = ActiveWebPorts();
            if (activeWebPorts.Count > 0)
            {
                message += "提示：Web 服务正在运行（端口 " + string.Join("、", activeWebPorts.ToArray()) + "），建议先停止服务再修改插件。仍要继续吗？";
            }
            else
            {
                message += "确定继续吗？";
            }
            if (!Confirm(message, actionTitle)) return -1;

            CancellationTokenSource cts = new CancellationTokenSource();
            _cts = cts;
            _busy = true;
            UpdateButtons();
            _log.AppendInfo(actionTitle);
            _log.AppendMuted("命令：" + spec.GetDisplayText());

            int exitCode = -1;
            bool canceled = false;
            try
            {
                exitCode = await ProcessRunner.RunAsync(
                    spec,
                    delegate(string line) { Post(delegate { _log.AppendOutput(line); }); },
                    delegate(string line) { Post(delegate { _log.AppendError(line); }); },
                    cts.Token);
                canceled = cts.IsCancellationRequested;
            }
            catch (Exception ex)
            {
                _log.AppendError("无法执行命令：" + ex.Message);
                exitCode = -2;
            }

            if (ReferenceEquals(_cts, cts))
            {
                _busy = false;
                _cts = null;
            }
            cts.Dispose();
            UpdateButtons();

            if (canceled)
            {
                _log.AppendInfo(actionTitle + " 已取消。");
                return exitCode;
            }
            if (exitCode == 0)
            {
                _log.AppendSuccess(actionTitle + " 完成（退出码 0）。");
            }
            else
            {
                _log.AppendError(actionTitle + " 失败，返回码 " + exitCode + "。请查看上方命令输出。");
            }

            if (reloadAfter)
            {
                await LoadPluginsAsync(false);
            }
            if (exitCode != 0)
            {
                ShowError(actionTitle + "失败，返回码 " + exitCode + "。\r\n请查看“操作日志”中的命令输出。");
            }
            return exitCode;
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

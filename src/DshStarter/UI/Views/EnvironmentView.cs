using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DshStarter.Core;

namespace DshStarter.UI.Views
{
    public sealed class EnvironmentView : PageView
    {
        private readonly LogBox _envLog;
        private readonly Label _latestLabel;
        private readonly RButton _refreshEnv;
        private readonly RButton _checkLatest;
        private readonly RButton _installLatest;
        private readonly RButton _installVersion;
        private readonly RButton _uninstall;
        private readonly RButton _dumpConfig;
        private readonly RButton _clearCache;
        private readonly RButton _cancelOp;
        private readonly LogBox _log;

        private CancellationTokenSource _cts;
        private bool _busy;
        private string _latestVersion;

        public EnvironmentView(LauncherContext context) : base(context)
        {
            _envLog = new LogBox();
            _latestLabel = new Label
            {
                Font = Theme.Font(8.5f),
                ForeColor = Theme.Muted,
                BackColor = Color.White,
                AutoSize = false,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                Height = 20,
                Text = "dsh 最新版本：未查询",
                UseMnemonic = false
            };
            _refreshEnv = Ui.Button("刷新", ButtonKind.Secondary, 72, Color.White, 30);
            _refreshEnv.Click += async delegate { await RefreshEnvironmentAsync(true); };
            _checkLatest = Ui.Button("检查最新版本", ButtonKind.Secondary, 108);
            _checkLatest.Click += async delegate { await CheckLatestAsync(); };
            _installLatest = Ui.Button("安装最新版", ButtonKind.Primary, 104);
            _installLatest.Click += OnInstallLatestClick;
            _installVersion = Ui.Button("安装指定版本...", ButtonKind.Secondary, 120);
            _installVersion.Click += OnInstallVersionClick;
            _uninstall = Ui.Button("卸载 dsh...", ButtonKind.Secondary, 96);
            _uninstall.Click += OnUninstallClick;
            _dumpConfig = Ui.Button("查看组合配置", ButtonKind.Secondary, 108);
            _dumpConfig.Click += async delegate { await DumpConfigAsync(); };
            _clearCache = Ui.Button("清空缓存", ButtonKind.Secondary, 88);
            _clearCache.Click += async delegate { await ClearCacheAsync(); };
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
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.Controls.Add(BuildEnvCard(), 0, 0);
            root.Controls.Add(BuildActionsCard(), 0, 1);
            root.Controls.Add(BuildLogCard(), 0, 2);
            Controls.Add(root);
        }

        private Control BuildEnvCard()
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Height = 264,
                Padding = new Padding(14, 12, 14, 12),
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

            Label title = Ui.Title("环境自检");
            title.Margin = new Padding(0, 2, 0, 6);
            layout.Controls.Add(title, 0, 0);
            _refreshEnv.Margin = new Padding(0, 0, 0, 6);
            layout.Controls.Add(_refreshEnv, 1, 0);
            Panel host = Ui.LogHost(_envLog);
            host.Margin = new Padding(0);
            layout.Controls.Add(host, 0, 1);
            layout.SetColumnSpan(host, 2);
            card.Controls.Add(layout);
            return card;
        }

        private Control BuildActionsCard()
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Height = 176,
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

            Label title = Ui.Title("dsh 安装与维护");
            title.Margin = new Padding(0, 0, 0, 0);
            content.Controls.Add(title, 0, 0);
            Label subtitle = Ui.CardMuted("安装或更新全局 npm 包 @deepseek-ai/dsh；卸载不会删除 DSH_HOME 下的配置、会话与工作区。");
            subtitle.Margin = new Padding(0, 2, 0, 4);
            content.Controls.Add(subtitle, 0, 1);

            FlowLayoutPanel row1 = Ui.Row();
            row1.Dock = DockStyle.Fill;
            row1.Margin = new Padding(0, 2, 0, 0);
            row1.Controls.Add(_installLatest);
            row1.Controls.Add(_installVersion);
            row1.Controls.Add(_uninstall);
            row1.Controls.Add(_cancelOp);
            content.Controls.Add(row1, 0, 2);

            FlowLayoutPanel row2 = Ui.Row();
            row2.Dock = DockStyle.Fill;
            row2.Margin = new Padding(0, 4, 0, 0);
            row2.Controls.Add(_checkLatest);
            row2.Controls.Add(_dumpConfig);
            row2.Controls.Add(_clearCache);
            content.Controls.Add(row2, 0, 3);

            _latestLabel.Margin = new Padding(0, 4, 0, 0);
            content.Controls.Add(_latestLabel, 0, 4);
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
            Label title = Ui.Title("维护日志");
            title.Margin = new Padding(0, 0, 0, 6);
            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(Ui.LogHost(_log), 0, 1);
            card.Controls.Add(layout);
            return card;
        }

        public override void RefreshState()
        {
            RefreshReport();
            UpdateLatestLabel();
            UpdateButtons();
        }

        private void RefreshReport()
        {
            _envLog.Clear();
            _envLog.AppendOutput(Context.BuildEnvironmentReport());
            _envLog.ScrollToHome();
        }

        private void UpdateLatestLabel()
        {
            if (string.IsNullOrEmpty(_latestVersion))
            {
                _latestLabel.Text = "dsh 最新版本：未查询";
                return;
            }
            string text = "dsh 最新版本：" + _latestVersion;
            if (Context.Dsh != null && Context.Dsh.Available && !string.IsNullOrEmpty(Context.Dsh.Version))
            {
                SemVer latest;
                SemVer current;
                if (SemVer.TryParse(_latestVersion, out latest) && SemVer.TryParse(Context.Dsh.Version, out current))
                {
                    if (latest.CompareTo(current) == 0) text += "（当前已是最新）";
                    else if (latest.CompareTo(current) > 0) text += "（当前 " + Context.Dsh.Version + "，可更新）";
                    else text += "（当前 " + Context.Dsh.Version + "）";
                }
                else
                {
                    text += "（当前 " + Context.Dsh.Version + "）";
                }
            }
            _latestLabel.Text = text;
        }

        private void UpdateButtons()
        {
            bool idle = !_busy;
            _refreshEnv.Enabled = idle;
            _checkLatest.Enabled = idle;
            _installLatest.Enabled = idle;
            _installVersion.Enabled = idle;
            _uninstall.Enabled = idle && Context.Dsh != null && Context.Dsh.Available;
            _dumpConfig.Enabled = idle && Context.Dsh != null && Context.Dsh.Available;
            _clearCache.Enabled = idle;
            _cancelOp.Enabled = _busy && _cts != null && !_cts.IsCancellationRequested;
        }

        private void BeginBusy(CancellationTokenSource cts)
        {
            _cts = cts;
            _busy = true;
            UpdateButtons();
        }

        private void EndBusy(CancellationTokenSource cts)
        {
            if (ReferenceEquals(_cts, cts))
            {
                _busy = false;
                _cts = null;
            }
            UpdateButtons();
        }

        private async Task RefreshEnvironmentAsync(bool userInitiated)
        {
            if (_busy) return;
            _busy = true;
            _cts = null;
            UpdateButtons();
            try
            {
                await Task.Run(delegate { Context.RefreshEnvironment(); });
                RefreshReport();
                UpdateLatestLabel();
                if (userInitiated) _log.AppendSuccess("环境信息已刷新。");
            }
            catch (Exception ex)
            {
                _log.AppendError("刷新环境信息失败：" + ex.Message);
            }
            finally
            {
                _busy = false;
                _cts = null;
                UpdateButtons();
            }
        }

        private async Task CheckLatestAsync()
        {
            if (_busy) return;
            CancellationTokenSource cts = new CancellationTokenSource();
            BeginBusy(cts);
            _log.AppendInfo("正在向 npm registry 查询 " + LauncherOptions.PackageName + " 的最新版本...");
            try
            {
                string latest = await Context.GetDshLatestVersionAsync(false, cts.Token);
                _latestVersion = latest;
                UpdateLatestLabel();
                _log.AppendSuccess("查询完成：" + _latestLabel.Text);
            }
            catch (OperationCanceledException)
            {
                _log.AppendInfo("已取消查询最新版本。");
            }
            catch (Exception ex)
            {
                _latestLabel.Text = "dsh 最新版本：查询失败";
                _log.AppendError("查询最新版本失败：" + ex.Message);
            }
            finally
            {
                EndBusy(cts);
                cts.Dispose();
            }
        }

        private void OnInstallLatestClick(object sender, EventArgs e)
        {
            if (_busy) return;
            _ = ExecuteNpmActionAsync(
                DshCommands.BuildNpmInstallLatestArguments().ToArray(),
                "安装最新版 dsh",
                "即将安装 " + LauncherOptions.PackageName + " 的最新版本。\r\n当前版本：" + CurrentDshVersion(),
                true);
        }

        private void OnInstallVersionClick(object sender, EventArgs e)
        {
            if (_busy) return;
            string input = PromptDialog.Show(FindForm(), "安装指定版本 dsh",
                "输入要安装的版本号，格式为主版本.次版本.补丁版本，可带预发布/构建标记。\r\n例如：0.3.0-rc.1、v1.0.0+build.1，也可以直接粘贴 @deepseek-ai/dsh@版本号。",
                string.Empty, false);
            if (input == null) return;
            string normalized;
            if (!VersionRules.TryNormalizeVersion(input, out normalized))
            {
                ShowError("版本号格式不合法。正确格式为 主版本.次版本.补丁版本，例如 0.3.0-rc.1，可带预发布/构建标记。");
                return;
            }
            _ = ExecuteNpmActionAsync(
                DshCommands.BuildNpmInstallVersionArguments(normalized).ToArray(),
                "安装指定版本 dsh",
                "即将安装 " + LauncherOptions.PackageName + "@" + normalized + "。\r\n当前版本：" + CurrentDshVersion(),
                true);
        }

        private void OnUninstallClick(object sender, EventArgs e)
        {
            if (_busy) return;
            if (Context.Dsh == null || !Context.Dsh.Available)
            {
                ShowInfo("当前未检测到已安装的 dsh，无需卸载。");
                return;
            }
            _ = ExecuteNpmActionAsync(
                DshCommands.BuildNpmUninstallArguments().ToArray(),
                "卸载 dsh",
                "即将执行 npm uninstall -g " + LauncherOptions.PackageName + "。\r\n\r\n" +
                "说明：仅卸载全局 npm 包，不会删除 " + Context.Options.DshHome + " 下的配置、会话与工作区。\r\n" +
                "如正在运行 dsh 或 Web 服务，建议先停止它们。",
                true);
        }

        private string CurrentDshVersion()
        {
            if (Context.Dsh != null && Context.Dsh.Available)
            {
                return string.IsNullOrEmpty(Context.Dsh.Version) ? "未知" : Context.Dsh.Version;
            }
            return "未安装";
        }

        private async Task<bool> ExecuteNpmActionAsync(string[] arguments, string actionTitle, string confirmText, bool refreshAfter)
        {
            if (_busy) return false;
            LaunchSpec spec;
            try
            {
                spec = Context.CreateNpmLaunch(arguments);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
                return false;
            }

            string message = confirmText + "\r\n\r\n将执行：\r\n" + FormatCommandForConfirm(spec.GetDisplayText()) + "\r\n\r\n";
            List<string> activeWebPorts = new List<string>();
            List<WebServiceInfo> services = Context.Web.Services;
            for (int i = 0; i < services.Count; i++)
            {
                if (services[i].State == WebState.Starting || services[i].State == WebState.Running)
                {
                    activeWebPorts.Add(services[i].Port.ToString());
                }
            }
            if (activeWebPorts.Count > 0)
            {
                message += "提示：Web 服务正在运行（端口 " + string.Join("、", activeWebPorts.ToArray()) + "），安装或更新期间可能会影响正在运行的 dsh。仍要继续吗？";
            }
            else
            {
                message += "确定继续吗？";
            }
            if (!Confirm(message, actionTitle)) return false;

            CancellationTokenSource cts = new CancellationTokenSource();
            BeginBusy(cts);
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

            EndBusy(cts);
            cts.Dispose();

            if (canceled)
            {
                _log.AppendInfo(actionTitle + " 已取消。");
                return false;
            }
            if (exitCode != 0)
            {
                _log.AppendError(actionTitle + " 失败，返回码 " + exitCode + "。请查看上方命令输出。");
                ShowError(actionTitle + "失败，返回码 " + exitCode + "。\r\n请查看“维护日志”中的命令输出。");
                return false;
            }

            _log.AppendSuccess(actionTitle + " 完成，正在刷新环境信息...");
            if (refreshAfter)
            {
                _latestVersion = null;
                await RefreshEnvironmentAfterChangeAsync();
            }
            return true;
        }

        private async Task RefreshEnvironmentAfterChangeAsync()
        {
            if (_busy) return;
            _busy = true;
            _cts = null;
            UpdateButtons();
            try
            {
                await Task.Run(delegate { Context.RefreshEnvironment(); });
                RefreshReport();
                UpdateLatestLabel();
                _log.AppendSuccess("环境信息已刷新。当前 dsh 版本：" + CurrentDshVersion());
            }
            catch (Exception ex)
            {
                _log.AppendError("刷新环境信息失败：" + ex.Message);
            }
            finally
            {
                _busy = false;
                _cts = null;
                UpdateButtons();
            }
        }

        private async Task DumpConfigAsync()
        {
            if (_busy) return;
            LaunchSpec spec;
            try
            {
                spec = Context.CreateDshLaunch(new[] { "--profile", LauncherOptions.Profile, "--dump-config" });
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
                return;
            }

            CancellationTokenSource cts = new CancellationTokenSource();
            BeginBusy(cts);
            _log.AppendInfo("正在读取组合配置（仅展示，不会启动服务）...");
            _log.AppendMuted("命令：" + spec.GetDisplayText());

            CommandOutput output = await Context.RunCaptureAsync(spec, cts.Token);
            EndBusy(cts);
            bool canceled = cts.IsCancellationRequested;
            cts.Dispose();

            if (canceled || output.Canceled)
            {
                _log.AppendInfo("已取消读取组合配置。");
                return;
            }
            if (!output.Started || !string.IsNullOrEmpty(output.StartError))
            {
                _log.AppendError("读取组合配置失败：" + (output.StartError ?? "无法启动命令"));
                ShowError("读取组合配置失败：" + output.StartError);
                return;
            }
            if (output.ExitCode != 0)
            {
                _log.AppendError("读取组合配置失败，返回码 " + output.ExitCode + "。" + (string.IsNullOrWhiteSpace(output.StdErr) ? string.Empty : " " + output.StdErr.Trim()));
                ShowError("读取组合配置失败，返回码 " + output.ExitCode + "。请查看维护日志与下方输出。\r\n\r\n" + Ui.Elide((string.IsNullOrWhiteSpace(output.StdErr) ? output.StdOut : output.StdErr).Trim(), 600));
                return;
            }

            string content = output.StdOut ?? string.Empty;
            _log.AppendSuccess("组合配置已读取，共 " + content.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).Length + " 行，已在窗口中显示。");
            if (string.IsNullOrWhiteSpace(content))
            {
                ShowInfo("命令执行成功，但没有返回任何配置内容。");
                return;
            }
            TextViewerDialog.ShowText(FindForm(), "组合配置 - profile: " + LauncherOptions.Profile, content);
        }

        private async Task ClearCacheAsync()
        {
            if (_busy) return;
            Context.Registry.ClearCache();
            _latestVersion = null;
            _log.AppendSuccess("已清除内存缓存（插件最新版本、dsh 最新版本等）。");
            await RefreshEnvironmentAsync(false);
            _log.AppendSuccess("缓存已清空，环境信息已重新探测。");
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

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DshStarter.Core
{
    public enum WebState
    {
        Stopped,
        Starting,
        Running,
        Stopping,
        Failed
    }

    public enum WebLogLevel
    {
        Info,
        Output,
        Error,
        Success
    }

    public sealed class WebLogEntry
    {
        public int Port;
        public string Text;
        public WebLogLevel Level;
    }

    public sealed class WebServiceManager
    {
        private static readonly Regex UrlRegex = new Regex(@"https?://[^\s""'<>]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex AnsiRegex = new Regex(@"\x1B\[[0-9;?]*[ -/]*[@-~]", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private sealed class ServiceEntry
        {
            public int Port;
            public WebState State;
            public RunningProcess Process;
            public string Url;
        }

        private readonly LauncherContext _context;
        private readonly PortScanner _ports;
        private readonly object _sync = new object();
        private readonly Dictionary<int, ServiceEntry> _services = new Dictionary<int, ServiceEntry>();

        public event Action Changed;
        public event Action<WebLogEntry> LogReceived;

        public WebServiceManager(LauncherContext context)
        {
            _context = context;
            _ports = context.Ports;
        }

        public List<WebServiceInfo> Services
        {
            get
            {
                lock (_sync)
                {
                    List<ServiceEntry> entries = new List<ServiceEntry>(_services.Values);
                    entries.Sort(delegate(ServiceEntry left, ServiceEntry right) { return left.Port.CompareTo(right.Port); });
                    List<WebServiceInfo> result = new List<WebServiceInfo>(entries.Count);
                    for (int i = 0; i < entries.Count; i++) result.Add(ToInfo(entries[i]));
                    return result;
                }
            }
        }

        public int ActiveServiceCount
        {
            get
            {
                lock (_sync)
                {
                    int count = 0;
                    foreach (ServiceEntry entry in _services.Values)
                    {
                        if (IsActiveState(entry.State)) count++;
                    }
                    return count;
                }
            }
        }

        public int ActiveProcessCount
        {
            get
            {
                lock (_sync)
                {
                    int count = 0;
                    foreach (ServiceEntry entry in _services.Values)
                    {
                        if (entry.Process != null && IsActiveState(entry.State)) count++;
                    }
                    return count;
                }
            }
        }

        public bool HasActiveServices
        {
            get { return ActiveServiceCount > 0; }
        }

        public WebServiceInfo FindService(int port)
        {
            lock (_sync)
            {
                ServiceEntry entry;
                return _services.TryGetValue(port, out entry) ? ToInfo(entry) : null;
            }
        }

        public bool IsManagedActive(int port)
        {
            lock (_sync)
            {
                ServiceEntry entry;
                return _services.TryGetValue(port, out entry) && IsActiveState(entry.State);
            }
        }

        public bool TryGetRunningUrl(int port, out string url)
        {
            lock (_sync)
            {
                ServiceEntry entry;
                if (_services.TryGetValue(port, out entry) && entry.State == WebState.Running)
                {
                    url = entry.Url;
                    return true;
                }
            }
            url = null;
            return false;
        }

        public async Task<WebStartResult> StartAsync(int port, bool customPort, bool autoOpen)
        {
            if (!PortRules.IsValid(port))
            {
                return new WebStartResult { Success = false, Message = "端口必须在 1-65535 之间。" };
            }
            if (!System.IO.Directory.Exists(_context.WorkDir))
            {
                return new WebStartResult { Success = false, Message = "工作目录不存在，请先在右上角重新选择工作目录。" };
            }

            ServiceEntry entry;
            lock (_sync)
            {
                ServiceEntry existing;
                if (_services.TryGetValue(port, out existing))
                {
                    if (existing.State == WebState.Starting || existing.State == WebState.Running)
                    {
                        return new WebStartResult
                        {
                            Success = false,
                            AlreadyRunning = true,
                            Message = "端口 " + port + " 上的 Web 服务已在运行。"
                        };
                    }
                    if (existing.State == WebState.Stopping)
                    {
                        return new WebStartResult { Success = false, Message = "端口 " + port + " 上的 Web 服务正在停止，请稍候再试。" };
                    }
                }
                entry = new ServiceEntry
                {
                    Port = port,
                    State = WebState.Starting,
                    Url = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture)
                };
                _services[port] = entry;
            }

            PublishLog(port, "正在端口 " + port + " 检查并启动 Web 服务...", WebLogLevel.Info);
            RaiseChanged();

            List<TcpListenerInfo> occupied = _ports.GetTcpListeners(port);
            if (occupied.Count > 0)
            {
                bool web = await _ports.ProbeHtmlAsync(port, System.Threading.CancellationToken.None);
                string who = DescribeListener(occupied[0]);
                string message = web
                    ? "端口 " + port + " 上已有 Web 界面在运行（" + who + "）。可在端口列表中打开或停止它。"
                    : "端口 " + port + " 已被占用（" + who + "），请更换端口或先关闭占用进程。";
                if (RemoveUnstartedEntry(entry))
                {
                    PublishLog(port, message, WebLogLevel.Error);
                    RaiseChanged();
                }
                return new WebStartResult { Success = false, AlreadyRunning = web, Message = message };
            }

            if (!IsEntryStarting(entry))
            {
                return new WebStartResult { Success = false, Message = "启动已取消。" };
            }

            LaunchSpec spec;
            try
            {
                List<string> arguments = DshCommands.BuildWebArguments(port, customPort, autoOpen);
                spec = _context.CreateDshLaunch(arguments, _context.WorkDir);
            }
            catch (Exception ex)
            {
                if (RemoveUnstartedEntry(entry))
                {
                    PublishLog(port, "无法启动端口 " + port + " 上的 Web 服务: " + ex.Message, WebLogLevel.Error);
                    RaiseChanged();
                }
                return new WebStartResult { Success = false, Message = ex.Message };
            }

            PublishLog(port, "执行: " + spec.GetDisplayText(), WebLogLevel.Info);
            PublishLog(port, "工作目录: " + _context.WorkDir, WebLogLevel.Info);

            RunningProcess running;
            try
            {
                running = await ProcessRunner.StartAsync(
                    spec,
                    delegate(string line) { HandleOutput(entry, line, false); },
                    delegate(string line) { HandleOutput(entry, line, true); });
            }
            catch (Exception ex)
            {
                if (RemoveUnstartedEntry(entry))
                {
                    PublishLog(port, "无法启动端口 " + port + " 上的 Web 服务: " + ex.Message, WebLogLevel.Error);
                    RaiseChanged();
                }
                return new WebStartResult { Success = false, Message = ex.Message };
            }

            bool cancelled = false;
            lock (_sync)
            {
                ServiceEntry current;
                if (!_services.TryGetValue(port, out current) || !ReferenceEquals(current, entry) || entry.State != WebState.Starting)
                {
                    cancelled = true;
                }
                else
                {
                    entry.Process = running;
                }
            }
            if (cancelled)
            {
                try { ProcessCompat.KillTree(running.Process); } catch { }
                return new WebStartResult { Success = false, Message = "启动已取消。" };
            }

            _ = running.Completion.ContinueWith(delegate(Task<int> task)
            {
                int code = TaskResult(task);
                HandleProcessExit(entry, running, code);
            }, TaskScheduler.Default);

            RaiseChanged();

            bool ready = await WaitUntilReadyAsync(entry, running);
            if (!ready)
            {
                lock (_sync)
                {
                    ServiceEntry current;
                    if (!_services.TryGetValue(port, out current) || !ReferenceEquals(current, entry) || entry.State == WebState.Stopping)
                    {
                        return new WebStartResult { Success = false, Message = "启动已取消。" };
                    }
                }
                return new WebStartResult
                {
                    Success = false,
                    Message = "端口 " + port + " 上的 Web 服务进程已退出。请查看下方日志。"
                };
            }

            lock (_sync)
            {
                ServiceEntry current;
                if (!_services.TryGetValue(port, out current) || !ReferenceEquals(current, entry) || entry.State != WebState.Running)
                {
                    return new WebStartResult { Success = false, Message = "启动已取消。" };
                }
            }
            return new WebStartResult { Success = true, Message = null };
        }

        private async Task<bool> WaitUntilReadyAsync(ServiceEntry entry, RunningProcess running)
        {
            int port = entry.Port;
            DateTime deadline = DateTime.UtcNow.AddSeconds(60);
            while (DateTime.UtcNow < deadline)
            {
                if (running.Completion.IsCompleted)
                {
                    int code = await running.Completion;
                    HandleProcessExit(entry, running, code);
                    return false;
                }

                bool html = await _ports.ProbeHtmlAsync(port, System.Threading.CancellationToken.None);
                if (html && !running.Completion.IsCompleted)
                {
                    // dsh 会把带令牌的访问地址打印到输出中，稍等片刻以便捕获该地址，避免打开界面时缺少 token。
                    string placeholder = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture);
                    for (int wait = 0; wait < 10; wait++)
                    {
                        string currentUrl;
                        lock (_sync) { currentUrl = entry.Url; }
                        if (!string.Equals(currentUrl, placeholder, StringComparison.OrdinalIgnoreCase)) break;
                        if (running.Completion.IsCompleted) break;
                        await Task.Delay(150);
                    }

                    bool becameRunning = false;
                    string readyUrl = null;
                    lock (_sync)
                    {
                        ServiceEntry current;
                        if (_services.TryGetValue(port, out current) &&
                            ReferenceEquals(current, entry) &&
                            ReferenceEquals(entry.Process, running) &&
                            entry.State == WebState.Starting)
                        {
                            entry.State = WebState.Running;
                            readyUrl = entry.Url;
                            becameRunning = true;
                        }
                    }
                    if (becameRunning)
                    {
                        PublishLog(port, "Web 服务已在端口 " + port + " 就绪：" + readyUrl, WebLogLevel.Success);
                        RaiseChanged();
                        return true;
                    }
                }

                if (running.Completion.IsCompleted)
                {
                    int code = await running.Completion;
                    HandleProcessExit(entry, running, code);
                    return false;
                }

                await Task.Delay(350);
            }

            if (running.Completion.IsCompleted)
            {
                int code = await running.Completion;
                HandleProcessExit(entry, running, code);
                return false;
            }

            bool runningUnconfirmed = false;
            lock (_sync)
            {
                ServiceEntry current;
                if (_services.TryGetValue(port, out current) &&
                    ReferenceEquals(current, entry) &&
                    ReferenceEquals(entry.Process, running) &&
                    entry.State == WebState.Starting)
                {
                    entry.State = WebState.Running;
                    runningUnconfirmed = true;
                }
            }
            if (!runningUnconfirmed) return false;

            PublishLog(port, "端口 " + port + " 上的 Web 服务进程仍在运行，但 60 秒内未能确认该端口就绪。请稍后刷新端口列表或重试打开界面。", WebLogLevel.Info);
            RaiseChanged();
            return true;
        }

        public async Task StopManagedAsync(int port)
        {
            ServiceEntry entry;
            RunningProcess running = null;
            bool removedWithoutProcess = false;
            bool logStopping = false;
            lock (_sync)
            {
                if (!_services.TryGetValue(port, out entry)) return;
                if (entry.Process == null)
                {
                    _services.Remove(port);
                    removedWithoutProcess = true;
                }
                else
                {
                    running = entry.Process;
                    if (entry.State != WebState.Stopping)
                    {
                        entry.State = WebState.Stopping;
                        logStopping = true;
                    }
                }
            }

            if (removedWithoutProcess)
            {
                RaiseChanged();
                return;
            }

            if (logStopping)
            {
                PublishLog(port, "正在停止端口 " + port + " 上的 Web 服务...", WebLogLevel.Info);
                RaiseChanged();
            }

            await running.StopAsync();
            int code = 0;
            try { code = await running.Completion; } catch { }
            HandleProcessExit(entry, running, code);
        }

        public async Task StopAllManagedAsync()
        {
            List<int> ports = new List<int>();
            lock (_sync)
            {
                foreach (int port in _services.Keys) ports.Add(port);
            }
            if (ports.Count == 0) return;

            List<Task> tasks = new List<Task>(ports.Count);
            for (int i = 0; i < ports.Count; i++) tasks.Add(StopManagedAsync(ports[i]));
            await Task.WhenAll(tasks.ToArray());
        }

        public async Task<bool> StopExternalAsync(int pid, int port)
        {
            try
            {
                using (Process process = Process.GetProcessById(pid))
                {
                    if (!PortScanner.IsNodeImage(process.ProcessName)) return false;
                    ProcessCompat.KillTree(process);
                }
            }
            catch
            {
                return false;
            }

            for (int i = 0; i < 12; i++)
            {
                await Task.Delay(250);
                if (_ports.GetNodeListeners(port).Count == 0) return true;
            }
            return _ports.GetNodeListeners(port).Count == 0;
        }

        private void HandleProcessExit(ServiceEntry entry, RunningProcess running, int exitCode)
        {
            bool expectedStop;
            lock (_sync)
            {
                if (!ReferenceEquals(entry.Process, running)) return;
                entry.Process = null;
                expectedStop = entry.State == WebState.Stopping;
                if (expectedStop)
                {
                    ServiceEntry current;
                    if (_services.TryGetValue(entry.Port, out current) && ReferenceEquals(current, entry))
                    {
                        _services.Remove(entry.Port);
                    }
                }
                else
                {
                    entry.State = WebState.Failed;
                }
            }

            if (expectedStop)
            {
                PublishLog(entry.Port, "端口 " + entry.Port + " 上的 Web 服务已停止。", WebLogLevel.Success);
            }
            else
            {
                PublishLog(entry.Port, "端口 " + entry.Port + " 上的 Web 服务进程已退出（退出码 " + exitCode + "）。", WebLogLevel.Error);
            }
            RaiseChanged();
        }

        private bool IsEntryStarting(ServiceEntry entry)
        {
            lock (_sync)
            {
                ServiceEntry current;
                return _services.TryGetValue(entry.Port, out current) &&
                       ReferenceEquals(current, entry) &&
                       entry.State == WebState.Starting;
            }
        }

        private bool RemoveUnstartedEntry(ServiceEntry entry)
        {
            bool removed = false;
            lock (_sync)
            {
                ServiceEntry current;
                if (_services.TryGetValue(entry.Port, out current) &&
                    ReferenceEquals(current, entry) &&
                    entry.Process == null &&
                    entry.State == WebState.Starting)
                {
                    _services.Remove(entry.Port);
                    removed = true;
                }
            }
            return removed;
        }

        private void HandleOutput(ServiceEntry entry, string line, bool isError)
        {
            string clean = AnsiRegex.Replace(line ?? string.Empty, string.Empty).TrimEnd('\r');
            if (!isError) TryCaptureUrl(entry, clean);
            PublishLog(entry.Port, clean, isError ? WebLogLevel.Error : WebLogLevel.Output);
        }

        private void TryCaptureUrl(ServiceEntry entry, string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            MatchCollection matches = UrlRegex.Matches(line);
            if (matches.Count == 0) return;
            int port = entry.Port;
            string chosen = null;
            for (int i = 0; i < matches.Count; i++)
            {
                string value = matches[i].Value.TrimEnd('.', ',', ';', ')', ']');
                if (value.IndexOf(":" + port, StringComparison.Ordinal) >= 0)
                {
                    chosen = value;
                    break;
                }
                if (chosen == null) chosen = value;
            }
            if (chosen != null)
            {
                lock (_sync)
                {
                    ServiceEntry current;
                    if (_services.TryGetValue(port, out current) && ReferenceEquals(current, entry))
                    {
                        entry.Url = chosen;
                    }
                }
            }
        }

        private static WebServiceInfo ToInfo(ServiceEntry entry)
        {
            return new WebServiceInfo
            {
                Port = entry.Port,
                State = entry.State,
                Url = entry.Url,
                IsManaged = true
            };
        }

        private static bool IsActiveState(WebState state)
        {
            return state == WebState.Starting || state == WebState.Running || state == WebState.Stopping;
        }

        private static string DescribeListener(TcpListenerInfo listener)
        {
            string image = string.IsNullOrEmpty(listener.Image) ? "未知进程" : listener.Image;
            return "PID " + listener.Pid + "，进程 " + image;
        }

        private static int TaskResult(Task<int> task)
        {
            try { return task.Result; } catch { return -1; }
        }

        private void PublishLog(int port, string text, WebLogLevel level)
        {
            Action<WebLogEntry> handler = LogReceived;
            if (handler != null)
            {
                try
                {
                    handler(new WebLogEntry { Port = port, Text = text, Level = level });
                }
                catch
                {
                }
            }
        }

        private void RaiseChanged()
        {
            Action handler = Changed;
            if (handler != null)
            {
                try { handler(); } catch { }
            }
        }
    }
}

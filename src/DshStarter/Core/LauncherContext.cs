using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DshStarter.Core
{
    public sealed class LauncherContext
    {
        public LauncherOptions Options { get; private set; }
        public SettingsStore SettingsStore { get; private set; }
        public AppSettings Settings { get; private set; }
        public string SettingsError { get; private set; }
        public NodeInfo Node { get; private set; }
        public DshInstallation Dsh { get; private set; }
        public bool IsAdmin { get; private set; }
        public string WorkDir { get; private set; }
        public PortScanner Ports { get; private set; }
        public RegistryClient Registry { get; private set; }
        public PluginService Plugins { get; private set; }
        public WebServiceManager Web { get; private set; }

        public event Action EnvironmentChanged;

        public LauncherContext()
        {
            Options = new LauncherOptions();
            SettingsStore = new SettingsStore(Options.SettingsFile);
            Settings = SettingsStore.Load(out string loadError);
            SettingsError = loadError;
            Ports = new PortScanner();
            Registry = new RegistryClient();
            Plugins = new PluginService(this);
            RefreshEnvironmentCore();
            Web = new WebServiceManager(this);
        }

        private void RefreshEnvironmentCore()
        {
            NodeLocator locator = new NodeLocator(Options, Settings);
            Node = locator.Probe(true);
            Dsh = new DshLocator().Resolve(Node, Settings, Options);
            IsAdmin = Options.IsAdmin;
            WorkDir = Options.ResolveWorkDir(Settings.WorkDir);
        }

        public void RefreshEnvironment()
        {
            RefreshEnvironmentCore();
            RaiseEnvironmentChanged();
        }

        public string UpdateSettings(AppSettings updated)
        {
            if (updated == null) throw new ArgumentNullException("updated");
            Settings = updated;
            string error = null;
            try
            {
                SettingsStore.Save(Settings);
            }
            catch (Exception ex)
            {
                error = "保存设置失败: " + ex.Message;
            }
            RefreshEnvironmentCore();
            RaiseEnvironmentChanged();
            return error;
        }

        public string SetWorkDir(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory)) return "目录不能为空。";
            string full;
            try
            {
                if (!Directory.Exists(directory)) return "目录不存在: " + directory;
                full = Path.GetFullPath(directory);
            }
            catch (Exception ex)
            {
                return "目录无效: " + ex.Message;
            }

            Settings.WorkDir = full;
            WorkDir = full;
            string error = null;
            try
            {
                SettingsStore.Save(Settings);
            }
            catch (Exception ex)
            {
                error = "保存设置失败: " + ex.Message;
            }
            RaiseEnvironmentChanged();
            return error;
        }

        private void RaiseEnvironmentChanged()
        {
            Action handler = EnvironmentChanged;
            if (handler != null) handler();
        }

        public LaunchSpec CreateDshLaunch(IEnumerable<string> dshArguments, string workingDirectory = null)
        {
            if (Dsh == null || !Dsh.Available)
            {
                throw new InvalidOperationException(
                    !string.IsNullOrEmpty(Dsh == null ? null : Dsh.Error)
                        ? Dsh.Error
                        : "当前未安装 dsh（@deepseek-ai/dsh）。请先在“安装与环境”页面安装。");
            }

            string cwd = ResolveWorkingDirectory(workingDirectory);
            List<string> userArguments = dshArguments == null ? new List<string>() : new List<string>(dshArguments);
            LaunchSpec spec = new LaunchSpec { WorkingDirectory = cwd };

            if (Dsh.CanRunDirect)
            {
                if (Node == null || !Node.Found)
                {
                    throw new InvalidOperationException("未找到可用的 Node.js，无法启动 dsh。");
                }
                spec.FileName = Node.Path;
                spec.Arguments.Add(Dsh.BinJsPath);
                spec.Arguments.AddRange(userArguments);
            }
            else if (!string.IsNullOrEmpty(Dsh.ShimPath))
            {
                spec.FileName = GetComSpec();
                spec.RawArguments = "/d /s /c \"" + "chcp 65001>nul & call " +
                                    BuildBatchCall(Dsh.ShimPath, userArguments) + "\"";
            }
            else
            {
                throw new InvalidOperationException("dsh 安装信息不完整，无法启动。");
            }

            ApplyChildPath(spec, true);
            spec.DisplayText = BuildDshDisplay(userArguments);
            return spec;
        }

        public LaunchSpec CreateNpmLaunch(IEnumerable<string> npmArguments, string workingDirectory = null)
        {
            if (Node == null || !Node.Found)
            {
                throw new InvalidOperationException("未找到可用的 Node.js，无法使用 npm。");
            }
            NpmInfo npm = Node.Npm;
            if (npm == null || !npm.Found)
            {
                throw new InvalidOperationException(
                    npm != null && !string.IsNullOrEmpty(npm.Error)
                        ? npm.Error
                        : "未找到 npm，无法安装、更新或卸载 dsh。");
            }

            string cwd = ResolveWorkingDirectory(workingDirectory);
            List<string> userArguments = npmArguments == null ? new List<string>() : new List<string>(npmArguments);
            LaunchSpec spec = new LaunchSpec { WorkingDirectory = cwd };

            if (!string.IsNullOrEmpty(npm.CliJsPath))
            {
                spec.FileName = Node.Path;
                spec.Arguments.Add(npm.CliJsPath);
                spec.Arguments.AddRange(userArguments);
            }
            else if (!string.IsNullOrEmpty(npm.ExePath))
            {
                spec.FileName = npm.ExePath;
                spec.Arguments.AddRange(userArguments);
            }
            else if (!string.IsNullOrEmpty(npm.CmdPath))
            {
                spec.FileName = GetComSpec();
                spec.RawArguments = "/d /s /c \"" + "chcp 65001>nul & call " +
                                    BuildBatchCall(npm.CmdPath, userArguments) + "\"";
            }
            else
            {
                throw new InvalidOperationException("npm 安装信息不完整，无法执行。");
            }

            ApplyChildPath(spec, true);
            spec.DisplayText = "npm " + ArgumentQuoting.Build(userArguments);
            return spec;
        }

        public LaunchSpec CreateShellLaunch(string command, string workingDirectory)
        {
            if (string.IsNullOrWhiteSpace(command)) throw new InvalidOperationException("命令不能为空。");
            string cwd = ResolveWorkingDirectory(workingDirectory);
            LaunchSpec spec = new LaunchSpec
            {
                FileName = GetComSpec(),
                WorkingDirectory = cwd,
                RawArguments = "/d /s /c \"" + "chcp 65001>nul & " + command.Trim() + "\"",
                DisplayText = command.Trim()
            };
            ApplyChildPath(spec, true);
            return spec;
        }

        private string ResolveWorkingDirectory(string workingDirectory)
        {
            string cwd = string.IsNullOrWhiteSpace(workingDirectory) ? WorkDir : workingDirectory;
            if (string.IsNullOrWhiteSpace(cwd) || !Directory.Exists(cwd))
            {
                throw new InvalidOperationException("工作目录不存在: " + (cwd ?? string.Empty));
            }
            return cwd;
        }

        private void ApplyChildPath(LaunchSpec spec, bool includeDshDirectory)
        {
            List<string> prepend = new List<string>();
            if (Node != null && Node.Found && !string.IsNullOrEmpty(Node.Path))
            {
                AddDirectory(prepend, Path.GetDirectoryName(Node.Path));
            }
            if (Node != null && Node.Npm != null)
            {
                if (!string.IsNullOrEmpty(Node.Npm.ExePath)) AddDirectory(prepend, Path.GetDirectoryName(Node.Npm.ExePath));
                if (!string.IsNullOrEmpty(Node.Npm.CmdPath)) AddDirectory(prepend, Path.GetDirectoryName(Node.Npm.CmdPath));
            }
            if (includeDshDirectory && Dsh != null && !string.IsNullOrEmpty(Dsh.ShimPath))
            {
                AddDirectory(prepend, Path.GetDirectoryName(Dsh.ShimPath));
            }

            string existing = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            StringBuilder builder = new StringBuilder();
            foreach (string directory in prepend)
            {
                builder.Append(directory).Append(';');
            }
            builder.Append(existing);
            spec.Environment["PATH"] = builder.ToString();
        }

        private static void AddDirectory(List<string> list, string directory)
        {
            if (string.IsNullOrWhiteSpace(directory)) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], directory, StringComparison.OrdinalIgnoreCase)) return;
            }
            list.Add(directory);
        }

        private static string GetComSpec()
        {
            string comspec = Environment.GetEnvironmentVariable("ComSpec");
            return string.IsNullOrWhiteSpace(comspec) ? "cmd.exe" : comspec;
        }

        private static string BuildBatchCall(string scriptPath, IEnumerable<string> arguments)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(ArgumentQuoting.Quote(scriptPath));
            if (arguments != null)
            {
                foreach (string argument in arguments)
                {
                    builder.Append(' ').Append(ArgumentQuoting.Quote(argument));
                }
            }
            return builder.ToString();
        }

        private static string BuildDshDisplay(IEnumerable<string> dshArguments)
        {
            List<string> parts = new List<string>();
            parts.Add("dsh");
            if (dshArguments != null)
            {
                foreach (string argument in dshArguments)
                {
                    string value = argument ?? string.Empty;
                    if (value.Length > 160) value = value.Substring(0, 157) + "...";
                    parts.Add(value);
                }
            }
            return string.Join(" ", parts.ConvertAll(ArgumentQuoting.Quote).ToArray());
        }

        public async Task<CommandOutput> RunCaptureAsync(LaunchSpec spec, CancellationToken cancellationToken)
        {
            StringBuilder stdout = new StringBuilder();
            StringBuilder stderr = new StringBuilder();
            object sync = new object();
            try
            {
                int exitCode = await ProcessRunner.RunAsync(
                    spec,
                    delegate(string line) { lock (sync) stdout.AppendLine(line); },
                    delegate(string line) { lock (sync) stderr.AppendLine(line); },
                    cancellationToken).ConfigureAwait(false);

                string outText;
                string errText;
                lock (sync)
                {
                    outText = stdout.ToString();
                    errText = stderr.ToString();
                }
                return new CommandOutput
                {
                    Started = true,
                    ExitCode = exitCode,
                    StdOut = outText,
                    StdErr = errText,
                    Canceled = cancellationToken.IsCancellationRequested
                };
            }
            catch (Exception ex)
            {
                return new CommandOutput
                {
                    Started = false,
                    ExitCode = -1,
                    StartError = ex.Message,
                    StdOut = "",
                    StdErr = "",
                    Canceled = cancellationToken.IsCancellationRequested
                };
            }
        }

        public string BuildEnvironmentReport()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("[权限]");
            builder.AppendLine(IsAdmin
                ? "  当前程序拥有管理员权限，所有功能均可使用。"
                : "  当前程序没有管理员权限，全局 npm 安装等操作可能受影响。");
            builder.AppendLine();
            builder.AppendLine("[dsh]");
            if (Dsh != null && Dsh.Available)
            {
                builder.AppendLine("  真实 CLI : " + (Dsh.CanRunDirect ? Dsh.BinJsPath : Dsh.ShimPath));
                builder.AppendLine("  版本     : " + (string.IsNullOrEmpty(Dsh.Version) ? "未知" : Dsh.Version));
            }
            else
            {
                builder.AppendLine("  真实 CLI : 未安装");
                if (Dsh != null && !string.IsNullOrEmpty(Dsh.Error)) builder.AppendLine("  说明     : " + Dsh.Error);
            }
            builder.AppendLine();
            builder.AppendLine("[Node.js]");
            if (Node != null && Node.Found)
            {
                builder.AppendLine("  版本 : " + (Node.VersionParsed ? Node.DisplayVersion : "无法识别（" + Node.RawVersion + "）"));
                if (Node.VersionParsed && IsNodeBelowMinimum())
                {
                    builder.AppendLine("  提醒 : 低于 " + LauncherOptions.MinimumNodeVersion + "，安装或使用 dsh 时可能会出错。");
                }
                builder.AppendLine("  路径 : " + Node.Path);
            }
            else
            {
                builder.AppendLine("  未找到可用的 Node.js");
            }
            builder.AppendLine("[npm]");
            if (Node != null && Node.Npm != null && Node.Npm.Found)
            {
                builder.AppendLine("  版本 : " + (string.IsNullOrEmpty(Node.Npm.Version) ? "无法读取" : Node.Npm.Version));
                builder.AppendLine("  路径 : " + (!string.IsNullOrEmpty(Node.Npm.CliJsPath) ? Node.Npm.CliJsPath :
                    (!string.IsNullOrEmpty(Node.Npm.ExePath) ? Node.Npm.ExePath : Node.Npm.CmdPath)));
            }
            else
            {
                builder.AppendLine("  未找到 npm");
            }
            builder.AppendLine();
            builder.AppendLine("[环境变量]");
            builder.AppendLine("  DEEPSEEK_BASE_URL = " + (Options.HasApiBaseUrl ? Options.ApiBaseUrl : "未设置"));
            builder.AppendLine("  DEEPSEEK_API_KEY  = " + (Options.HasApiKey ? "已配置" : "未配置"));
            builder.AppendLine("  DSH_HOME          = " + Options.DshHome + (Options.DshHomeFromEnvironment ? "  [来自环境变量]" : "  [使用默认值]"));
            builder.AppendLine();
            builder.AppendLine("[DSH_HOME 数据目录]");
            builder.AppendLine("  " + Options.DshHome + (Directory.Exists(Options.DshHome) ? "  (存在)" : "  (不存在，首次启动时会自动创建)"));
            builder.AppendLine("[Web profile 目录]");
            builder.AppendLine("  " + Options.ProfileDir + (Directory.Exists(Options.ProfileDir) ? "  (存在)" : "  (尚未初始化，首次启动 Web 界面时自动生成)"));
            builder.AppendLine();
            builder.AppendLine("[当前工作目录]");
            builder.AppendLine("  " + WorkDir + (Directory.Exists(WorkDir) ? "  (可用)" : "  (不存在)"));
            builder.AppendLine();
            builder.AppendLine("[设置文件]");
            builder.AppendLine("  " + Options.SettingsFile);
            return builder.ToString();
        }

        public bool IsNodeBelowMinimum()
        {
            if (Node == null || !Node.VersionParsed) return true;
            SemVer actual;
            SemVer minimum;
            if (!SemVer.TryParse(Node.Version, out actual)) return true;
            if (!SemVer.TryParse(LauncherOptions.MinimumNodeVersion, out minimum)) return false;
            return actual.CompareTo(minimum) < 0;
        }

        public async Task<string> GetDshLatestVersionAsync(bool useCache, CancellationToken cancellationToken)
        {
            return await Registry.GetLatestVersionAsync(LauncherOptions.PackageName, useCache, cancellationToken).ConfigureAwait(false);
        }

        public async Task<string> GetDshVersionByTagAsync(string tag, bool useCache, CancellationToken cancellationToken)
        {
            return await Registry.GetTaggedVersionAsync(LauncherOptions.PackageName, tag, useCache, cancellationToken).ConfigureAwait(false);
        }

        public async Task<string> GetPluginLatestVersionAsync(string packageName, bool useCache, CancellationToken cancellationToken)
        {
            return await Registry.GetLatestVersionAsync(packageName, useCache, cancellationToken).ConfigureAwait(false);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DshStarter.Core;

namespace DshStarter.Checks
{
    internal static class Program
    {
        private static int _checks;
        private static int _failures;

        private static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && string.Equals(args[0], "--integration", StringComparison.OrdinalIgnoreCase))
            {
                return RunIntegrationAsync().GetAwaiter().GetResult();
            }
            if (args != null && args.Length > 0 && string.Equals(args[0], "--ui", StringComparison.OrdinalIgnoreCase))
            {
                if (args.Length < 2)
                {
                    Console.WriteLine("用法: DshStarter.Checks.exe --ui <DshStarter.exe> [screenshot-output-directory]");
                    return 2;
                }
                return UiSmoke.Run(args[1], args.Length > 2 ? args[2] : null);
            }
#if NET48
            const string framework = "net48";
#else
            const string framework = "net8.0-windows";
#endif
            Console.WriteLine("DshStarter checks (" + framework + ")");

            CheckSemVer();
            CheckVersionRules();
            CheckNodeVersionExtraction();
            CheckNodeStartupPolicy();
            CheckArgumentQuoting();
            CheckJson();
            CheckPortRules();
            CheckCommandArguments();

            Console.WriteLine();
            Console.WriteLine(_failures == 0
                ? "PASS: " + _checks + " checks"
                : "FAIL: " + _failures + " of " + _checks + " checks failed");
            return _failures == 0 ? 0 : 1;
        }

        private static void Check(string name, bool condition, string detail)
        {
            _checks++;
            if (condition) return;
            _failures++;
            Console.WriteLine("[FAIL] " + name + (string.IsNullOrEmpty(detail) ? string.Empty : " :: " + detail));
        }

        private static void Check(string name, bool condition)
        {
            Check(name, condition, string.Empty);
        }

        private static void CheckSemVer()
        {
            string[] ordered =
            {
                "1.0.0-alpha", "1.0.0-alpha.1", "1.0.0-alpha.beta", "1.0.0-beta",
                "1.0.0-beta.2", "1.0.0-beta.11", "1.0.0-rc.1", "1.0.0",
                "1.0.1", "1.1.0", "2.0.0"
            };
            for (int i = 0; i < ordered.Length - 1; i++)
            {
                SemVer left = null;
                SemVer right = null;
                bool parsed = SemVer.TryParse(ordered[i], out left) && SemVer.TryParse(ordered[i + 1], out right);
                Check("semver parse " + ordered[i] + " / " + ordered[i + 1], parsed);
                if (parsed) Check("semver order " + ordered[i] + " < " + ordered[i + 1], left.CompareTo(right) < 0);
            }

            SemVer build1;
            SemVer build2;
            SemVer.TryParse("1.0.0+build.1", out build1);
            SemVer.TryParse("1.0.0+build.2", out build2);
            Check("semver build metadata ignored", build1.CompareTo(build2) == 0);

            string[] invalid = { "", "1.0", "01.0.0", "1.0.0-", "v1.0.0", "1.0.0.0", "1.0.0+", "1.0.0-01" };
            for (int i = 0; i < invalid.Length; i++)
            {
                SemVer parsed;
                Check("semver invalid " + invalid[i], !SemVer.TryParse(invalid[i], out parsed));
            }
        }

        private static void CheckVersionRules()
        {
            Check("normalize version prefix", VersionRules.NormalizeVersionInput(" @deepseek-ai/dsh@v0.3.0-rc.1 ") == "0.3.0-rc.1");
            Check("normalize quoted version", VersionRules.NormalizeVersionInput("\"v1.0.0+build.1\"") == "1.0.0+build.1");
            Check("normalize plain version", VersionRules.NormalizeVersionInput("0.4.23") == "0.4.23");

            string normalized;
            Check("version validation valid", VersionRules.TryNormalizeVersion("@deepseek-ai/dsh@v0.3.0-rc.1", out normalized) && normalized == "0.3.0-rc.1");
            Check("version validation invalid", !VersionRules.TryNormalizeVersion("1.02.0", out normalized));

            string[] validPackages =
            {
                "dsh-interview", "@linxin666/dsh-web-all", "pkg@1.2.3",
                "@scope/pkg@latest", "pkg@0.4.23-rc.1", "@scope/pkg@1.0.0+build.1"
            };
            for (int i = 0; i < validPackages.Length; i++)
            {
                Check("package valid " + validPackages[i], VersionRules.IsValidPackageSpec(validPackages[i]));
            }
            string[] invalidPackages = { "", "bad pkg", "pkg;calc", "@scope/", "pkg&whoami", "-pkg", "pkg@" };
            for (int i = 0; i < invalidPackages.Length; i++)
            {
                Check("package invalid " + invalidPackages[i], !VersionRules.IsValidPackageSpec(invalidPackages[i]));
            }
        }

        private static void CheckNodeVersionExtraction()
        {
            string version;
            string display;
            Check("node version v prefix", VersionRules.TryExtractNodeVersion("v24.22.3\r\n", out version, out display) && version == "24.22.3" && display == "v24.22.3");
            Check("node version plain", VersionRules.TryExtractNodeVersion("22.1.0", out version, out display) && version == "22.1.0");
            Check("node version prerelease", VersionRules.TryExtractNodeVersion("v24.22.3-rc.1", out version, out display) && version == "24.22.3-rc.1");
            Check("node version garbage", !VersionRules.TryExtractNodeVersion("garbage output", out version, out display));
            Check("node version empty", !VersionRules.TryExtractNodeVersion("", out version, out display));
        }

        private static NodeInfo NodeFor(string version, NodeSource source = NodeSource.Auto)
        {
            return new NodeInfo
            {
                Found = true,
                Version = version,
                DisplayVersion = "v" + version,
                VersionParsed = true,
                RawVersion = "v" + version,
                Source = source
            };
        }

        private static void CheckNodeStartupPolicy()
        {
            NodeCheckDecision missing = StartupCheck.Evaluate(NodeInfo.Missing("not found"));
            Check("node missing warns and continues", missing.Action == NodeCheckAction.WarnAndContinue);
            Check("node missing has prompt title", !string.IsNullOrEmpty(missing.Title) && missing.Title.Contains("未检测到 Node.js"));
            Check("node missing message not detected", missing.Message.Contains("未检测到可用的 Node.js"));
            Check("node missing message guides settings", missing.Message.Contains("如果已安装 Node.js") && missing.Message.Contains("“设置”中配置"));
            Check("node missing message continues", missing.Message.Contains("程序仍会继续启动"));
            Check("node missing message no longer exits", !missing.Message.Contains("程序即将退出"));

            NodeInfo badConfigured = NodeInfo.Missing("Node.js 不存在: C:\\missing\\node.exe", NodeSource.Settings, "C:\\missing\\node.exe");
            NodeCheckDecision badConfiguredDecision = StartupCheck.Evaluate(badConfigured);
            Check("node configured missing warns", badConfiguredDecision.Action == NodeCheckAction.WarnAndContinue);
            Check("node configured missing title", badConfiguredDecision.Title.Contains("未检测到 Node.js"));
            Check("node configured missing mentions settings", badConfiguredDecision.Message.Contains("通过设置配置的 Node.js"));
            Check("node configured missing mentions path", badConfiguredDecision.Message.Contains("C:\\missing\\node.exe"));
            Check("node configured missing continues", badConfiguredDecision.Message.Contains("程序仍会继续启动"));

            NodeCheckDecision auto = StartupCheck.Evaluate(NodeFor("24.22.3"));
            Check("node auto result continues", auto.Action == NodeCheckAction.Continue);
            Check("node auto result always prompts", !string.IsNullOrEmpty(auto.Title) && !string.IsNullOrEmpty(auto.Message));
            Check("node auto result says auto detected", auto.Message.Contains("已自动检测到当前 Node.js"));
            Check("node auto result shows version", auto.Message.Contains("v24.22.3"));
            Check("node auto result says continues", auto.Message.Contains("继续启动"));

            NodeCheckDecision configured = StartupCheck.Evaluate(NodeFor("24.22.3", NodeSource.Settings));
            Check("node settings result continues", configured.Action == NodeCheckAction.Continue);
            Check("node settings result always prompts", !string.IsNullOrEmpty(configured.Title) && !string.IsNullOrEmpty(configured.Message));
            Check("node settings result says detected via settings", configured.Message.Contains("已通过设置检测到当前 Node.js"));
            Check("node settings result not auto wording", !configured.Message.Contains("已自动检测到当前 Node.js"));
            Check("node settings result shows version", configured.Message.Contains("v24.22.3"));

            NodeCheckDecision lower = StartupCheck.Evaluate(NodeFor("24.22.2"));
            Check("node lower warns", lower.Action == NodeCheckAction.WarnAndContinue);
            Check("node lower has prompt title", !string.IsNullOrEmpty(lower.Title));
            Check("node lower says auto detected", lower.Message.Contains("已自动检测到当前 Node.js"));
            Check("node lower shows version", lower.Message.Contains("v24.22.2"));
            Check("node lower message mentions threshold", lower.Message.Contains("低于 24.22.3"));
            Check("node lower message mentions dsh errors", lower.Message.Contains("安装或使用 dsh 时可能会出错"));
            Check("node lower still continues", lower.Message.Contains("继续启动"));

            NodeCheckDecision lowerConfigured = StartupCheck.Evaluate(NodeFor("22.0.0", NodeSource.Settings));
            Check("node settings lower warns", lowerConfigured.Action == NodeCheckAction.WarnAndContinue);
            Check("node settings lower says detected via settings", lowerConfigured.Message.Contains("已通过设置检测到当前 Node.js"));
            Check("node settings lower shows version", lowerConfigured.Message.Contains("v22.0.0"));
            Check("node settings lower mentions threshold", lowerConfigured.Message.Contains("低于 24.22.3"));
            Check("node settings lower still continues", lowerConfigured.Message.Contains("继续启动"));

            Check("node equal continues", StartupCheck.Evaluate(NodeFor("24.22.3")).Action == NodeCheckAction.Continue);
            Check("node higher continues", StartupCheck.Evaluate(NodeFor("24.22.4")).Action == NodeCheckAction.Continue);
            Check("node major higher continues", StartupCheck.Evaluate(NodeFor("25.0.0")).Action == NodeCheckAction.Continue);
            Check("node higher shows version", StartupCheck.Evaluate(NodeFor("25.0.0")).Message.Contains("v25.0.0"));
            Check("node prerelease lower warns", StartupCheck.Evaluate(NodeFor("24.22.3-rc.1")).Action == NodeCheckAction.WarnAndContinue);
            Check("node v22 warns", StartupCheck.Evaluate(NodeFor("22.0.0")).Action == NodeCheckAction.WarnAndContinue);

            NodeInfo unknown = new NodeInfo { Found = true, VersionParsed = false, RawVersion = "garbage output", DisplayVersion = "garbage output", Source = NodeSource.Auto };
            NodeCheckDecision unknownDecision = StartupCheck.Evaluate(unknown);
            Check("node unknown version warns", unknownDecision.Action == NodeCheckAction.WarnAndContinue);
            Check("node unknown version has prompt title", !string.IsNullOrEmpty(unknownDecision.Title));
            Check("node unknown version says detected", unknownDecision.Message.Contains("已自动检测到当前 Node.js"));
            Check("node unknown version message", unknownDecision.Message.Contains("无法识别版本号"));
            Check("node unknown version continues", unknownDecision.Message.Contains("继续启动"));

            NodeInfo unknownConfigured = new NodeInfo { Found = true, VersionParsed = false, RawVersion = "garbage output", DisplayVersion = "garbage output", Source = NodeSource.Settings };
            Check("node settings unknown version says detected via settings", StartupCheck.Evaluate(unknownConfigured).Message.Contains("已通过设置检测到当前 Node.js"));
        }

        private static void CheckArgumentQuoting()
        {
            Check("quote plain", ArgumentQuoting.Quote("abc") == "abc");
            Check("quote empty", ArgumentQuoting.Quote("") == "\"\"");
            Check("quote space", ArgumentQuoting.Quote("a b") == "\"a b\"");
            Check("quote tab", ArgumentQuoting.Quote("a\tb") == "\"a\tb\"");
            Check("quote embedded quote", ArgumentQuoting.Quote("a\"b") == "\"a\\\"b\"");
            Check("quote trailing backslash", ArgumentQuoting.Quote("C:\\Program Files\\nodejs\\") == "\"C:\\Program Files\\nodejs\\\\\"");
            Check("build arguments", ArgumentQuoting.Build(new[] { "node", "-e", "a b" }) == "node -e \"a b\"");
            Check("build keeps shell characters in one argument", ArgumentQuoting.Build(new[] { "headless", "a & b | c > d" }) == "headless \"a & b | c > d\"");
            Check("build empty list", ArgumentQuoting.Build(new string[0]) == "");
        }

        private static void CheckJson()
        {
            string pluginJson =
                "[{\"name\":\"dsh-profile-web\",\"private\":true,\"dependencies\":{" +
                "\"dsh-interview\":{\"version\":\"0.2.0\"}," +
                "\"@linxin666/dsh-web-all\":{\"version\":\"0.4.26\"}}}," +
                "{\"name\":\"other\",\"dependencies\":{\"z-plugin\":{\"version\":\"1.0.0\"}}}]";
            List<PluginListEntry> entries = JsonCompat.Deserialize<List<PluginListEntry>>(pluginJson);
            Check("plugin json entries", entries != null && entries.Count == 2);
            Check("plugin json dependencies", entries != null && entries[0].dependencies != null && entries[0].dependencies.Count == 2);
            Check("plugin json scoped version", entries != null && entries[0].dependencies["@linxin666/dsh-web-all"].version == "0.4.26");
            Check("plugin json second entry", entries != null && entries[1].dependencies["z-plugin"].version == "1.0.0");

            RegistryPackageInfo package = JsonCompat.Deserialize<RegistryPackageInfo>("{\"name\":\"@deepseek-ai/dsh\",\"version\":\"0.3.0-rc.1\"}");
            Check("registry json version", package != null && package.version == "0.3.0-rc.1");

            AppSettings settings = new AppSettings
            {
                WorkDir = "D:\\工作 目录\\workspace",
                DshPathOverride = "C:\\tools\\dsh.cmd",
                NodePathOverride = "C:\\Program Files\\nodejs\\node.exe",
                AutoOpenBrowser = false
            };
            string json = JsonCompat.Serialize(settings, true);
            AppSettings back = JsonCompat.Deserialize<AppSettings>(json);
            Check("settings json roundtrip workdir", back != null && back.WorkDir == settings.WorkDir);
            Check("settings json roundtrip dsh", back != null && back.DshPathOverride == settings.DshPathOverride);
            Check("settings json roundtrip node", back != null && back.NodePathOverride == settings.NodePathOverride);
            Check("settings json roundtrip auto open", back != null && back.AutoOpenBrowser == false);

            AppSettings defaults = new AppSettings();
            Check("settings default auto open", defaults.AutoOpenBrowser);
        }

        private static void CheckPortRules()
        {
            Check("port 0 invalid", !PortRules.IsValid(0));
            Check("port 1 valid", PortRules.IsValid(1));
            Check("port 3080 valid", PortRules.IsValid(3080));
            Check("port 65535 valid", PortRules.IsValid(65535));
            Check("port 65536 invalid", !PortRules.IsValid(65536));
            int port;
            Check("port parse valid", PortRules.TryParse(" 18080 ", out port) && port == 18080);
            Check("port parse text invalid", !PortRules.TryParse("abc", out port));
            Check("port parse out of range", !PortRules.TryParse("70000", out port));
        }

        private static void CheckCommandArguments()
        {
            Check("app version", LauncherOptions.AppVersion == "0.1.0", LauncherOptions.AppVersion);
            Check("web default args", Join(DshCommands.BuildWebArguments(3080, false, true)) == "--profile|web");
            Check("web custom args", Join(DshCommands.BuildWebArguments(18080, true, true)) == "--profile|web|--port|18080");
            Check("web custom no open", Join(DshCommands.BuildWebArguments(18080, true, false)) == "--profile|web|--port|18080|--no-open");
            Check("web default no open", Join(DshCommands.BuildWebArguments(3080, false, false)) == "--profile|web|--no-open");
            Check("plugin list args", Join(DshCommands.BuildPluginListArguments()) == "plugin|--profile|web|list|--depth|0|--json");
            Check("dump config args", Join(DshCommands.BuildDumpConfigArguments()) == "--profile|web|--dump-config");
            Check("npm install latest args", Join(DshCommands.BuildNpmInstallLatestArguments()) == "install|-g|@deepseek-ai/dsh@latest");
            Check("npm install latest tag args", Join(DshCommands.BuildNpmInstallTagArguments("latest")) == "install|-g|@deepseek-ai/dsh@latest");
            Check("npm install next tag args", Join(DshCommands.BuildNpmInstallTagArguments("next")) == "install|-g|@deepseek-ai/dsh@next");
            Check("npm install alpha tag args", Join(DshCommands.BuildNpmInstallTagArguments("alpha")) == "install|-g|@deepseek-ai/dsh@alpha");
            Check("npm install version args", Join(DshCommands.BuildNpmInstallVersionArguments("0.3.0-rc.1")) == "install|-g|@deepseek-ai/dsh@0.3.0-rc.1");
            Check("npm uninstall args", Join(DshCommands.BuildNpmUninstallArguments()) == "uninstall|-g|@deepseek-ai/dsh");
            Check("npm view versions args", Join(DshCommands.BuildNpmViewVersionsArguments()) == "view|@deepseek-ai/dsh|versions");
        }

        private static async Task<int> RunIntegrationAsync()
        {
#if NET48
            const string framework = "net48";
#else
            const string framework = "net8.0-windows";
#endif
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
            Console.WriteLine("DshStarter integration checks (" + framework + ")");
            _checks = 0;
            _failures = 0;

            string originalPath = Environment.GetEnvironmentVariable("PATH");
            string originalDshHome = Environment.GetEnvironmentVariable("DSH_HOME");
            string tempRoot = Path.Combine(Path.GetTempPath(), "dshstarter-it-" + Guid.NewGuid().ToString("N"));
            string tempHome = Path.Combine(tempRoot, "dsh-home");
            string tempWork = Path.Combine(tempRoot, "work");
            Directory.CreateDirectory(tempHome);
            Directory.CreateDirectory(tempWork);

            string machinePath = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine) ?? string.Empty;
            string userPath = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? string.Empty;
            Environment.SetEnvironmentVariable("PATH", machinePath + ";" + userPath + ";" + originalPath);
            Environment.SetEnvironmentVariable("DSH_HOME", tempHome);

            LauncherContext context = null;
            List<string> webLogs = new List<string>();
            try
            {
                LauncherOptions options = new LauncherOptions();
                Check("integration temp DSH_HOME active", string.Equals(options.DshHome, tempHome, StringComparison.OrdinalIgnoreCase), options.DshHome);

                NodeLocator nodeLocator = new NodeLocator(options, new AppSettings());
                NodeInfo node = nodeLocator.Probe(true);
                Console.WriteLine("  Node: found=" + node.Found + " version=" + node.DisplayVersion + " path=" + node.Path);
                Console.WriteLine("  npm : found=" + (node.Npm != null && node.Npm.Found) + " version=" +
                                  (node.Npm == null ? string.Empty : node.Npm.Version) + " path=" +
                                  (node.Npm == null ? string.Empty : (node.Npm.CliJsPath ?? node.Npm.ExePath ?? node.Npm.CmdPath)));
                Check("integration node found", node.Found, node.Error);
                Check("integration node version", node.VersionParsed && node.Version == "24.22.3", node.Version);
                Check("integration node source auto", node.Source == NodeSource.Auto, node.Source.ToString());
                NodeCheckDecision autoDecision = StartupCheck.Evaluate(node);
                Check("integration startup continues", autoDecision.Action == NodeCheckAction.Continue);
                Check("integration startup prompt says auto detected", autoDecision.Message.Contains("已自动检测到当前 Node.js"), autoDecision.Message);
                Check("integration startup prompt shows version", autoDecision.Message.Contains("24.22.3"), autoDecision.Message);
                Check("integration npm found", node.Npm != null && node.Npm.Found && !string.IsNullOrEmpty(node.Npm.Version),
                    node.Npm == null ? "null" : node.Npm.Error);

                AppSettings configuredNodeSettings = new AppSettings { NodePathOverride = node.Path };
                NodeInfo configuredNode = new NodeLocator(options, configuredNodeSettings).Probe(false);
                NodeCheckDecision configuredDecision = StartupCheck.Evaluate(configuredNode);
                Check("integration settings node found", configuredNode.Found && configuredNode.Source == NodeSource.Settings, configuredNode.Error);
                Check("integration settings node prompt says via settings",
                    configuredDecision.Message.Contains("已通过设置检测到当前 Node.js") && configuredDecision.Message.Contains("24.22.3"),
                    configuredDecision.Message);

                AppSettings missingNodeSettings = new AppSettings { NodePathOverride = Path.Combine(tempRoot, "missing-node.exe") };
                NodeInfo missingConfiguredNode = new NodeLocator(options, missingNodeSettings).Probe(false);
                NodeCheckDecision missingConfiguredDecision = StartupCheck.Evaluate(missingConfiguredNode);
                Check("integration settings missing node not found",
                    !missingConfiguredNode.Found && missingConfiguredNode.Source == NodeSource.Settings, missingConfiguredNode.Error);
                Check("integration settings missing node prompt",
                    missingConfiguredDecision.Action == NodeCheckAction.WarnAndContinue &&
                    missingConfiguredDecision.Message.Contains("未检测到") &&
                    missingConfiguredDecision.Message.Contains("通过设置配置的 Node.js") &&
                    missingConfiguredDecision.Message.Contains("程序仍会继续启动"),
                    missingConfiguredDecision.Message);

                DshInstallation dsh = new DshLocator().Resolve(node, new AppSettings(), options);
                Console.WriteLine("  dsh : available=" + dsh.Available + " version=" + dsh.Version +
                                  " bin=" + dsh.BinJsPath + " shim=" + dsh.ShimPath + " err=" + dsh.Error);
                Check("integration dsh available", dsh.Available, dsh.Error);
                Check("integration dsh direct node", dsh.CanRunDirect && !string.IsNullOrEmpty(dsh.BinJsPath) && File.Exists(dsh.BinJsPath));
                Check("integration dsh version", string.Equals(dsh.Version, "0.3.0-rc.1", StringComparison.OrdinalIgnoreCase), dsh.Version);
                Check("integration dsh not launcher copy", string.IsNullOrEmpty(dsh.ShimPath) || !DshLocator.IsLauncherCopy(dsh.ShimPath));

                context = new LauncherContext();
                Console.WriteLine("  context: node=" + (context.Node == null ? "null" : context.Node.DisplayVersion) +
                                  " dsh=" + (context.Dsh == null ? "null" : context.Dsh.Version) +
                                  " workDir=" + context.WorkDir + " settings=" + context.Options.SettingsFile +
                                  " settingsError=" + context.SettingsError);
                Check("context node", context.Node != null && context.Node.Found, context.Node == null ? "null" : context.Node.Error);
                Check("context dsh", context.Dsh != null && context.Dsh.Available, context.Dsh == null ? "null" : context.Dsh.Error);
                Check("context workdir exists", Directory.Exists(context.WorkDir), context.WorkDir);

                string settingsFile = Path.Combine(tempRoot, "settings.json");
                SettingsStore store = new SettingsStore(settingsFile);
                store.Save(new AppSettings
                {
                    WorkDir = tempWork,
                    DshPathOverride = string.Empty,
                    NodePathOverride = string.Empty,
                    AutoOpenBrowser = false
                });
                string loadError;
                AppSettings loaded = store.Load(out loadError);
                Check("integration settings save/load", loadError == null && loaded.WorkDir == tempWork && !loaded.AutoOpenBrowser);
                File.WriteAllText(settingsFile, "{ not valid json", new UTF8Encoding(false));
                AppSettings fallback = store.Load(out loadError);
                Check("integration settings corrupt fallback", fallback != null && !string.IsNullOrEmpty(loadError) && fallback.AutoOpenBrowser);

                CommandOutput shellNode = await CaptureAsync(context, context.CreateShellLaunch("node --version", tempWork), 20000);
                Console.WriteLine("  shell node --version: exit=" + shellNode.ExitCode + " out=" + OneLine(shellNode.StdOut) + " err=" + OneLine(shellNode.StdErr));
                Check("integration shell node version", shellNode.Started && shellNode.ExitCode == 0 &&
                    shellNode.StdOut.IndexOf("v24.22.3", StringComparison.Ordinal) >= 0, OneLine(shellNode.StdErr));

                CommandOutput shellDsh = await CaptureAsync(context, context.CreateShellLaunch("dsh --version", tempWork), 30000);
                Console.WriteLine("  shell dsh --version: exit=" + shellDsh.ExitCode + " out=" + OneLine(shellDsh.StdOut) + " err=" + OneLine(shellDsh.StdErr));
                Check("integration shell dsh version", shellDsh.Started && shellDsh.ExitCode == 0 &&
                    shellDsh.StdOut.IndexOf("0.3.0-rc.1", StringComparison.Ordinal) >= 0, OneLine(shellDsh.StdErr));

                CommandOutput dump = await CaptureAsync(context, context.CreateDshLaunch(DshCommands.BuildDumpConfigArguments()), 60000);
                Console.WriteLine("  dump-config: exit=" + dump.ExitCode + " outLen=" + (dump.StdOut == null ? 0 : dump.StdOut.Length) + " err=" + OneLine(dump.StdErr));
                Check("integration dump-config", dump.Started && dump.ExitCode == 0 && dump.StdOut != null && dump.StdOut.Trim().Length > 20, OneLine(dump.StdErr));

                using (CancellationTokenSource cts = new CancellationTokenSource(60000))
                {
                    PluginListResult plugins = await context.Plugins.ListAsync(cts.Token);
                    Console.WriteLine("  plugin list: success=" + plugins.Success + " count=" + plugins.Plugins.Count + " error=" + OneLine(plugins.Error));
                    for (int i = 0; i < plugins.Plugins.Count; i++)
                    {
                        Console.WriteLine("    - " + plugins.Plugins[i].Name + " " + plugins.Plugins[i].Version);
                    }
                    Check("integration plugin list", plugins.Success, OneLine(plugins.Error));
                }

                try
                {
                    using (CancellationTokenSource cts = new CancellationTokenSource(20000))
                    {
                        string latest = await context.GetDshLatestVersionAsync(true, cts.Token);
                        Console.WriteLine("  registry latest dsh = " + latest);
                        SemVer latestSemVer;
                        Check("integration registry latest semver", SemVer.TryParse(latest, out latestSemVer), latest);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("  registry latest skipped (network): " + ex.Message);
                }

                int webChanges = 0;
                context.Web.LogReceived += delegate(WebLogEntry entry)
                {
                    lock (webLogs) webLogs.Add("[" + entry.Level + "] " + entry.Text);
                };
                context.Web.Changed += delegate { Interlocked.Increment(ref webChanges); };

                int freePort = FindFreePort();
                int secondPort = FindFreePort();
                while (secondPort == freePort) secondPort = FindFreePort();
                Console.WriteLine("  web: starting managed service on port " + freePort + " ...");
                WebStartResult start = await WithTimeout(context.Web.StartAsync(freePort, true, false), 90000);
                WebServiceInfo firstInfo = context.Web.FindService(freePort);
                Console.WriteLine("  web: success=" + start.Success + " message=" + OneLine(start.Message) + " state=" +
                                  (firstInfo == null ? "null" : firstInfo.State.ToString()));
                Check("integration web start", start.Success, start.Message);
                Check("integration web state running", firstInfo != null && firstInfo.State == WebState.Running,
                    firstInfo == null ? "null" : firstInfo.State.ToString());
                string firstUrl;
                bool firstUrlOk = context.Web.TryGetRunningUrl(freePort, out firstUrl);
                Check("integration web url", firstUrlOk && !string.IsNullOrEmpty(firstUrl) &&
                    firstUrl.IndexOf(freePort.ToString(), StringComparison.Ordinal) >= 0, firstUrl);
                Check("integration web active counts one",
                    context.Web.ActiveServiceCount == 1 && context.Web.ActiveProcessCount == 1,
                    context.Web.ActiveServiceCount + "/" + context.Web.ActiveProcessCount);

                bool html = await context.Ports.ProbeHtmlAsync(freePort, CancellationToken.None);
                Check("integration web http html", html);

                List<NodeListener> listeners = await context.Ports.ScanNodeListenersAsync(CancellationToken.None);
                bool portFound = false;
                bool portIsWeb = false;
                for (int i = 0; i < listeners.Count; i++)
                {
                    if (listeners[i].Port != freePort) continue;
                    portFound = true;
                    portIsWeb = listeners[i].IsWeb;
                }
                Console.WriteLine("  web: listeners=" + listeners.Count + " portFound=" + portFound + " web=" + portIsWeb);
                Check("integration web listener detected", portFound);
                Check("integration web scanned as html", portIsWeb);

                WebStartResult duplicate = await WithTimeout(context.Web.StartAsync(freePort, true, false), 10000);
                Check("integration web duplicate rejected", !duplicate.Success && duplicate.AlreadyRunning, duplicate.Message);

                Console.WriteLine("  web: starting second managed service on port " + secondPort + " while first is running ...");
                WebStartResult startSecond = await WithTimeout(context.Web.StartAsync(secondPort, true, false), 90000);
                WebServiceInfo secondInfo = context.Web.FindService(secondPort);
                Console.WriteLine("  web: second success=" + startSecond.Success + " message=" + OneLine(startSecond.Message) + " state=" +
                                  (secondInfo == null ? "null" : secondInfo.State.ToString()));
                Check("integration web second start", startSecond.Success, startSecond.Message);
                Check("integration web second state running", secondInfo != null && secondInfo.State == WebState.Running,
                    secondInfo == null ? "null" : secondInfo.State.ToString());
                string secondUrl;
                bool secondUrlOk = context.Web.TryGetRunningUrl(secondPort, out secondUrl);
                Check("integration web second url", secondUrlOk && !string.IsNullOrEmpty(secondUrl) &&
                    secondUrl.IndexOf(secondPort.ToString(), StringComparison.Ordinal) >= 0, secondUrl);
                Check("integration web both running",
                    context.Web.ActiveServiceCount == 2 && context.Web.ActiveProcessCount == 2,
                    context.Web.ActiveServiceCount + "/" + context.Web.ActiveProcessCount);
                WebServiceInfo firstStillRunning = context.Web.FindService(freePort);
                Check("integration web first still running", firstStillRunning != null && firstStillRunning.State == WebState.Running);
                Check("integration web second http html", await context.Ports.ProbeHtmlAsync(secondPort, CancellationToken.None));

                List<NodeListener> bothListeners = await context.Ports.ScanNodeListenersAsync(CancellationToken.None);
                int bothWebCount = 0;
                for (int i = 0; i < bothListeners.Count; i++)
                {
                    if ((bothListeners[i].Port == freePort || bothListeners[i].Port == secondPort) && bothListeners[i].IsWeb) bothWebCount++;
                }
                Check("integration web both scanned as html", bothWebCount == 2, bothWebCount.ToString());

                bool loggedToken = false;
                lock (webLogs)
                {
                    for (int i = 0; i < webLogs.Count; i++)
                    {
                        if (webLogs[i].IndexOf("?token=", StringComparison.Ordinal) >= 0) loggedToken = true;
                    }
                }
                if (loggedToken)
                {
                    Check("integration web token url captured", firstUrl.IndexOf("?token=", StringComparison.Ordinal) >= 0, firstUrl);
                    Check("integration web second token url captured", secondUrl.IndexOf("?token=", StringComparison.Ordinal) >= 0, secondUrl);
                }

                WebStartResult duplicateSecond = await WithTimeout(context.Web.StartAsync(secondPort, true, false), 10000);
                Check("integration web duplicate second rejected", !duplicateSecond.Success && duplicateSecond.AlreadyRunning, duplicateSecond.Message);

                await WithTimeout(context.Web.StopManagedAsync(freePort), 30000);
                bool releasedFirst = await WaitPortReleased(context.Ports, freePort, 8000);
                Check("integration web first stopped", context.Web.FindService(freePort) == null);
                Check("integration web first port released", releasedFirst);
                WebServiceInfo secondAfterFirstStop = context.Web.FindService(secondPort);
                Check("integration web second remains running",
                    secondAfterFirstStop != null && secondAfterFirstStop.State == WebState.Running,
                    secondAfterFirstStop == null ? "null" : secondAfterFirstStop.State.ToString());
                Check("integration web second html after first stop", await context.Ports.ProbeHtmlAsync(secondPort, CancellationToken.None));
                Check("integration web active process one after first stop",
                    context.Web.ActiveProcessCount == 1 && ProcessRunner.ActiveCount == 1,
                    context.Web.ActiveProcessCount + "/" + ProcessRunner.ActiveCount);

                await WithTimeout(context.Web.StopAllManagedAsync(), 30000);
                bool releasedSecond = await WaitPortReleased(context.Ports, secondPort, 8000);
                Check("integration web all stopped", context.Web.Services.Count == 0 && !context.Web.HasActiveServices,
                    context.Web.Services.Count.ToString());
                Check("integration web second port released", releasedSecond);
                Check("integration active processes zero", ProcessRunner.ActiveCount == 0, ProcessRunner.ActiveCount.ToString());
                Check("integration web changed events", webChanges > 0, webChanges.ToString());

                int externalPort = FindFreePort();
                RunningProcess external = await ProcessRunner.StartAsync(
                    context.CreateDshLaunch(DshCommands.BuildWebArguments(externalPort, true, false)),
                    delegate(string line) { },
                    delegate(string line) { });
                try
                {
                    bool externalReady = await WaitHtmlReady(context.Ports, externalPort, external, 60000);
                    Check("integration external web ready", externalReady);
                    List<NodeListener> externalListeners = context.Ports.GetNodeListeners(externalPort);
                    Check("integration external listener present", externalListeners.Count > 0);
                    if (externalListeners.Count > 0)
                    {
                        int externalPid = externalListeners[0].Pid;
                        Console.WriteLine("  external stop: port=" + externalPort + " pid=" + externalPid + " childPid=" + external.Process.Id);
                        // dsh 会启动一个子 node 进程监听端口，端口上的 PID 可能不同于直接启动的 CLI 进程 PID。
                        bool externalStopped = await context.Web.StopExternalAsync(externalPid, externalPort);
                        Check("integration external stop", externalStopped);
                        Check("integration external port released", await WaitPortReleased(context.Ports, externalPort, 6000));
                        Task exitWait = await Task.WhenAny(external.Completion, Task.Delay(6000));
                        Check("integration external process exited", ReferenceEquals(exitWait, external.Completion));
                    }
                }
                finally
                {
                    try { ProcessCompat.KillTree(external.Process); } catch { }
                }
            }
            catch (Exception ex)
            {
                _failures++;
                Console.WriteLine("[FAIL] integration exception: " + ex);
            }
            finally
            {
                if (webLogs.Count > 0)
                {
                    Console.WriteLine("  web log tail:");
                    int from = Math.Max(0, webLogs.Count - 12);
                    for (int i = from; i < webLogs.Count; i++) Console.WriteLine("    " + OneLine(webLogs[i]));
                }
                try
                {
                    if (context != null && context.Web.HasActiveServices)
                    {
                        await WithTimeout(context.Web.StopAllManagedAsync(), 15000);
                    }
                }
                catch
                {
                }
                try { ProcessRunner.KillAllActive(); } catch { }
                Environment.SetEnvironmentVariable("PATH", originalPath);
                Environment.SetEnvironmentVariable("DSH_HOME", originalDshHome);
                try { await Task.Delay(400); } catch { }
                try
                {
                    if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("  cleanup warning: " + ex.Message);
                }
            }

            Console.WriteLine();
            Console.WriteLine(_failures == 0
                ? "PASS: " + _checks + " integration checks"
                : "FAIL: " + _failures + " of " + _checks + " integration checks failed");
            return _failures == 0 ? 0 : 1;
        }

        private static async Task<CommandOutput> CaptureAsync(LauncherContext context, LaunchSpec spec, int timeoutMs)
        {
            using (CancellationTokenSource cts = new CancellationTokenSource(timeoutMs))
            {
                return await context.RunCaptureAsync(spec, cts.Token).ConfigureAwait(false);
            }
        }

        private static int FindFreePort()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                return ((IPEndPoint)listener.LocalEndpoint).Port;
            }
            finally
            {
                listener.Stop();
            }
        }

        private static async Task<bool> WaitPortReleased(PortScanner ports, int port, int timeoutMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                if (ports.GetNodeListeners(port).Count == 0 && ports.GetTcpListeners(port).Count == 0) return true;
                await Task.Delay(300).ConfigureAwait(false);
            }
            return false;
        }

        private static async Task<bool> WaitHtmlReady(PortScanner ports, int port, RunningProcess running, int timeoutMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                if (running != null && running.Completion.IsCompleted) return false;
                if (await ports.ProbeHtmlAsync(port, CancellationToken.None).ConfigureAwait(false)) return true;
                await Task.Delay(400).ConfigureAwait(false);
            }
            return false;
        }

        private static async Task<T> WithTimeout<T>(Task<T> task, int timeoutMs)
        {
            Task completed = await Task.WhenAny(task, Task.Delay(timeoutMs)).ConfigureAwait(false);
            if (!ReferenceEquals(completed, task)) throw new TimeoutException("操作在 " + timeoutMs + " 毫秒内未完成");
            return await task.ConfigureAwait(false);
        }

        private static async Task WithTimeout(Task task, int timeoutMs)
        {
            Task completed = await Task.WhenAny(task, Task.Delay(timeoutMs)).ConfigureAwait(false);
            if (!ReferenceEquals(completed, task)) throw new TimeoutException("操作在 " + timeoutMs + " 毫秒内未完成");
            await task.ConfigureAwait(false);
        }

        private static string OneLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string value = text.Trim().Replace("\r", " ").Replace("\n", " ");
            if (value.Length > 240) value = value.Substring(0, 240) + "...";
            return value;
        }

        private static string Join(List<string> values)
        {
            return string.Join("|", values.ToArray());
        }
    }
}

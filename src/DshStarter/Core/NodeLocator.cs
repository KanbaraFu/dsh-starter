using System;
using System.Collections.Generic;
using System.IO;

namespace DshStarter.Core
{
    public sealed class NodeLocator
    {
        private readonly LauncherOptions _options;
        private readonly AppSettings _settings;

        public NodeLocator(LauncherOptions options, AppSettings settings)
        {
            _options = options;
            _settings = settings ?? new AppSettings();
        }

        public NodeInfo Probe(bool includeNpm)
        {
            string overridePath = (_settings.NodePathOverride ?? string.Empty).Trim().Trim('"');
            if (overridePath.Length > 0)
            {
                // 设置中明确指定了 Node.js：只使用该配置，找不到时如实报告，便于用户修正。
                string resolved = TryResolveNodePath(overridePath);
                if (resolved == null)
                {
                    return NodeInfo.Missing(
                        "通过设置配置的 Node.js 路径不存在或无效: " + overridePath,
                        NodeSource.Settings,
                        overridePath);
                }

                NodeInfo configured = ProbeNodeFile(resolved, NodeSource.Settings);
                if (!configured.Found) return configured;
                configured.Npm = includeNpm ? FindNpm(configured) : new NpmInfo();
                return configured;
            }

            string lastError = null;
            foreach (string candidate in EnumerateNodeCandidates())
            {
                NodeInfo info = ProbeNodeFile(candidate, NodeSource.Auto);
                if (info.Found)
                {
                    info.Npm = includeNpm ? FindNpm(info) : new NpmInfo();
                    return info;
                }
                if (!string.IsNullOrEmpty(info.Error)) lastError = info.Error;
            }

            return NodeInfo.Missing(lastError ?? "未找到可执行的 node.exe", NodeSource.None);
        }

        public NodeInfo ProbeSingle(string nodePath, bool includeNpm)
        {
            if (string.IsNullOrWhiteSpace(nodePath)) return NodeInfo.Missing("Node.js 路径为空", NodeSource.Settings, nodePath);
            NodeInfo info = ProbeNodeFile(nodePath.Trim().Trim('"'), NodeSource.Settings);
            if (info.Found && includeNpm) info.Npm = FindNpm(info);
            return info;
        }

        private IEnumerable<string> EnumerateNodeCandidates()
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string directory in GetPathDirectories())
            {
                string candidate = TryCombineFile(directory, "node.exe");
                if (candidate != null && seen.Add(candidate)) yield return candidate;
            }

            foreach (string directory in GetStandardNodeDirectories())
            {
                string candidate = TryCombineFile(directory, "node.exe");
                if (candidate != null && seen.Add(candidate)) yield return candidate;
            }
        }

        private static string TryResolveNodePath(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    string inDirectory = Path.Combine(path, "node.exe");
                    return File.Exists(inDirectory) ? Path.GetFullPath(inDirectory) : null;
                }
                if (File.Exists(path)) return Path.GetFullPath(path);
            }
            catch
            {
            }
            return null;
        }

        private static string TryCombineFile(string directory, string fileName)
        {
            if (string.IsNullOrWhiteSpace(directory)) return null;
            try
            {
                string cleaned = Environment.ExpandEnvironmentVariables(directory.Trim().Trim('"').Trim());
                if (cleaned.Length == 0) return null;
                string candidate = Path.Combine(cleaned, fileName);
                return File.Exists(candidate) ? Path.GetFullPath(candidate) : null;
            }
            catch
            {
                return null;
            }
        }

        private static IEnumerable<string> GetStandardNodeDirectories()
        {
            List<string> list = new List<string>();
            AddIfNotEmpty(list, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs"));
            AddIfNotEmpty(list, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "nodejs"));
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            AddIfNotEmpty(list, Path.Combine(local, "Programs", "nodejs"));
            AddIfNotEmpty(list, Path.Combine(local, "Volta", "bin"));
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            AddIfNotEmpty(list, Path.Combine(profile, "scoop", "apps", "nodejs", "current"));
            AddIfNotEmpty(list, Path.Combine(profile, "scoop", "apps", "nodejs-lts", "current"));
            return list;
        }

        private static void AddIfNotEmpty(List<string> list, string value)
        {
            if (!string.IsNullOrWhiteSpace(value)) list.Add(value);
        }

        internal static IEnumerable<string> GetPathDirectories()
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            string[] parts = path.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim().Trim('"');
                if (part.Length > 0) yield return part;
            }
        }

        private static NodeInfo ProbeNodeFile(string candidate, NodeSource source)
        {
            string configuredPath = source == NodeSource.Settings ? candidate : null;
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(candidate);
                if (!File.Exists(fullPath)) return NodeInfo.Missing("Node.js 不存在: " + candidate, source, configuredPath);
            }
            catch (Exception ex)
            {
                return NodeInfo.Missing("Node.js 路径无效: " + ex.Message, source, configuredPath);
            }

            LaunchSpec spec = new LaunchSpec
            {
                FileName = fullPath,
                WorkingDirectory = Path.GetDirectoryName(fullPath)
            };
            spec.Arguments.Add("--version");

            CommandOutput result = ProcessCapture.RunSync(spec, 5000);
            if (!result.Started)
            {
                return NodeInfo.Missing("无法运行 Node.js: " + result.StartError, source, configuredPath);
            }
            if (result.Canceled)
            {
                return NodeInfo.Missing("Node.js 版本检测超时: " + fullPath, source, configuredPath);
            }
            if (result.ExitCode != 0)
            {
                string detail = FirstNonEmptyLine(result.StdErr, result.StdOut);
                return NodeInfo.Missing("Node.js 无法正常运行（退出码 " + result.ExitCode + "）" + (detail.Length > 0 ? ": " + detail : string.Empty), source, configuredPath);
            }

            string raw = !string.IsNullOrWhiteSpace(result.StdOut) ? result.StdOut.Trim() : result.StdErr.Trim();
            string version;
            string display;
            bool parsed = VersionRules.TryExtractNodeVersion(raw, out version, out display);

            return new NodeInfo
            {
                Found = true,
                Path = fullPath,
                Version = parsed ? version : null,
                DisplayVersion = parsed ? display : (FirstNonEmptyLine(raw, string.Empty)),
                VersionParsed = parsed,
                RawVersion = FirstNonEmptyLine(raw, string.Empty),
                Source = source,
                ConfiguredPath = configuredPath,
                Npm = new NpmInfo()
            };
        }

        private static string FirstNonEmptyLine(string first, string second)
        {
            string value = first ?? string.Empty;
            if (string.IsNullOrWhiteSpace(value)) value = second ?? string.Empty;
            string[] lines = value.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return lines.Length > 0 ? lines[0].Trim() : string.Empty;
        }

        private NpmInfo FindNpm(NodeInfo node)
        {
            NpmInfo npm = new NpmInfo();
            string nodeDirectory = Path.GetDirectoryName(node.Path);

            string cliJs = TryCombineFile(nodeDirectory, Path.Combine("node_modules", "npm", "bin", "npm-cli.js"));
            string exe = TryCombineFile(nodeDirectory, "npm.exe");
            string cmd = TryCombineFile(nodeDirectory, "npm.cmd");

            if (exe == null)
            {
                foreach (string directory in GetPathDirectories())
                {
                    exe = TryCombineFile(directory, "npm.exe");
                    if (exe != null) break;
                }
            }
            if (cmd == null)
            {
                foreach (string directory in GetPathDirectories())
                {
                    cmd = TryCombineFile(directory, "npm.cmd");
                    if (cmd != null) break;
                }
            }

            npm.CliJsPath = cliJs;
            npm.ExePath = exe;
            npm.CmdPath = cmd;
            npm.Found = cliJs != null || exe != null || cmd != null;
            if (!npm.Found)
            {
                npm.Error = "未找到 npm（需要它来安装、更新或卸载 dsh）";
                return npm;
            }

            string versionOutput = null;
            CommandOutput result = null;
            if (cliJs != null)
            {
                LaunchSpec spec = new LaunchSpec { FileName = node.Path, WorkingDirectory = nodeDirectory };
                spec.Arguments.Add(cliJs);
                spec.Arguments.Add("--version");
                result = ProcessCapture.RunSync(spec, 6000);
            }
            else if (exe != null)
            {
                LaunchSpec spec = new LaunchSpec { FileName = exe, WorkingDirectory = nodeDirectory };
                spec.Arguments.Add("--version");
                result = ProcessCapture.RunSync(spec, 6000);
            }
            else if (cmd != null)
            {
                LaunchSpec spec = new LaunchSpec
                {
                    FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe",
                    WorkingDirectory = nodeDirectory,
                    RawArguments = "/d /s /c \"chcp 65001>nul & call \"" + cmd + "\" --version\""
                };
                result = ProcessCapture.RunSync(spec, 6000);
            }

            if (result != null && result.Started && result.ExitCode == 0)
            {
                versionOutput = FirstNonEmptyLine(result.StdOut, result.StdErr);
                npm.Version = versionOutput;
            }
            else
            {
                npm.Error = "无法读取 npm 版本";
            }
            return npm;
        }
    }
}

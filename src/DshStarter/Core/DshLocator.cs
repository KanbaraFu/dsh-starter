using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DshStarter.Core
{
    public sealed class DshLocator
    {
        private const string LauncherMarker = ":find_real_dsh";

        public DshInstallation Resolve(NodeInfo node, AppSettings settings, LauncherOptions options)
        {
            string overridePath = (settings.DshPathOverride ?? string.Empty).Trim().Trim('"');
            if (overridePath.Length > 0)
            {
                DshInstallation overridden = ResolveOverride(overridePath, node, options);
                if (overridden != null) return overridden;
                return new DshInstallation
                {
                    Available = false,
                    Error = "指定的 dsh 路径无效，或指向的是启动脚本副本: " + overridePath
                };
            }

            DshInstallation fallback = null;
            foreach (string candidate in EnumerateCandidates(node, options))
            {
                if (IsLauncherCopy(candidate)) continue;
                DshInstallation installation = BuildFromShim(candidate, options);
                if (installation == null) continue;
                if (installation.CanRunDirect) return installation;
                if (fallback == null) fallback = installation;
            }

            if (fallback != null)
            {
                if (string.IsNullOrEmpty(fallback.Version) && node != null && node.Found)
                {
                    fallback.Version = TryProbeShimVersion(fallback.ShimPath, node, options);
                }
                return fallback;
            }

            return new DshInstallation { Available = false, Error = null };
        }

        private DshInstallation ResolveOverride(string path, NodeInfo node, LauncherOptions options)
        {
            string full;
            try
            {
                if (Directory.Exists(path))
                {
                    DshInstallation fromDir = BuildFromDirectory(path, node, options);
                    if (fromDir != null) return fromDir;
                    string shim = Path.Combine(path, "dsh.cmd");
                    if (File.Exists(shim) && !IsLauncherCopy(shim))
                    {
                        DshInstallation fromShim = BuildFromShim(shim, options);
                        if (fromShim != null && string.IsNullOrEmpty(fromShim.Version) && node != null && node.Found)
                        {
                            fromShim.Version = TryProbeShimVersion(fromShim.ShimPath, node, options);
                        }
                        return fromShim;
                    }
                    return null;
                }

                if (!File.Exists(path)) return null;
                full = Path.GetFullPath(path);
            }
            catch
            {
                return null;
            }

            if (string.Equals(Path.GetFileName(full), "bin.js", StringComparison.OrdinalIgnoreCase))
            {
                string packageDirectory = Path.GetDirectoryName(Path.GetDirectoryName(full));
                if (!File.Exists(full)) return null;
                return new DshInstallation
                {
                    Available = true,
                    BinJsPath = full,
                    PackageDir = packageDirectory,
                    Version = string.IsNullOrEmpty(packageDirectory)
                        ? null
                        : VersionRules.TryReadPackageVersion(Path.Combine(packageDirectory, "package.json"))
                };
            }

            if (full.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) ||
                full.EndsWith(".bat", StringComparison.OrdinalIgnoreCase))
            {
                if (IsLauncherCopy(full)) return null;
                DshInstallation installation = BuildFromShim(full, options);
                if (installation != null && string.IsNullOrEmpty(installation.Version) && node != null && node.Found)
                {
                    installation.Version = TryProbeShimVersion(full, node, options);
                }
                return installation;
            }

            return null;
        }

        private DshInstallation BuildFromDirectory(string directory, NodeInfo node, LauncherOptions options)
        {
            string binJs = Path.Combine(directory, "lib", "bin.js");
            if (File.Exists(binJs) &&
                File.Exists(Path.Combine(directory, "package.json")))
            {
                return new DshInstallation
                {
                    Available = true,
                    BinJsPath = binJs,
                    PackageDir = directory,
                    Version = VersionRules.TryReadPackageVersion(Path.Combine(directory, "package.json"))
                };
            }

            string nested = Path.Combine(directory, "node_modules", "@deepseek-ai", "dsh", "lib", "bin.js");
            if (File.Exists(nested))
            {
                string packageDir = Path.GetDirectoryName(Path.GetDirectoryName(nested));
                return new DshInstallation
                {
                    Available = true,
                    BinJsPath = nested,
                    PackageDir = packageDir,
                    Version = VersionRules.TryReadPackageVersion(Path.Combine(packageDir, "package.json"))
                };
            }
            return null;
        }

        private DshInstallation BuildFromShim(string shimPath, LauncherOptions options)
        {
            string full;
            try
            {
                if (!File.Exists(shimPath)) return null;
                full = Path.GetFullPath(shimPath);
            }
            catch
            {
                return null;
            }

            string shimDirectory = Path.GetDirectoryName(full);
            List<string> packageDirectories = new List<string>();
            packageDirectories.Add(Path.Combine(shimDirectory, "node_modules", "@deepseek-ai", "dsh"));
            if (string.Equals(Path.GetFileName(shimDirectory), ".bin", StringComparison.OrdinalIgnoreCase))
            {
                string nodeModulesDirectory = Path.GetDirectoryName(shimDirectory);
                if (!string.IsNullOrEmpty(nodeModulesDirectory))
                {
                    packageDirectories.Add(Path.Combine(nodeModulesDirectory, "@deepseek-ai", "dsh"));
                }
            }

            foreach (string packageDirectory in packageDirectories)
            {
                string binJs = Path.Combine(packageDirectory, "lib", "bin.js");
                if (File.Exists(binJs))
                {
                    return new DshInstallation
                    {
                        Available = true,
                        ShimPath = full,
                        BinJsPath = binJs,
                        PackageDir = packageDirectory,
                        Version = VersionRules.TryReadPackageVersion(Path.Combine(packageDirectory, "package.json"))
                    };
                }
            }

            return new DshInstallation
            {
                Available = true,
                ShimPath = full
            };
        }

        private IEnumerable<string> EnumerateCandidates(NodeInfo node, LauncherOptions options)
        {
            List<string> list = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            LaunchSpec whereSpec = new LaunchSpec
            {
                FileName = "where.exe",
                WorkingDirectory = options.AppDirectory
            };
            whereSpec.Arguments.Add("dsh.cmd");
            CommandOutput whereResult = ProcessCapture.RunSync(whereSpec, 4000);
            if (whereResult.Started && whereResult.ExitCode == 0)
            {
                string[] lines = whereResult.StdOut.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0) continue;
                    try
                    {
                        string full = Path.GetFullPath(line);
                        if (seen.Add(full)) list.Add(full);
                    }
                    catch
                    {
                    }
                }
            }

            if (node != null && node.Found && !string.IsNullOrEmpty(node.Path))
            {
                try
                {
                    string nearNode = Path.Combine(Path.GetDirectoryName(node.Path), "dsh.cmd");
                    if (File.Exists(nearNode))
                    {
                        string full = Path.GetFullPath(nearNode);
                        if (seen.Add(full)) list.Add(full);
                    }
                }
                catch
                {
                }
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string npmShim = Path.Combine(appData, "npm", "dsh.cmd");
            try
            {
                if (File.Exists(npmShim))
                {
                    string full = Path.GetFullPath(npmShim);
                    if (seen.Add(full)) list.Add(full);
                }
            }
            catch
            {
            }

            string prefix = Environment.GetEnvironmentVariable("npm_config_prefix");
            if (!string.IsNullOrWhiteSpace(prefix))
            {
                try
                {
                    string prefixShim = Path.Combine(prefix.Trim().Trim('"'), "dsh.cmd");
                    if (File.Exists(prefixShim))
                    {
                        string full = Path.GetFullPath(prefixShim);
                        if (seen.Add(full)) list.Add(full);
                    }
                }
                catch
                {
                }
            }

            // A dsh.cmd placed next to the launcher is almost always a launcher copy.
            for (int i = list.Count - 1; i >= 0; i--)
            {
                try
                {
                    string directory = Path.GetDirectoryName(list[i]);
                    if (string.Equals(directory, options.AppDirectory, StringComparison.OrdinalIgnoreCase) &&
                        SeenLauncherCopyMarker(list[i]))
                    {
                        list.RemoveAt(i);
                    }
                }
                catch
                {
                }
            }

            return list;
        }

        private static bool SeenLauncherCopyMarker(string path)
        {
            try
            {
                return File.ReadAllText(path, Encoding.UTF8).IndexOf(LauncherMarker, StringComparison.Ordinal) >= 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsLauncherCopy(string path)
        {
            return SeenLauncherCopyMarker(path);
        }

        private static string TryProbeShimVersion(string shimPath, NodeInfo node, LauncherOptions options)
        {
            try
            {
                string existingPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
                string nodeDirectory = Path.GetDirectoryName(node.Path);
                LaunchSpec spec = new LaunchSpec
                {
                    FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe",
                    WorkingDirectory = options.AppDirectory,
                    RawArguments = "/d /s /c \"chcp 65001>nul & call \"" + shimPath + "\" --version\""
                };
                spec.Environment["PATH"] = nodeDirectory + ";" + existingPath;
                CommandOutput result = ProcessCapture.RunSync(spec, 8000);
                if (!result.Started || result.ExitCode != 0) return null;
                string[] lines = result.StdOut.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    string line = lines[i].Trim();
                    if (line.Length > 0) return line;
                }
            }
            catch
            {
            }
            return null;
        }
    }
}

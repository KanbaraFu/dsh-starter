using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DshStarter.Core
{
    public sealed class PluginService
    {
        private readonly LauncherContext _context;

        public PluginService(LauncherContext context)
        {
            _context = context;
        }

        public async Task<PluginListResult> ListAsync(CancellationToken cancellationToken)
        {
            LaunchSpec spec;
            try
            {
                spec = _context.CreateDshLaunch(DshCommands.BuildPluginListArguments());
            }
            catch (Exception ex)
            {
                return new PluginListResult { Success = false, Error = ex.Message };
            }

            CommandOutput output = await _context.RunCaptureAsync(spec, cancellationToken).ConfigureAwait(false);
            if (output.Canceled || cancellationToken.IsCancellationRequested)
            {
                return new PluginListResult { Success = false, Canceled = true, Error = "已取消", RawOutput = output.StdOut };
            }
            if (!output.Started || !string.IsNullOrEmpty(output.StartError))
            {
                return new PluginListResult
                {
                    Success = false,
                    Error = string.IsNullOrEmpty(output.StartError) ? "无法启动插件查询" : output.StartError,
                    RawOutput = output.StdOut
                };
            }
            if (output.ExitCode != 0)
            {
                return new PluginListResult
                {
                    Success = false,
                    Error = "插件列表命令失败（退出码 " + output.ExitCode + "）" + FormatDetail(output.StdErr, output.StdOut),
                    RawOutput = output.StdOut
                };
            }

            string text = output.StdOut ?? string.Empty;
            int start = text.IndexOf('[');
            int end = text.LastIndexOf(']');
            if (start < 0 || end <= start)
            {
                return new PluginListResult
                {
                    Success = false,
                    Error = "无法解析插件列表输出" + FormatDetail(output.StdErr, output.StdOut),
                    RawOutput = output.StdOut
                };
            }

            try
            {
                string json = text.Substring(start, end - start + 1);
                List<PluginListEntry> entries = JsonCompat.Deserialize<List<PluginListEntry>>(json);
                List<PluginInfo> plugins = new List<PluginInfo>();
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (entries != null)
                {
                    foreach (PluginListEntry entry in entries)
                    {
                        if (entry == null || entry.dependencies == null) continue;
                        foreach (KeyValuePair<string, PluginDependencyInfo> pair in entry.dependencies)
                        {
                            if (string.IsNullOrWhiteSpace(pair.Key)) continue;
                            if (!seen.Add(pair.Key)) continue;
                            string version = pair.Value != null && !string.IsNullOrWhiteSpace(pair.Value.version)
                                ? pair.Value.version.Trim()
                                : "?";
                            plugins.Add(new PluginInfo { Name = pair.Key, Version = version });
                        }
                    }
                }
                plugins.Sort(delegate(PluginInfo a, PluginInfo b)
                {
                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });
                return new PluginListResult { Success = true, Plugins = plugins, RawOutput = output.StdOut };
            }
            catch (Exception ex)
            {
                return new PluginListResult
                {
                    Success = false,
                    Error = "解析插件列表失败: " + ex.Message,
                    RawOutput = output.StdOut
                };
            }
        }

        private static string FormatDetail(string stderr, string stdout)
        {
            string detail = !string.IsNullOrWhiteSpace(stderr) ? stderr : stdout;
            if (string.IsNullOrWhiteSpace(detail)) return string.Empty;
            string trimmed = detail.Trim();
            if (trimmed.Length > 400) trimmed = trimmed.Substring(trimmed.Length - 400);
            return "：" + trimmed.Replace("\r", " ").Replace("\n", " ");
        }
    }
}

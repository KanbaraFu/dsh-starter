using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace DshStarter.Core
{
    public sealed class TcpListenerInfo
    {
        public int Port;
        public int Pid;
        public string Image;
    }

    public sealed class PortScanner
    {
        private static readonly HttpClient ProbeClient = CreateProbeClient();

        private static HttpClient CreateProbeClient()
        {
            HttpClientHandler handler = new HttpClientHandler { UseProxy = false };
            HttpClient client = new HttpClient(handler);
            client.Timeout = TimeSpan.FromMilliseconds(2000);
            return client;
        }

        public List<TcpListenerInfo> GetTcpListeners(int? portFilter)
        {
            List<TcpListenerInfo> listeners = new List<TcpListenerInfo>();
            try
            {
                LaunchSpec spec = new LaunchSpec { FileName = "netstat.exe" };
                spec.Arguments.Add("-ano");
                CommandOutput result = ProcessCapture.RunSync(spec, 6000);
                if (!result.Started || result.ExitCode != 0) return listeners;

                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string[] lines = result.StdOut.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < lines.Length; i++)
                {
                    string[] parts = lines[i].Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 5) continue;
                    if (!string.Equals(parts[0], "TCP", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!string.Equals(parts[3], "LISTENING", StringComparison.OrdinalIgnoreCase)) continue;

                    int port;
                    if (!TryGetPort(parts[1], out port)) continue;
                    if (portFilter.HasValue && portFilter.Value != port) continue;

                    int pid;
                    if (!int.TryParse(parts[4], out pid) || pid <= 0) continue;
                    string key = port + ":" + pid;
                    if (!seen.Add(key)) continue;

                    listeners.Add(new TcpListenerInfo
                    {
                        Port = port,
                        Pid = pid,
                        Image = GetImageName(pid)
                    });
                }
            }
            catch
            {
            }
            return listeners;
        }

        public List<NodeListener> GetNodeListeners(int? portFilter)
        {
            List<NodeListener> result = new List<NodeListener>();
            foreach (TcpListenerInfo listener in GetTcpListeners(portFilter))
            {
                if (!IsNodeImage(listener.Image)) continue;
                result.Add(new NodeListener
                {
                    Port = listener.Port,
                    Pid = listener.Pid,
                    Image = "node.exe",
                    IsWeb = false
                });
            }
            result.Sort(delegate(NodeListener a, NodeListener b) { return a.Port.CompareTo(b.Port); });
            return result;
        }

        public async Task<List<NodeListener>> ScanNodeListenersAsync(CancellationToken cancellationToken)
        {
            List<NodeListener> listeners = await Task.Run(delegate { return GetNodeListeners(null); }, cancellationToken).ConfigureAwait(false);
            List<Task> probes = new List<Task>();
            foreach (NodeListener listener in listeners)
            {
                NodeListener captured = listener;
                probes.Add(Task.Run(async delegate
                {
                    captured.IsWeb = await ProbeHtmlAsync(captured.Port, cancellationToken).ConfigureAwait(false);
                }, cancellationToken));
            }
            if (probes.Count > 0)
            {
                try
                {
                    await Task.WhenAll(probes).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
            }
            return listeners;
        }

        public async Task<bool> ProbeHtmlAsync(int port, CancellationToken cancellationToken)
        {
            try
            {
                using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    timeout.CancelAfter(1900);
                    using (HttpResponseMessage response = await ProbeClient.GetAsync(
                        "http://127.0.0.1:" + port + "/",
                        HttpCompletionOption.ResponseHeadersRead,
                        timeout.Token).ConfigureAwait(false))
                    {
                        // dsh 的 Web 界面在未携带令牌时会返回 401 的 HTML 页面，因此只要响应是 HTML 就视为 Web 界面。
                        if (response.Content == null || response.Content.Headers == null || response.Content.Headers.ContentType == null) return false;
                        string mediaType = response.Content.Headers.ContentType.MediaType ?? string.Empty;
                        return mediaType.IndexOf("text/html", StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool IsNodeImage(string image)
        {
            if (string.IsNullOrEmpty(image)) return false;
            string value = image.Trim();
            return string.Equals(value, "node", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(value, "node.exe", StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryGetPort(string localEndpoint, out int port)
        {
            port = 0;
            if (string.IsNullOrEmpty(localEndpoint)) return false;
            int colon = localEndpoint.LastIndexOf(':');
            if (colon < 0 || colon == localEndpoint.Length - 1) return false;
            return int.TryParse(localEndpoint.Substring(colon + 1), out port) && PortRules.IsValid(port);
        }

        private static string GetImageName(int pid)
        {
            try
            {
                using (Process process = Process.GetProcessById(pid))
                {
                    return process.ProcessName ?? string.Empty;
                }
            }
            catch
            {
                return "未知进程";
            }
        }
    }
}

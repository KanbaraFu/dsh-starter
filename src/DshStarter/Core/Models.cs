using System.Collections.Generic;

namespace DshStarter.Core
{
    public sealed class AppSettings
    {
        public string WorkDir { get; set; }
        public string DshPathOverride { get; set; }
        public string NodePathOverride { get; set; }
        public bool AutoOpenBrowser { get; set; }

        public AppSettings()
        {
            WorkDir = string.Empty;
            DshPathOverride = string.Empty;
            NodePathOverride = string.Empty;
            AutoOpenBrowser = true;
        }
    }

    public sealed class NpmInfo
    {
        public bool Found;
        public string Version;
        public string ExePath;
        public string CmdPath;
        public string CliJsPath;
        public string Error;
    }

    public enum NodeSource
    {
        None,
        Auto,
        Settings
    }

    public sealed class NodeInfo
    {
        public bool Found;
        public string Path;
        public string Version;
        public string DisplayVersion;
        public bool VersionParsed;
        public string RawVersion;
        public string Error;
        public NodeSource Source;
        public string ConfiguredPath;
        public NpmInfo Npm;

        public static NodeInfo Missing(string error, NodeSource source = NodeSource.None, string configuredPath = null)
        {
            return new NodeInfo
            {
                Found = false,
                Error = error,
                Source = source,
                ConfiguredPath = configuredPath,
                Npm = new NpmInfo()
            };
        }
    }

    public sealed class DshInstallation
    {
        public bool Available;
        public string ShimPath;
        public string BinJsPath;
        public string PackageDir;
        public string Version;
        public string Error;

        public bool CanRunDirect
        {
            get { return !string.IsNullOrEmpty(BinJsPath); }
        }
    }

    public sealed class PluginListEntry
    {
        public Dictionary<string, PluginDependencyInfo> dependencies { get; set; }
    }

    public sealed class PluginDependencyInfo
    {
        public string version { get; set; }
    }

    public sealed class RegistryPackageInfo
    {
        public string version { get; set; }
    }

    public sealed class PluginInfo
    {
        public string Name;
        public string Version;
    }

    public sealed class PluginListResult
    {
        public bool Success;
        public List<PluginInfo> Plugins = new List<PluginInfo>();
        public string Error;
        public string RawOutput;
        public bool Canceled;
    }

    public sealed class CommandOutput
    {
        public int ExitCode;
        public string StdOut;
        public string StdErr;
        public string StartError;
        public bool Canceled;
        public bool Started;
    }

    public enum NodeCheckAction
    {
        Continue,
        WarnAndContinue
    }

    public sealed class NodeCheckDecision
    {
        public NodeCheckAction Action;
        public string Title;
        public string Message;
    }

    public sealed class WebStartResult
    {
        public bool Success;
        public bool AlreadyRunning;
        public string Message;
    }

    public sealed class WebServiceInfo
    {
        public int Port;
        public WebState State;
        public string Url;
        public bool IsManaged;

        public bool IsActive
        {
            get
            {
                return State == WebState.Starting || State == WebState.Running || State == WebState.Stopping;
            }
        }
    }

    public sealed class NodeListener
    {
        public int Port;
        public int Pid;
        public string Image;
        public bool IsWeb;
        public string Source;
    }
}

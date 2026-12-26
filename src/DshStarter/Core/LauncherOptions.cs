using System;
using System.IO;
using System.Security.Principal;

namespace DshStarter.Core
{
    public sealed class LauncherOptions
    {
        public const string AppName = "DshStarter";
        public const string AppVersion = "0.1.0";
        public const string AppTitle = "DeepSeek Harness 启动器";
        public const string PackageName = "@deepseek-ai/dsh";
        public const string Profile = "web";
        public const int DefaultWebPort = 3080;
        public const string MinimumNodeVersion = "24.22.3";

        public string UserProfile
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); }
        }

        public string DshHome
        {
            get
            {
                string fromEnv = Environment.GetEnvironmentVariable("DSH_HOME");
                if (!string.IsNullOrWhiteSpace(fromEnv)) return fromEnv.Trim().Trim('"');
                return Path.Combine(UserProfile, ".dsh");
            }
        }

        public bool DshHomeFromEnvironment
        {
            get { return !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DSH_HOME")); }
        }

        public string ProfilesDir
        {
            get { return Path.Combine(DshHome, "profiles"); }
        }

        public string ProfileDir
        {
            get { return Path.Combine(ProfilesDir, Profile); }
        }

        public string SessionsDir
        {
            get { return Path.Combine(DshHome, "sessions"); }
        }

        public string LogsDir
        {
            get { return Path.Combine(DshHome, "launcher", "logs"); }
        }

        public string ProfileConfigFile
        {
            get { return Path.Combine(ProfileDir, "cordis.patch.yml"); }
        }

        public string SettingsDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    AppName);
            }
        }

        public string SettingsFile
        {
            get { return Path.Combine(SettingsDirectory, "settings.json"); }
        }

        public string AppDirectory
        {
            get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); }
        }

        public string DefaultWorkDir
        {
            get
            {
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string defaultWorkspace = Path.Combine(documents, "deepseek-harness", "default-workspace");
                if (Directory.Exists(defaultWorkspace)) return defaultWorkspace;
                string harnessDir = Path.Combine(documents, "deepseek-harness");
                if (Directory.Exists(harnessDir)) return harnessDir;
                return UserProfile;
            }
        }

        public string ResolveWorkDir(string savedWorkDir)
        {
            if (!string.IsNullOrWhiteSpace(savedWorkDir))
            {
                string candidate = savedWorkDir.Trim().Trim('"');
                if (Directory.Exists(candidate)) return Path.GetFullPath(candidate);
            }
            return DefaultWorkDir;
        }

        public string ApiBaseUrl
        {
            get { return Environment.GetEnvironmentVariable("DEEPSEEK_BASE_URL"); }
        }

        public bool HasApiBaseUrl
        {
            get { return !string.IsNullOrEmpty(ApiBaseUrl); }
        }

        public bool HasApiKey
        {
            get { return !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY")); }
        }

        public bool IsAdmin
        {
            get
            {
                try
                {
                    using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                    {
                        WindowsPrincipal principal = new WindowsPrincipal(identity);
                        return principal.IsInRole(WindowsBuiltInRole.Administrator);
                    }
                }
                catch
                {
                    return false;
                }
            }
        }
    }

    public static class PortRules
    {
        public static bool IsValid(int port)
        {
            return port >= 1 && port <= 65535;
        }

        public static bool TryParse(string text, out int port)
        {
            port = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            if (!int.TryParse(text.Trim(), out port)) return false;
            return IsValid(port);
        }
    }
}

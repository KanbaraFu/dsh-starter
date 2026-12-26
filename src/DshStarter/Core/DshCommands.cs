using System.Collections.Generic;
using System.Globalization;

namespace DshStarter.Core
{
    public static class DshCommands
    {
        public static List<string> BuildWebArguments(int port, bool customPort, bool autoOpen)
        {
            List<string> arguments = new List<string> { "--profile", LauncherOptions.Profile };
            if (customPort)
            {
                arguments.Add("--port");
                arguments.Add(port.ToString(CultureInfo.InvariantCulture));
            }
            if (!autoOpen) arguments.Add("--no-open");
            return arguments;
        }

        public static List<string> BuildPluginListArguments()
        {
            return new List<string>
            {
                "plugin", "--profile", LauncherOptions.Profile, "list", "--depth", "0", "--json"
            };
        }

        public static List<string> BuildDumpConfigArguments()
        {
            return new List<string> { "--profile", LauncherOptions.Profile, "--dump-config" };
        }

        public static List<string> BuildNpmInstallTagArguments(string tag)
        {
            return new List<string> { "install", "-g", LauncherOptions.PackageName + "@" + tag };
        }

        public static List<string> BuildNpmInstallLatestArguments()
        {
            return BuildNpmInstallTagArguments("latest");
        }

        public static List<string> BuildNpmInstallVersionArguments(string normalizedVersion)
        {
            return new List<string> { "install", "-g", LauncherOptions.PackageName + "@" + normalizedVersion };
        }

        public static List<string> BuildNpmUninstallArguments()
        {
            return new List<string> { "uninstall", "-g", LauncherOptions.PackageName };
        }

        public static List<string> BuildNpmViewVersionsArguments()
        {
            return new List<string> { "view", LauncherOptions.PackageName, "versions" };
        }
    }
}

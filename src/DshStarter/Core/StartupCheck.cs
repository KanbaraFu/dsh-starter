using System;

namespace DshStarter.Core
{
    public static class StartupCheck
    {
        public static NodeCheckDecision Evaluate(NodeInfo node)
        {
            if (node == null || !node.Found)
            {
                bool fromSettings = node != null && node.Source == NodeSource.Settings;
                string detail = node != null && !string.IsNullOrEmpty(node.Error) ? node.Error : "未找到可执行的 node.exe";
                string configuredPath = node != null && !string.IsNullOrEmpty(node.ConfiguredPath) ? node.ConfiguredPath : null;
                string message;
                if (fromSettings)
                {
                    message = "未检测到可用的 Node.js。\r\n\r\n" +
                              "通过设置配置的 Node.js 无法使用" +
                              (configuredPath != null ? "：" + configuredPath : string.Empty) + "\r\n" +
                              "原因：" + detail + "\r\n\r\n" +
                              "请点击左下角“设置”检查并修正 Node.js 路径（node.exe 或其所在目录）。\r\n" +
                              "如果尚未安装 Node.js，建议安装 " + LauncherOptions.MinimumNodeVersion + " 或更高版本。\r\n\r\n" +
                              "程序仍会继续启动。";
                }
                else
                {
                    message = "未检测到可用的 Node.js。\r\n\r\n" +
                              "Node.js 用于安装、更新或卸载 dsh，以及启动 dsh Web 服务。\r\n" +
                              "如果已安装 Node.js，请在“设置”中配置 Node.js 路径（node.exe 或其所在目录）。\r\n" +
                              "如果尚未安装 Node.js，建议安装 " + LauncherOptions.MinimumNodeVersion + " 或更高版本。\r\n\r\n" +
                              "程序仍会继续启动。";
                }

                return new NodeCheckDecision
                {
                    Action = NodeCheckAction.WarnAndContinue,
                    Title = LauncherOptions.AppName + " - 未检测到 Node.js",
                    Message = message
                };
            }

            bool detectedFromSettings = node.Source == NodeSource.Settings;
            string sourceText = detectedFromSettings
                ? "已通过设置检测到当前 Node.js"
                : "已自动检测到当前 Node.js";
            string display = !string.IsNullOrWhiteSpace(node.DisplayVersion)
                ? node.DisplayVersion.Trim()
                : (!string.IsNullOrWhiteSpace(node.Version) ? "v" + node.Version : "未知版本");
            string pathText = !string.IsNullOrEmpty(node.Path)
                ? "\r\n\r\n路径：" + node.Path
                : string.Empty;

            SemVer actual = null;
            bool parsed = node.VersionParsed &&
                          !string.IsNullOrEmpty(node.Version) &&
                          SemVer.TryParse(node.Version, out actual);
            if (!parsed)
            {
                string raw = string.IsNullOrWhiteSpace(node.RawVersion) ? "无版本输出" : node.RawVersion.Trim();
                return new NodeCheckDecision
                {
                    Action = NodeCheckAction.WarnAndContinue,
                    Title = LauncherOptions.AppName + " - Node.js 版本提醒",
                    Message = sourceText + "，但无法识别版本号（输出：" + display + "；原始输出：" + raw + "）。" + pathText + "\r\n\r\n" +
                              "如果版本低于 " + LauncherOptions.MinimumNodeVersion + "，安装或使用 dsh 时可能会出错。\r\n\r\n" +
                              "程序仍会继续启动。"
                };
            }

            SemVer required;
            if (!SemVer.TryParse(LauncherOptions.MinimumNodeVersion, out required) ||
                actual.CompareTo(required) >= 0)
            {
                return new NodeCheckDecision
                {
                    Action = NodeCheckAction.Continue,
                    Title = LauncherOptions.AppName + " - Node.js 检测结果",
                    Message = sourceText + "，版本号 " + display + "。" + pathText + "\r\n\r\n" +
                              "程序将继续启动。"
                };
            }

            return new NodeCheckDecision
            {
                Action = NodeCheckAction.WarnAndContinue,
                Title = LauncherOptions.AppName + " - Node.js 版本提醒",
                Message = sourceText + "，版本号 " + display + "，低于 " + LauncherOptions.MinimumNodeVersion + "。" + pathText + "\r\n\r\n" +
                          "安装或使用 dsh 时可能会出错。\r\n\r\n" +
                          "程序仍会继续启动。"
            };
        }
    }
}

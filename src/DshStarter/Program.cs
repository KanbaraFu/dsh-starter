using System;
using System.Windows.Forms;
using DshStarter.Core;
using DshStarter.UI;

namespace DshStarter
{
    internal static class Program
    {
        [STAThread]
        private static int Main()
        {
#if !NET48
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
#endif
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            try
            {
                LauncherOptions options = new LauncherOptions();
                SettingsStore store = new SettingsStore(options.SettingsFile);
                string loadError;
                AppSettings settings = store.Load(out loadError);
                NodeLocator locator = new NodeLocator(options, settings);
                NodeInfo node = locator.Probe(false);
                NodeCheckDecision decision = StartupCheck.Evaluate(node);

                // 每次启动都提示 Node.js 检测结果，但无论结果如何都允许继续进入程序。
                MessageBox.Show(
                    decision.Message,
                    decision.Title,
                    MessageBoxButtons.OK,
                    decision.Action == NodeCheckAction.WarnAndContinue ? MessageBoxIcon.Warning : MessageBoxIcon.Information);

                LauncherContext context = new LauncherContext();
                using (MainForm form = new MainForm(context))
                {
                    Application.Run(form);
                }
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "DshStarter 启动失败：\r\n" + ex.Message,
                    LauncherOptions.AppName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}

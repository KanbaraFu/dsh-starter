using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using DshStarter.Core;

namespace DshStarter.Checks
{
    internal static class UiSmoke
    {
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, StringBuilder lParam);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int maxCount);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extraInfo);
        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();

        private const uint WM_CLOSE = 0x0010;
        private const uint WM_COMMAND = 0x0111;
        private const uint WM_GETTEXT = 0x000D;
        private const uint WM_KEYDOWN = 0x0100;
        private const uint WM_KEYUP = 0x0101;
        private const uint BM_GETCHECK = 0x00F0;
        private const uint BM_CLICK = 0x00F5;
        private const uint CB_GETCOUNT = 0x0146;
        private const int VK_UP = 0x26;
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const int SW_RESTORE = 9;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        private static int _checks;
        private static int _failures;
        private static string _settingsFile;
        private static string _nodeVersionDisplay;

        public static int Run(string exePath, string outputRoot)
        {
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
            // 辅助进程必须与目标程序一样感知 DPI，否则窗口坐标、鼠标坐标和截图会按虚拟化坐标计算而出现偏移。
            try
            {
                if (!SetProcessDpiAwarenessContext(new IntPtr(-4))) SetProcessDPIAware();
            }
            catch
            {
                try { SetProcessDPIAware(); } catch { }
            }
            _checks = 0;
            _failures = 0;
            string fullExe = Path.GetFullPath(exePath);
            Console.WriteLine("DshStarter UI smoke (" + (Environment.Is64BitProcess ? "x64" : "x86") + "): " + fullExe);
            if (string.IsNullOrEmpty(outputRoot))
            {
                string variant = Path.GetFileName(Path.GetDirectoryName(fullExe));
                outputRoot = Path.Combine(Path.GetTempPath(), "dshstarter-ui-smoke", variant);
            }
            Directory.CreateDirectory(outputRoot);
            try
            {
                foreach (string old in Directory.GetFiles(outputRoot, "*.png")) File.Delete(old);
            }
            catch
            {
            }
            Console.WriteLine("  screenshots: " + outputRoot);

            string tempRoot = Path.Combine(Path.GetTempPath(), "dshstarter-ui-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);

            // 将自动打开浏览器关闭（备份并在结束时还原用户原有设置），避免测试弹出浏览器窗口。
            string settingsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DshStarter");
            _settingsFile = Path.Combine(settingsDir, "settings.json");
            bool settingsDirExisted = Directory.Exists(settingsDir);
            string originalSettings = File.Exists(_settingsFile) ? File.ReadAllText(_settingsFile, Encoding.UTF8) : null;
            bool settingsTouched = false;

            string machinePath = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine) ?? string.Empty;
            string userPath = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? string.Empty;
            string fullPath = machinePath + ";" + userPath + ";" + (Environment.GetEnvironmentVariable("PATH") ?? string.Empty);
            const string minimalPath = @"C:\Windows\System32;C:\Windows;C:\Windows\System32\Wbem";

            string nodeExe = FindExecutableInPath(fullPath, new[] { "node.exe" });
            _nodeVersionDisplay = null;
            if (!string.IsNullOrEmpty(nodeExe))
            {
                AppSettings probeSettings = new AppSettings { NodePathOverride = nodeExe };
                NodeInfo info = new NodeLocator(new LauncherOptions(), probeSettings).Probe(false);
                if (info.Found && info.VersionParsed) _nodeVersionDisplay = info.DisplayVersion;
                else nodeExe = null;
            }
            string lowerExe = FindLowerVersionExecutable(fullPath);
            Console.WriteLine("  node exe: " + (nodeExe ?? "(not found)") + " version=" + (_nodeVersionDisplay ?? "?"));
            Console.WriteLine("  lower-version stub: " + (lowerExe ?? "(not found)"));

            try
            {
                Directory.CreateDirectory(settingsDir);
                settingsTouched = true;

                TestMissingNode(fullExe, minimalPath, tempRoot, outputRoot);
                TestInvalidConfiguredNode(fullExe, fullPath, tempRoot, outputRoot);
                TestSettingsConfiguredNode(fullExe, fullPath, tempRoot, outputRoot, nodeExe);
                TestLowerVersionNode(fullExe, fullPath, tempRoot, outputRoot, lowerExe);
                TestMainGui(fullExe, fullPath, tempRoot, outputRoot);
                TestCloseWhileRunning(fullExe, fullPath, tempRoot, outputRoot);
            }
            catch (Exception ex)
            {
                _failures++;
                Console.WriteLine("[FAIL] ui smoke exception: " + ex);
            }
            finally
            {
                if (settingsTouched)
                {
                    try
                    {
                        if (originalSettings != null) File.WriteAllText(_settingsFile, originalSettings, new UTF8Encoding(false));
                        else if (File.Exists(_settingsFile)) File.Delete(_settingsFile);
                        if (!settingsDirExisted && Directory.Exists(settingsDir) && Directory.GetFileSystemEntries(settingsDir).Length == 0)
                        {
                            Directory.Delete(settingsDir);
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("  settings restore warning: " + ex.Message);
                    }
                }
                try
                {
                    if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
                }
                catch
                {
                }
            }

            Console.WriteLine();
            Console.WriteLine(_failures == 0
                ? "PASS: " + _checks + " UI checks"
                : "FAIL: " + _failures + " of " + _checks + " UI checks failed");
            return _failures == 0 ? 0 : 1;
        }

        private static void WriteSettings(string nodeOverride)
        {
            string json = "{\"WorkDir\":\"\",\"DshPathOverride\":\"\",\"NodePathOverride\":\"" +
                          (nodeOverride ?? string.Empty).Replace("\\", "\\\\") + "\",\"AutoOpenBrowser\":false}";
            File.WriteAllText(_settingsFile, json, new UTF8Encoding(false));
        }

        private static IntPtr ExpectStartupPrompt(Process process, string label, string titlePart, string[] contains, string[] notContains, string screenshotPath)
        {
            IntPtr dialog = WaitDialog(process, "Node.js", 20000);
            Check(label + ": startup prompt shown", dialog != IntPtr.Zero);
            if (dialog == IntPtr.Zero)
            {
                DumpWindows(process);
                return IntPtr.Zero;
            }
            string title = WindowText(dialog);
            string all = AllChildText(dialog);
            Console.WriteLine("    prompt title: " + title);
            Console.WriteLine("    prompt: " + all.Replace("\r", string.Empty).Replace("\n", " | "));
            Check(label + ": prompt title mentions expected result", title.IndexOf(titlePart, StringComparison.Ordinal) >= 0, title);
            if (contains != null)
            {
                for (int i = 0; i < contains.Length; i++)
                {
                    Check(label + ": prompt contains " + contains[i], all.IndexOf(contains[i], StringComparison.Ordinal) >= 0);
                }
            }
            if (notContains != null)
            {
                for (int i = 0; i < notContains.Length; i++)
                {
                    Check(label + ": prompt does not contain " + notContains[i], all.IndexOf(notContains[i], StringComparison.Ordinal) < 0);
                }
            }
            BringToFront(dialog);
            Thread.Sleep(300);
            CaptureWindow(dialog, screenshotPath);
            DismissDialog(dialog, "确定", "OK", 1);
            return dialog;
        }

        private static bool FindSidebarHint(IntPtr main, out IntPtr hint, out IntPtr settings)
        {
            hint = FindChildContaining(main, "未检测到 Node.js", false, true);
            settings = FindChild(main, "设置", true, true);
            return hint != IntPtr.Zero;
        }

        private static void CheckHintAboveSettings(IntPtr main, string label)
        {
            IntPtr hint;
            IntPtr settings;
            bool found = FindSidebarHint(main, out hint, out settings);
            Check(label + ": sidebar Node.js hint visible", found);
            Check(label + ": sidebar settings button found", settings != IntPtr.Zero);
            if (!found || settings == IntPtr.Zero) return;

            string text = WindowText(hint);
            Check(label + ": sidebar hint mentions configure in settings", text.IndexOf("设置", StringComparison.Ordinal) >= 0, text);
            RECT hintRect;
            RECT settingsRect;
            if (GetWindowRect(hint, out hintRect) && GetWindowRect(settings, out settingsRect))
            {
                Console.WriteLine("    hint rect: " + hintRect.Left + "," + hintRect.Top + "-" + hintRect.Right + "," + hintRect.Bottom +
                                  " settings rect: " + settingsRect.Left + "," + settingsRect.Top + "-" + settingsRect.Right + "," + settingsRect.Bottom);
                Check(label + ": sidebar hint above settings button", hintRect.Bottom <= settingsRect.Top + 2,
                    "hintBottom=" + hintRect.Bottom + " settingsTop=" + settingsRect.Top);
                Check(label + ": sidebar hint aligned with settings button",
                    hintRect.Left <= settingsRect.Right && hintRect.Right >= settingsRect.Left);
            }
            else
            {
                Check(label + ": sidebar hint and settings rects available", false);
            }
        }

        private static void TestMissingNode(string exePath, string minimalPath, string tempRoot, string outputRoot)
        {
            Console.WriteLine("  [1] startup check without Node.js (prompt, then continue)");
            WriteSettings(string.Empty);
            string home = Path.Combine(tempRoot, "home-missing");
            Directory.CreateDirectory(home);
            Process process = StartExe(exePath, minimalPath, home);
            try
            {
                IntPtr dialog = ExpectStartupPrompt(process, "missing node", "未检测到 Node.js",
                    new[] { "未检测到可用的 Node.js", "如果已安装 Node.js", "“设置”中配置", "程序仍会继续启动" },
                    new[] { "程序即将退出" },
                    Path.Combine(outputRoot, "01-missing-node.png"));
                if (dialog == IntPtr.Zero) return;

                IntPtr main = WaitMainWindow(process, "DeepSeek Harness 启动器", 30000);
                Check("missing node: main window shown after prompt", main != IntPtr.Zero,
                    process.HasExited ? "exited with code " + SafeExitCode(process) : string.Empty);
                if (main == IntPtr.Zero)
                {
                    DumpWindows(process);
                    return;
                }
                BringToFront(main);
                Thread.Sleep(700);
                CaptureWindow(main, Path.Combine(outputRoot, "01b-missing-node-main.png"));
                CheckHintAboveSettings(main, "missing node");

                PostMessage(main, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                bool exited = WaitExit(process, 12000);
                Check("missing node: app exits cleanly", exited);
                if (exited) Check("missing node: exit code is 0", process.ExitCode == 0, process.ExitCode.ToString());
                if (!exited) DumpWindows(process);
            }
            finally
            {
                if (!process.HasExited)
                {
                    try { process.Kill(); } catch { }
                }
                process.Dispose();
            }
        }

        private static void TestInvalidConfiguredNode(string exePath, string fullPath, string tempRoot, string outputRoot)
        {
            Console.WriteLine("  [2] startup check with invalid configured Node.js (prompt, then continue)");
            WriteSettings("C:\\missing-dshstarter-node\\node.exe");
            string home = Path.Combine(tempRoot, "home-invalid-config");
            Directory.CreateDirectory(home);
            Process process = StartExe(exePath, fullPath, home);
            try
            {
                IntPtr dialog = ExpectStartupPrompt(process, "invalid configured node", "未检测到 Node.js",
                    new[] { "未检测到可用的 Node.js", "通过设置配置的 Node.js", "missing-dshstarter-node", "“设置”", "程序仍会继续启动" },
                    new[] { "程序即将退出" },
                    Path.Combine(outputRoot, "02-invalid-settings-node.png"));
                if (dialog == IntPtr.Zero) return;

                IntPtr main = WaitMainWindow(process, "DeepSeek Harness 启动器", 30000);
                Check("invalid configured node: main window shown after prompt", main != IntPtr.Zero,
                    process.HasExited ? "exited with code " + SafeExitCode(process) : string.Empty);
                if (main == IntPtr.Zero)
                {
                    DumpWindows(process);
                    return;
                }
                BringToFront(main);
                Thread.Sleep(700);
                CaptureWindow(main, Path.Combine(outputRoot, "02b-invalid-settings-main.png"));
                CheckHintAboveSettings(main, "invalid configured node");

                PostMessage(main, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                bool exited = WaitExit(process, 12000);
                Check("invalid configured node: app exits cleanly", exited);
                if (exited) Check("invalid configured node: exit code is 0", process.ExitCode == 0, process.ExitCode.ToString());
                if (!exited) DumpWindows(process);
            }
            finally
            {
                if (!process.HasExited)
                {
                    try { process.Kill(); } catch { }
                }
                process.Dispose();
            }
        }

        private static void TestSettingsConfiguredNode(string exePath, string fullPath, string tempRoot, string outputRoot, string nodeExe)
        {
            Console.WriteLine("  [3] startup check with Node.js configured in settings");
            if (string.IsNullOrEmpty(nodeExe))
            {
                Console.WriteLine("    skipped: node.exe not found in PATH");
                return;
            }
            WriteSettings(nodeExe);
            string home = Path.Combine(tempRoot, "home-settings-node");
            Directory.CreateDirectory(home);
            Process process = StartExe(exePath, fullPath, home);
            try
            {
                List<string> contains = new List<string> { "已通过设置检测到当前 Node.js", "程序将继续启动" };
                if (!string.IsNullOrEmpty(_nodeVersionDisplay)) contains.Add(_nodeVersionDisplay);
                IntPtr dialog = ExpectStartupPrompt(process, "settings node", "Node.js 检测结果",
                    contains.ToArray(),
                    new[] { "已自动检测到当前 Node.js" },
                    Path.Combine(outputRoot, "03-settings-node.png"));
                if (dialog == IntPtr.Zero) return;

                IntPtr main = WaitMainWindow(process, "DeepSeek Harness 启动器", 30000);
                Check("settings node: main window shown after prompt", main != IntPtr.Zero,
                    process.HasExited ? "exited with code " + SafeExitCode(process) : string.Empty);
                if (main == IntPtr.Zero)
                {
                    DumpWindows(process);
                    return;
                }
                BringToFront(main);
                Thread.Sleep(600);
                Check("settings node: sidebar missing-node hint hidden", FindChildContaining(main, "未检测到 Node.js", false, true) == IntPtr.Zero);

                PostMessage(main, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                bool exited = WaitExit(process, 12000);
                Check("settings node: app exits cleanly", exited);
                if (exited) Check("settings node: exit code is 0", process.ExitCode == 0, process.ExitCode.ToString());
                if (!exited) DumpWindows(process);
            }
            finally
            {
                if (!process.HasExited)
                {
                    try { process.Kill(); } catch { }
                }
                process.Dispose();
            }
        }

        private static void TestLowerVersionNode(string exePath, string fullPath, string tempRoot, string outputRoot, string lowerExe)
        {
            Console.WriteLine("  [4] startup check with lower Node.js version (prompt, then continue)");
            if (string.IsNullOrEmpty(lowerExe))
            {
                Console.WriteLine("    skipped: no lower-version executable stub found");
                return;
            }
            AppSettings lowerSettings = new AppSettings { NodePathOverride = lowerExe };
            NodeInfo lowerInfo = new NodeLocator(new LauncherOptions(), lowerSettings).Probe(false);
            string display = lowerInfo.Found ? lowerInfo.DisplayVersion : "v0.1.0";
            WriteSettings(lowerExe);
            string home = Path.Combine(tempRoot, "home-lower-node");
            Directory.CreateDirectory(home);
            Process process = StartExe(exePath, fullPath, home);
            try
            {
                IntPtr dialog = ExpectStartupPrompt(process, "lower node", "Node.js 版本提醒",
                    new[] { "已通过设置检测到当前 Node.js", display, "低于 24.22.3", "安装或使用 dsh 时可能会出错", "程序仍会继续启动" },
                    new[] { "程序即将退出" },
                    Path.Combine(outputRoot, "04-lower-version-node.png"));
                if (dialog == IntPtr.Zero) return;

                IntPtr main = WaitMainWindow(process, "DeepSeek Harness 启动器", 30000);
                Check("lower node: main window shown after prompt", main != IntPtr.Zero,
                    process.HasExited ? "exited with code " + SafeExitCode(process) : string.Empty);
                if (main == IntPtr.Zero)
                {
                    DumpWindows(process);
                    return;
                }
                BringToFront(main);
                Thread.Sleep(600);
                Check("lower node: sidebar missing-node hint hidden", FindChildContaining(main, "未检测到 Node.js", false, true) == IntPtr.Zero);

                PostMessage(main, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                bool exited = WaitExit(process, 12000);
                Check("lower node: app exits cleanly", exited);
                if (exited) Check("lower node: exit code is 0", process.ExitCode == 0, process.ExitCode.ToString());
                if (!exited) DumpWindows(process);
            }
            finally
            {
                if (!process.HasExited)
                {
                    try { process.Kill(); } catch { }
                }
                process.Dispose();
            }
        }

        private static void TestMainGui(string exePath, string fullPath, string tempRoot, string outputRoot)
        {
            Console.WriteLine("  [5] main window, multi-instance Web services, pages");
            WriteSettings(string.Empty);
            string home = Path.Combine(tempRoot, "home-gui");
            Directory.CreateDirectory(home);
            Process process = StartExe(exePath, fullPath, home);
            try
            {
                List<string> startupContains = new List<string> { "已自动检测到当前 Node.js", "程序将继续启动" };
                if (!string.IsNullOrEmpty(_nodeVersionDisplay)) startupContains.Add(_nodeVersionDisplay);
                IntPtr startupDialog = ExpectStartupPrompt(process, "auto node", "Node.js 检测结果",
                    startupContains.ToArray(),
                    new[] { "程序即将退出" },
                    Path.Combine(outputRoot, "05-startup-auto-node.png"));
                if (startupDialog == IntPtr.Zero) return;

                IntPtr main = WaitMainWindow(process, "DeepSeek Harness 启动器", 45000);
                Check("gui: main window shown", main != IntPtr.Zero, process.HasExited ? "exited with code " + SafeExitCode(process) : string.Empty);
                if (main == IntPtr.Zero)
                {
                    DumpWindows(process);
                    return;
                }
                Console.WriteLine("    main title: " + WindowText(main));
                BringToFront(main);
                Thread.Sleep(700);
                Check("gui: sidebar shows version v0.1.0", FindChildContaining(main, "v0.1.0", false, true) != IntPtr.Zero);
                Check("gui: sidebar missing-node hint hidden when Node present", FindChildContaining(main, "未检测到 Node.js", false, true) == IntPtr.Zero);

                bool currentIsAdmin = IsCurrentProcessAdmin();
                IntPtr permissionNotice = FindChildContaining(main, "权限提示：", false, true);
                Check("overview: permission notice visible", permissionNotice != IntPtr.Zero);
                if (permissionNotice != IntPtr.Zero)
                {
                    string noticeText = WindowText(permissionNotice);
                    Console.WriteLine("    permission notice: " + noticeText);
                    if (currentIsAdmin)
                    {
                        Check("overview: admin notice says administrator rights granted",
                            noticeText.IndexOf("当前程序已获得管理员权限", StringComparison.Ordinal) >= 0, noticeText);
                    }
                    else
                    {
                        Check("overview: non-admin notice says no administrator rights",
                            noticeText.IndexOf("当前程序没有管理员权限", StringComparison.Ordinal) >= 0, noticeText);
                        Check("overview: non-admin notice mentions npm impact",
                            noticeText.IndexOf("全局 npm 安装等操作可能受影响", StringComparison.Ordinal) >= 0, noticeText);
                    }
                }
                CaptureWindow(main, Path.Combine(outputRoot, "06-overview.png"));

                IntPtr overviewCombo = FindVisibleComboBox(main);
                Check("overview: service dropdown found", overviewCombo != IntPtr.Zero);
                if (overviewCombo != IntPtr.Zero)
                {
                    Check("overview: dropdown disabled when no service running", !IsWindowEnabled(overviewCombo));
                }
                IntPtr overviewOpen = FindChild(main, "打开 Web 界面", true, true);
                Check("overview: open button found", overviewOpen != IntPtr.Zero);
                if (overviewOpen != IntPtr.Zero)
                {
                    Check("overview: open button disabled when no service running", !IsWindowEnabled(overviewOpen));
                }

                IntPtr navWeb = FindChild(main, "Web 服务", true, true);
                Check("gui: sidebar Web button found", navWeb != IntPtr.Zero);
                Click(navWeb, main);
                IntPtr startButton = WaitChild(main, "启动服务", true, true, 8000);
                Check("gui: Web page merged start button visible", startButton != IntPtr.Zero);
                if (startButton == IntPtr.Zero)
                {
                    CaptureWindow(main, Path.Combine(outputRoot, "debug-web-page.png"));
                    return;
                }
                Check("gui: legacy default-port start button removed", FindChild(main, "启动默认端口（3080）", true, true) == IntPtr.Zero);
                Check("gui: legacy custom start button removed", FindChild(main, "启动", true, true) == IntPtr.Zero);
                Check("gui: legacy custom port label removed", FindChild(main, "自定义端口", false, true) == IntPtr.Zero);
                Check("gui: port label present", FindChild(main, "端口", false, true) != IntPtr.Zero);
                Check("gui: default port input is 3080", FindVisibleEditWithText(main, "3080") != IntPtr.Zero);
                Check("gui: default port 3080 free before start", !IsPortListening(3080));
                Check("gui: default port 3081 free before test", !IsPortListening(3081));
                Thread.Sleep(700);
                CaptureWindow(main, Path.Combine(outputRoot, "07-web-idle.png"));

                IntPtr combo = FindVisibleComboBox(main);
                Check("gui: open dropdown found", combo != IntPtr.Zero);
                if (combo != IntPtr.Zero)
                {
                    Check("gui: open dropdown disabled with no running service", !IsWindowEnabled(combo));
                    Check("gui: open dropdown shows placeholder when none running", ComboCount(combo) == 1 && ComboText(combo).IndexOf("无已启动", StringComparison.Ordinal) >= 0,
                        "count=" + ComboCount(combo) + " text=" + ComboText(combo));
                }
                IntPtr openInitial = FindChild(main, "打开界面", true, true);
                Check("gui: open button disabled with no running service", openInitial != IntPtr.Zero && !IsWindowEnabled(openInitial));

                IntPtr autoOpen = FindChild(main, "启动后自动打开浏览器", false, true);
                Check("gui: auto-open checkbox found", autoOpen != IntPtr.Zero);
                if (autoOpen != IntPtr.Zero)
                {
                    bool checkedNow = SendMessage(autoOpen, BM_GETCHECK, IntPtr.Zero, IntPtr.Zero).ToInt64() == 1;
                    Check("gui: auto-open disabled for test run", !checkedNow);
                }

                startButton = FindChild(main, "启动服务", true, true);
                Click(startButton, main);
                Console.WriteLine("    starting Web service on current port 3080 ...");
                bool running = WaitUntil(delegate
                {
                    IntPtr open = FindChild(main, "打开界面", true, true);
                    IntPtr comboNow = FindVisibleComboBox(main);
                    return open != IntPtr.Zero && IsWindowEnabled(open) && IsPortListening(3080) &&
                           comboNow != IntPtr.Zero && IsWindowEnabled(comboNow) && ComboCount(comboNow) == 1;
                }, 90000);
                Check("gui: Web service running on 3080", running);
                if (running)
                {
                    Thread.Sleep(700);
                    IntPtr startAfterOne = FindChild(main, "启动服务", true, true);
                    Check("gui: start service button stays enabled after first start", startAfterOne != IntPtr.Zero && IsWindowEnabled(startAfterOne));
                    combo = FindVisibleComboBox(main);
                    Check("gui: open dropdown enabled after first start", combo != IntPtr.Zero && IsWindowEnabled(combo));
                    if (combo != IntPtr.Zero)
                    {
                        Check("gui: open dropdown lists port 3080", ComboCount(combo) == 1 && ComboText(combo).IndexOf("3080", StringComparison.Ordinal) >= 0,
                            "count=" + ComboCount(combo) + " text=" + ComboText(combo));
                    }
                    CaptureWindow(main, Path.Combine(outputRoot, "08-web-one-running.png"));

                    bool portNudged = SetPortInputValue(main, 3080, 3081);
                    Check("gui: port input changed to 3081", portNudged);
                    if (portNudged)
                    {
                        IntPtr startSecondButton = FindChild(main, "启动服务", true, true);
                        Click(startSecondButton, main);
                        Console.WriteLine("    starting second Web service on current port 3081 ...");
                        bool secondRunning = WaitUntil(delegate
                        {
                            IntPtr comboNow = FindVisibleComboBox(main);
                            return IsPortListening(3081) && comboNow != IntPtr.Zero && IsWindowEnabled(comboNow) && ComboCount(comboNow) == 2;
                        }, 90000);
                        Check("gui: second Web service running on 3081", secondRunning);
                        if (secondRunning)
                        {
                            Thread.Sleep(800);
                            IntPtr startAfterTwo = FindChild(main, "启动服务", true, true);
                            Check("gui: start service button stays enabled with two services", startAfterTwo != IntPtr.Zero && IsWindowEnabled(startAfterTwo));
                            Check("gui: both ports listening", IsPortListening(3080) && IsPortListening(3081));
                            combo = FindVisibleComboBox(main);
                            if (combo != IntPtr.Zero)
                            {
                                Check("gui: open dropdown lists two services", ComboCount(combo) == 2, ComboCount(combo).ToString());
                                Check("gui: open dropdown selects newly started 3081", ComboText(combo).IndexOf("3081", StringComparison.Ordinal) >= 0, ComboText(combo));
                            }
                            CaptureWindow(main, Path.Combine(outputRoot, "09-web-two-running.png"));

                            IntPtr stop = FindChild(main, "停止服务", true, true);
                            Check("gui: stop button found and enabled", stop != IntPtr.Zero && IsWindowEnabled(stop));
                            if (stop != IntPtr.Zero)
                            {
                                Click(stop, main);
                                IntPtr confirm = WaitDialog(process, "停止 Web 服务", 10000);
                                Check("gui: stop confirmation shown", confirm != IntPtr.Zero);
                                if (confirm != IntPtr.Zero)
                                {
                                    string confirmText = AllChildText(confirm);
                                    Check("gui: stop confirmation targets selected port 3081", confirmText.IndexOf("3081", StringComparison.Ordinal) >= 0, confirmText);
                                    BringToFront(confirm);
                                    Thread.Sleep(300);
                                    CaptureWindow(confirm, Path.Combine(outputRoot, "10-stop-confirm-3081.png"));
                                    DismissDialog(confirm, "是", "Yes", 6);
                                }
                            }
                            bool oneStopped = WaitUntil(delegate
                            {
                                IntPtr comboNow = FindVisibleComboBox(main);
                                return !IsPortListening(3081) && IsPortListening(3080) &&
                                       comboNow != IntPtr.Zero && IsWindowEnabled(comboNow) && ComboCount(comboNow) == 1;
                            }, 20000);
                            Check("gui: selected service 3081 stopped, 3080 still running", oneStopped);
                            if (oneStopped)
                            {
                                combo = FindVisibleComboBox(main);
                                if (combo != IntPtr.Zero)
                                {
                                    Check("gui: open dropdown now lists 3080", ComboText(combo).IndexOf("3080", StringComparison.Ordinal) >= 0, ComboText(combo));
                                }
                                IntPtr openLeft = FindChild(main, "打开界面", true, true);
                                Check("gui: open button still enabled for remaining service", openLeft != IntPtr.Zero && IsWindowEnabled(openLeft));
                                Thread.Sleep(500);
                                CaptureWindow(main, Path.Combine(outputRoot, "11-web-one-left.png"));

                                IntPtr stop2 = FindChild(main, "停止服务", true, true);
                                Click(stop2, main);
                                IntPtr confirm2 = WaitDialog(process, "停止 Web 服务", 10000);
                                Check("gui: second stop confirmation shown", confirm2 != IntPtr.Zero);
                                if (confirm2 != IntPtr.Zero)
                                {
                                    string confirmText2 = AllChildText(confirm2);
                                    Check("gui: second stop confirmation targets port 3080", confirmText2.IndexOf("3080", StringComparison.Ordinal) >= 0, confirmText2);
                                    DismissDialog(confirm2, "是", "Yes", 6);
                                }
                                bool allStopped = WaitUntil(delegate
                                {
                                    IntPtr comboNow = FindVisibleComboBox(main);
                                    return !IsPortListening(3080) && comboNow != IntPtr.Zero && !IsWindowEnabled(comboNow);
                                }, 20000);
                                Check("gui: all Web services stopped", allStopped);
                                if (allStopped)
                                {
                                    Thread.Sleep(500);
                                    combo = FindVisibleComboBox(main);
                                    IntPtr openAfter = FindChild(main, "打开界面", true, true);
                                    IntPtr startAfter = FindChild(main, "启动服务", true, true);
                                    Check("gui: open dropdown disabled again after all stopped", combo != IntPtr.Zero && !IsWindowEnabled(combo));
                                    Check("gui: open button disabled again after all stopped", openAfter != IntPtr.Zero && !IsWindowEnabled(openAfter));
                                    Check("gui: start service button enabled after all stopped", startAfter != IntPtr.Zero && IsWindowEnabled(startAfter));
                                    CaptureWindow(main, Path.Combine(outputRoot, "12-web-all-stopped.png"));
                                }
                            }
                        }
                        else
                        {
                            CaptureWindow(main, Path.Combine(outputRoot, "debug-web-second-not-running.png"));
                        }
                    }
                }
                else
                {
                    CaptureWindow(main, Path.Combine(outputRoot, "debug-web-not-running.png"));
                }

                string[][] pages =
                {
                    new[] { "插件管理", "13-plugins.png", "刷新列表" },
                    new[] { "安装与环境", "14-environment.png", "检查 latest 版本" },
                    new[] { "数据与命令行", "15-tools.png", "打开交互式 CMD" },
                    new[] { "运行任务", "16-tasks.png", "清空日志" }
                };
                for (int i = 0; i < pages.Length; i++)
                {
                    string title = pages[i][0];
                    IntPtr nav = FindChild(main, title, true, true);
                    Check("gui: nav " + title + " found", nav != IntPtr.Zero);
                    if (nav == IntPtr.Zero) continue;
                    Click(nav, main);
                    IntPtr marker = WaitChild(main, pages[i][2], true, true, 10000);
                    Check("gui: page " + title + " active", marker != IntPtr.Zero);
                    if (title == "插件管理")
                    {
                        WaitUntil(delegate
                        {
                            IntPtr refresh = FindChild(main, "刷新列表", true, true);
                            return refresh != IntPtr.Zero && IsWindowEnabled(refresh);
                        }, 20000);
                        Thread.Sleep(700);
                    }
                    else if (title == "安装与环境")
                    {
                        IntPtr dump = WaitChild(main, "查看组合配置", true, true, 8000);
                        Check("gui: dump-config button found", dump != IntPtr.Zero);
                        if (dump != IntPtr.Zero)
                        {
                            Click(dump, main);
                            IntPtr viewer = WaitOwnedForm(process, "组合配置", false, 30000);
                            Check("gui: dump-config viewer shown", viewer != IntPtr.Zero);
                            if (viewer != IntPtr.Zero)
                            {
                                BringToFront(viewer);
                                Thread.Sleep(400);
                                CaptureWindow(viewer, Path.Combine(outputRoot, "14b-dump-config.png"));
                                IntPtr close = FindChild(viewer, "关闭", true, true);
                                Click(close, viewer);
                                bool viewerClosed = WaitUntil(delegate { return !IsWindow(viewer) || !IsWindowVisible(viewer); }, 6000);
                                Check("gui: dump-config viewer closed", viewerClosed);
                            }
                        }
                        Thread.Sleep(500);
                    }
                    else
                    {
                        Thread.Sleep(900);
                    }
                    CaptureWindow(main, Path.Combine(outputRoot, pages[i][1]));
                }
                // 回到概览确认下拉框在无服务时仍为灰色。

                IntPtr settingsButton = FindChild(main, "设置", true, true);
                Check("gui: sidebar settings button found", settingsButton != IntPtr.Zero);
                if (settingsButton != IntPtr.Zero)
                {
                    Click(settingsButton, main);
                    IntPtr settings = WaitOwnedForm(process, "设置", true, 8000);
                    Check("gui: settings dialog shown", settings != IntPtr.Zero);
                    if (settings != IntPtr.Zero)
                    {
                        BringToFront(settings);
                        Thread.Sleep(400);
                        CaptureWindow(settings, Path.Combine(outputRoot, "17-settings.png"));
                        IntPtr cancel = FindChild(settings, "取消", true, true);
                        Check("gui: settings cancel button found", cancel != IntPtr.Zero);
                        if (cancel != IntPtr.Zero) Click(cancel, settings);
                        bool settingsClosed = WaitUntil(delegate { return !IsWindow(settings); }, 6000);
                        Check("gui: settings dialog closed", settingsClosed);
                    }
                }

                BringToFront(main);
                Thread.Sleep(300);
                IntPtr navOverview = FindChild(main, "概览", true, true);
                if (navOverview != IntPtr.Zero) Click(navOverview, main);
                Thread.Sleep(700);
                IntPtr overviewComboEnd = FindVisibleComboBox(main);
                Check("overview: dropdown still disabled when no service running", overviewComboEnd != IntPtr.Zero && !IsWindowEnabled(overviewComboEnd));
                CaptureWindow(main, Path.Combine(outputRoot, "18-overview-final.png"));

                PostMessage(main, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                bool exited = WaitExit(process, 12000);
                Check("gui: app exits cleanly", exited);
                if (exited) Check("gui: exit code is 0", process.ExitCode == 0, process.ExitCode.ToString());
                if (!exited) DumpWindows(process);
            }
            finally
            {
                if (!process.HasExited)
                {
                    try { process.Kill(); } catch { }
                }
                process.Dispose();
            }
        }

        private static void TestCloseWhileRunning(string exePath, string fullPath, string tempRoot, string outputRoot)
        {
            Console.WriteLine("  [6] close while two Web services are running");
            WriteSettings(string.Empty);
            string home = Path.Combine(tempRoot, "home-close");
            Directory.CreateDirectory(home);
            Process process = StartExe(exePath, fullPath, home);
            try
            {
                List<string> startupContains = new List<string> { "已自动检测到当前 Node.js", "程序将继续启动" };
                if (!string.IsNullOrEmpty(_nodeVersionDisplay)) startupContains.Add(_nodeVersionDisplay);
                IntPtr startupDialog = ExpectStartupPrompt(process, "close startup", "Node.js 检测结果",
                    startupContains.ToArray(),
                    new[] { "程序即将退出" },
                    Path.Combine(outputRoot, "20-close-startup-node.png"));
                if (startupDialog == IntPtr.Zero) return;

                IntPtr main = WaitMainWindow(process, "DeepSeek Harness 启动器", 45000);
                Check("close: main window shown", main != IntPtr.Zero);
                if (main == IntPtr.Zero)
                {
                    DumpWindows(process);
                    return;
                }
                BringToFront(main);
                Thread.Sleep(500);

                IntPtr navWeb = FindChild(main, "Web 服务", true, true);
                Click(navWeb, main);
                IntPtr startButton = WaitChild(main, "启动服务", true, true, 8000);
                Check("close: Web page ready", startButton != IntPtr.Zero);
                if (startButton == IntPtr.Zero) return;
                Click(startButton, main);
                Console.WriteLine("    starting Web service on current port 3080 ...");
                bool running = WaitUntil(delegate
                {
                    IntPtr open = FindChild(main, "打开界面", true, true);
                    IntPtr comboNow = FindVisibleComboBox(main);
                    return open != IntPtr.Zero && IsWindowEnabled(open) && IsPortListening(3080) &&
                           comboNow != IntPtr.Zero && IsWindowEnabled(comboNow) && ComboCount(comboNow) == 1;
                }, 90000);
                Check("close: Web service running", running);
                if (!running) return;

                bool portNudged = SetPortInputValue(main, 3080, 3081);
                Check("close: port input changed to 3081", portNudged);
                if (portNudged)
                {
                    IntPtr startSecondButton = FindChild(main, "启动服务", true, true);
                    Click(startSecondButton, main);
                    Console.WriteLine("    starting second Web service on current port 3081 ...");
                    bool secondRunning = WaitUntil(delegate
                    {
                        IntPtr comboNow = FindVisibleComboBox(main);
                        return IsPortListening(3081) && comboNow != IntPtr.Zero && IsWindowEnabled(comboNow) && ComboCount(comboNow) == 2;
                    }, 90000);
                    Check("close: second Web service running", secondRunning);
                    if (!secondRunning) return;
                }

                PostMessage(main, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                IntPtr confirm = WaitDialog(process, "DshStarter", 10000);
                Check("close: confirmation dialog shown", confirm != IntPtr.Zero);
                if (confirm == IntPtr.Zero)
                {
                    DumpWindows(process);
                    return;
                }
                string all = AllChildText(confirm);
                Console.WriteLine("    prompt: " + all.Replace("\r", string.Empty).Replace("\n", " | "));
                Check("close: confirmation mentions Web service still running", all.IndexOf("Web 服务仍在运行", StringComparison.Ordinal) >= 0);
                Check("close: confirmation mentions both services", all.IndexOf("共 2 个", StringComparison.Ordinal) >= 0, all);
                Check("close: no spurious other-task warning", all.IndexOf("仍有命令或任务正在运行", StringComparison.Ordinal) < 0);
                BringToFront(confirm);
                Thread.Sleep(300);
                CaptureWindow(confirm, Path.Combine(outputRoot, "21-close-confirm.png"));

                DismissDialog(confirm, "是", "Yes", 6);
                bool exited = WaitExit(process, 15000);
                Check("close: app exits after confirmation", exited);
                if (exited) Check("close: exit code is 0", process.ExitCode == 0, process.ExitCode.ToString());
                bool released = WaitUntil(delegate { return !IsPortListening(3080) && !IsPortListening(3081); }, 10000);
                Check("close: both Web services stopped on exit", released);
            }
            finally
            {
                if (!process.HasExited)
                {
                    try { process.Kill(); } catch { }
                }
                process.Dispose();
            }
        }

        private static IntPtr WaitOwnedForm(Process process, string titlePart, bool exactMatch, int timeoutMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                if (process.HasExited) return IntPtr.Zero;
                foreach (IntPtr window in TopWindows(process.Id))
                {
                    if (!IsWindowVisible(window)) continue;
                    if (ClassName(window) == "#32770") continue;
                    string title = WindowText(window);
                    bool match = exactMatch
                        ? string.Equals(title, titlePart, StringComparison.Ordinal)
                        : title.IndexOf(titlePart, StringComparison.Ordinal) >= 0;
                    if (match) return window;
                }
                Thread.Sleep(150);
            }
            return IntPtr.Zero;
        }

        private static Process StartExe(string exePath, string pathValue, string dshHome)
        {
            ProcessStartInfo info = new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = Path.GetDirectoryName(exePath),
                UseShellExecute = false
            };
            info.EnvironmentVariables["PATH"] = pathValue;
            info.EnvironmentVariables["DSH_HOME"] = dshHome;
            return Process.Start(info);
        }

        private static bool IsCurrentProcessAdmin()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        private static string FindExecutableInPath(string pathValue, string[] names)
        {
            string[] dirs = (pathValue ?? string.Empty).Split(';');
            for (int n = 0; n < names.Length; n++)
            {
                for (int i = 0; i < dirs.Length; i++)
                {
                    string dir = dirs[i].Trim().Trim('"');
                    if (dir.Length == 0) continue;
                    try
                    {
                        string candidate = Path.Combine(dir, names[n]);
                        if (File.Exists(candidate)) return Path.GetFullPath(candidate);
                    }
                    catch
                    {
                    }
                }
            }
            return null;
        }

        private static string FindLowerVersionExecutable(string fullPath)
        {
            string[] names = { "python.exe", "python3.exe", "py.exe", "dotnet.exe" };
            string[] dirs = (fullPath ?? string.Empty).Split(';');
            HashSet<string> tried = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            SemVer minimum;
            SemVer.TryParse(LauncherOptions.MinimumNodeVersion, out minimum);
            for (int n = 0; n < names.Length; n++)
            {
                for (int i = 0; i < dirs.Length; i++)
                {
                    string dir = dirs[i].Trim().Trim('"');
                    if (dir.Length == 0) continue;
                    string candidate;
                    try
                    {
                        candidate = Path.Combine(dir, names[n]);
                        if (!File.Exists(candidate)) continue;
                        candidate = Path.GetFullPath(candidate);
                    }
                    catch
                    {
                        continue;
                    }
                    if (!tried.Add(candidate)) continue;
                    try
                    {
                        AppSettings settings = new AppSettings { NodePathOverride = candidate };
                        NodeInfo info = new NodeLocator(new LauncherOptions(), settings).Probe(false);
                        if (!info.Found || !info.VersionParsed) continue;
                        SemVer version;
                        if (SemVer.TryParse(info.Version, out version) && version.CompareTo(minimum) < 0)
                        {
                            Console.WriteLine("    using lower-version stub: " + candidate + " -> " + info.DisplayVersion);
                            return candidate;
                        }
                    }
                    catch
                    {
                    }
                }
            }
            return null;
        }

        private static void Check(string name, bool condition, string detail = "")
        {
            _checks++;
            if (condition)
            {
                Console.WriteLine("[ok] " + name);
                return;
            }
            _failures++;
            Console.WriteLine("[FAIL] " + name + (string.IsNullOrEmpty(detail) ? string.Empty : " :: " + detail));
        }

        private static List<IntPtr> TopWindows(int pid)
        {
            List<IntPtr> result = new List<IntPtr>();
            EnumWindowsProc callback = delegate(IntPtr hWnd, IntPtr lParam)
            {
                uint windowPid;
                GetWindowThreadProcessId(hWnd, out windowPid);
                if (windowPid == (uint)pid) result.Add(hWnd);
                return true;
            };
            EnumWindows(callback, IntPtr.Zero);
            return result;
        }

        private static List<IntPtr> Children(IntPtr parent)
        {
            List<IntPtr> result = new List<IntPtr>();
            EnumWindowsProc callback = delegate(IntPtr hWnd, IntPtr lParam)
            {
                result.Add(hWnd);
                return true;
            };
            EnumChildWindows(parent, callback, IntPtr.Zero);
            return result;
        }

        private static string WindowText(IntPtr hWnd)
        {
            StringBuilder builder = new StringBuilder(1024);
            SendMessage(hWnd, WM_GETTEXT, new IntPtr(builder.Capacity), builder);
            return builder.ToString();
        }

        private static string ClassName(IntPtr hWnd)
        {
            StringBuilder builder = new StringBuilder(256);
            GetClassName(hWnd, builder, builder.Capacity);
            return builder.ToString();
        }

        private static string AllChildText(IntPtr parent)
        {
            StringBuilder builder = new StringBuilder();
            foreach (IntPtr child in Children(parent))
            {
                string text = WindowText(child);
                if (text.Length > 0) builder.AppendLine(text);
            }
            return builder.ToString();
        }

        private static void DumpWindows(Process process)
        {
            foreach (IntPtr window in TopWindows(process.Id))
            {
                Console.WriteLine("    window: [" + ClassName(window) + "] " + WindowText(window) + " visible=" + IsWindowVisible(window));
                foreach (IntPtr child in Children(window))
                {
                    if (!IsWindowVisible(child)) continue;
                    string text = WindowText(child);
                    if (text.Length > 0 || ClassName(child).IndexOf("COMBOBOX", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Console.WriteLine("      child: [" + ClassName(child) + "] " + text + " enabled=" + IsWindowEnabled(child));
                    }
                }
            }
        }

        private static IntPtr FindChild(IntPtr parent, string text, bool buttonOnly, bool visibleOnly)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindowsProc callback = delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (visibleOnly && !IsWindowVisible(hWnd)) return true;
                if (buttonOnly && ClassName(hWnd).IndexOf("BUTTON", StringComparison.OrdinalIgnoreCase) < 0) return true;
                if (!string.Equals(WindowText(hWnd), text, StringComparison.Ordinal)) return true;
                found = hWnd;
                return false;
            };
            EnumChildWindows(parent, callback, IntPtr.Zero);
            return found;
        }

        private static IntPtr FindChildContaining(IntPtr parent, string substring, bool buttonOnly, bool visibleOnly)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindowsProc callback = delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (visibleOnly && !IsWindowVisible(hWnd)) return true;
                if (buttonOnly && ClassName(hWnd).IndexOf("BUTTON", StringComparison.OrdinalIgnoreCase) < 0) return true;
                if (WindowText(hWnd).IndexOf(substring, StringComparison.Ordinal) < 0) return true;
                found = hWnd;
                return false;
            };
            EnumChildWindows(parent, callback, IntPtr.Zero);
            return found;
        }

        private static IntPtr FindVisibleComboBox(IntPtr parent)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindowsProc callback = delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (!IsWindowVisible(hWnd)) return true;
                if (ClassName(hWnd).IndexOf("COMBOBOX", StringComparison.OrdinalIgnoreCase) < 0) return true;
                found = hWnd;
                return false;
            };
            EnumChildWindows(parent, callback, IntPtr.Zero);
            return found;
        }

        private static int ComboCount(IntPtr combo)
        {
            return SendMessage(combo, CB_GETCOUNT, IntPtr.Zero, IntPtr.Zero).ToInt32();
        }

        private static string ComboText(IntPtr combo)
        {
            return WindowText(combo);
        }

        private static IntPtr FindVisibleEditWithText(IntPtr parent, string text)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindowsProc callback = delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (!IsWindowVisible(hWnd)) return true;
                string cls = ClassName(hWnd);
                if (cls.IndexOf("EDIT", StringComparison.OrdinalIgnoreCase) < 0) return true;
                if (cls.IndexOf("RichEdit", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (!string.Equals(WindowText(hWnd), text, StringComparison.Ordinal)) return true;
                found = hWnd;
                return false;
            };
            EnumChildWindows(parent, callback, IntPtr.Zero);
            return found;
        }

        private static bool SetPortInputValue(IntPtr main, int current, int target)
        {
            int steps = target - current;
            if (steps == 0) return true;
            IntPtr edit = FindVisibleEditWithText(main, current.ToString());
            if (edit == IntPtr.Zero) return false;
            BringToFront(main);
            uint vk = steps > 0 ? (uint)VK_UP : 0x28;
            for (int i = 0; i < Math.Abs(steps); i++)
            {
                PostMessage(edit, WM_KEYDOWN, new IntPtr(vk), IntPtr.Zero);
                PostMessage(edit, WM_KEYUP, new IntPtr(vk), IntPtr.Zero);
                Thread.Sleep(120);
            }
            bool changed = WaitUntil(delegate { return FindVisibleEditWithText(main, target.ToString()) != IntPtr.Zero; }, 2500);
            if (changed) return true;

            // 回退方案：点击 NumericUpDown 右侧的上箭头区域。
            for (int i = 0; i < Math.Abs(steps); i++)
            {
                IntPtr container = GetParent(edit);
                RECT rect;
                if (container == IntPtr.Zero || !GetWindowRect(container, out rect)) break;
                int x = rect.Right - 8;
                int y = steps > 0 ? rect.Top + (rect.Bottom - rect.Top) / 4 : rect.Bottom - (rect.Bottom - rect.Top) / 4;
                ClickAt(main, x, y);
                Thread.Sleep(150);
            }
            return WaitUntil(delegate { return FindVisibleEditWithText(main, target.ToString()) != IntPtr.Zero; }, 2500);
        }

        private static IntPtr WaitChild(IntPtr parent, string text, bool buttonOnly, bool visibleOnly, int timeoutMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                IntPtr found = FindChild(parent, text, buttonOnly, visibleOnly);
                if (found != IntPtr.Zero) return found;
                Thread.Sleep(150);
            }
            return IntPtr.Zero;
        }

        private static IntPtr WaitMainWindow(Process process, string titlePart, int timeoutMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                if (process.HasExited) return IntPtr.Zero;
                foreach (IntPtr window in TopWindows(process.Id))
                {
                    if (!IsWindowVisible(window)) continue;
                    if (ClassName(window) == "#32770") continue;
                    string title = WindowText(window);
                    if (title.IndexOf(titlePart, StringComparison.Ordinal) >= 0) return window;
                }
                Thread.Sleep(150);
            }
            return IntPtr.Zero;
        }

        private static IntPtr WaitDialog(Process process, string titlePart, int timeoutMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                if (process.HasExited) return IntPtr.Zero;
                foreach (IntPtr window in TopWindows(process.Id))
                {
                    if (!IsWindowVisible(window)) continue;
                    if (ClassName(window) != "#32770") continue;
                    string title = WindowText(window);
                    if (title.IndexOf(titlePart, StringComparison.Ordinal) >= 0) return window;
                }
                Thread.Sleep(150);
            }
            return IntPtr.Zero;
        }

        private static bool WaitUntil(Func<bool> condition, int timeoutMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    if (condition()) return true;
                }
                catch
                {
                }
                Thread.Sleep(150);
            }
            return false;
        }

        private static bool WaitExit(Process process, int timeoutMs)
        {
            try
            {
                return process.WaitForExit(timeoutMs);
            }
            catch
            {
                return process.HasExited;
            }
        }

        private static string SafeExitCode(Process process)
        {
            try { return process.ExitCode.ToString(); } catch { return "?"; }
        }

        private static void BringToFront(IntPtr hwnd)
        {
            ShowWindow(hwnd, SW_RESTORE);
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
            SetForegroundWindow(hwnd);
            Thread.Sleep(150);
        }

        private static void Click(IntPtr control, IntPtr ownerWindow)
        {
            if (control == IntPtr.Zero) return;
            RECT rect;
            if (!GetWindowRect(control, out rect)) return;
            BringToFront(ownerWindow);
            int x = rect.Left + (rect.Right - rect.Left) / 2;
            int y = rect.Top + (rect.Bottom - rect.Top) / 2;
            ClickAt(ownerWindow, x, y);
        }

        private static void ClickAt(IntPtr ownerWindow, int x, int y)
        {
            BringToFront(ownerWindow);
            SetCursorPos(x, y);
            Thread.Sleep(120);
            mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
            Thread.Sleep(50);
            mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
            Thread.Sleep(200);
        }

        private static void DismissDialog(IntPtr dialog, string buttonText1, string buttonText2, int commandId)
        {
            IntPtr target = IntPtr.Zero;
            foreach (IntPtr child in Children(dialog))
            {
                if (ClassName(child).IndexOf("BUTTON", StringComparison.OrdinalIgnoreCase) < 0) continue;
                string text = WindowText(child);
                if (text.IndexOf(buttonText1, StringComparison.Ordinal) >= 0 ||
                    (!string.IsNullOrEmpty(buttonText2) && text.IndexOf(buttonText2, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    target = child;
                    break;
                }
            }
            if (target != IntPtr.Zero)
            {
                PostMessage(target, BM_CLICK, IntPtr.Zero, IntPtr.Zero);
            }
            else
            {
                PostMessage(dialog, WM_COMMAND, new IntPtr(commandId), IntPtr.Zero);
            }
            for (int i = 0; i < 50 && IsWindow(dialog); i++) Thread.Sleep(100);
        }

        private static bool IsPortListening(int port)
        {
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult result = client.BeginConnect(IPAddress.Loopback, port, null, null);
                    if (!result.AsyncWaitHandle.WaitOne(300)) return false;
                    client.EndConnect(result);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static void CaptureWindow(IntPtr hwnd, string path)
        {
            try
            {
                RECT rect;
                if (!GetWindowRect(hwnd, out rect))
                {
                    Console.WriteLine("    screenshot skipped (no rect): " + path);
                    return;
                }
                int width = rect.Right - rect.Left;
                int height = rect.Bottom - rect.Top;
                if (width <= 0 || height <= 0) return;
                using (Bitmap bitmap = new Bitmap(width, height))
                {
                    using (Graphics graphics = Graphics.FromImage(bitmap))
                    {
                        try
                        {
                            graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(width, height), CopyPixelOperation.SourceCopy);
                        }
                        catch
                        {
                            IntPtr hdc = graphics.GetHdc();
                            try { PrintWindow(hwnd, hdc, 2); }
                            finally { graphics.ReleaseHdc(hdc); }
                        }
                    }
                    bitmap.Save(path, ImageFormat.Png);
                }
                Console.WriteLine("    screenshot: " + path + " (" + width + "x" + height + ")");
            }
            catch (Exception ex)
            {
                Console.WriteLine("    screenshot failed: " + ex.Message);
            }
        }
    }
}

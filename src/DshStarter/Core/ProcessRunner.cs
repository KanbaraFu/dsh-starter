using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DshStarter.Core
{
    public sealed class LaunchSpec
    {
        public string FileName { get; set; }
        public List<string> Arguments { get; set; }
        public string RawArguments { get; set; }
        public string WorkingDirectory { get; set; }
        public Dictionary<string, string> Environment { get; set; }
        public string DisplayText { get; set; }

        public LaunchSpec()
        {
            Arguments = new List<string>();
            Environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        public string GetDisplayText()
        {
            if (!string.IsNullOrEmpty(DisplayText)) return DisplayText;
            string arguments = RawArguments ?? ArgumentQuoting.Build(Arguments);
            return string.IsNullOrEmpty(arguments) ? FileName : FileName + " " + arguments;
        }
    }

    public static class ProcessStartInfoFactory
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        public static ProcessStartInfo Create(LaunchSpec spec)
        {
            string workingDirectory = string.IsNullOrEmpty(spec.WorkingDirectory)
                ? Environment.CurrentDirectory
                : spec.WorkingDirectory;

            ProcessStartInfo info = new ProcessStartInfo
            {
                FileName = spec.FileName,
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = false,
                StandardOutputEncoding = Utf8,
                StandardErrorEncoding = Utf8
            };

            ProcessCompat.ApplyArguments(info, spec);

            if (spec.Environment != null)
            {
                foreach (KeyValuePair<string, string> pair in spec.Environment)
                {
                    info.EnvironmentVariables[pair.Key] = pair.Value;
                }
            }
            return info;
        }
    }

    public sealed class RunningProcess
    {
        public Process Process { get; private set; }
        public Task<int> Completion { get; private set; }
        public LaunchSpec Spec { get; private set; }

        internal RunningProcess(Process process, Task<int> completion, LaunchSpec spec)
        {
            Process = process;
            Completion = completion;
            Spec = spec;
        }

        public async Task StopAsync()
        {
            try
            {
                ProcessCompat.KillTree(Process);
            }
            catch
            {
            }
            try
            {
                await Task.WhenAny(Completion, Task.Delay(5000)).ConfigureAwait(false);
            }
            catch
            {
            }
        }
    }

    public static class ProcessRunner
    {
        private static readonly object ActiveLock = new object();
        private static readonly HashSet<Process> ActiveProcesses = new HashSet<Process>();

        public static int ActiveCount
        {
            get
            {
                lock (ActiveLock) return ActiveProcesses.Count;
            }
        }

        public static void KillAllActive()
        {
            List<Process> copy;
            lock (ActiveLock)
            {
                copy = new List<Process>(ActiveProcesses);
            }
            foreach (Process process in copy)
            {
                ProcessCompat.KillTree(process);
            }
        }

        public static Task<RunningProcess> StartAsync(LaunchSpec spec, Action<string> onStdout, Action<string> onStderr)
        {
            return StartAsync(spec, onStdout, onStderr, true);
        }

        internal static Task<RunningProcess> StartAsync(LaunchSpec spec, Action<string> onStdout, Action<string> onStderr, bool trackActive)
        {
            Process process = new Process();
            process.StartInfo = ProcessStartInfoFactory.Create(spec);
            process.EnableRaisingEvents = true;

            TaskCompletionSource<int> completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            int signaled = 0;

            process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                if (onStdout != null)
                {
                    try { onStdout(e.Data); } catch { }
                }
            };

            process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                if (onStderr != null)
                {
                    try { onStderr(e.Data); } catch { }
                }
            };

            process.Exited += delegate
            {
                Task.Run(delegate
                {
                    int exitCode = -1;
                    try { process.WaitForExit(); } catch { }
                    try { exitCode = process.ExitCode; } catch { }
                    if (trackActive)
                    {
                        lock (ActiveLock) { ActiveProcesses.Remove(process); }
                    }
                    if (Interlocked.Exchange(ref signaled, 1) == 0)
                    {
                        completion.TrySetResult(exitCode);
                    }
                });
            };

            try
            {
                if (!process.Start())
                {
                    process.Dispose();
                    return Task.FromException<RunningProcess>(new InvalidOperationException("无法启动进程。" ));
                }
            }
            catch (Exception ex)
            {
                try { process.Dispose(); } catch { }
                return Task.FromException<RunningProcess>(new InvalidOperationException("无法启动进程: " + ex.Message, ex));
            }

            if (trackActive)
            {
                lock (ActiveLock) { ActiveProcesses.Add(process); }
            }

            try
            {
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
            }
            catch
            {
            }

            return Task.FromResult(new RunningProcess(process, completion.Task, spec));
        }

        public static async Task<int> RunAsync(LaunchSpec spec, Action<string> onStdout, Action<string> onStderr, CancellationToken cancellationToken)
        {
            RunningProcess running = await StartAsync(spec, onStdout, onStderr).ConfigureAwait(false);
            using (cancellationToken.Register(delegate { ProcessCompat.KillTree(running.Process); }))
            {
                return await running.Completion.ConfigureAwait(false);
            }
        }
    }

    public static class ProcessCapture
    {
        public static CommandOutput RunSync(LaunchSpec spec, int timeoutMs)
        {
            StringBuilder stdout = new StringBuilder();
            StringBuilder stderr = new StringBuilder();
            object sync = new object();

            RunningProcess running;
            try
            {
                running = ProcessRunner.StartAsync(
                    spec,
                    delegate(string line) { lock (sync) stdout.AppendLine(line); },
                    delegate(string line) { lock (sync) stderr.AppendLine(line); },
                    false).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                return new CommandOutput
                {
                    Started = false,
                    ExitCode = -1,
                    StartError = ex.Message,
                    StdOut = string.Empty,
                    StdErr = string.Empty
                };
            }

            bool exited = false;
            try
            {
                exited = running.Completion.Wait(timeoutMs);
            }
            catch
            {
                exited = running.Completion.IsCompleted;
            }

            if (!exited)
            {
                ProcessCompat.KillTree(running.Process);
                try { running.Completion.Wait(2000); } catch { }
            }

            int exitCode = -1;
            try
            {
                if (running.Completion.IsCompleted) exitCode = running.Completion.Result;
            }
            catch
            {
            }

            string outText;
            string errText;
            lock (sync)
            {
                outText = stdout.ToString();
                errText = stderr.ToString();
            }

            return new CommandOutput
            {
                Started = true,
                ExitCode = exitCode,
                StdOut = outText,
                StdErr = errText,
                StartError = exited ? null : "进程执行超时，已终止。",
                Canceled = !exited
            };
        }
    }
}

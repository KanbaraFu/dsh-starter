using System;
using System.Diagnostics;

namespace DshStarter.Core
{
    public static class ProcessCompat
    {
        public static void ApplyArguments(ProcessStartInfo info, LaunchSpec spec)
        {
            if (spec.RawArguments != null)
            {
                info.Arguments = spec.RawArguments;
                return;
            }
#if NET48
            info.Arguments = ArgumentQuoting.Build(spec.Arguments);
#else
            foreach (string argument in spec.Arguments)
            {
                info.ArgumentList.Add(argument);
            }
#endif
        }

        public static void KillTree(Process process)
        {
            if (process == null) return;
            try
            {
                if (process.HasExited) return;
            }
            catch
            {
                return;
            }

#if NET48
            try
            {
                ProcessStartInfo info = new ProcessStartInfo
                {
                    FileName = "taskkill.exe",
                    Arguments = "/PID " + process.Id + " /T /F",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (Process killer = Process.Start(info))
                {
                    if (killer != null) killer.WaitForExit(5000);
                }
            }
            catch
            {
            }
            try
            {
                if (!process.HasExited) process.Kill();
            }
            catch
            {
            }
#else
            try
            {
                process.Kill(true);
            }
            catch
            {
                try
                {
                    if (!process.HasExited) process.Kill();
                }
                catch
                {
                }
            }
#endif
        }
    }
}

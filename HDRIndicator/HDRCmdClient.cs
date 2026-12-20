using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace HDRIndicator
{
    public enum HdrStatus
    {
        Enabled,
        Disabled,
        Unsupported,
        Error
    }

    /// <summary>
    /// Reads the current HDR state from the HDRTray command-line helper.
    /// </summary>
    public sealed class HdrCmdClient
    {
        public const string StatusArguments = "status --mode exitcode";
        public const int DefaultTimeoutMilliseconds = 2000;

        private readonly string executablePath;
        private readonly int timeoutMilliseconds;
        private int queryInProgress;

        public static string DefaultExecutablePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HDRCmd.exe"); }
        }

        public HdrCmdClient()
            : this(DefaultExecutablePath, DefaultTimeoutMilliseconds)
        {
        }

        public HdrCmdClient(string executablePath)
            : this(executablePath, DefaultTimeoutMilliseconds)
        {
        }

        public HdrCmdClient(string executablePath, int timeoutMilliseconds)
        {
            if (string.IsNullOrWhiteSpace(executablePath))
                throw new ArgumentException("An HDRCmd.exe path is required.", nameof(executablePath));
            if (timeoutMilliseconds <= 0)
                throw new ArgumentOutOfRangeException(nameof(timeoutMilliseconds));

            this.executablePath = Path.GetFullPath(executablePath);
            this.timeoutMilliseconds = timeoutMilliseconds;
        }

        public string ExecutablePath
        {
            get { return executablePath; }
        }

        public bool IsQueryInProgress
        {
            get { return Interlocked.CompareExchange(ref queryInProgress, 0, 0) != 0; }
        }

        /// <summary>
        /// Returns null during shutdown, when cancelled, or when another query is still running.
        /// </summary>
        public async Task<HdrStatus?> QueryAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            if (cancellationToken.IsCancellationRequested || Interlocked.CompareExchange(ref queryInProgress, 1, 0) != 0)
                return null;

            try
            {
                if (!File.Exists(executablePath))
                    return HdrStatus.Error;

                using (var process = new Process())
                {
                    process.StartInfo = new ProcessStartInfo
                    {
                        FileName = executablePath,
                        Arguments = StatusArguments,
                        WorkingDirectory = Path.GetDirectoryName(executablePath),
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };

                    var exited = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    EventHandler exitedHandler = (sender, e) => exited.TrySetResult(true);
                    process.Exited += exitedHandler;

                    try
                    {
                        // The session may already be shutting down before our window is notified.
                        if (cancellationToken.IsCancellationRequested || Native.IsSessionShuttingDown)
                            return null;

                        if (!process.Start())
                            return HdrStatus.Error;

                        process.EnableRaisingEvents = true;
                        if (process.HasExited)
                            exited.TrySetResult(true);

                        using (cancellationToken.Register(() =>
                        {
                            // Cancellation can run on the window thread; do not wait for the child to exit.
                            TryKill(process);
                            exited.TrySetResult(false);
                        }))
                        {
                            var completed = await Task.WhenAny(
                                exited.Task,
                                Task.Delay(timeoutMilliseconds)).ConfigureAwait(false);

                            if (cancellationToken.IsCancellationRequested)
                                return null;

                            if (completed != exited.Task)
                            {
                                Terminate(process);
                                return HdrStatus.Error;
                            }

                            return FromExitCode(process.ExitCode);
                        }
                    }
                    catch (Exception)
                    {
                        Terminate(process);
                        return cancellationToken.IsCancellationRequested ? (HdrStatus?)null : HdrStatus.Error;
                    }
                    finally
                    {
                        process.Exited -= exitedHandler;
                    }
                }
            }
            catch (Exception)
            {
                return cancellationToken.IsCancellationRequested ? (HdrStatus?)null : HdrStatus.Error;
            }
            finally
            {
                Volatile.Write(ref queryInProgress, 0);
            }
        }

        public static HdrStatus FromExitCode(int exitCode)
        {
            switch (exitCode)
            {
                case 0:
                    return HdrStatus.Enabled;
                case 1:
                    return HdrStatus.Disabled;
                case 2:
                    return HdrStatus.Unsupported;
                default:
                    return HdrStatus.Error;
            }
        }

        private static void TryKill(Process process)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill();
            }
            catch (Exception)
            {
            }
        }

        private static void Terminate(Process process)
        {
            TryKill(process);
            try
            {
                process.WaitForExit(100);
            }
            catch (Exception)
            {
            }
        }
    }
}

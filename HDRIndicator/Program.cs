/*
 * Created 09.07.2017 18:16
 * 
 * Copyright (c) Jonas Kohl <https://jonaskohl.de/>
 */
using Microsoft.Win32;
using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace HDRIndicator
{
    internal sealed class Program
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr LoadCursor(IntPtr hInstance, int lpCursorName);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        private const int IDC_HAND = 32649;
        private static Cursor SystemHandCursor;

        private static void ApplyHandCursorFix()
        {
            try
            {
                SystemHandCursor = new Cursor(LoadCursor(IntPtr.Zero, IDC_HAND));

                typeof(Cursors).GetField("hand", BindingFlags.Static | BindingFlags.NonPublic)
                               .SetValue(null, SystemHandCursor);
            }
            catch { }
        }

        public static bool keepFirstRunDialogOpen = true;

        public static MainForm MainForm { get; private set; }

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int dwProcessId);

        private const string InstanceGuid = "{4337BB13-A4C2-4EF8-8554-9B02D64F7049}";
        private const int ASFW_ANY = -1;
        private static readonly Mutex mutex = new Mutex(false, InstanceGuid);
        private static readonly EventWaitHandle showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceGuid + "-show");
        private static RegisteredWaitHandle showWindowWait;
        private static bool mutexOwned;

        private static bool TryAcquireMutex()
        {
            try
            {
                return mutex.WaitOne(TimeSpan.Zero, false);
            }
            catch (AbandonedMutexException)
            {
                return true;
            }
        }

        private static void ListenForShowRequests()
        {
            var form = MainForm;
            // Hidden startup still needs a handle on the UI thread before requests arrive.
            _ = form.Handle;
            showWindowWait = ThreadPool.RegisterWaitForSingleObject(showWindowEvent, (state, timedOut) =>
            {
                if (form.IsDisposed || form.Disposing || !form.IsHandleCreated)
                    return;

                try
                {
                    form.BeginInvoke((MethodInvoker)(() => form.ShowSettingsWindow()));
                }
                catch (ObjectDisposedException)
                {
                }
                catch (InvalidOperationException)
                {
                }
            }, null, Timeout.Infinite, false);
        }

        [STAThread]
        private static void Main(string[] args)
        {
            mutexOwned = TryAcquireMutex();
            if (!mutexOwned)
            {
                try
                {
                    if (!Array.Exists(args, arg => string.Equals(arg, AutostartManager.AutostartArgument, StringComparison.OrdinalIgnoreCase)))
                    {
                        AllowSetForegroundWindow(ASFW_ANY);
                        showWindowEvent.Set();
                    }
                }
                finally
                {
                    showWindowEvent.Dispose();
                    mutex.Dispose();
                }
                return;
            }

            try
            {
                SettingsManager.Load();
                if (!File.Exists(HdrCmdClient.DefaultExecutablePath))
                {
                    var selectedLanguage = SettingsManager.GetOrDefault<string>("selectedLanguage");
                    if (selectedLanguage == "zh-CN" || selectedLanguage == "ja")
                        Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(selectedLanguage);

                    Application.EnableVisualStyles();
                    MessageBox.Show(strings.hdrStatusError, "HDRIndicator", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                SettingsManager.Save();
                AutostartManager.UpdatePath(Application.ExecutablePath);

                if (DarkModeProvider.IsDark)
                    Native.SetPrefferDarkMode(true);

                var runApp = true;
                var isFirstRun = SettingsManager.Get<bool>("firstRun");

                ApplyHandCursorFix();

                if (isFirstRun)
                {
                    do
                    {
                        using (var d = new FirstRunDialog())
                        {
                            var res = d.ShowDialog();
                            if (res == DialogResult.OK)
                            {
                                SettingsManager.Set("firstRun", false);
                                runApp = true;
                            }
                            else
                                runApp = false;
                        }
                    } while (keepFirstRunDialogOpen);
                }

                if (runApp)
                {
                    MainForm = new MainForm();
                    ListenForShowRequests();

                    // The first-run dialog is gone; activate settings once the UI loop starts.
                    if (isFirstRun)
                        MainForm.BeginInvoke(new MethodInvoker(MainForm.ShowSettingsWindow));

                    Application.Run();
                }

                SettingsManager.Save();
            }
            finally
            {
                showWindowWait?.Unregister(null);
                showWindowEvent.Dispose();
                ReleaseMutex();
                mutex.Dispose();
            }
        }

        public static void ReleaseMutex()
        {
            if (!mutexOwned)
                return;

            mutexOwned = false;
            mutex.ReleaseMutex();
        }

    }
}

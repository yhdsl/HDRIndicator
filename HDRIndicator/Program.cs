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

        // Create a mutex to check if an instance is already running
        static Mutex mutex = new Mutex(true, "{4337BB13-A4C2-4EF8-8554-9B02D64F7049}");
        [STAThread]
        private static void Main(string[] args)
        {
            SettingsManager.Load();

            //if (Environment.OSVersion.Version.Major >= 6)
            //    SetProcessDPIAware();

            if (mutex.WaitOne(TimeSpan.Zero, true)) // No instance is open
            {
                if (!File.Exists(HdrCmdClient.DefaultExecutablePath))
                {
                    var selectedLanguage = SettingsManager.GetOrDefault<string>("selectedLanguage");
                    if (selectedLanguage == "zh-CN" || selectedLanguage == "ja")
                        Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(selectedLanguage);

                    Application.EnableVisualStyles();
                    MessageBox.Show(strings.hdrStatusError, "HDRIndicator", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    mutex.ReleaseMutex();
                    mutex.Dispose();
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                SettingsManager.Save();

                if (DarkModeProvider.IsDark)
                    Native.SetPrefferDarkMode(true);

                var runApp = true;

                ApplyHandCursorFix();
                
                if (SettingsManager.Get<bool>("firstRun"))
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

                    Application.Run();
                }

                // Release the mutex
                mutex.ReleaseMutex();

                SettingsManager.Save();
            }
            else // An instance is already open
            {
                Application.EnableVisualStyles();
                MessageBox.Show("An instance is already open!");
            }
        }

        public static void ReleaseMutex()
        {
            mutex.ReleaseMutex();
            mutex.Close();
            mutex.Dispose();
        }

    }
}

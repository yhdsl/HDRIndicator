/*
 * Created 09.07.2017 18:16
 * 
 * Copyright (c) Jonas Kohl <https://jonaskohl.de/>
 */

using System;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Reflection;
using System.Resources;
using System.Linq;
using Microsoft.Win32;
using System.Globalization;
using System.Threading;
using System.IO;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;
using System.Web.Script.Serialization;

namespace HDRIndicator
{
    public partial class MainForm : DarkModeForm
    {
        //Imports the user32.dll
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, IntPtr lParam);
        const int BM_SETIMAGE = 0x00F7;

        public bool isHidden = false;

        // Define variables used to load the application and HDR status icons.
        ResourceManager resources;

        Icon AppIcon;
        Icon SdrIcon;
        Icon HdrIcon;

        private readonly HdrCmdClient hdrCmdClient = new HdrCmdClient();
        private System.Windows.Forms.Timer hdrStatusTimer;
        private HdrStatus hdrStatus = HdrStatus.Error;
        private bool hasHdrStatus;
        private bool hdrStatusMonitoringStarted;
        private CancellationTokenSource hdrStatusQuery;
        private bool sessionEnding;
        private bool CanMonitorHdrStatus => !sessionEnding && !isExiting && !IsDisposed && !Disposing;

        public bool askCancel = true;
        private bool shouldClose = false;
        private bool isExiting;

        readonly string version;

        public MainForm()
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(assembly.Location);
            version = fvi.FileVersion;

            // Initialize component
            InitializeComponent();

            hdrStatusTimer = new System.Windows.Forms.Timer(components)
            {
                Interval = 1000
            };
            hdrStatusTimer.Tick += HdrStatusTimer_Tick;

            Visible = false;

            // Load "resources.resx" into a ResourceManager to access its resources
            resources = new ResourceManager("HDRIndicator.resources", Assembly.GetExecutingAssembly());

            // Load the icons into variables
            ReloadIcons();

            // Load settings
            if (SettingsManager.Get<bool>("upgradeRequired"))
            {
                SettingsManager.Set("upgradeRequired", false);
            }

            generalIcon.ContextMenu = contextMenu1;

            HandleCreated += (sender, e) =>
            {
                DarkModeChanged += MainForm_DarkModeChanged;
                DarkModeProvider.RegisterForm(this);
                StartHdrStatusMonitoring();
            };

            // Reading startup state must not invoke the user-action writer.
            startonlogonCheckBox.CheckedChanged -= startonlogonCheckBox_CheckedChanged;
            startonlogonCheckBox.Checked = AutostartManager.IsEnabled;
            startonlogonCheckBox.CheckedChanged += startonlogonCheckBox_CheckedChanged;
            hideOnStartupCheckBox.Checked = SettingsManager.Get<bool>("hideOnStartup");
            checkForUpdatedCheckBox.Checked = SettingsManager.Get<bool>("checkForUpdates");

            AddCultures();

            ApplyLocales();
            UpdateWarningBanner();

            pictureBox1.Image = SysIcons.GetSystemIcon(SysIcons.SHSTOCKICONID.SIID_SHIELD, SysIcons.IconSize.Large).ToBitmap();

            SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;

            displayTimeSlider.Value = SettingsManager.Get<int>("indDisplayTime") > 0 ? SettingsManager.Get<int>("indDisplayTime") : 10001;
            displayTimeLabel.Text = displayTimeSlider.Value < 10001 ? string.Format("{0} ms", displayTimeSlider.Value) : strings.permanentIndicator;

            opacitySlider.Value = SettingsManager.Get<int>("indOpacity");
            opacityLabel.Text = string.Format("{0} %", opacitySlider.Value);

            bdSizeSlider.Value = SettingsManager.Get<int>("bdSize");
            bdSizeLabel.Text = string.Format("{0}", bdSizeSlider.Value);

            backgroundColourActivatedPreview.BackColor = SettingsManager.Get<Color>("indBgColourActive");
            backgroundColourDeactivatedPreview.BackColor = SettingsManager.Get<Color>("indBgColourInactive");

            foregroundColourActivatedPreview.BackColor = SettingsManager.Get<Color>("indFgColourActive");
            foregroundColourDeactivatedPreview.BackColor = SettingsManager.Get<Color>("indFgColourInactive");

            borderColourActivatedPreview.BackColor = SettingsManager.Get<Color>("indBdColourActive");
            borderColourDeactivatedPreview.BackColor = SettingsManager.Get<Color>("indBdColourInactive");

            fontButton.Font = SettingsManager.GetOrDefault<Font>("indFont");

            darkModeCheckBox.Enabled = DarkModeProvider.SystemSupportsDarkMode;

            switch (SettingsManager.Get<IndicatorDisplayPosition>("overlayPosition"))
            {
                case IndicatorDisplayPosition.TopLeft:
                    positionTopLeft.Checked = true;
                    break;
                case IndicatorDisplayPosition.TopCenter:
                    positionTopCenter.Checked = true;
                    break;
                case IndicatorDisplayPosition.TopRight:
                    positionTopRight.Checked = true;
                    break;
                case IndicatorDisplayPosition.MiddleLeft:
                    positionMiddleLeft.Checked = true;
                    break;
                case IndicatorDisplayPosition.MiddleCenter:
                    positionMiddleCenter.Checked = true;
                    break;
                case IndicatorDisplayPosition.MiddleRight:
                    positionMiddleRight.Checked = true;
                    break;
                case IndicatorDisplayPosition.BottomLeft:
                    positionBottomLeft.Checked = true;
                    break;
                case IndicatorDisplayPosition.BottomCenter:
                    positionBottomCenter.Checked = true;
                    break;
                case IndicatorDisplayPosition.BottomRight:
                    positionBottomRight.Checked = true;
                    break;
                default:
                    break;
            }

            darkModeCheckBox.Checked = DarkModeProvider.IsDark;
            searchOnResumeCheckBox.Checked = SettingsManager.Get<bool>("searchForUpdatesAfterResume");

            darkModeCheckBox.CheckedChanged += DarkModeCheckBox_CheckedChanged;
            searchOnResumeCheckBox.CheckedChanged += SearchOnResumeCheckBox_CheckedChanged;

            allScreensCheckBox.Checked = SettingsManager.Get<bool>("showNotificationOnAllScreens");
            allScreensCheckBox.CheckedChanged += (sender, e) =>
            {
                SettingsManager.Set("showNotificationOnAllScreens", allScreensCheckBox.Checked);
                SettingsManager.Save();
            };

            roundedCornersCheckBox.Visible = Versions.IsWindows11;
            if (!Versions.IsWindows11)
                tabPage2.Tag = "216";
            roundedCornersCheckBox.Checked = SettingsManager.Get<bool>("indRoundedCorners");
            roundedCornersCheckBox.CheckedChanged += (sender, e) =>
            {
                SettingsManager.Set("indRoundedCorners", roundedCornersCheckBox.Checked);
                SettingsManager.Save();
                foreach (var overlay in GetOverlays())
                    overlay.RefreshCornerStyle();
            };

            tabControl1.SelectedIndexChanged += TabControl1_SelectedIndexChanged;

            if (!SettingsManager.Get<bool>("hideOnStartup"))
                Visible = true;

            var warningIcon = SysIcons.GetSystemIconRaw(SysIcons.SHSTOCKICONID.SIID_SHIELD, SysIcons.IconSize.Small);
            SendMessage(resetSettingsButton.Handle, BM_SETIMAGE, 1, warningIcon);

            TabControl1_SelectedIndexChanged(tabControl1, EventArgs.Empty);
            if (IsHandleCreated)
                StartHdrStatusMonitoring();
            CenterToScreen();

        }

        private void TabControl1_SelectedIndexChanged(object sender, EventArgs e)
        {
            var sz = ClientSize;
            sz.Height = (int)(int.Parse(tabControl1.SelectedTab.Tag.ToString()) * DPIHelper.GetScalingFactorPercent(Handle));
            ClientSize = sz;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_QUERYENDSESSION)
            {
                sessionEnding = true;
                PauseHdrStatusMonitoring();
            }
            else if (m.Msg == Native.WM_ENDSESSION)
            {
                if (m.WParam != IntPtr.Zero)
                {
                    PrepareToExit();
                    base.WndProc(ref m);
                    // Program uses Application.Run() without a main form.
                    Application.ExitThread();
                    return;
                }

                if (sessionEnding)
                {
                    sessionEnding = false;
                    if (hdrStatusMonitoringStarted && CanMonitorHdrStatus)
                        hdrStatusTimer.Start();
                }
            }

            base.WndProc(ref m);
        }

        private void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                if (SettingsManager.Get<bool>("searchForUpdatesAfterResume"))
                    doVersionCheck(false);

                foreach (var overlay in GetOverlays())
                    overlay.Close();
            }
        }

        private void MainForm_DarkModeChanged(object sender, EventArgs e)
        {
            var dark = DarkModeProvider.IsDark;

            Native.UseImmersiveDarkModeColors(Handle, dark);
            SetHdrStatusIcon(hdrStatus);
            if (AppIcon != null)
                Icon = AppIcon;
            startonlogonCheckBox.ForeColor =
            hideOnStartupCheckBox.ForeColor =
            displayTimeGroup.ForeColor =
            displayTimeLabel.ForeColor =
            fontGroupBox.ForeColor =
            fontButton.ForeColor =
            positionGroup.ForeColor =
            opacityGroup.ForeColor =
            opacityLabel.ForeColor =
            coloursGroup.ForeColor =
            backgroundColourActivatedButton.ForeColor =
            backgroundColourDeactivatedButton.ForeColor =
            foregroundColourActivatedButton.ForeColor =
            foregroundColourDeactivatedButton.ForeColor =
            borderColourActivatedButton.ForeColor =
            borderColourDeactivatedButton.ForeColor =
            borderGroup.ForeColor =
            bdSizeLabel.ForeColor =
            dark ? Color.White : SystemColors.WindowText;

            startonlogonCheckBox.FlatStyle =
            hideOnStartupCheckBox.FlatStyle =
            checkForUpdatedCheckBox.FlatStyle =
            localeComboBox.FlatStyle =
            darkModeCheckBox.FlatStyle =
            searchOnResumeCheckBox.FlatStyle =
            allScreensCheckBox.FlatStyle =
            roundedCornersCheckBox.FlatStyle =
            dark ? FlatStyle.Standard : FlatStyle.System;

            startonlogonCheckBox.DarkMode =
            hideOnStartupCheckBox.DarkMode =
            checkForUpdatedCheckBox.DarkMode =
            mainToolTip.DarkMode =
            localeComboBox.DarkMode =
            darkModeCheckBox.DarkMode =
            searchOnResumeCheckBox.DarkMode =
            allScreensCheckBox.DarkMode =
            roundedCornersCheckBox.DarkMode =
            dark;

            BackColor = dark ? Color.FromArgb(255, 32, 32, 32) : SystemColors.Window;
            ForeColor = dark ? Color.White : SystemColors.WindowText;
            aboutPanelTopBorder.BackColor =
            appNameLabel.LinkColor =
            appNameLabel.ActiveLinkColor =
            dark ? Color.FromArgb(255, 196, 204, 238) : Color.FromArgb(255, 52, 77, 180); ;
            logo.Image = (Bitmap)resources.GetObject("logo" + (dark ? "_dark" : ""));

            foreach (TabPage p in tabControl1.TabPages)
            {
                p.BackColor = dark ? Color.FromArgb(255, 25, 25, 25) : SystemColors.Window;
                p.ForeColor = dark ? Color.White : SystemColors.WindowText;
            }
            tabControl1.MyBackColor = BackColor;
            tabControl1.DarkMode = dark;

            ControlScheduleSetDarkMode(checkForUpdatesButton, dark);
            ControlScheduleSetDarkMode(exitApplication, dark);
            ControlScheduleSetDarkMode(hideWindow, dark);
            ControlScheduleSetDarkMode(localeComboBox, dark);
            ControlScheduleSetDarkMode(advSettingsButton, dark);
            ControlScheduleSetDarkMode(resetSettingsButton, dark);
            ControlScheduleSetDarkMode(fontButton, dark);
            ControlScheduleSetDarkMode(backgroundColourActivatedButton, dark);
            ControlScheduleSetDarkMode(backgroundColourDeactivatedButton, dark);
            ControlScheduleSetDarkMode(foregroundColourActivatedButton, dark);
            ControlScheduleSetDarkMode(foregroundColourDeactivatedButton, dark);
            ControlScheduleSetDarkMode(borderColourActivatedButton, dark);
            ControlScheduleSetDarkMode(borderColourDeactivatedButton, dark);
            ControlScheduleSetDarkMode(positionTopLeft, dark);
            ControlScheduleSetDarkMode(positionTopCenter, dark);
            ControlScheduleSetDarkMode(positionTopRight, dark);
            ControlScheduleSetDarkMode(positionMiddleLeft, dark);
            ControlScheduleSetDarkMode(positionMiddleCenter, dark);
            ControlScheduleSetDarkMode(positionMiddleRight, dark);
            ControlScheduleSetDarkMode(positionBottomLeft, dark);
            ControlScheduleSetDarkMode(positionBottomCenter, dark);
            ControlScheduleSetDarkMode(positionBottomRight, dark);
            ControlScheduleSetDarkMode(displayTimeSlider, dark);
            ControlScheduleSetDarkMode(opacitySlider, dark);
            ControlScheduleSetDarkMode(bdSizeSlider, dark);
        }

        public void ReloadIcons(bool isUserInitiated = false)
        {
            var dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

            var appIconPath = Path.Combine(dir, "HDRIndicator.ico");
            var sdrIconPath = Path.Combine(dir, "sdr.ico");
            var hdrIconPath = Path.Combine(dir, "hdr.ico");
            AppIcon = File.Exists(appIconPath) ? new Icon(appIconPath) : null;
            SdrIcon = File.Exists(sdrIconPath) ? new Icon(sdrIconPath) : null;
            HdrIcon = File.Exists(hdrIconPath) ? new Icon(hdrIconPath) : null;

            if (AppIcon != null)
                Icon = AppIcon;

            SetHdrStatusIcon(hdrStatus);
            generalIcon.Visible = true;

        }

        public void SetHdrStatusIcon(HdrStatus status)
        {
            var statusIcon = status == HdrStatus.Enabled ? HdrIcon : SdrIcon;
            if (statusIcon != null)
                generalIcon.Icon = statusIcon;
        }

        private void AddCultures()
        {
            localeComboBox.Items.Clear();
            localeComboBox.Items.Add(new DropDownLocale("__default", "English (United Kingdom)"));
            localeComboBox.Items.Add(new DropDownLocale("zh-CN", "简体中文"));
            localeComboBox.Items.Add(new DropDownLocale("ja", "日本語"));

            var selLang = SettingsManager.Get<string>("selectedLanguage");
            localeComboBox.SelectedIndex = selLang == "zh-CN" ? 1 : selLang == "ja" ? 2 : 0;
        }

        void ApplyLocales()
        {
            appNameLabel.Text = strings.appName;
            hideWindow.Text = strings.hideWindow;
            exitApplication.Text = strings.exitApplication;
            checkForUpdatesButton.Text = strings.checkForUpdates;
            startonlogonCheckBox.Text = strings.startOnLogon;
            showToolStripMenuItem.Text = strings.contextMenuShow;
            showMenuItem.Text = strings.contextMenuShow;
            exitToolStripMenuItem.Text = strings.contextMenuExit;
            exitMenuItem.Text = strings.contextMenuExit;
            hideOnStartupCheckBox.Text = strings.hideOnStartup;
            mainToolTip.SetToolTip(checkForUpdatedCheckBox, strings.autoCheckForUpdates);
            mainToolTip.SetToolTip(appNameLabel, strings.visitWebsite);
            displayTimeGroup.Text = strings.displayTime;
            opacityGroup.Text = strings.opacity;
            fontGroupBox.Text = strings.fontGroup;
            coloursGroup.Text = strings.coloursGroup;
            fontButton.Text = GetHdrStatusText(hdrStatus);
            backgroundColourActivatedButton.Text = strings.backgroundColourActivatedButton;
            backgroundColourDeactivatedButton.Text = strings.backgroundColourDeactivatedButton;
            borderColourActivatedButton.Text = strings.borderColourActivatedButton;
            borderColourDeactivatedButton.Text = strings.borderColourDeactivatedButton;
            foregroundColourActivatedButton.Text = strings.foregroundColourActivatedButton;
            foregroundColourDeactivatedButton.Text = strings.foregroundColourDeactivatedButton;
            positionGroup.Text = strings.overlayPositionGroup;
            borderGroup.Text = strings.borderThicknessGroup;
            advSettingsButton.Text = strings.advancedSettings;
            resetSettingsButton.Text = strings.resetSettings;
            tabPage3.Text = strings.tabGeneral;
            tabPage1.Text = strings.tabNotification;
            tabPage2.Text = strings.tabAdvancedOptions;
            darkModeCheckBox.Text = strings.darkModeOption;
            searchOnResumeCheckBox.Text = strings.searchForUpdatesOnResumeOption;
            allScreensCheckBox.Text = strings.showNotificationOnAllScreens;
            roundedCornersCheckBox.Text = strings.roundedNotificationCorners;
            mainToolTip.SetToolTip(dismissButton, strings.dismiss);

            tabControl1.UpdateItemSize();

            UpdateWarningBanner();
        }

        private void UpdateWarningBanner()
        {
            if (hdrStatus == HdrStatus.Unsupported)
            {
                label1.Text = strings.hdrUnsupported;
                dismissButton.Visible = false;
                tableLayoutPanel3.Visible = true;
                return;
            }

            dismissButton.Visible = false;
            tableLayoutPanel3.Visible = false;
        }

        private void SetHdrSettingsEnabled(bool enabled)
        {
            // Keep the tab control and exit path available while the HDR-dependent
            // settings are disabled.
            SetControlTreeEnabled(tabPage1, enabled);
            SetControlTreeEnabled(tabPage2, enabled);

            startonlogonCheckBox.Enabled = enabled;
            hideOnStartupCheckBox.Enabled = enabled;
            localeComboBox.Enabled = enabled;
            hideWindow.Enabled = enabled;
            checkForUpdatesButton.Enabled = enabled;
            checkForUpdatedCheckBox.Enabled = enabled;
            darkModeCheckBox.Enabled = enabled && DarkModeProvider.SystemSupportsDarkMode;
            searchOnResumeCheckBox.Enabled = enabled;
            advSettingsButton.Enabled = enabled;
            resetSettingsButton.Enabled = enabled;
            dismissButton.Enabled = enabled;
            exitApplication.Enabled = true;
        }

        private static void SetControlTreeEnabled(Control control, bool enabled)
        {
            control.Enabled = enabled;
            foreach (Control child in control.Controls)
                SetControlTreeEnabled(child, enabled);
        }

        void ShowOverlay(HdrStatus status, string message)
        {
            int timeOut = SettingsManager.Get<int>("indDisplayTime");
            ShowOverlay(status, message, timeOut);
        }

        void ShowOverlay(HdrStatus status, string message, int timeOut)
        {
            var isActive = status == HdrStatus.Enabled;
            var trigger = new IndicatorTrigger
            {
                Status = status,
                DisplayText = message
            };

            var background = SettingsManager.Get<Color>(isActive ? "indBgColourActive" : "indBgColourInactive");
            var foreground = SettingsManager.Get<Color>(isActive ? "indFgColourActive" : "indFgColourInactive");
            var border = SettingsManager.Get<Color>(isActive ? "indBdColourActive" : "indBdColourInactive");
            var borderSize = SettingsManager.Get<int>("bdSize");
            var font = SettingsManager.GetOrDefault<Font>("indFont");
            var position = SettingsManager.Get<IndicatorDisplayPosition>("overlayPosition");
            var opacity = SettingsManager.Get<int>("indOpacity");

            // A null target keeps the existing cursor-following behaviour.
            var screens = SettingsManager.Get<bool>("showNotificationOnAllScreens")
                ? Screen.AllScreens
                : new Screen[] { null };
            if (screens.Length == 0)
                screens = new Screen[] { null };

            var overlays = GetOverlays();
            foreach (var overlay in overlays)
            {
                if (!screens.Any(screen => SameScreen(screen, overlay.TargetScreen)))
                    overlay.Close();
            }

            foreach (var screen in screens)
            {
                var overlay = overlays.FirstOrDefault(o => !o.IsDisposed && SameScreen(screen, o.TargetScreen));
                if (overlay == null)
                    new IndicatorOverlay(trigger, timeOut, background, foreground, border, borderSize, font, position, opacity, screen);
                else
                    overlay.UpdateIndicator(trigger, timeOut, background, foreground, border, borderSize, font, position, opacity, screen);
            }
        }

        private static IndicatorOverlay[] GetOverlays()
        {
            return Application.OpenForms.OfType<IndicatorOverlay>().Where(f => !f.IsDisposed).ToArray();
        }

        private static bool SameScreen(Screen first, Screen second)
        {
            return first == second || (first != null && second != null &&
                string.Equals(first.DeviceName, second.DeviceName, StringComparison.OrdinalIgnoreCase));
        }

        void ShowOverlayInfo(string message)
        {
            int timeOut = SettingsManager.Get<int>("indDisplayTime");
            if (timeOut < 0)
                timeOut = 10000;
            ShowOverlay(HdrStatus.Error, message, timeOut);
        }

        private void HandleVersion(string jsonData)
        {
            if (isExiting || IsDisposed || Disposing)
                return;

            try
            {
                if (string.IsNullOrWhiteSpace(jsonData))
                    return;

                var manifest = new JavaScriptSerializer().Deserialize<VersionManifest>(jsonData);
                Version currentVersion;
                Version latestVersion;
                if (manifest == null || string.IsNullOrWhiteSpace(manifest.version)
                    || !Version.TryParse(version, out currentVersion)
                    || !Version.TryParse(manifest.version, out latestVersion)
                    || latestVersion <= currentVersion)
                    return;

                using (var ud = new UpdateDialog())
                {
                    ud.infoLabel.Text = string.Format(strings.updateInfoFormat, latestVersion);
                    DialogResult res = ShowDialogInFront(ud);

                    if (res == DialogResult.OK)
                        Process.Start(URLs.LatestRelease);
                }
            }
            catch
            {
            }
            finally
            {
                if (!isExiting && !IsDisposed && !Disposing)
                {
                    checkForUpdatesButton.Text = strings.checkForUpdates;
                    checkForUpdatesButton.Enabled = hdrStatus != HdrStatus.Unsupported;
                }
            }
        }

        private DialogResult ShowDialogInFront(Form dialog)
        {
            dialog.ShowInTaskbar = true;
            dialog.Shown += (sender, e) => Native.BringToFrontOrFlash(dialog);
            if (Visible)
            {
                dialog.StartPosition = FormStartPosition.CenterParent;
                return dialog.ShowDialog(this);
            }

            return dialog.ShowDialog();
        }

        void doVersionCheck(bool isManualCheck)
        {
            if (isExiting || IsDisposed || Disposing || !IsHandleCreated)
                return;

            try
            {
                // Load can run before the WinForms synchronization context is installed.
                BeginInvoke((MethodInvoker)(() =>
                {
                    if (!isExiting && !IsDisposed && !Disposing)
                        VersionCheck.IsLatestVersion(HandleVersion, isManualCheck);
                }));
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        void MainFormLoad(object sender, EventArgs e)
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(assembly.Location);
            string version = fvi.FileVersion;
            string copyright = fvi.LegalCopyright;
            aboutText.Text = string.Format(resources.GetString("aboutTextFormat"), version, copyright);

            if (SettingsManager.Get<bool>("checkForUpdates"))
                doVersionCheck(false);
        }

        private async void HdrStatusTimer_Tick(object sender, EventArgs e)
        {
            await UpdateHdrStatusAsync();
        }

        private async Task UpdateHdrStatusAsync()
        {
            if (!CanMonitorHdrStatus || hdrStatusQuery != null)
                return;

            using (var query = new CancellationTokenSource())
            {
                hdrStatusQuery = query;
                try
                {
                    var result = await hdrCmdClient.QueryAsync(query.Token);
                    if (result.HasValue && !query.IsCancellationRequested
                        && CanMonitorHdrStatus && !Native.IsSessionShuttingDown)
                        ApplyHdrStatus(result.Value);
                }
                finally
                {
                    hdrStatusQuery = null;
                }
            }
        }

        private void StartHdrStatusMonitoring()
        {
            if (hdrStatusMonitoringStarted)
                return;

            hdrStatusMonitoringStarted = true;
            if (!CanMonitorHdrStatus)
                return;

            hdrStatusTimer.Start();
            // Defer the first query until the UI loop can run its continuation.
            BeginInvoke(new MethodInvoker(() => _ = UpdateHdrStatusAsync()));
        }

        private void PauseHdrStatusMonitoring()
        {
            hdrStatusTimer?.Stop();
            hdrStatusQuery?.Cancel();
        }

        private void ApplyHdrStatus(HdrStatus status)
        {
            var isInitialStatus = !hasHdrStatus;
            var statusChanged = !isInitialStatus && hdrStatus != status;

            hdrStatus = status;
            hasHdrStatus = true;
            fontButton.Text = GetHdrStatusText(status);
            SetHdrStatusIcon(status);
            SetHdrSettingsEnabled(status != HdrStatus.Unsupported);
            UpdateWarningBanner();

            if (status == HdrStatus.Error)
            {
                if (isInitialStatus || statusChanged)
                    ShowOverlayInfo(strings.hdrStatusError);
                return;
            }

            if (statusChanged)
            {
                ShowOverlay(status, GetHdrStatusText(status));
            }
        }

        private static string GetHdrStatusText(HdrStatus status)
        {
            switch (status)
            {
                case HdrStatus.Enabled:
                    return strings.hdrEnabled;
                case HdrStatus.Unsupported:
                    return strings.hdrUnsupported;
                case HdrStatus.Disabled:
                    return strings.hdrDisabled;
                default:
                    return strings.hdrStatusError;
            }
        }

        void ExitApplicationClick(object sender, EventArgs e)
        {
            if (MessageBox.Show(strings.exitMessage, "HDRIndicator", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            {
                shouldClose = true;
                //Close();
                Exit();
            }
        }
        void HideWindowClick(object sender, EventArgs e)
        {
            HideForm();
        }

        private void HideForm()
        {
            Hide();
            isHidden = true;

            if (!generalIcon.Visible || generalIcon.Icon == null || SettingsManager.Get<bool>("hideHintShown"))
                return;

            generalIcon.ShowBalloonTip(5000, strings.appName, strings.generalIconBalloonText, ToolTipIcon.Info);
            SettingsManager.Set("hideHintShown", true);
            SettingsManager.Save();
        }

        void GeneralIconMouseDoubleClick(object sender, MouseEventArgs e)
        {
            ShowSettingsWindow();
        }

        public void ShowSettingsWindow()
        {
            if (isExiting || IsDisposed || Disposing)
                return;

            Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            isHidden = false;
            ShowInTaskbar = true;
            Native.BringToFrontOrFlash(this);
        }

        private void checkForUpdatesButton_Click(object sender, EventArgs e)
        {
            checkForUpdatesButton.Enabled = false;
            checkForUpdatesButton.Text = strings.checkingForUpdates;
            doVersionCheck(true);
        }

        private void startonlogonCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            if (startonlogonCheckBox.Checked)
                AutostartManager.Enable(Application.ExecutablePath);
            else
                AutostartManager.Disable();
        }

        private void hideOnStartupCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            SettingsManager.Set("hideOnStartup", hideOnStartupCheckBox.Checked);
            SettingsManager.Save();
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            // WinForms raises this while Windows is still asking if it can end the session.
            if (e.CloseReason == CloseReason.WindowsShutDown)
                return;

            if (e.CloseReason == CloseReason.UserClosing && !shouldClose)
            {
                e.Cancel = true;
                HideForm();
                return;
            }

            Exit();
        }

        private void lnkLabel1_Click(object sender, EventArgs e)
        {
            Process.Start(URLs.MainWebsite);
        }

        private void showToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ShowSettingsWindow();
        }

        private void exitToolStripMenuItem_Click(object sender, EventArgs e)
        {
            shouldClose = true;
            //Close();
            Exit();
        }

        private void appNameLabel_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start(URLs.GithubRepo);
        }

        private void checkForUpdatedCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            SettingsManager.Set("checkForUpdates", checkForUpdatedCheckBox.Checked);
            SettingsManager.Save();
        }

        private void localeComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            DropDownLocale locale = (DropDownLocale)localeComboBox.SelectedItem;

            if (locale.localeString == "__default")
            {
                Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("en-GB");
            }
            else
            {
                Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(locale.localeString);
            }

            //SettingsManager.Set("selectedUICulture", localeComboBox.SelectedIndex);
            SettingsManager.Set("selectedLanguage", locale.localeString);
            SettingsManager.Save();

            ApplyLocales();
        }

        private void localeComboBox_Format(object sender, ListControlConvertEventArgs e)
        {
            var itm = (DropDownLocale)e.ListItem;
            if (itm.localeString == "__default")
                e.Value = itm.displayText;
            else
                e.Value = string.Format("{0} ({1})", itm.displayText, itm.localeString);
        }

        private void showMenuItem_Click(object sender, EventArgs e)
        {
            ShowSettingsWindow();
        }

        private void exitMenuItem_Click(object sender, EventArgs e)
        {
            shouldClose = true;
            Exit();
        }

        private void Exit()
        {
            if (isExiting)
                return;

            PrepareToExit();
            Application.Exit();
        }

        private void PrepareToExit()
        {
            if (isExiting)
                return;

            isExiting = true;
            PauseHdrStatusMonitoring();
            SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
            generalIcon.Visible = false;
        }

        private void advSettings_Click(object sender, EventArgs e)
        {

        }

        private void displayTimeSlider_Scroll(object sender, EventArgs e)
        {
            SettingsManager.Set("indDisplayTime", displayTimeSlider.Value < 10001 ? displayTimeSlider.Value : -1);
            displayTimeLabel.Text = displayTimeSlider.Value < 10001 ? string.Format("{0} ms", displayTimeSlider.Value) : strings.permanentIndicator;
        }

        private void displayTimeLabel_Click(object sender, EventArgs e)
        {
            if (displayTimeSlider.Value > 10000)
                return;
            NumberInputDialog numberInputDialog = new NumberInputDialog(displayTimeSlider.Value, displayTimeSlider.Minimum, displayTimeSlider.Maximum - 1);
            if (numberInputDialog.ShowDialog() == DialogResult.OK)
            {
                displayTimeSlider.Value = numberInputDialog.Value;
                SettingsManager.Set("indDisplayTime", numberInputDialog.Value);
                displayTimeLabel.Text = string.Format("{0} ms", displayTimeSlider.Value);
            }
        }

        private void backgroundColourActivatedButton_Click(object sender, EventArgs e)
        {
            mainColourPicker.Color = SettingsManager.Get<Color>("indBgColourActive");
            if (mainColourPicker.ShowDialog() == DialogResult.OK)
            {
                SettingsManager.Set("indBgColourActive", mainColourPicker.Color);
            }
            backgroundColourActivatedPreview.BackColor = mainColourPicker.Color;
        }

        private void backgroundColourDeactivatedButton_Click(object sender, EventArgs e)
        {
            mainColourPicker.Color = SettingsManager.Get<Color>("indBgColourInactive");
            if (mainColourPicker.ShowDialog() == DialogResult.OK)
            {
                SettingsManager.Set("indBgColourInactive", mainColourPicker.Color);
            }
            backgroundColourDeactivatedPreview.BackColor = mainColourPicker.Color;
        }

        private void foregroundColourActivatedButton_Click(object sender, EventArgs e)
        {
            mainColourPicker.Color = SettingsManager.Get<Color>("indFgColourActive");
            if (mainColourPicker.ShowDialog() == DialogResult.OK)
            {
                SettingsManager.Set("indFgColourActive", mainColourPicker.Color);
            }
            foregroundColourActivatedPreview.BackColor = mainColourPicker.Color;
        }

        private void foregroundColourDeactivatedButton_Click(object sender, EventArgs e)
        {
            mainColourPicker.Color = SettingsManager.Get<Color>("indFgColourInactive");
            if (mainColourPicker.ShowDialog() == DialogResult.OK)
            {
                SettingsManager.Set("indFgColourInactive", mainColourPicker.Color);
            }
            foregroundColourDeactivatedPreview.BackColor = mainColourPicker.Color;
        }

        private void borderColourActivatedButton_Click(object sender, EventArgs e)
        {
            mainColourPicker.Color = SettingsManager.Get<Color>("indBdColourActive");
            if (mainColourPicker.ShowDialog() == DialogResult.OK)
            {
                SettingsManager.Set("indBdColourActive", mainColourPicker.Color);
            }
            borderColourActivatedPreview.BackColor = mainColourPicker.Color;
        }

        private void borderColourDeactivatedButton_Click(object sender, EventArgs e)
        {
            mainColourPicker.Color = SettingsManager.Get<Color>("indBdColourInactive");
            if (mainColourPicker.ShowDialog() == DialogResult.OK)
            {
                SettingsManager.Set("indBdColourInactive", mainColourPicker.Color);
            }
            borderColourDeactivatedPreview.BackColor = mainColourPicker.Color;
        }

        private void fontButton_Click(object sender, EventArgs e)
        {
            indFontChooser.Font = SettingsManager.GetOrDefault<Font>("indFont");
            if (indFontChooser.ShowDialog() == DialogResult.OK)
            {
                SettingsManager.Set("indFont", indFontChooser.Font);
                fontButton.Font = indFontChooser.Font;
            }
        }

        private void cancelButton_Click(object sender, EventArgs e)
        {

        }

        private void positionButton_CheckedChanged(object sender, EventArgs e)
        {
            RadioButton _sender = sender as RadioButton;
            string posName = _sender.Name.Substring(8);
            Enum.TryParse(posName, out IndicatorDisplayPosition position);
            SettingsManager.Set("overlayPosition", position);
        }

        private void opacityLabel_Click(object sender, EventArgs e)
        {
            NumberInputDialog numberInputDialog = new NumberInputDialog(opacitySlider.Value, opacitySlider.Minimum, opacitySlider.Maximum);
            if (numberInputDialog.ShowDialog() == DialogResult.OK)
            {
                opacitySlider.Value = numberInputDialog.Value;
                SettingsManager.Set("indOpacity", numberInputDialog.Value);
                opacityLabel.Text = string.Format("{0} %", opacitySlider.Value);
            }
        }

        private void opacitySlider_Scroll(object sender, EventArgs e)
        {
            SettingsManager.Set("indOpacity", opacitySlider.Value);
            opacityLabel.Text = string.Format("{0} %", opacitySlider.Value);
        }

        private void bdSizeLabel_Click(object sender, EventArgs e)
        {
            NumberInputDialog numberInputDialog = new NumberInputDialog(bdSizeSlider.Value, bdSizeSlider.Minimum, bdSizeSlider.Maximum);
            if (numberInputDialog.ShowDialog() == DialogResult.OK)
            {
                bdSizeSlider.Value = numberInputDialog.Value;
                SettingsManager.Set("bdSize", numberInputDialog.Value);
                bdSizeLabel.Text = string.Format("{0}", bdSizeSlider.Value);
            }
        }

        private void bdSizeSlider_Scroll(object sender, EventArgs e)
        {
            SettingsManager.Set("bdSize", bdSizeSlider.Value);
            bdSizeLabel.Text = string.Format("{0}", bdSizeSlider.Value);
        }

        private void lnkLabel1_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            if (!SettingsManager.Get<bool>("advSettingsWarnShown"))
            {
                if (MessageBox.Show("Before you edit the settings, please exit HDRIndicator completely. This message will only be shown once. Do you wish to proceed?", "", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) != DialogResult.Yes)
                    return;
                SettingsManager.Set("advSettingsWarnShown", true);
            }
            Process.Start("explorer", "/select,\"" + SettingsManager.GetActualPath() + "\"");
        }

        private void DarkModeCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            var f = DarkModeChangingForm.Show(this, darkModeCheckBox.Checked);
            //Opacity = 0;
            Hide();
            Enabled = false;
            Application.DoEvents();
            DarkModeProvider.SetDarkModeEnabled(darkModeCheckBox.Checked);
            Enabled = true;
            //Opacity = 1;
            Show();
            f.Close();
        }

        private void SearchOnResumeCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            SettingsManager.Set("searchForUpdatesAfterResume", searchOnResumeCheckBox.Checked);
        }

        private void advSettingsButton_Click(object sender, EventArgs e)
        {
            using (var f = new AdvancedSettings())
                f.ShowDialog(this);
        }

        private void resetSettingsButton_Click(object sender, EventArgs e)
        {
            if (MessageBox.Show(strings.resetSettingsConfirmationText, "HDRIndicator", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) == DialogResult.Yes)
            {
                SettingsManager.ResetAll();
                SettingsManager.Save();
                Program.ReleaseMutex();
                Application.Restart();
            }
        }

        private void tableLayoutPanel3_Paint(object sender, PaintEventArgs e)
        {
            using (var b = new LinearGradientBrush(new Point(0, 0), new Point(tableLayoutPanel3.Width), Color.FromArgb(unchecked((int)0xfff2b100)), Color.FromArgb(unchecked((int)0xfffecd48))))
                e.Graphics.FillRectangle(b, new Rectangle(0, 0, tableLayoutPanel3.Width, tableLayoutPanel3.Height));
        }

    }
}

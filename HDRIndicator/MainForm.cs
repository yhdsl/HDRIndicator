/*
 * Created 09.07.2017 18:16
 * 
 * Copyright (c) Jonas Kohl <https://jonaskohl.de/>
 */

//#define _DEBUG_FEATURE_EOL

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Reflection;
using System.Resources;
using System.Linq;
using Microsoft.Win32;
using System.Xml.Linq;
using System.Globalization;
using System.Threading;
using System.IO;
using System.ComponentModel;
using System.Text;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;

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
        private bool eolBannerVisible;

        public bool askCancel = true;
        private bool shouldClose = false;

        const int UNSUPPORTED_REASON_CLI = 0;
        const int UNSUPPORTED_REASON_WIN = 1;

        readonly string version;
        readonly string oldVersion;

        private int unsupportedReason = -1;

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

            oldVersion = SettingsManager.Get<string>("versionNo");

            SettingsManager.Set("versionNo", version);

            generalIcon.ContextMenu = contextMenu1;

            HandleCreated += (sender, e) =>
            {
                DarkModeChanged += MainForm_DarkModeChanged;
                DarkModeProvider.RegisterForm(this);
                StartHdrStatusMonitoring();
            };

            // Check if application is in startup
            startonlogonCheckBox.Checked = Registry.GetValue(@"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HDRIndicator", null) != null;
            hideOnStartupCheckBox.Checked = SettingsManager.Get<bool>("hideOnStartup");
            checkForUpdatedCheckBox.Checked = SettingsManager.Get<bool>("checkForUpdates");

            AddCultures();

            ApplyLocales();

#if DEBUG && _DEBUG_FEATURE_EOL
            unsupportedReason = 1;
            ApplyEOLStrings();
            eolBannerVisible = true;
            tableLayoutPanel3.Visible = true;
#else
            eolBannerVisible = !SettingsManager.Get<bool>("supressEOLMessage") && Environment.OSVersion.Version < new Version(6, 3);
            tableLayoutPanel3.Visible = eolBannerVisible;
#endif
            label1.Text = string.Format(label1.Text, GetOSName());
            UpdateWarningBanner();

            var scale = Native.GetScalingFactor();

            pictureBox1.Image = SysIcons.GetSystemIcon(SysIcons.SHSTOCKICONID.SIID_SHIELD, SysIcons.IconSize.Large).ToBitmap();

            if (Environment.OSVersion.Version >= new Version(6, 2))
            {
                var sz = (int)(scale * 16);
                dismissButton.Image = IconExtractor.GetIcon("imageres.dll", Versions.IsWindows11 ? 236 : 235, sz)?.ToBitmap();
                dismissButton.FlatStyle = FlatStyle.Flat;
                dismissButton.FlatAppearance.BorderSize = 0;
                dismissButton.FlatAppearance.MouseOverBackColor =
                dismissButton.FlatAppearance.MouseDownBackColor = Color.Transparent;
                dismissButton.Padding = Padding.Empty;
                dismissButton.Width = dismissButton.Height = sz;
                dismissButton.Text = "";
                dismissButton.Cursor = Cursors.Hand;
            }

            SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;

            if (!SettingsManager.Get<bool>("supressEOLMessage"))
                CheckSupport();

            displayTimeSlider.Value = SettingsManager.Get<int>("indDisplayTime") > 0 ? SettingsManager.Get<int>("indDisplayTime") : 2001;
            displayTimeLabel.Text = displayTimeSlider.Value < 2001 ? string.Format("{0} ms", displayTimeSlider.Value) : strings.permanentIndicator;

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

            var oldVersionVer = Version.Parse(oldVersion);

            if (oldVersionVer < Versions.SettingsToTabs)
                tutorialTimer.Start();

            tabControl1.SelectedIndexChanged += TabControl1_SelectedIndexChanged;

            if (!SettingsManager.Get<bool>("hideOnStartup"))
                Visible = true;

            var warningIcon = SysIcons.GetSystemIconRaw(SysIcons.SHSTOCKICONID.SIID_SHIELD, SysIcons.IconSize.Small);
            SendMessage(resetSettingsButton.Handle, BM_SETIMAGE, 1, warningIcon);

            TabControl1_SelectedIndexChanged(tabControl1, EventArgs.Empty);
            if (IsHandleCreated)
                StartHdrStatusMonitoring();
            CenterToScreen();

#if DEBUG && TEST_EOL
            Wc_DownloadStringCompleted(null, null);
#endif
        }

        private void TabControl1_SelectedIndexChanged(object sender, EventArgs e)
        {
            var sz = ClientSize;
            sz.Height = (int)(int.Parse(tabControl1.SelectedTab.Tag.ToString()) * DPIHelper.GetScalingFactorPercent(Handle));
            ClientSize = sz;
        }

        private void tutorialTimer_Tick(object sender, EventArgs e)
        {
            var pt = GetRectCenter(tabControl1.GetTabRect(1));
            tutorialTimer.Stop();
            tutorialToolTip.Active = true;
            // Hack to fix incorrect step/tip placement on first invokation
            // See: https://stackoverflow.com/a/8716963
            tutorialToolTip.Show(string.Empty, tabControl1, pt, 1);
            tutorialToolTip.Show(
                strings.settingsChangedToolTip,
                tabControl1,
                pt, 6000);
        }

        private Point GetRectCenter(Rectangle rectangle)
        {
            var p = new Point();
            p.X = rectangle.X + rectangle.Width / 2;
            p.Y = rectangle.Y + rectangle.Height / 2;
            return p;
        }

        private void CheckSupport()
        {
            var ub = new UriBuilder(URLs.ClientSupported);
            var qb = new QueryBuilder();
#if DEBUG
            qb.Append("e", "debug");
#else
            qb.Append("e", "release");
#endif
            qb.Append("c", version);
            qb.Append("o", GetOSBuildVersion());
            ub.Query = qb.ToString();

            var wc = new WebClient();
            wc.DownloadStringCompleted += Wc_DownloadStringCompleted;
            wc.DownloadStringAsync(ub.Uri);
        }

        private string GetOSBuildVersion()
        {
            return string.Join(".", new[]
            {
                Environment.OSVersion.Version.Major.ToString(),
                Environment.OSVersion.Version.Minor.ToString(),
                Environment.OSVersion.Version.Build.ToString()
            });
        }

        private void Wc_DownloadStringCompleted(object sender, DownloadStringCompletedEventArgs e)
        {

            try
            {
#if !(DEBUG && TEST_EOL)
                var (client, os, supportStatus, reason) = e.Result.Split('\n');
                var intReason = reason.Length > 0 ? int.Parse(reason) : -1;

                if (supportStatus == "YES")
                {
                    eolBannerVisible = false;
                    UpdateWarningBanner();
                    return;
                }
                else
#else
                var intReason = 1;
#endif
                {
                    unsupportedReason = intReason;
                    eolBannerVisible = true;
                    ApplyEOLStrings();
                    UpdateWarningBanner();
                }
            }
            catch { }

            (sender as WebClient)?.Dispose();
        }

        private void ApplyEOLStrings()
        {
            string[] messages = new[]
            {
                strings.unsupportedCLI,
                strings.unsupportedWin
            };

            if (unsupportedReason < 0 || unsupportedReason >= messages.Length)
                return;

            var sf = new StringFormatter(messages[unsupportedReason]);
            sf.Add("os", GetOSName());
            sf.Add("version", version);
            label1.Text = sf;
        }

        private static string GetOSVersion()
        {
            var maj = Environment.OSVersion.Version.Major;
            var min = Environment.OSVersion.Version.Minor;
            var sb = new StringBuilder();
            sb.Append(maj);
            sb.Append(".");
            sb.Append(min);
            if (maj >= 10)
            {
                sb.Append(".");
                sb.Append(GetReleaseId());
            }

            return sb.ToString();
        }

        private static string GetReleaseId11()
        {
            var id = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion", "").ToString();
            return id;
        }

        private static string GetReleaseId()
        {
            var id = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ReleaseId", "").ToString();
            if (id.Length < 4)
                return id;
            var year = id.Substring(0, 2);
            var intYear = int.Parse(year);
            if (intYear >= 20)
            {
                if (intYear > 20 && id.EndsWith("04"))
                    return year + "H1";
                else if (id.EndsWith("09"))
                    return year + "H2";
                else
                    return id;
            }
            return id;
        }

        private static string GetOSName()
        {
            var osVer = Environment.OSVersion.Version;
            var version = Versions.IsWindows11 ? "11" : osVer.Major.ToString() + "." + osVer.Minor.ToString();
            switch (version)
            {
                case "11": return ("Windows 11 " + GetReleaseId11()).Trim();
                case "10.0": return ("Windows 10 " + GetReleaseId()).Trim();
                case "6.3": return "Windows 8.1";
                case "6.2": return "Windows 8";
                case "6.1": return "Windows 7";
                case "6.0": return "Windows Vista";
                case "5.2": return "Windows XP 64-Bit Edition";
                case "5.1": return "Windows XP";
                case "5.0": return "Windows 2000";
            }
            return Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\", "ProductName", "unknown").ToString();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);

            SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
        }

        private void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                if (SettingsManager.Get<bool>("searchForUpdatesAfterResume"))
                    doVersionCheck(false);

                foreach (var i in Application.OpenForms.OfType<IndicatorOverlay>().Where(f => !f.IsDisposed))
                    i.Close();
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
            dark ? FlatStyle.Standard : FlatStyle.System;

            startonlogonCheckBox.DarkMode =
            hideOnStartupCheckBox.DarkMode =
            checkForUpdatedCheckBox.DarkMode =
            mainToolTip.DarkMode =
            localeComboBox.DarkMode =
            darkModeCheckBox.DarkMode =
            searchOnResumeCheckBox.DarkMode =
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
            hideWindow.Text = strings.hideWindow;
            exitApplication.Text = strings.exitApplication;
            checkForUpdatesButton.Text = strings.checkForUpdates;
            startonlogonCheckBox.Text = strings.startOnLogon;
            generalIcon.BalloonTipText = strings.generalIconBalloonText;
            showToolStripMenuItem.Text = strings.contextMenuShow;
            showMenuItem.Text = strings.contextMenuShow;
            exitToolStripMenuItem.Text = strings.contextMenuExit;
            exitMenuItem.Text = strings.contextMenuExit;
            hideOnStartupCheckBox.Text = strings.hideOnStartup;
            mainToolTip.SetToolTip(checkForUpdatedCheckBox, strings.autoCheckForUpdates);
            displayTimeGroup.Text = strings.displayTime;
            opacityGroup.Text = strings.opacity;
            fontGroupBox.Text = strings.fontGroup;
            coloursGroup.Text = strings.coloursGroup;
            fontButton.Text = "Aa";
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

            dismissButton.Visible = true;
            tableLayoutPanel3.Visible = eolBannerVisible;
            if (eolBannerVisible)
                ApplyEOLStrings();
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

            if (Application.OpenForms.OfType<IndicatorOverlay>().Any() && Application.OpenForms.OfType<IndicatorOverlay>().Where(f => !f.IsDisposed).Any())
            {
                IndicatorOverlay indicatorOverlay = Application.OpenForms.OfType<IndicatorOverlay>().Where(f => !f.IsDisposed).First();
                indicatorOverlay.UpdateIndicator(
                      trigger
                    , timeOut
                    , isActive ? SettingsManager.Get<Color>("indBgColourActive") : SettingsManager.Get<Color>("indBgColourInactive")
                    , isActive ? SettingsManager.Get<Color>("indFgColourActive") : SettingsManager.Get<Color>("indFgColourInactive")
                    , isActive ? SettingsManager.Get<Color>("indBdColourActive") : SettingsManager.Get<Color>("indBdColourInactive")
                    , SettingsManager.Get<int>("bdSize")
                    , SettingsManager.GetOrDefault<Font>("indFont")
                    , SettingsManager.Get<IndicatorDisplayPosition>("overlayPosition")
                    , SettingsManager.Get<int>("indOpacity")
                );
            }
            else
            {
                IndicatorOverlay indicatorOverlay = new IndicatorOverlay(
                      trigger
                    , timeOut
                    , isActive ? SettingsManager.Get<Color>("indBgColourActive") : SettingsManager.Get<Color>("indBgColourInactive")
                    , isActive ? SettingsManager.Get<Color>("indFgColourActive") : SettingsManager.Get<Color>("indFgColourInactive")
                    , isActive ? SettingsManager.Get<Color>("indBdColourActive") : SettingsManager.Get<Color>("indBdColourInactive")
                    , SettingsManager.Get<int>("bdSize")
                    , SettingsManager.GetOrDefault<Font>("indFont")
                    , SettingsManager.Get<IndicatorDisplayPosition>("overlayPosition")
                    , SettingsManager.Get<int>("indOpacity")
                );
            }
        }

        void ShowOverlayInfo(string message)
        {
            int timeOut = SettingsManager.Get<int>("indDisplayTime");
            if (timeOut < 0)
                timeOut = 2000;
            ShowOverlay(HdrStatus.Error, message, timeOut);
        }

        void handleVersion(string xmlData)
        {
            try
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(assembly.Location);
                string currentVersion = fvi.FileVersion;

                XDocument doc = XDocument.Parse(xmlData);

                IEnumerable<XElement> parent = doc.Descendants("cli");

                string latestVersion = parent.Descendants()
                                             .Where(x => (string)x.Attribute("name") == "version_number")
                                             .FirstOrDefault()
                                             .Value;

                string release_date = parent.Descendants()
                                            .Where(x => (string)x.Attribute("name") == "release_date")
                                            .FirstOrDefault()
                                            .Value;

                string release_url = parent.Descendants()
                                           .Where(x => (string)x.Attribute("name") == "release_url")
                                           .FirstOrDefault()
                                           .Value;

                string download_url = parent.Descendants()
                                            .Where(x => (string)x.Attribute("name") == "download_url")
                                            .FirstOrDefault()
                                            .Value;

                string changelog = parent.Descendants()
                                         .Where(x => (string)x.Attribute("name") == "changelog")
                                         .FirstOrDefault()
                                         .Value;

                string min_os = parent.Descendants()
                                         .Where(x => (string)x.Attribute("name") == "minos")
                                         .FirstOrDefault()
                                         .Value;

                Version cVersion = new Version(currentVersion);
                Version lVersion = new Version(latestVersion);
                Version oVersion = new Version(min_os);

#if !DEBUG || DEBUG
                if (lVersion > cVersion)
#endif
                {

                    var rdate = DateTime.Parse(release_date, CultureInfo.InvariantCulture);
                    var release_date_formatted = rdate.ToLongDateString();

                    UpdateDialog ud = new UpdateDialog();
                    ud.ShowInTaskbar = isHidden;
                    ud.SetNewVersion(lVersion, oVersion);
                    ud.changelogRtf.Rtf = changelog;
                    ud.infoLabel.Text = string.Format(strings.updateInfoFormat, latestVersion, release_date_formatted);
                    DialogResult res = ud.ShowDialog();

                    if (res == DialogResult.OK)
                    {
                        DownloadDialog dd = new DownloadDialog();
                        dd.DownloadURL = download_url;
                        dd.ShowDialog();
                    }
                    else if (res == DialogResult.Ignore) // Download manually
                    {
                        Process.Start(release_url + "&ov=" + currentVersion);
                    }
                }
            }
            catch (Exception)
            {

            }

            checkForUpdatesButton.Text = strings.checkForUpdates;
            checkForUpdatesButton.Enabled = hdrStatus != HdrStatus.Unsupported;
        }

        void doVersionCheck(bool isManualCheck)
        {
            VersionCheck.IsLatestVersion(handleVersion, isManualCheck);
            CheckSupport();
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
            var result = await hdrCmdClient.QueryAsync();
            if (!result.HasValue || IsDisposed || Disposing)
                return;

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action(() => ApplyHdrStatus(result.Value)));
                }
                catch (ObjectDisposedException)
                {
                }
                catch (InvalidOperationException)
                {
                }
                return;
            }

            ApplyHdrStatus(result.Value);
        }

        private void StartHdrStatusMonitoring()
        {
            if (hdrStatusMonitoringStarted)
                return;

            hdrStatusMonitoringStarted = true;
            hdrStatusTimer.Start();
            _ = UpdateHdrStatusAsync();
        }

        private void ApplyHdrStatus(HdrStatus status)
        {
            var isInitialStatus = !hasHdrStatus;
            var statusChanged = !isInitialStatus && hdrStatus != status;

            hdrStatus = status;
            hasHdrStatus = true;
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
            //generalIcon.Visible = true;
            //generalIcon.ShowBalloonTip(100);
            Hide();
            isHidden = true;
            //Opacity = 1;
        }

        void GeneralIconMouseDoubleClick(object sender, MouseEventArgs e)
        {
            Show();
            Focus();
            //generalIcon.Visible = false;
            isHidden = false;
            ShowInTaskbar = true;
        }

        private void checkForUpdatesButton_Click(object sender, EventArgs e)
        {
            checkForUpdatesButton.Enabled = false;
            checkForUpdatesButton.Text = strings.checkingForUpdates;
            doVersionCheck(true);
        }

        private void startonlogonCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);

            if (startonlogonCheckBox.Checked)
                rk.SetValue("HDRIndicator", Application.ExecutablePath);
            else
                rk.DeleteValue("HDRIndicator", false);
        }

        private void hideOnStartupCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            SettingsManager.Set("hideOnStartup", hideOnStartupCheckBox.Checked);
            SettingsManager.Save();
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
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
            Show();
            Focus();
            generalIcon.Visible = true;
            isHidden = false;
            ShowInTaskbar = true;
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
            Show();
            Focus();
            generalIcon.Visible = true;
            isHidden = false;
            ShowInTaskbar = true;
        }

        private void exitMenuItem_Click(object sender, EventArgs e)
        {
            shouldClose = true;
            Exit();
        }

        private void Exit()
        {
            hdrStatusTimer.Stop();
            generalIcon.Visible = false;
            Application.Exit();
        }

        private void advSettings_Click(object sender, EventArgs e)
        {

        }

        private void button1_Click(object sender, EventArgs e)
        {
            if (hdrStatus == HdrStatus.Unsupported)
                return;

            eolBannerVisible = false;
            tableLayoutPanel3.Hide();
        }



        private void displayTimeSlider_Scroll(object sender, EventArgs e)
        {
            SettingsManager.Set("indDisplayTime", displayTimeSlider.Value < 2001 ? displayTimeSlider.Value : -1);
            displayTimeLabel.Text = displayTimeSlider.Value < 2001 ? string.Format("{0} ms", displayTimeSlider.Value) : strings.permanentIndicator;
        }

        private void displayTimeLabel_Click(object sender, EventArgs e)
        {
            if (displayTimeSlider.Value > 2000)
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

/*
 * Created 09.07.2017 20:22
 * 
 * Copyright (c) Jonas Kohl <https://jonaskohl.de/>
 */
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HDRIndicator
{
    /// <summary>
    /// A form that indicates if an HDR state has changed.
    /// </summary>
    public partial class IndicatorOverlay : Form
    {
        [DllImport("user32.dll", SetLastError = true)]
        static extern uint GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
        private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, uint dwNewLong);
        [DllImport("user32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        static extern int SetLayeredWindowAttributes(IntPtr hWnd, int crKey, byte bAlpha, uint dwFlags);
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "GetWindowLong")]
        static extern int GetWindowLongInt(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")]
        static extern int SetWindowLong(IntPtr hWnd, int nIndex, uint dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, SetWindowPosFlags uFlags);

        [Flags()]
        private enum SetWindowPosFlags : uint
        {
            AsynchronousWindowPosition = 0x4000,
            DeferErase = 0x2000,
            DrawFrame = 0x0020,
            FrameChanged = 0x0020,
            HideWindow = 0x0080,
            DoNotActivate = 0x0010,
            DoNotCopyBits = 0x0100,
            IgnoreMove = 0x0002,
            DoNotChangeOwnerZOrder = 0x0200,
            DoNotRedraw = 0x0008,
            DoNotReposition = 0x0200,
            DoNotSendChangingEvent = 0x0400,
            IgnoreResize = 0x0001,
            IgnoreZOrder = 0x0004,
            ShowWindow = 0x0040,
        }

        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        static readonly IntPtr HWND_TOP = new IntPtr(0);
        static readonly IntPtr HWND_BOTTOM = new IntPtr(1);

        public static class HWND
        {
            public static IntPtr
            NoTopMost = new IntPtr(-2),
            TopMost = new IntPtr(-1),
            Top = new IntPtr(0),
            Bottom = new IntPtr(1);
        }

        public static class SWP
        {
            public static readonly int
            NOSIZE = 0x0001,
            NOMOVE = 0x0002,
            NOZORDER = 0x0004,
            NOREDRAW = 0x0008,
            NOACTIVATE = 0x0010,
            DRAWFRAME = 0x0020,
            FRAMECHANGED = 0x0020,
            SHOWWINDOW = 0x0040,
            HIDEWINDOW = 0x0080,
            NOCOPYBITS = 0x0100,
            NOOWNERZORDER = 0x0200,
            NOREPOSITION = 0x0200,
            NOSENDCHANGING = 0x0400,
            DEFERERASE = 0x2000,
            ASYNCWINDOWPOS = 0x4000;
        }


        const uint WS_EX_LAYERED = 0x80000;
        const uint WS_EX_TOPMOST = 0x00000008;
        const uint WS_EX_TOOLWINDOW = 0x00000080;
        const uint WS_EX_TRANSPARENT = 0x00000020;
        const uint LWA_ALPHA = 0x2;
        const uint LWA_COLORKEY = 0x1;
        const int GWL_EXSTYLE = -20;
        const int WM_NCHITTEST = 0x84;
        const int HTTRANSPARENT = -1;

        private Size notificationSize;

        private IndicatorDisplayPosition pos = IndicatorDisplayPosition.BottomRight;
        public Screen TargetScreen { get; private set; }
        private bool roundedCorners;
        private const int ROUNDED_CORNER_RADIUS = 8;

        const int WINDOW_MARGIN = 16;
        const int FADE_TIMER_INTERVAL = 25;
        private double lastOpacity = 1;
        double opacity_timer_value = 2.0;
        double opacity_timer_step = 0.1;

        Color BorderColour = Color.FromArgb(
            0xFF,
            0x34,
            0x4D,
            0xB4
        );
        int BorderSize = 4;

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            fadeTimer.Stop();
            windowCloseTimer.Stop();
            positionUpdateTimer.Stop();
            base.OnFormClosing(e);
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= (int)(WS_EX_TOPMOST | WS_EX_TOOLWINDOW);
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST)
                m.Result = (IntPtr)HTTRANSPARENT;
            else
                base.WndProc(ref m);
        }

        protected override void OnShown(EventArgs e)
        {
            if (UpdatePosition())
                base.OnShown(e);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
        }

        private bool UpdatePosition()
        {
            Rectangle workingArea;
            if (TargetScreen != null)
            {
                Screen currentTarget = null;
                foreach (var screen in Screen.AllScreens)
                    if (string.Equals(screen.DeviceName, TargetScreen.DeviceName, StringComparison.OrdinalIgnoreCase))
                    {
                        currentTarget = screen;
                        break;
                    }
                if (currentTarget == null)
                {
                    Close();
                    return false;
                }
                TargetScreen = currentTarget;
                workingArea = currentTarget.WorkingArea;
            }
            else
                workingArea = Screen.GetWorkingArea(Cursor.Position);

            var size = notificationSize.IsEmpty ? Size : notificationSize;
            int width = Math.Max(1, Math.Min(size.Width, workingArea.Width));
            int height = Math.Max(1, Math.Min(size.Height, workingArea.Height));
            int left = Math.Min(workingArea.Right - width, workingArea.Left + WINDOW_MARGIN);
            int right = Math.Max(workingArea.Left, workingArea.Right - width - WINDOW_MARGIN);
            int top = Math.Min(workingArea.Bottom - height, workingArea.Top + WINDOW_MARGIN);
            int bottom = Math.Max(workingArea.Top, workingArea.Bottom - height - WINDOW_MARGIN);
            int middleX = workingArea.Left + (workingArea.Width - width) / 2;
            int middleY = workingArea.Top + (workingArea.Height - height) / 2;

            switch (pos)
            {
                case IndicatorDisplayPosition.TopLeft:
                    SetBounds(left, top, width, height);
                    break;
                case IndicatorDisplayPosition.TopCenter:
                    SetBounds(middleX, top, width, height);
                    break;
                case IndicatorDisplayPosition.TopRight:
                    SetBounds(right, top, width, height);
                    break;
                case IndicatorDisplayPosition.MiddleLeft:
                    SetBounds(left, middleY, width, height);
                    break;
                case IndicatorDisplayPosition.MiddleCenter:
                    SetBounds(middleX, middleY, width, height);
                    break;
                case IndicatorDisplayPosition.MiddleRight:
                    SetBounds(right, middleY, width, height);
                    break;
                case IndicatorDisplayPosition.BottomLeft:
                    SetBounds(left, bottom, width, height);
                    break;
                case IndicatorDisplayPosition.BottomCenter:
                    SetBounds(middleX, bottom, width, height);
                    break;
                case IndicatorDisplayPosition.BottomRight:
                    SetBounds(right, bottom, width, height);
                    break;
                default:
                    break;
            }
            return true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            if (BorderSize > 0)
            {
                float scale = DeviceDpi / 96f;
                int penWidth = Math.Max(1, (int)(BorderSize * scale));
                using (var pen = new Pen(BorderColour, penWidth))
                {
                    if (roundedCorners)
                    {
                        float half = penWidth / 2f;
                        using (var path = RoundedRectangle(new RectangleF(half, half,
                            Math.Max(1, ClientSize.Width - penWidth), Math.Max(1, ClientSize.Height - penWidth)),
                            Math.Max(0.5f, ROUNDED_CORNER_RADIUS * scale - half)))
                        {
                            var oldSmoothing = e.Graphics.SmoothingMode;
                            var oldOffset = e.Graphics.PixelOffsetMode;
                            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                            e.Graphics.DrawPath(pen, path);
                            e.Graphics.PixelOffsetMode = oldOffset;
                            e.Graphics.SmoothingMode = oldSmoothing;
                        }
                    }
                    else
                        e.Graphics.DrawRectangle(pen, e.ClipRectangle);
                }
            }

            //using (var sf = new StringFormat() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            //using (var b = new SolidBrush(contentLabel.ForeColor))
            //    e.Graphics.DrawString(contentLabel.Text, contentLabel.Font, b, new Rectangle(
            //        Padding.Left,
            //        Padding.Top,
            //        Width - Padding.Horizontal,
            //        Height - Padding.Vertical
            //    ), sf);

            TextRenderer.DrawText(e.Graphics, contentLabel.Text, contentLabel.Font, new Rectangle(
                Padding.Left,
                Padding.Top,
                Width - Padding.Horizontal,
                Height - Padding.Vertical
            ), ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private static GraphicsPath RoundedRectangle(RectangleF bounds, float radius)
        {
            float diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            var path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateWindowRegion();
        }

        private void UpdateWindowRegion()
        {
            if (IsDisposed)
                return;
            if (!roundedCorners || ClientSize.Width <= 0 || ClientSize.Height <= 0)
            {
                if (Region != null)
                    Region = null;
                return;
            }

            // DWM does not guarantee rounding for a borderless layered window.
            using (var path = RoundedRectangle(ClientRectangle, ROUNDED_CORNER_RADIUS * DeviceDpi / 96f))
                Region = new Region(path);
        }

        internal void RefreshCornerStyle()
        {
            roundedCorners = Versions.IsWindows11 && SettingsManager.GetOrDefault<bool>("indRoundedCorners", false);
            UpdateWindowRegion();
            Invalidate();
        }

        private int ClickThroughWindow(double opacity = 1d)
        {
            if (IsDisposed)
                return -1;

            uint windowLong = GetWindowLong(Handle, GWL_EXSTYLE);
            SetWindowLong32(Handle, GWL_EXSTYLE, windowLong | WS_EX_LAYERED);
            SetLayeredWindowAttributes(Handle, 0, (byte)(opacity * 255), LWA_ALPHA);

            SetWindowStyles();

            return 0;
        }

        private void SetWindowStyles()
        {
            var style = GetWindowLong(Handle, GWL_EXSTYLE);
            SetWindowLong(Handle, GWL_EXSTYLE, style | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOPMOST);
        }

        public IndicatorOverlay(string content)
        {
            InitializeComponent();
        }

        private void ConfigureFadeTimer(int timeoutInMs)
        {
            fadeTimer.Interval = FADE_TIMER_INTERVAL;
            opacity_timer_step = 2d * FADE_TIMER_INTERVAL / Math.Max(1, timeoutInMs);
        }

        public IndicatorOverlay(IndicatorTrigger trigger, int timeoutInMs, IndicatorDisplayPosition position)
        {
            pos = position;

            if (IsDisposed)
                return;

            InitializeComponent();
            ReapplyPadding();

            if (IsDisposed)
                return;

            contentLabel.Text = trigger.DisplayText;

            if (timeoutInMs < 0)
            {
                windowCloseTimer.Enabled = false;
                fadeTimer.Enabled = false;
            }
            else
            {
                windowCloseTimer.Interval = timeoutInMs;
                ConfigureFadeTimer(timeoutInMs);
            }
            ClickThroughWindow();
            RecalculateSize();
            BringToFrontNoFocus();
        }

        public IndicatorOverlay(IndicatorTrigger trigger, int timeoutInMs, Color bgColour, Color fgColour, Color bdColour, int bdSize, Font font, IndicatorDisplayPosition position, int indOpacity, Screen targetScreen = null)
        {
            var ret = 0;

            pos = position;
            TargetScreen = targetScreen;

            InitializeComponent();

            contentLabel.Text = trigger.DisplayText;
            Font = font;

            ReapplyPadding();
            RecalculateSize();

            var op = indOpacity / 100d;
            lastOpacity = op;
            ret |= SetOpacity(op);
            if (timeoutInMs < 0)
            {
                windowCloseTimer.Enabled = false;
                fadeTimer.Enabled = false;
            }
            else
            {
                windowCloseTimer.Interval = timeoutInMs;
                ConfigureFadeTimer(timeoutInMs);
            }
            BackColor = bgColour;
            ForeColor = fgColour;
            BorderColour = bdColour;
            BorderSize = bdSize;
            if (!UpdatePosition())
                return;

            RefreshCornerStyle();
            ret |= ClickThroughWindow(op);
            if (ret != -1)
                Show();

            BringToFrontNoFocus();
        }

        private int SetOpacity(double op)
        {
            if (IsDisposed)
                return -1;

            byte opb = 0xFF;

            try
            {
                opb = (byte)Math.Min(255, Math.Max(op * 0xFF, 0));
            }
            catch (OverflowException) { }
            SetLayeredWindowAttributes(Handle, 0, opb, LWA_ALPHA);
            return 0;
        }

        public void UpdateIndicator(IndicatorTrigger trigger, IndicatorDisplayPosition position)
        {
            pos = position;
            Opacity = 1;
            contentLabel.Text = trigger.DisplayText;
            opacity_timer_value = 2.0;
            windowCloseTimer.Stop();
            windowCloseTimer.Start();
            fadeTimer.Stop();
            fadeTimer.Start();
            ReapplyPadding();
            RecalculateSize();
            if (!UpdatePosition())
                return;
            Show();
            positionUpdateTimer.Start();
            SetWindowStyles();
            BringToFrontNoFocus();
        }

        public void UpdateIndicator(IndicatorTrigger trigger, int timeoutInMs, IndicatorDisplayPosition position)
        {
            pos = position;
            Opacity = 1;
            contentLabel.Text = trigger.DisplayText;
            opacity_timer_value = 2.0;
            if (timeoutInMs < 0)
            {
                windowCloseTimer.Enabled = false;
                fadeTimer.Enabled = false;
            }
            else
            {
                windowCloseTimer.Stop();
                windowCloseTimer.Interval = timeoutInMs;
                windowCloseTimer.Start();
                fadeTimer.Stop();
                ConfigureFadeTimer(timeoutInMs);
                fadeTimer.Start();
            }
            ReapplyPadding();
            RecalculateSize();
            if (!UpdatePosition())
                return;
            Show();
            positionUpdateTimer.Start();
            SetWindowStyles();
            BringToFrontNoFocus();
        }


        public void UpdateIndicator(IndicatorTrigger trigger, int timeoutInMs, Color bgColour, Color fgColour, Color bdColour, int bdSize, Font font, IndicatorDisplayPosition position, int indOpacity, Screen targetScreen = null)
        {
            pos = position;
            TargetScreen = targetScreen;
            var op = indOpacity / 100d;
            lastOpacity = op;
            SetOpacity(op);
            contentLabel.Text = trigger.DisplayText;
            Font = font;
            opacity_timer_value = 2.0;
            if (timeoutInMs < 0)
            {
                windowCloseTimer.Enabled = false;
                fadeTimer.Enabled = false;
            }
            else
            {
                windowCloseTimer.Stop();
                windowCloseTimer.Interval = timeoutInMs;
                windowCloseTimer.Start();
                fadeTimer.Stop();
                ConfigureFadeTimer(timeoutInMs);
                fadeTimer.Start();
            }
            BackColor = bgColour;
            ForeColor = fgColour;
            BorderColour = bdColour;
            BorderSize = bdSize;
            ReapplyPadding();
            RecalculateSize();
            if (!UpdatePosition())
                return;
            RefreshCornerStyle();
            Show();
            positionUpdateTimer.Start();
            SetWindowStyles();
            BringToFrontNoFocus();
        }

        void WindowCloseTimerTick(object sender, EventArgs e)
        {
            windowCloseTimer.Stop();
            fadeTimer.Stop();
            positionUpdateTimer.Stop();
            Hide();
        }

        private void fadeTimer_Tick(object sender, EventArgs e)
        {
            if (opacity_timer_value > 0)
            {
                opacity_timer_value -= opacity_timer_step;
                opacity_timer_value = Math.Max(opacity_timer_value, 0);
                if (opacity_timer_value <= 1.0)
                    SetOpacity(opacity_timer_value * lastOpacity);
            }
        }

        private void positionUpdateTimer_Tick(object sender, EventArgs e)
        {
            if (!Visible)
            {
                positionUpdateTimer.Stop();
                return;
            }
            if (UpdatePosition())
                SetWindowStyles();
        }

        void RecalculateSize()
        {
            var textSize = TextRenderer.MeasureText(contentLabel.Text, Font);
            textSize.Width += Padding.Horizontal;
            textSize.Height += Padding.Vertical;
            notificationSize = textSize;
        }
        void BringToFrontNoFocus()
        {
            SetWindowPos(Handle, HWND_TOP, 0, 0, 0, 0, SetWindowPosFlags.DoNotActivate | SetWindowPosFlags.IgnoreResize | SetWindowPosFlags.IgnoreMove);
        }
        void ReapplyPadding()
        {
            Padding = SettingsManager.Get<Padding>("indPadding");
        }
    }
}

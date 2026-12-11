using System;
using System.Drawing;

namespace System.Windows.Forms
{
    public class DarkModeListView : ListView
    {
        private const int WM_THEMECHANGED = 0x031A;
        private bool dark;
        private ListViewItem hotItem;

        public IntPtr HeaderHandle => IsHandleCreated
            ? HDRIndicator.Native.SendMessage(Handle, HDRIndicator.Native.LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero)
            : IntPtr.Zero;

        private Color HeaderBackColor => Palette(Color.FromArgb(43, 43, 43), SystemColors.Window);
        private Color HeaderTextColor => SystemInformation.HighContrast ? SystemColors.WindowText : Palette(Color.FromArgb(222, 222, 222), SystemColors.ControlText);
        private Color HeaderLineColor => SystemInformation.HighContrast ? SystemColors.WindowText : Palette(Color.FromArgb(70, 70, 70), Color.FromArgb(229, 229, 229));
        private Color HotBackColor => Palette(Color.FromArgb(68, 68, 68), Color.FromArgb(229, 243, 255));
        private Color SelectedBackColor => Palette(Color.FromArgb(98, 98, 98), Color.FromArgb(204, 232, 255));

        public DarkModeListView()
        {
            DoubleBuffered = true;
            OwnerDraw = true;
        }

        private Color Palette(Color darkColor, Color lightColor)
        {
            return SystemInformation.HighContrast ? SystemColors.Window : (dark ? darkColor : lightColor);
        }

        public void SetDark(bool dark)
        {
            this.dark = dark && !SystemInformation.HighContrast;
            BackColor = this.dark ? Color.FromArgb(32, 32, 32) : SystemColors.Window;
            ForeColor = this.dark ? Color.White : SystemColors.WindowText;

            if (IsHandleCreated && HDRIndicator.DarkModeProvider.SystemSupportsDarkMode)
            {
                HDRIndicator.Native.AllowDarkModeForWindow(Handle, this.dark);
                HDRIndicator.Native.SetWindowTheme(Handle, this.dark ? "DarkMode_Explorer" : "Explorer", null);

                var header = HeaderHandle;
                if (header != IntPtr.Zero)
                {
                    HDRIndicator.Native.AllowDarkModeForWindow(header, this.dark);
                    HDRIndicator.Native.SetWindowTheme(header, this.dark ? "DarkMode_ItemsView" : "ItemsView", null);
                    HDRIndicator.Native.SendMessage(header, WM_THEMECHANGED, IntPtr.Zero, IntPtr.Zero);
                }
            }

            Invalidate(true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SetDark(dark);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            SetHotItem(GetItemAt(e.X, e.Y));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            SetHotItem(null);
        }

        private void SetHotItem(ListViewItem item)
        {
            if (item == hotItem)
                return;
            var previous = hotItem;
            hotItem = item;
            if (previous != null && previous.ListView == this)
                Invalidate(previous.Bounds);
            if (item != null)
                Invalidate(item.Bounds);
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
        {
            var bounds = e.Bounds;
            using (var brush = new SolidBrush(HeaderBackColor))
                e.Graphics.FillRectangle(brush, bounds);
            using (var pen = new Pen(HeaderLineColor))
            {
                e.Graphics.DrawLine(pen, bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);
                e.Graphics.DrawLine(pen, bounds.Right - 1, bounds.Top + 4, bounds.Right - 1, bounds.Bottom - 5);
            }
            var textBounds = new Rectangle(bounds.Left + 6, bounds.Top, Math.Max(bounds.Width - 12, 0), bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, Font, textBounds, HeaderTextColor,
                AlignmentFlags(e.Header.TextAlign) | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void OnDrawItem(DrawListViewItemEventArgs e)
        {
            e.DrawDefault = false;
            var rowColor = RowBackColor(e.Item);
            using (var brush = new SolidBrush(rowColor))
                e.Graphics.FillRectangle(brush, e.Bounds);
            if (View != View.Details)
                DrawCell(e.Graphics, e.Item, e.Item.Text, e.Bounds, HorizontalAlignment.Left);
            if (e.Item.Focused && Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, e.Bounds, ForeColor, rowColor);
        }

        protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
        {
            e.DrawDefault = false;
            DrawCell(e.Graphics, e.Item, e.SubItem.Text, e.Bounds, e.Header.TextAlign);
        }

        private Color RowBackColor(ListViewItem item)
        {
            if (SystemInformation.HighContrast)
                return item.Selected && Focused ? SystemColors.Highlight : SystemColors.Window;
            if (item.Selected && Focused)
                return SelectedBackColor;
            if (item == hotItem || (item.Selected && !HideSelection))
                return HotBackColor;
            return BackColor;
        }

        private void DrawCell(Graphics graphics, ListViewItem item, string text, Rectangle bounds, HorizontalAlignment alignment)
        {
            var x = bounds.Left + 6;
            var textBounds = new Rectangle(x, bounds.Top, Math.Max(bounds.Right - x - 4, 0), bounds.Height);
            TextRenderer.DrawText(graphics, text, Font, textBounds,
                SystemInformation.HighContrast && item.Selected && Focused ? SystemColors.HighlightText : ForeColor,
                AlignmentFlags(alignment) | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static TextFormatFlags AlignmentFlags(HorizontalAlignment alignment)
        {
            switch (alignment)
            {
                case HorizontalAlignment.Center: return TextFormatFlags.HorizontalCenter;
                case HorizontalAlignment.Right: return TextFormatFlags.Right;
                default: return TextFormatFlags.Left;
            }
        }

    }
}

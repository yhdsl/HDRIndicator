using System;
using System.Drawing;
using System.Windows.Forms;

namespace HDRIndicator
{
    public partial class UpdateDialog : DarkModeForm
    {
        public UpdateDialog()
        {
            InitializeComponent();

            Text = strings.updateAvailable;
            openReleaseButton.Text = strings.openRelease;
            dismissButton.Text = strings.dismissButton;

            HandleCreated += (sender, e) =>
            {
                DarkModeChanged += UpdateDialog_DarkModeChanged;
                DarkModeProvider.RegisterForm(this);
            };
        }

        private void UpdateDialog_DarkModeChanged(object sender, EventArgs e)
        {
            var dark = DarkModeProvider.IsDark;

            Native.UseImmersiveDarkModeColors(Handle, dark);

            BackColor = dark ? Color.FromArgb(255, 32, 32, 32) : SystemColors.Window;
            ForeColor = dark ? Color.White : SystemColors.WindowText;
            infoLabel.ForeColor = dark ? Color.FromArgb(255, 196, 204, 238) : Color.FromArgb(255, 52, 77, 180);

            ControlScheduleSetDarkMode(dismissButton, dark);
            ControlScheduleSetDarkMode(openReleaseButton, dark);
        }
    }
}

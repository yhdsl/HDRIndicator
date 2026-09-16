namespace HDRIndicator
{
    partial class UpdateDialog
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.openReleaseButton = new System.Windows.Forms.Button();
            this.dismissButton = new System.Windows.Forms.Button();
            this.infoLabel = new System.Windows.Forms.Label();
            this.SuspendLayout();
            // 
            // openReleaseButton
            // 
            this.openReleaseButton.DialogResult = System.Windows.Forms.DialogResult.OK;
            this.openReleaseButton.FlatStyle = System.Windows.Forms.FlatStyle.System;
            this.openReleaseButton.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            this.openReleaseButton.Location = new System.Drawing.Point(164, 55);
            this.openReleaseButton.Name = "openReleaseButton";
            this.openReleaseButton.Size = new System.Drawing.Size(125, 27);
            this.openReleaseButton.TabIndex = 1;
            this.openReleaseButton.Text = "&Open release page";
            this.openReleaseButton.UseVisualStyleBackColor = true;
            // 
            // dismissButton
            // 
            this.dismissButton.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.dismissButton.FlatStyle = System.Windows.Forms.FlatStyle.System;
            this.dismissButton.Location = new System.Drawing.Point(295, 55);
            this.dismissButton.Name = "dismissButton";
            this.dismissButton.Size = new System.Drawing.Size(87, 27);
            this.dismissButton.TabIndex = 2;
            this.dismissButton.Text = "&Dismiss";
            this.dismissButton.UseVisualStyleBackColor = true;
            // 
            // infoLabel
            // 
            this.infoLabel.AutoSize = true;
            this.infoLabel.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            this.infoLabel.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(52)))), ((int)(((byte)(77)))), ((int)(((byte)(180)))));
            this.infoLabel.Location = new System.Drawing.Point(12, 18);
            this.infoLabel.Name = "infoLabel";
            this.infoLabel.Size = new System.Drawing.Size(27, 15);
            this.infoLabel.TabIndex = 5;
            this.infoLabel.Text = "null";
            // 
            // UpdateDialog
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.BackColor = System.Drawing.SystemColors.Window;
            this.CancelButton = this.dismissButton;
            this.ClientSize = new System.Drawing.Size(449, 91);
            this.Controls.Add(this.infoLabel);
            this.Controls.Add(this.dismissButton);
            this.Controls.Add(this.openReleaseButton);
            this.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "UpdateDialog";
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "HDRIndicator Update available!";
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion
        private System.Windows.Forms.Button openReleaseButton;
        private System.Windows.Forms.Button dismissButton;
        public System.Windows.Forms.Label infoLabel;
    }
}

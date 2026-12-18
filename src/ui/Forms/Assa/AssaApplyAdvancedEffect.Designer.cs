namespace Nikse.SubtitleEdit.Forms.Assa
{
    sealed partial class AssaApplyAdvancedEffect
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
            this.labelSearch = new System.Windows.Forms.Label();
            this.textBoxSearch = new System.Windows.Forms.TextBox();
            this.comboBoxCategory = new System.Windows.Forms.ComboBox();
            this.panelEffects = new System.Windows.Forms.FlowLayoutPanel();
            this.labelNoMatches = new System.Windows.Forms.Label();
            this.panelPreview = new System.Windows.Forms.Panel();
            this.labelPreviewNoVideo = new System.Windows.Forms.Label();
            this.comboBoxLines = new System.Windows.Forms.ComboBox();
            this.buttonPlayCurrent = new System.Windows.Forms.Button();
            this.groupBoxCustomize = new System.Windows.Forms.GroupBox();
            this.panelSettings = new System.Windows.Forms.Panel();
            this.labelEffectDescription = new System.Windows.Forms.Label();
            this.labelEffectName = new System.Windows.Forms.Label();
            this.groupBoxApplyTo = new System.Windows.Forms.GroupBox();
            this.labelSelectionInfo = new System.Windows.Forms.Label();
            this.radioButtonSelectedAndForward = new System.Windows.Forms.RadioButton();
            this.radioButtonSelectedLines = new System.Windows.Forms.RadioButton();
            this.radioButtonAllLines = new System.Windows.Forms.RadioButton();
            this.buttonOK = new System.Windows.Forms.Button();
            this.buttonCancel = new System.Windows.Forms.Button();
            this.panelPreview.SuspendLayout();
            this.groupBoxCustomize.SuspendLayout();
            this.groupBoxApplyTo.SuspendLayout();
            this.SuspendLayout();
            // 
            // labelSearch
            // 
            this.labelSearch.AutoSize = true;
            this.labelSearch.Location = new System.Drawing.Point(12, 12);
            this.labelSearch.Name = "labelSearch";
            this.labelSearch.Size = new System.Drawing.Size(100, 13);
            this.labelSearch.TabIndex = 0;
            this.labelSearch.Text = "Search effects...";
            // 
            // textBoxSearch
            // 
            this.textBoxSearch.Location = new System.Drawing.Point(12, 29);
            this.textBoxSearch.Name = "textBoxSearch";
            this.textBoxSearch.Size = new System.Drawing.Size(300, 20);
            this.textBoxSearch.TabIndex = 1;
            this.textBoxSearch.TextChanged += new System.EventHandler(this.textBoxSearch_TextChanged);
            // 
            // comboBoxCategory
            // 
            this.comboBoxCategory.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboBoxCategory.FormattingEnabled = true;
            this.comboBoxCategory.Location = new System.Drawing.Point(12, 58);
            this.comboBoxCategory.Name = "comboBoxCategory";
            this.comboBoxCategory.Size = new System.Drawing.Size(300, 21);
            this.comboBoxCategory.TabIndex = 2;
            this.comboBoxCategory.SelectedIndexChanged += new System.EventHandler(this.comboBoxCategory_SelectedIndexChanged);
            //
            // panelEffects
            //
            this.panelEffects.AutoScroll = true;
            this.panelEffects.BackColor = System.Drawing.SystemColors.Control;
            this.panelEffects.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.panelEffects.Location = new System.Drawing.Point(12, 88);
            this.panelEffects.Name = "panelEffects";
            this.panelEffects.Size = new System.Drawing.Size(300, 580);
            this.panelEffects.TabIndex = 3;
            //
            // labelNoMatches
            //
            this.labelNoMatches.BackColor = System.Drawing.SystemColors.Control;
            this.labelNoMatches.Location = new System.Drawing.Point(12, 360);
            this.labelNoMatches.Name = "labelNoMatches";
            this.labelNoMatches.Size = new System.Drawing.Size(300, 40);
            this.labelNoMatches.TabIndex = 11;
            this.labelNoMatches.Text = "No effects match the search";
            this.labelNoMatches.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.labelNoMatches.Visible = false;
            // 
            // panelPreview
            // 
            this.panelPreview.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(18)))), ((int)(((byte)(18)))), ((int)(((byte)(18)))));
            this.panelPreview.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.panelPreview.Controls.Add(this.labelPreviewNoVideo);
            this.panelPreview.Location = new System.Drawing.Point(324, 12);
            this.panelPreview.Name = "panelPreview";
            this.panelPreview.Size = new System.Drawing.Size(704, 300);
            this.panelPreview.TabIndex = 4;
            // 
            // labelPreviewNoVideo
            // 
            this.labelPreviewNoVideo.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(32)))), ((int)(((byte)(32)))), ((int)(((byte)(32)))));
            this.labelPreviewNoVideo.Dock = System.Windows.Forms.DockStyle.Fill;
            this.labelPreviewNoVideo.ForeColor = System.Drawing.Color.White;
            this.labelPreviewNoVideo.Location = new System.Drawing.Point(0, 0);
            this.labelPreviewNoVideo.Name = "labelPreviewNoVideo";
            this.labelPreviewNoVideo.Size = new System.Drawing.Size(702, 298);
            this.labelPreviewNoVideo.TabIndex = 0;
            this.labelPreviewNoVideo.Text = "Sample preview - open a video to see the real rendering";
            this.labelPreviewNoVideo.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            // 
            // comboBoxLines
            // 
            this.comboBoxLines.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboBoxLines.FormattingEnabled = true;
            this.comboBoxLines.Location = new System.Drawing.Point(324, 322);
            this.comboBoxLines.Name = "comboBoxLines";
            this.comboBoxLines.Size = new System.Drawing.Size(592, 21);
            this.comboBoxLines.TabIndex = 5;
            this.comboBoxLines.SelectedIndexChanged += new System.EventHandler(this.comboBoxLines_SelectedIndexChanged);
            // 
            // buttonPlayCurrent
            // 
            this.buttonPlayCurrent.Location = new System.Drawing.Point(924, 320);
            this.buttonPlayCurrent.Name = "buttonPlayCurrent";
            this.buttonPlayCurrent.Size = new System.Drawing.Size(104, 23);
            this.buttonPlayCurrent.TabIndex = 6;
            this.buttonPlayCurrent.Text = "Play current";
            this.buttonPlayCurrent.UseVisualStyleBackColor = true;
            this.buttonPlayCurrent.Click += new System.EventHandler(this.buttonPlayCurrent_Click);
            // 
            // groupBoxCustomize
            // 
            this.groupBoxCustomize.Controls.Add(this.panelSettings);
            this.groupBoxCustomize.Controls.Add(this.labelEffectDescription);
            this.groupBoxCustomize.Controls.Add(this.labelEffectName);
            this.groupBoxCustomize.Location = new System.Drawing.Point(324, 352);
            this.groupBoxCustomize.Name = "groupBoxCustomize";
            this.groupBoxCustomize.Size = new System.Drawing.Size(704, 210);
            this.groupBoxCustomize.TabIndex = 7;
            this.groupBoxCustomize.TabStop = false;
            this.groupBoxCustomize.Text = "Customize";
            // 
            // panelSettings
            // 
            this.panelSettings.AutoScroll = true;
            this.panelSettings.Location = new System.Drawing.Point(12, 92);
            this.panelSettings.Name = "panelSettings";
            this.panelSettings.Size = new System.Drawing.Size(682, 108);
            this.panelSettings.TabIndex = 2;
            // 
            // labelEffectDescription
            // 
            this.labelEffectDescription.Location = new System.Drawing.Point(12, 43);
            this.labelEffectDescription.Name = "labelEffectDescription";
            this.labelEffectDescription.Size = new System.Drawing.Size(680, 47);
            this.labelEffectDescription.TabIndex = 1;
            this.labelEffectDescription.Text = "Effect description";
            // 
            // labelEffectName
            // 
            this.labelEffectName.AutoEllipsis = true;
            this.labelEffectName.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold);
            this.labelEffectName.Location = new System.Drawing.Point(12, 19);
            this.labelEffectName.Name = "labelEffectName";
            this.labelEffectName.Size = new System.Drawing.Size(680, 20);
            this.labelEffectName.TabIndex = 0;
            this.labelEffectName.Text = "Effect name";
            // 
            // groupBoxApplyTo
            // 
            this.groupBoxApplyTo.Controls.Add(this.labelSelectionInfo);
            this.groupBoxApplyTo.Controls.Add(this.radioButtonSelectedAndForward);
            this.groupBoxApplyTo.Controls.Add(this.radioButtonSelectedLines);
            this.groupBoxApplyTo.Controls.Add(this.radioButtonAllLines);
            this.groupBoxApplyTo.Location = new System.Drawing.Point(324, 572);
            this.groupBoxApplyTo.Name = "groupBoxApplyTo";
            this.groupBoxApplyTo.Size = new System.Drawing.Size(704, 94);
            this.groupBoxApplyTo.TabIndex = 8;
            this.groupBoxApplyTo.TabStop = false;
            this.groupBoxApplyTo.Text = "Apply to";
            // 
            // labelSelectionInfo
            // 
            this.labelSelectionInfo.AutoEllipsis = true;
            this.labelSelectionInfo.Location = new System.Drawing.Point(12, 51);
            this.labelSelectionInfo.Name = "labelSelectionInfo";
            this.labelSelectionInfo.Size = new System.Drawing.Size(680, 30);
            this.labelSelectionInfo.TabIndex = 3;
            this.labelSelectionInfo.Text = "Selected lines: 1";
            // 
            // radioButtonSelectedAndForward
            // 
            this.radioButtonSelectedAndForward.AutoSize = true;
            this.radioButtonSelectedAndForward.Location = new System.Drawing.Point(260, 24);
            this.radioButtonSelectedAndForward.Name = "radioButtonSelectedAndForward";
            this.radioButtonSelectedAndForward.Size = new System.Drawing.Size(150, 17);
            this.radioButtonSelectedAndForward.TabIndex = 2;
            this.radioButtonSelectedAndForward.Text = "Selected lines and forward";
            this.radioButtonSelectedAndForward.UseVisualStyleBackColor = true;
            this.radioButtonSelectedAndForward.CheckedChanged += new System.EventHandler(this.ApplyToChanged);
            // 
            // radioButtonSelectedLines
            // 
            this.radioButtonSelectedLines.AutoSize = true;
            this.radioButtonSelectedLines.Location = new System.Drawing.Point(120, 24);
            this.radioButtonSelectedLines.Name = "radioButtonSelectedLines";
            this.radioButtonSelectedLines.Size = new System.Drawing.Size(100, 17);
            this.radioButtonSelectedLines.TabIndex = 1;
            this.radioButtonSelectedLines.Text = "Selected lines";
            this.radioButtonSelectedLines.UseVisualStyleBackColor = true;
            this.radioButtonSelectedLines.CheckedChanged += new System.EventHandler(this.ApplyToChanged);
            // 
            // radioButtonAllLines
            // 
            this.radioButtonAllLines.AutoSize = true;
            this.radioButtonAllLines.Checked = true;
            this.radioButtonAllLines.Location = new System.Drawing.Point(12, 24);
            this.radioButtonAllLines.Name = "radioButtonAllLines";
            this.radioButtonAllLines.Size = new System.Drawing.Size(70, 17);
            this.radioButtonAllLines.TabIndex = 0;
            this.radioButtonAllLines.TabStop = true;
            this.radioButtonAllLines.Text = "All lines";
            this.radioButtonAllLines.UseVisualStyleBackColor = true;
            this.radioButtonAllLines.CheckedChanged += new System.EventHandler(this.ApplyToChanged);
            // 
            // buttonOK
            // 
            this.buttonOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonOK.Location = new System.Drawing.Point(870, 682);
            this.buttonOK.Name = "buttonOK";
            this.buttonOK.Size = new System.Drawing.Size(75, 23);
            this.buttonOK.TabIndex = 9;
            this.buttonOK.Text = "&OK";
            this.buttonOK.UseVisualStyleBackColor = true;
            this.buttonOK.Click += new System.EventHandler(this.buttonOK_Click);
            // 
            // buttonCancel
            // 
            this.buttonCancel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.buttonCancel.Location = new System.Drawing.Point(953, 682);
            this.buttonCancel.Name = "buttonCancel";
            this.buttonCancel.Size = new System.Drawing.Size(75, 23);
            this.buttonCancel.TabIndex = 10;
            this.buttonCancel.Text = "C&ancel";
            this.buttonCancel.UseVisualStyleBackColor = true;
            // 
            // AssaApplyAdvancedEffect
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.CancelButton = this.buttonCancel;
            this.ClientSize = new System.Drawing.Size(1040, 720);
            this.Controls.Add(this.buttonCancel);
            this.Controls.Add(this.buttonOK);
            this.Controls.Add(this.groupBoxApplyTo);
            this.Controls.Add(this.groupBoxCustomize);
            this.Controls.Add(this.buttonPlayCurrent);
            this.Controls.Add(this.comboBoxLines);
            this.Controls.Add(this.panelPreview);
            this.Controls.Add(this.panelEffects);
            this.Controls.Add(this.labelNoMatches);
            this.Controls.Add(this.comboBoxCategory);
            this.Controls.Add(this.textBoxSearch);
            this.Controls.Add(this.labelSearch);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.KeyPreview = true;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "AssaApplyAdvancedEffect";
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Apply advanced effect";
            this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.AssaApplyAdvancedEffect_FormClosing);
            this.Shown += new System.EventHandler(this.AssaApplyAdvancedEffect_Shown);
            this.KeyDown += new System.Windows.Forms.KeyEventHandler(this.AssaApplyAdvancedEffect_KeyDown);
            this.panelPreview.ResumeLayout(false);
            this.groupBoxCustomize.ResumeLayout(false);
            this.groupBoxApplyTo.ResumeLayout(false);
            this.groupBoxApplyTo.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        #endregion

        private System.Windows.Forms.Label labelSearch;
        private System.Windows.Forms.TextBox textBoxSearch;
        private System.Windows.Forms.ComboBox comboBoxCategory;
        private System.Windows.Forms.FlowLayoutPanel panelEffects;
        private System.Windows.Forms.Label labelNoMatches;
        private System.Windows.Forms.Panel panelPreview;
        private System.Windows.Forms.Label labelPreviewNoVideo;
        private System.Windows.Forms.ComboBox comboBoxLines;
        private System.Windows.Forms.Button buttonPlayCurrent;
        private System.Windows.Forms.GroupBox groupBoxCustomize;
        private System.Windows.Forms.Panel panelSettings;
        private System.Windows.Forms.Label labelEffectDescription;
        private System.Windows.Forms.Label labelEffectName;
        private System.Windows.Forms.GroupBox groupBoxApplyTo;
        private System.Windows.Forms.Label labelSelectionInfo;
        private System.Windows.Forms.RadioButton radioButtonSelectedAndForward;
        private System.Windows.Forms.RadioButton radioButtonSelectedLines;
        private System.Windows.Forms.RadioButton radioButtonAllLines;
        private System.Windows.Forms.Button buttonOK;
        private System.Windows.Forms.Button buttonCancel;
    }
}

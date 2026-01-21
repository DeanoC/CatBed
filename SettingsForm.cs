using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed class SettingsForm : Form
{
    private readonly Config _config;
    private readonly TextBox _keyboardPrefixes;
    private readonly TextBox _mousePrefixes;
    private readonly CheckBox _requireBoth;
    private readonly CheckBox _disableParent;
    private readonly CheckBox _diagnostics;
    private readonly CheckBox _autoStart;
    private readonly RadioButton _modeConfigMgr;
    private readonly RadioButton _modeHidHide;
    private readonly RadioButton _modeInterception;

    public SettingsForm(Config config)
    {
        _config = config;
        Text = "CatBed Settings";
        Icon = IconHelper.LoadAppIcon();
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        Width = 680;
        Height = 620;
        MinimumSize = new System.Drawing.Size(640, 560);
        AutoScaleMode = AutoScaleMode.Font;

        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4,
            Padding = new Padding(12),
            AutoSize = true,
            AutoScroll = true
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _requireBoth = new CheckBox { Text = "Require BT keyboard and mouse", Checked = _config.RequireBluetoothKeyboardAndMouse, AutoSize = true };
        _disableParent = new CheckBox { Text = "Disable parent devices", Checked = _config.DisableParentDevices, AutoSize = true };
        _diagnostics = new CheckBox { Text = "Diagnostics logging", Checked = _config.EnableDiagnostics, AutoSize = true };
        _autoStart = new CheckBox { Text = "Start with Windows", Checked = _config.AutoStart, AutoSize = true };

        _modeConfigMgr = new RadioButton { Text = "ConfigMgr disable", Checked = !_config.UseHidHideForKeyboard && !_config.UseInterceptionForKeyboard, AutoSize = true };
        _modeHidHide = new RadioButton { Text = "HidHide block", Checked = _config.UseHidHideForKeyboard && !_config.UseInterceptionForKeyboard, AutoSize = true };
        _modeInterception = new RadioButton { Text = "Interception block", Checked = _config.UseInterceptionForKeyboard, AutoSize = true };

        var controlMargin = new Padding(0, 0, 0, 6);
        _requireBoth.Margin = controlMargin;
        _disableParent.Margin = controlMargin;
        _diagnostics.Margin = controlMargin;
        _autoStart.Margin = controlMargin;
        _modeConfigMgr.Margin = controlMargin;
        _modeHidHide.Margin = controlMargin;
        _modeInterception.Margin = controlMargin;

        _keyboardPrefixes = new TextBox
        {
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            Text = string.Join(Environment.NewLine, _config.InternalKeyboardIdPrefixes)
        };
        _keyboardPrefixes.MinimumSize = new System.Drawing.Size(0, 120);

        _mousePrefixes = new TextBox
        {
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            Text = string.Join(Environment.NewLine, _config.InternalMouseIdPrefixes)
        };
        _mousePrefixes.MinimumSize = new System.Drawing.Size(0, 120);

        panel.Controls.Add(new Label { Text = "Keyboard IDs", AutoSize = true }, 0, 0);
        panel.Controls.Add(_keyboardPrefixes, 1, 0);

        panel.Controls.Add(new Label { Text = "Mouse IDs", AutoSize = true }, 0, 1);
        panel.Controls.Add(_mousePrefixes, 1, 1);

        panel.Controls.Add(new Label { Text = "Keyboard mode", AutoSize = true }, 0, 2);
        var modePanel = new TableLayoutPanel
        {
            ColumnCount = 1,
            RowCount = 3,
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        modePanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        modePanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        modePanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        modePanel.Controls.Add(_modeConfigMgr, 0, 0);
        modePanel.Controls.Add(_modeHidHide, 0, 1);
        modePanel.Controls.Add(_modeInterception, 0, 2);
        panel.Controls.Add(modePanel, 1, 2);

        panel.Controls.Add(new Label { Text = "Behavior", AutoSize = true }, 0, 3);
        var behaviorPanel = new TableLayoutPanel
        {
            ColumnCount = 1,
            RowCount = 4,
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        behaviorPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        behaviorPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        behaviorPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        behaviorPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        behaviorPanel.Controls.Add(_requireBoth, 0, 0);
        behaviorPanel.Controls.Add(_disableParent, 0, 1);
        behaviorPanel.Controls.Add(_diagnostics, 0, 2);
        behaviorPanel.Controls.Add(_autoStart, 0, 3);
        panel.Controls.Add(behaviorPanel, 1, 3);

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Bottom,
            Padding = new Padding(12),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        var saveButton = new Button { Text = "Save", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new System.Drawing.Size(90, 0) };
        var cancelButton = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new System.Drawing.Size(90, 0) };
        saveButton.Click += (_, _) => SaveAndClose();
        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(cancelButton);

        Controls.Add(panel);
        Controls.Add(buttons);
    }

    private void SaveAndClose()
    {
        _config.InternalKeyboardIdPrefixes = SplitLines(_keyboardPrefixes.Text);
        _config.InternalMouseIdPrefixes = SplitLines(_mousePrefixes.Text);
        _config.RequireBluetoothKeyboardAndMouse = _requireBoth.Checked;
        _config.DisableParentDevices = _disableParent.Checked;
        _config.EnableDiagnostics = _diagnostics.Checked;
        _config.AutoStart = _autoStart.Checked;

        _config.UseInterceptionForKeyboard = _modeInterception.Checked;
        _config.UseHidHideForKeyboard = _modeHidHide.Checked;

        Config.Save(_config);

        var exePath = Application.ExecutablePath;
        StartupManager.Apply(exePath, _config.AutoStart);
        Logger.DiagnosticsEnabled = _config.EnableDiagnostics;

        DialogResult = DialogResult.OK;
        Close();
    }

    private static System.Collections.Generic.List<string> SplitLines(string text)
    {
        return text
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .ToList();
    }
}

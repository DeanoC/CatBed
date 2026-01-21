using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

internal sealed class TrayAppContext : ApplicationContext
{
    private readonly NotifyIcon _trayIcon;
    private readonly DeviceWatcher _watcher;
    private readonly System.Windows.Forms.Timer _timer;
    private Config _config;
    private bool _lastDesiredDisabled;
    private ToolStripMenuItem? _modeConfigMgrItem;
    private ToolStripMenuItem? _modeHidHideItem;
    private ToolStripMenuItem? _modeInterceptionItem;
    private ToolStripMenuItem? _diagnosticsItem;
    private ToolStripMenuItem? _pauseItem;
    private ToolStripMenuItem? _autoStartItem;
    private bool _paused;

    public TrayAppContext()
    {
        _config = Config.LoadOrCreate();
        Logger.DiagnosticsEnabled = _config.EnableDiagnostics;
        StartupManager.Apply(Application.ExecutablePath, _config.AutoStart);

        _trayIcon = new NotifyIcon
        {
            Icon = IconHelper.LoadAppIcon(),
            Text = "CatBed: starting",
            Visible = true,
            ContextMenuStrip = BuildMenu()
        };

        _watcher = new DeviceWatcher();
        _watcher.DevicesChanged += (_, _) => UpdateState();

        _timer = new System.Windows.Forms.Timer { Interval = 10_000 };
        _timer.Tick += (_, _) => UpdateState();
        _timer.Start();

        UpdateState();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            RestoreNormalState();
            _timer.Stop();
            _timer.Dispose();
            _watcher.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }

        base.Dispose(disposing);
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();

        var statusItem = new ToolStripMenuItem("Status: Loading...");
        statusItem.Enabled = false;
        menu.Items.Add(statusItem);

        menu.Items.Add(new ToolStripSeparator());

        var modeMenu = new ToolStripMenuItem("Keyboard Mode");
        _modeConfigMgrItem = new ToolStripMenuItem("ConfigMgr Disable") { CheckOnClick = true };
        _modeHidHideItem = new ToolStripMenuItem("HidHide Block") { CheckOnClick = true };
        _modeInterceptionItem = new ToolStripMenuItem("Interception Block") { CheckOnClick = true };

        _modeConfigMgrItem.Click += (_, _) => SetKeyboardMode(KeyboardMode.ConfigMgr);
        _modeHidHideItem.Click += (_, _) => SetKeyboardMode(KeyboardMode.HidHide);
        _modeInterceptionItem.Click += (_, _) => SetKeyboardMode(KeyboardMode.Interception);

        modeMenu.DropDownItems.AddRange(new ToolStripItem[]
        {
            _modeConfigMgrItem,
            _modeHidHideItem,
            _modeInterceptionItem
        });
        menu.Items.Add(modeMenu);

        _diagnosticsItem = new ToolStripMenuItem("Diagnostics Logging") { CheckOnClick = true };
        _diagnosticsItem.Click += (_, _) => ToggleDiagnostics();
        menu.Items.Add(_diagnosticsItem);

        _autoStartItem = new ToolStripMenuItem("Start With Windows") { CheckOnClick = true };
        _autoStartItem.Click += (_, _) => ToggleAutoStart();
        menu.Items.Add(_autoStartItem);

        menu.Items.Add(new ToolStripMenuItem("Open Config Folder", null, (_, _) => OpenConfigFolder()));
        menu.Items.Add(new ToolStripMenuItem("Settings", null, (_, _) => OpenSettings()));
        menu.Items.Add(new ToolStripMenuItem("About", null, (_, _) => OpenAbout()));
        menu.Items.Add(new ToolStripMenuItem("Reload Config", null, (_, _) => ReloadConfig()));
        menu.Items.Add(new ToolStripMenuItem("Dump Devices To Log", null, (_, _) => DumpDevices()));

        menu.Items.Add(new ToolStripSeparator());
        _pauseItem = new ToolStripMenuItem("Pause Blocking") { CheckOnClick = true };
        _pauseItem.Click += (_, _) => TogglePause();
        menu.Items.Add(_pauseItem);

        menu.Items.Add(new ToolStripMenuItem("Exit", null, (_, _) => ExitThread()));

        UpdateMenuState();
        return menu;
    }

    private void UpdateState()
    {
        try
        {
            var hasBluetoothKeyboard = DeviceManager.HasBluetoothKeyboard();
            var hasBluetoothMouse = DeviceManager.HasBluetoothMouse();

            var shouldDisable = _config.RequireBluetoothKeyboardAndMouse
                ? hasBluetoothKeyboard && hasBluetoothMouse
                : hasBluetoothKeyboard || hasBluetoothMouse;

            if (_paused)
            {
                shouldDisable = false;
            }

            Logger.LogDiagnostic($"State: BT keyboard={hasBluetoothKeyboard}, BT mouse={hasBluetoothMouse}, disable={shouldDisable}");

            if (shouldDisable != _lastDesiredDisabled)
            {
                if (shouldDisable)
                {
                    DeviceManager.SetInternalDevicesEnabled(_config, enabled: false);
                }
                else
                {
                    DeviceManager.SetInternalDevicesEnabled(_config, enabled: true);
                }

                _lastDesiredDisabled = shouldDisable;
            }

            UpdateTrayText(hasBluetoothKeyboard, hasBluetoothMouse, _lastDesiredDisabled);
        }
        catch (Exception ex)
        {
            Logger.Log($"Update failed: {ex}");
            _trayIcon.Text = "CatBed: error (see log)";
        }
    }

    private void UpdateTrayText(bool hasBluetoothKeyboard, bool hasBluetoothMouse, bool internalDisabled)
    {
        var status = internalDisabled ? "internal off" : "internal on";
        var btStatus = $"{(hasBluetoothKeyboard ? "BT KB" : "no BT KB")}, {(hasBluetoothMouse ? "BT mouse" : "no BT mouse")}";

        _trayIcon.Text = Truncate($"{status} | {btStatus}");

        if (_trayIcon.ContextMenuStrip?.Items.Count > 0 &&
            _trayIcon.ContextMenuStrip.Items[0] is ToolStripMenuItem statusItem)
        {
            statusItem.Text = $"Status: {status} ({btStatus})";
        }
    }

    private void OpenConfigFolder()
    {
        var folder = Path.GetDirectoryName(Config.ConfigPath);
        if (folder == null)
        {
            return;
        }

        Process.Start(new ProcessStartInfo("explorer.exe", folder) { UseShellExecute = true });
    }

    private void ReloadConfig()
    {
        _config = Config.LoadOrCreate();
        Logger.DiagnosticsEnabled = _config.EnableDiagnostics;
        StartupManager.Apply(Application.ExecutablePath, _config.AutoStart);
        UpdateMenuState();
        UpdateState();
    }

    private void DumpDevices()
    {
        try
        {
            DeviceManager.LogAllDevices(_config);
            _trayIcon.ShowBalloonTip(2000, "CatBed", "Device list written to log.", ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            Logger.Log($"Dump devices failed: {ex}");
            _trayIcon.ShowBalloonTip(2000, "CatBed", "Device dump failed (see log).", ToolTipIcon.Error);
        }
    }

    private static string Truncate(string text)
    {
        const int maxLength = 63;
        return text.Length <= maxLength ? text : text[..maxLength];
    }

    private void SetKeyboardMode(KeyboardMode mode)
    {
        _config.UseInterceptionForKeyboard = mode == KeyboardMode.Interception;
        _config.UseHidHideForKeyboard = mode == KeyboardMode.HidHide;
        Config.Save(_config);
        UpdateMenuState();
        UpdateState();
    }

    private void ToggleDiagnostics()
    {
        _config.EnableDiagnostics = !_config.EnableDiagnostics;
        Logger.DiagnosticsEnabled = _config.EnableDiagnostics;
        Config.Save(_config);
        UpdateMenuState();
    }

    private void UpdateMenuState()
    {
        if (_modeConfigMgrItem != null)
        {
            _modeConfigMgrItem.Checked = !_config.UseInterceptionForKeyboard && !_config.UseHidHideForKeyboard;
        }

        if (_modeHidHideItem != null)
        {
            _modeHidHideItem.Checked = _config.UseHidHideForKeyboard && !_config.UseInterceptionForKeyboard;
        }

        if (_modeInterceptionItem != null)
        {
            _modeInterceptionItem.Checked = _config.UseInterceptionForKeyboard;
        }

        if (_diagnosticsItem != null)
        {
            _diagnosticsItem.Checked = _config.EnableDiagnostics;
        }

        if (_autoStartItem != null)
        {
            _autoStartItem.Checked = _config.AutoStart;
        }

        if (_pauseItem != null)
        {
            _pauseItem.Checked = _paused;
            _pauseItem.Text = _paused ? "Resume Blocking" : "Pause Blocking";
        }
    }

    private enum KeyboardMode
    {
        ConfigMgr,
        HidHide,
        Interception
    }

    private void ToggleAutoStart()
    {
        _config.AutoStart = !_config.AutoStart;
        StartupManager.Apply(Application.ExecutablePath, _config.AutoStart);
        Config.Save(_config);
        UpdateMenuState();
    }

    private void OpenSettings()
    {
        using var form = new SettingsForm(_config);
        if (form.ShowDialog() == DialogResult.OK)
        {
            ReloadConfig();
        }
    }

    private void OpenAbout()
    {
        using var form = new AboutForm();
        form.ShowDialog();
    }

    private void TogglePause()
    {
        _paused = !_paused;
        UpdateMenuState();
        if (_paused)
        {
            RestoreNormalState();
        }
        else
        {
            UpdateState();
        }
    }

    private void RestoreNormalState()
    {
        try
        {
            DeviceManager.SetInternalDevicesEnabled(_config, enabled: true);
            _lastDesiredDisabled = false;
        }
        catch (Exception ex)
        {
            Logger.Log($"Restore normal state failed: {ex}");
        }
    }
}

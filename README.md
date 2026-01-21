# CatBed

Tray app for Windows 11 that disables the built-in laptop keyboard and touchpad when a Bluetooth keyboard and mouse are connected.

## Build

```
dotnet restore
dotnet build -c Release
```

## Run

Run the generated `CatBed.exe` as administrator (the manifest will prompt for elevation).

## Settings

Use the tray menu -> "Settings" to edit device IDs, keyboard mode, and startup/diagnostics toggles.
Use the tray menu -> "About" to view the app info and image.

## Configure

Config file is created at:
`%AppData%\CatBed\config.json`

Edit `InternalKeyboardIdPrefixes` and `InternalMouseIdPrefixes` to match your laptop devices.
If your IDs contain backslashes (like `HID\...`), remember JSON needs them escaped as `\\`.

Tips:
- Use Device Manager > View > Devices by connection to find the built-in keyboard/touchpad hardware IDs.
- Built-in keyboard is often `ACPI\PNP0303`.
- Built-in touchpad is often `ACPI\PNP0F13` or a vendor HID path.
- If a HID device doesn't fully disable, set `DisableParentDevices` to `true` (default) to disable its parent controller too.
- Use the tray menu to switch keyboard blocking modes (ConfigMgr, HidHide, or Interception).
- Use the tray menu to toggle diagnostic logging.
- Use "Pause Blocking" in the tray menu to temporarily restore normal input without exiting the app.
- Use "Start With Windows" in the tray menu to toggle auto-start.

## HidHide (recommended for stubborn internal keyboards)

Some internal keyboards can't be disabled by Windows. CatBed can optionally use HidHide to *block* them instead.

1) Install HidHide from https://github.com/nefarius/HidHide/releases
2) Set `UseHidHideForKeyboard` to `true` in `config.json`
3) Keep your internal keyboard prefixes in `InternalKeyboardIdPrefixes`

CatBed will add/remove those device instance IDs from HidHide's blocked list and toggle HidHide active when needed.

## Interception (for PS/2/internal keyboards that bypass HidHide)

Some internal keyboards are exposed as PS/2 devices and can't be disabled or hidden via HID APIs.
CatBed can use the Interception filter driver to block keystrokes from specific hardware IDs.

1) Download Interception from https://github.com/oblitum/Interception/releases
2) Run `install-interception.exe /install` as administrator, then reboot
3) Copy `interception.dll` (x64) next to `CatBed.exe`
4) Set `UseInterceptionForKeyboard` to `true` in `config.json`

Interception will block keystrokes whose hardware ID starts with one of your `InternalKeyboardIdPrefixes`.

## Packaging / Install

Build first, then run:

```
tools\\Install.ps1 -Source .\\bin\\Release\\net8.0-windows -AutoStart
```

Uninstall:

```
tools\\Uninstall.ps1
```

Create a zip:

```
tools\\MakeZip.ps1
```

## Custom Icon / About Image

Place a PNG at `Assets\\catbed.png` (copied next to the exe) to show it in the About dialog and use it for the tray/icon.
Generate a baked-in exe icon with:

```
tools\\MakeIco.ps1
```

## Notes

If you use a wired USB keyboard/mouse and want the same behavior, set `RequireBluetoothKeyboardAndMouse` to `false` and adjust the detection logic in `DeviceManager.cs` to include USB devices.

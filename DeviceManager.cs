using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using Nefarius.Drivers.HidHide;
using Nefarius.Drivers.HidHide.Exceptions;

internal static class DeviceManager
{
    private static bool _loggedKeyboardModeHidHide;
    private static bool _loggedKeyboardModeCm;
    private static bool _loggedKeyboardModeInterception;
    private static readonly HashSet<string> LastDisabledKeyboard = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> LastDisabledMouse = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> ParentCacheKeyboard = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> ParentCacheMouse = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> LastParentKeyboard = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> LastParentMouse = new(StringComparer.OrdinalIgnoreCase);
    public static bool HasBluetoothKeyboard() => QueryDevices("Keyboard").Any(d => d.IsBluetooth);

    public static bool HasBluetoothMouse() => QueryDevices("Mouse").Any(d => d.IsBluetooth);

    public static void SetInternalDevicesEnabled(Config config, bool enabled)
    {
        var keyboardTargets = FindTargets(config.InternalKeyboardIdPrefixes, "Keyboard").ToList();
        var mouseTargets = FindTargets(config.InternalMouseIdPrefixes, "Mouse").ToList();

        if (config.UseInterceptionForKeyboard)
        {
            if (!_loggedKeyboardModeInterception)
            {
                Logger.LogDiagnostic("Keyboard mode: Interception (filter driver).");
                _loggedKeyboardModeInterception = true;
            }

            InterceptionKeyboardBlocker.SetBlockedPrefixes(
                config.InternalKeyboardIdPrefixes.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                block: !enabled);
        }
        else
        {
            InterceptionKeyboardBlocker.SetBlockedPrefixes(Array.Empty<string>(), block: false);
        }

        if (!config.UseInterceptionForKeyboard && config.UseHidHideForKeyboard)
        {
            if (!_loggedKeyboardModeHidHide)
            {
                Logger.LogDiagnostic("Keyboard mode: HidHide (blocking instance IDs).");
                _loggedKeyboardModeHidHide = true;
            }

            TrySetHidHideKeyboardBlocked(keyboardTargets, block: !enabled);
        }
        else if (!config.UseInterceptionForKeyboard)
        {
            if (!_loggedKeyboardModeCm)
            {
                Logger.LogDiagnostic("Keyboard mode: CM disable (ConfigMgr).");
                _loggedKeyboardModeCm = true;
            }

            var keyboardIds = enabled
                ? keyboardTargets.Concat(LastDisabledKeyboard).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                : keyboardTargets;

            foreach (var deviceId in keyboardIds)
            {
                var result = SetDeviceEnabledWithParentCached(
                    deviceId,
                    enabled,
                    config.DisableParentDevices,
                    ParentCacheKeyboard,
                    LastParentKeyboard);
                Logger.Log($"{(enabled ? "Enable" : "Disable")} {deviceId}: {result}");
            }

            if (enabled)
            {
                LastDisabledKeyboard.Clear();
                LastParentKeyboard.Clear();
            }
            else
            {
                foreach (var id in keyboardTargets)
                {
                    LastDisabledKeyboard.Add(id);
                }
            }
        }

        var mouseIds = enabled
            ? mouseTargets.Concat(LastDisabledMouse).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : mouseTargets;

        if (enabled && config.DisableParentDevices)
        {
            foreach (var parentId in LastParentMouse)
            {
                var parentResult = SetDeviceEnabled(parentId, enabled: true);
                Logger.Log($"Enable parent {parentId}: {parentResult}");
            }
        }

        foreach (var deviceId in mouseIds)
        {
            var result = SetDeviceEnabledWithParentCached(
                deviceId,
                enabled,
                config.DisableParentDevices,
                ParentCacheMouse,
                LastParentMouse);
            Logger.Log($"{(enabled ? "Enable" : "Disable")} {deviceId}: {result}");
        }

        if (enabled)
        {
            LastDisabledMouse.Clear();
            LastParentMouse.Clear();
        }
        else
        {
            foreach (var id in mouseTargets)
            {
                LastDisabledMouse.Add(id);
            }
        }
    }

    public static void LogAllDevices(Config config)
    {
        var keyboards = QueryDevices("Keyboard").ToList();
        var mice = QueryDevices("Mouse").ToList();

        Logger.Log("=== CatBed Device Dump ===");
        foreach (var device in keyboards.Concat(mice))
        {
            var isKeyboard = string.Equals(device.Class, "Keyboard", StringComparison.OrdinalIgnoreCase);
            var prefixes = isKeyboard ? config.InternalKeyboardIdPrefixes : config.InternalMouseIdPrefixes;
            var matches = prefixes.Any(prefix => device.PnpDeviceId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

            Logger.Log($"{device.Class} | {(device.IsBluetooth ? "BT" : "Non-BT")} | {(matches ? "MATCH" : "NO-MATCH")} | {device.PnpDeviceId} | {device.Name}");
        }
    }

    private static void TrySetHidHideKeyboardBlocked(IEnumerable<string> keyboardInstanceIds, bool block)
    {
        var targets = keyboardInstanceIds.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (targets.Count == 0)
        {
            Logger.Log("HidHide: no keyboard targets to update.");
            return;
        }

        try
        {
            var hidhide = new HidHideControlService();
            if (!hidhide.IsInstalled || !hidhide.IsOperational)
            {
                Logger.Log("HidHide: driver not installed or not operational.");
                return;
            }

            var blocked = new HashSet<string>(hidhide.BlockedInstanceIds, StringComparer.OrdinalIgnoreCase);

            if (block)
            {
                foreach (var id in targets)
                {
                    if (blocked.Add(id))
                    {
                        hidhide.AddBlockedInstanceId(id);
                        Logger.Log($"HidHide: blocked {id}");
                    }
                }

                if (!hidhide.IsActive)
                {
                    hidhide.IsActive = true;
                    Logger.Log("HidHide: activated.");
                }
            }
            else
            {
                foreach (var id in targets)
                {
                    if (blocked.Contains(id))
                    {
                        hidhide.RemoveBlockedInstanceId(id);
                        Logger.Log($"HidHide: unblocked {id}");
                    }
                }

                if (hidhide.BlockedInstanceIds.Count == 0 && hidhide.IsActive)
                {
                    hidhide.IsActive = false;
                    Logger.Log("HidHide: deactivated (no blocked devices).");
                }
            }
        }
        catch (HidHideException ex)
        {
            Logger.Log($"HidHide error: {ex}");
        }
        catch (Exception ex)
        {
            Logger.Log($"HidHide unexpected error: {ex}");
        }
    }

    private static IEnumerable<string> FindTargets(IReadOnlyList<string> prefixes, string pnpClass)
    {
        if (prefixes.Count == 0)
        {
            return Array.Empty<string>();
        }

        return QueryDevices(pnpClass)
            .Where(d => prefixes.Any(prefix => d.PnpDeviceId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .Select(d => d.PnpDeviceId)
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static IEnumerable<DeviceInfo> QueryDevices(string pnpClass)
    {
        using var searcher = new ManagementObjectSearcher(
            $"SELECT Name, PNPDeviceID, PNPClass FROM Win32_PnPEntity WHERE PNPClass = '{pnpClass}'");

        foreach (ManagementObject device in searcher.Get())
        {
            var pnpDeviceId = device["PNPDeviceID"] as string;
            var name = device["Name"] as string;
            var klass = device["PNPClass"] as string;

            if (string.IsNullOrWhiteSpace(pnpDeviceId) || string.IsNullOrWhiteSpace(klass))
            {
                continue;
            }

            yield return new DeviceInfo(
                pnpDeviceId,
                name ?? pnpDeviceId,
                klass,
                IsBluetoothDevice(pnpDeviceId));
        }
    }

    private static bool IsBluetoothDevice(string pnpDeviceId)
    {
        return pnpDeviceId.StartsWith("BTHENUM\\", StringComparison.OrdinalIgnoreCase) ||
               pnpDeviceId.StartsWith("BTHLE\\", StringComparison.OrdinalIgnoreCase) ||
               pnpDeviceId.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase) ||
               // Bluetooth service class GUIDs for HID: 0x1124 (classic) and 0x1812 (LE).
               pnpDeviceId.Contains("00001124-0000-1000-8000-00805f9b34fb", StringComparison.OrdinalIgnoreCase) ||
               pnpDeviceId.Contains("00001812-0000-1000-8000-00805f9b34fb", StringComparison.OrdinalIgnoreCase) ||
               // Some devices embed the base Bluetooth UUID without the service class prefix.
               pnpDeviceId.Contains("00805f9b34fb", StringComparison.OrdinalIgnoreCase);
    }

    private static string SetDeviceEnabledWithParentCached(
        string pnpDeviceId,
        bool enabled,
        bool includeParent,
        Dictionary<string, string> parentCache,
        HashSet<string> parentSet)
    {
        if (!includeParent)
        {
            return SetDeviceEnabled(pnpDeviceId, enabled);
        }

        var parentId = GetParentPnpDeviceId(pnpDeviceId);
        if (!string.IsNullOrWhiteSpace(parentId))
        {
            parentCache[pnpDeviceId] = parentId;
            parentSet.Add(parentId);
        }

        if (enabled)
        {
            var effectiveParentId = !string.IsNullOrWhiteSpace(parentId)
                ? parentId
                : (parentCache.TryGetValue(pnpDeviceId, out var cached) ? cached : null);

            var parentResult = string.IsNullOrWhiteSpace(effectiveParentId)
                ? "No parent"
                : SetDeviceEnabled(effectiveParentId, enabled);

            var childResult = SetDeviceEnabled(pnpDeviceId, enabled);

            if (childResult.StartsWith("Locate failed", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(effectiveParentId))
            {
                // Try once more after enabling the parent.
                childResult = SetDeviceEnabled(pnpDeviceId, enabled);
            }

            return $"{childResult}; parent: {parentResult}";
        }
        else
        {
            var childResult = SetDeviceEnabled(pnpDeviceId, enabled);
            var parentResult = string.IsNullOrWhiteSpace(parentId)
                ? "No parent"
                : SetDeviceEnabled(parentId, enabled);
            return $"{childResult}; parent: {parentResult}";
        }
    }

    private static string SetDeviceEnabled(string pnpDeviceId, bool enabled)
    {
        var locateResult = CM_Locate_DevNode(out var devInst, pnpDeviceId, 0);
        if (locateResult != 0)
        {
            return $"Locate failed (0x{locateResult:X})";
        }

        var result = enabled
            ? CM_Enable_DevNode(devInst, 0)
            : CM_Disable_DevNode(devInst, 0);

        return result == 0 ? "OK" : $"CM error (0x{result:X})";
    }

    private static string? GetParentPnpDeviceId(string pnpDeviceId)
    {
        var locateResult = CM_Locate_DevNode(out var devInst, pnpDeviceId, 0);
        if (locateResult != 0)
        {
            return null;
        }

        var parentResult = CM_Get_Parent(out var parentInst, devInst, 0);
        if (parentResult != 0)
        {
            return null;
        }

        var sizeResult = CM_Get_Device_ID_Size(out var length, parentInst, 0);
        if (sizeResult != 0 || length <= 0)
        {
            return null;
        }

        var buffer = new StringBuilder(length + 1);
        var idResult = CM_Get_Device_ID(parentInst, buffer, buffer.Capacity, 0);
        return idResult == 0 ? buffer.ToString() : null;
    }

    private readonly record struct DeviceInfo(
        string PnpDeviceId,
        string Name,
        string Class,
        bool IsBluetooth);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Locate_DevNode(out uint pdnDevInst, string pDeviceID, int ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_Parent(out uint pdnDevInst, uint dnDevInst, int ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_Device_ID_Size(out int pulLen, uint dnDevInst, int ulFlags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_ID(uint dnDevInst, StringBuilder buffer, int bufferLen, int ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Disable_DevNode(uint dnDevInst, int ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Enable_DevNode(uint dnDevInst, int ulFlags);
}

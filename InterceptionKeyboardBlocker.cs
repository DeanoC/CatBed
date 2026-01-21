using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

internal static class InterceptionKeyboardBlocker
{
    private static readonly object Sync = new();
    private static readonly InterceptionPredicate KeyboardPredicate = IsKeyboardDevice;
    private static CancellationTokenSource? _cts;
    private static Thread? _thread;
    private static volatile string[] _blockedPrefixes = Array.Empty<string>();
    private static bool _loggedUnavailable;
    private static readonly object SeenSync = new();
    private static readonly HashSet<string> SeenHardwareIds = new(StringComparer.OrdinalIgnoreCase);

    public static void SetBlockedPrefixes(string[] prefixes, bool block)
    {
        lock (Sync)
        {
            ResetSeenHardwareIds();
            if (block && prefixes.Length > 0)
            {
                _blockedPrefixes = prefixes;
                Logger.LogDiagnostic($"Interception: updated prefixes: {string.Join(", ", prefixes)}");
                Start();
            }
            else
            {
                _blockedPrefixes = Array.Empty<string>();
                Logger.LogDiagnostic($"Interception: blocker inactive (block={block}, prefixes={prefixes.Length}).");
                Stop();
            }
        }
    }

    private static void Start()
    {
        if (_thread != null)
        {
            return;
        }

        Logger.LogDiagnostic("Interception: starting blocker thread.");
        _cts = new CancellationTokenSource();
        _thread = new Thread(() => Run(_cts.Token))
        {
            IsBackground = true,
            Name = "CatBed-Interception"
        };
        _thread.Start();
    }

    private static void Stop()
    {
        if (_thread == null)
        {
            return;
        }

        _cts?.Cancel();
        if (!_thread.Join(1000))
        {
            _thread.Interrupt();
        }

        _thread = null;
        _cts?.Dispose();
        _cts = null;
    }

    private static void Run(CancellationToken token)
    {
        try
        {
            var ctx = interception_create_context();
            if (ctx == IntPtr.Zero)
            {
                Logger.Log("Interception: failed to create context.");
                return;
            }

            try
            {
                interception_set_filter(ctx, KeyboardPredicate, (ushort)(INTERCEPTION_FILTER_KEY_DOWN | INTERCEPTION_FILTER_KEY_UP));
                LogKeyboardDeviceIds(ctx);

                while (!token.IsCancellationRequested)
                {
                    var device = interception_wait_with_timeout(ctx, 100);
                    if (device == 0)
                    {
                        continue;
                    }

                    var stroke = new InterceptionKeyStroke();
                    if (interception_receive(ctx, device, ref stroke, 1) <= 0)
                    {
                        continue;
                    }

                    var hardwareId = TryGetHardwareId(ctx, device);
                    var shouldBlock = hardwareId != null && IsBlocked(hardwareId);

                    if (hardwareId != null)
                    {
                        LogHardwareIdOnce(hardwareId, shouldBlock);
                    }

                    if (!shouldBlock)
                    {
                        interception_send(ctx, device, ref stroke, 1);
                    }
                }
            }
            finally
            {
                interception_destroy_context(ctx);
            }
        }
        catch (DllNotFoundException)
        {
            if (!_loggedUnavailable)
            {
                Logger.Log("Interception: interception.dll not found. Place it next to CatBed.exe and install the driver.");
                _loggedUnavailable = true;
            }
        }
        catch (Exception ex)
        {
            Logger.Log($"Interception: unexpected error: {ex}");
        }
    }

    private static bool IsBlocked(string hardwareId)
    {
        var prefixes = _blockedPrefixes;
        return prefixes.Length > 0 && prefixes.Any(prefix =>
            hardwareId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    private static string? TryGetHardwareId(IntPtr context, int device)
    {
        var buffer = new StringBuilder(512);
        var length = interception_get_hardware_id(context, device, buffer, (uint)buffer.Capacity);
        return length > 0 ? buffer.ToString() : null;
    }

    private static int IsKeyboardDevice(int device)
    {
        return device >= 1 && device <= 10 ? 1 : 0;
    }

    private static void LogKeyboardDeviceIds(IntPtr context)
    {
        for (var device = 1; device <= 10; device++)
        {
            var id = TryGetHardwareId(context, device);
            if (!string.IsNullOrWhiteSpace(id))
            {
                var blocked = IsBlocked(id);
                Logger.LogDiagnostic($"Interception: device {device} {(blocked ? "BLOCK" : "PASS")} hardware ID {id}");
            }
        }
    }

    private static void LogHardwareIdOnce(string hardwareId, bool blocked)
    {
        lock (SeenSync)
        {
            if (!SeenHardwareIds.Add(hardwareId))
            {
                return;
            }
        }

        Logger.LogDiagnostic($"Interception: {(blocked ? "BLOCK" : "PASS")} hardware ID {hardwareId}");
    }

    private static void ResetSeenHardwareIds()
    {
        lock (SeenSync)
        {
            SeenHardwareIds.Clear();
        }
    }

    private const ushort INTERCEPTION_FILTER_KEY_DOWN = 0x0001;
    private const ushort INTERCEPTION_FILTER_KEY_UP = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    private struct InterceptionKeyStroke
    {
        public ushort Code;
        public ushort State;
        public uint Information;
    }

    private delegate int InterceptionPredicate(int device);

    [DllImport("interception.dll")]
    private static extern IntPtr interception_create_context();

    [DllImport("interception.dll")]
    private static extern void interception_destroy_context(IntPtr context);

    [DllImport("interception.dll")]
    private static extern void interception_set_filter(IntPtr context, InterceptionPredicate predicate, ushort filter);

    [DllImport("interception.dll")]
    private static extern int interception_wait_with_timeout(IntPtr context, uint milliseconds);

    [DllImport("interception.dll")]
    private static extern int interception_receive(IntPtr context, int device, ref InterceptionKeyStroke stroke, uint nstroke);

    [DllImport("interception.dll")]
    private static extern int interception_send(IntPtr context, int device, ref InterceptionKeyStroke stroke, uint nstroke);

    [DllImport("interception.dll", CharSet = CharSet.Unicode)]
    private static extern int interception_get_hardware_id(IntPtr context, int device, StringBuilder hardwareId, uint size);
}

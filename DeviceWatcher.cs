using System;
using System.Management;

internal sealed class DeviceWatcher : IDisposable
{
    private readonly ManagementEventWatcher _creationWatcher;
    private readonly ManagementEventWatcher _deletionWatcher;

    public event EventHandler? DevicesChanged;

    public DeviceWatcher()
    {
        var scope = new ManagementScope(@"\\.\root\CIMV2");
        scope.Connect();

        var creationQuery = new WqlEventQuery(
            "SELECT * FROM __InstanceCreationEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_PnPEntity'");
        _creationWatcher = new ManagementEventWatcher(scope, creationQuery);
        _creationWatcher.EventArrived += (_, _) => DevicesChanged?.Invoke(this, EventArgs.Empty);
        _creationWatcher.Start();

        var deletionQuery = new WqlEventQuery(
            "SELECT * FROM __InstanceDeletionEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_PnPEntity'");
        _deletionWatcher = new ManagementEventWatcher(scope, deletionQuery);
        _deletionWatcher.EventArrived += (_, _) => DevicesChanged?.Invoke(this, EventArgs.Empty);
        _deletionWatcher.Start();
    }

    public void Dispose()
    {
        _creationWatcher.Stop();
        _deletionWatcher.Stop();
        _creationWatcher.Dispose();
        _deletionWatcher.Dispose();
    }
}

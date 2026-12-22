using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Hardware;

public enum NetworkKind { None, Ethernet, Wireless, Mobile, Other }

public sealed record MemoryUsage(ulong Total, ulong Available)
{
    public double Percent => Total == 0 ? 0 : 100.0 * (Total - Available) / Total;

    // Auf 16 MB genau, für Anzeigen
    public MemoryUsage Rounded() => this with { Available = Available >> 24 << 24 };
}

public sealed record BatteryState(int Percent, bool IsCharging, bool OnMains);

// Messwerte direkt vom System, null = nicht verfügbar
public sealed class SystemStatus
{
    private long _idle, _total;
    private bool _primed;

    // Auslastung seit dem letzten Aufruf
    public double? CpuPercent()
    {
        if (!Kernel32.GetSystemTimes(out var idle, out var kernel, out var user))
            return null;
        var total = kernel + user;
        var (idleDelta, totalDelta) = (idle - _idle, total - _total);
        var primed = _primed;
        (_idle, _total, _primed) = (idle, total, true);
        return primed && totalDelta > 0 ? Math.Clamp(100.0 * (totalDelta - idleDelta) / totalDelta, 0, 100) : null;
    }

    public static MemoryUsage? Memory()
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return Kernel32.GlobalMemoryStatusEx(ref status) ? new MemoryUsage(status.TotalPhysical, status.AvailablePhysical) : null;
    }

    public static BatteryState? Battery()
    {
        if (!Kernel32.GetSystemPowerStatus(out var status) || (status.BatteryFlag & 0x80) != 0 || status.BatteryPercent > 100)
            return null;
        return new BatteryState(status.BatteryPercent, (status.BatteryFlag & 8) != 0 && status.BatteryFlag != 255, status.AcLine == 1);
    }

    public static DriveInfo? SystemDrive()
    {
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\");
            return drive.IsReady ? drive : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    // Empfangene und gesendete Bytes seit dem Start
    public static (long Received, long Sent)? Traffic()
    {
        try
        {
            long received = 0, sent = 0;
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                    continue;
                var statistics = adapter.GetIPStatistics();
                received += statistics.BytesReceived;
                sent += statistics.BytesSent;
            }
            return (received, sent);
        }
        catch (Exception error) when (error is NetworkInformationException or PlatformNotSupportedException)
        {
            return null;
        }
    }

    // Verbindung mit Standardgateway
    public static NetworkKind Network()
    {
        try
        {
            var active = NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up
                    && adapter.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                    && adapter.GetIPProperties().GatewayAddresses.Any(gateway => gateway.Address.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6))
                .Select(adapter => adapter.NetworkInterfaceType switch
                {
                    NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet => NetworkKind.Ethernet,
                    NetworkInterfaceType.Wireless80211 => NetworkKind.Wireless,
                    NetworkInterfaceType.Wwanpp or NetworkInterfaceType.Wwanpp2 => NetworkKind.Mobile,
                    _ => NetworkKind.Other,
                })
                .ToArray();
            return active.Length == 0 ? NetworkKind.None : active.Min();
        }
        catch (NetworkInformationException)
        {
            return NetworkKind.None;
        }
    }
}

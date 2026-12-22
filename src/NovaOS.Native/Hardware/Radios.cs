using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Networking.Connectivity;

namespace NovaOS.Native.Hardware;

public enum RadioType { Wireless, Bluetooth }

// IsLocked = per Schalter oder Richtlinie gesperrt
public sealed record RadioInfo(RadioType Type, string Name, bool IsOn, bool IsLocked);

public sealed record ConnectionInfo(string Name, bool IsWireless, int? Bars);

// Funkmodule und Verbindungen über die WinRT-Schnittstellen von Windows.
// Fehlt eine Schnittstelle, ist das Ergebnis leer statt geraten.
public static class Radios
{
    public static async Task<IReadOnlyList<RadioInfo>> ReadAsync()
    {
        try
        {
            var result = new List<RadioInfo>();
            foreach (var radio in await Radio.GetRadiosAsync())
                if (TypeOf(radio.Kind) is { } type)
                    result.Add(new RadioInfo(type, radio.Name, radio.State == RadioState.On, radio.State is RadioState.Disabled or RadioState.Unknown));
            return result;
        }
        catch (Exception)
        {
            return [];
        }
    }

    // false = Windows hat das Umschalten abgelehnt
    public static async Task<bool> SetAsync(RadioType type, bool on)
    {
        try
        {
            if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed)
                return false;
            var done = false;
            foreach (var radio in await Radio.GetRadiosAsync())
                if (TypeOf(radio.Kind) == type)
                    done |= await radio.SetStateAsync(on ? RadioState.On : RadioState.Off) == RadioAccessStatus.Allowed;
            return done;
        }
        catch (Exception)
        {
            return false;
        }
    }

    // Namen der gerade verbundenen Bluetooth-Geräte
    public static async Task<IReadOnlyList<string>> ConnectedBluetoothAsync()
    {
        try
        {
            var names = new List<string>();
            string[] selectors =
            [
                BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected),
                BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected),
            ];
            foreach (var selector in selectors)
                foreach (var device in await DeviceInformation.FindAllAsync(selector))
                    if (!string.IsNullOrWhiteSpace(device.Name))
                        names.Add(device.Name);
            return names.Distinct().ToList();
        }
        catch (Exception)
        {
            return [];
        }
    }

    // Verbindung, über die das Internet erreicht wird, null = keine oder unbekannt
    public static ConnectionInfo? Connection()
    {
        try
        {
            return NetworkInformation.GetInternetConnectionProfile() is { } profile
                ? new ConnectionInfo(profile.ProfileName ?? "", profile.IsWlanConnectionProfile, profile.GetSignalBars())
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static RadioType? TypeOf(RadioKind kind) => kind switch
    {
        RadioKind.WiFi => RadioType.Wireless,
        RadioKind.Bluetooth => RadioType.Bluetooth,
        _ => null,
    };
}

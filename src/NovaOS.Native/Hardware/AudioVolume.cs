using System.Runtime.InteropServices;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Hardware;

public sealed record VolumeState(double Level, bool IsMuted);

// Lautstärke, null = kein Gerät
public static class AudioVolume
{
    public static VolumeState? Read() => Use(volume =>
        volume.GetMasterVolumeLevelScalar(out var level) == 0 && volume.GetMute(out var muted) == 0
            ? new VolumeState(level, muted)
            : null);

    public static bool SetLevel(double level) =>
        Use<object>(volume => volume.SetMasterVolumeLevelScalar((float)Math.Clamp(level, 0, 1), Guid.Empty) == 0 ? volume : null) is not null;

    public static bool SetMuted(bool muted) =>
        Use<object>(volume => volume.SetMute(muted, Guid.Empty) >= 0 ? volume : null) is not null;

    private static T? Use<T>(Func<IEndpointVolume, T?> action) where T : class
    {
        object? enumerator = null, endpoint = null;
        IAudioDevice? device = null;
        try
        {
            enumerator = new DeviceEnumerator();
            if (((IDeviceEnumerator)enumerator).GetDefaultAudioEndpoint(0, 1, out device) != 0 || device is null)
                return null;
            if (device.Activate(typeof(IEndpointVolume).GUID, 23, 0, out endpoint) != 0 || endpoint is not IEndpointVolume volume)
                return null;
            return action(volume);
        }
        catch (Exception error) when (error is COMException or InvalidCastException)
        {
            return null;
        }
        finally
        {
            foreach (var item in new[] { endpoint, device, enumerator })
                if (item is not null)
                    Marshal.ReleaseComObject(item);
        }
    }
}

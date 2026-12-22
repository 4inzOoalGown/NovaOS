using System.Runtime.InteropServices;
using NovaOS.Native.Interop;

namespace NovaOS.Native.Monitoring;

// Leistungsindikatoren von Windows, null = nicht verfügbar
public sealed class PerformanceReader : IDisposable
{
    private readonly nint _query;
    private readonly nint _read, _write, _gpu;

    public PerformanceReader()
    {
        if (Pdh.PdhOpenQuery(null, 0, out _query) != 0)
            return;
        _read = Add(@"\PhysicalDisk(_Total)\Disk Read Bytes/sec");
        _write = Add(@"\PhysicalDisk(_Total)\Disk Write Bytes/sec");
        _gpu = Add(@"\GPU Engine(*)\Utilization Percentage");
        Collect();
    }

    public void Collect()
    {
        if (_query != 0)
            Pdh.PdhCollectQueryData(_query);
    }

    public double? DiskRead => Value(_read);
    public double? DiskWrite => Value(_write);

    // Am stärksten belegte Einheit der Grafikkarte
    public double? Gpu
    {
        get
        {
            uint size = 0, count = 0;
            if (_gpu == 0 || Pdh.PdhGetFormattedCounterArray(_gpu, Pdh.FormatDouble, ref size, ref count, 0) != Pdh.MoreData || size == 0)
                return null;
            var buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                if (Pdh.PdhGetFormattedCounterArray(_gpu, Pdh.FormatDouble, ref size, ref count, buffer) != 0)
                    return null;
                var length = Marshal.SizeOf<CounterItem>();
                var engines = new Dictionary<string, double>();
                for (var index = 0; index < count; index++)
                {
                    var item = Marshal.PtrToStructure<CounterItem>(buffer + index * length);
                    var name = Marshal.PtrToStringUni(item.Name) ?? "";
                    var engine = name[Math.Max(0, name.IndexOf("_luid", StringComparison.Ordinal))..];
                    if (item.Value.Status is 0 or 1)
                        engines[engine] = engines.GetValueOrDefault(engine) + item.Value.Double;
                }
                return engines.Count > 0 ? Math.Clamp(engines.Values.Max(), 0, 100) : null;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }

    public void Dispose()
    {
        if (_query != 0)
            Pdh.PdhCloseQuery(_query);
    }

    private nint Add(string path) => Pdh.PdhAddEnglishCounter(_query, path, 0, out var counter) == 0 ? counter : 0;

    private static double? Value(nint counter) =>
        counter != 0 && Pdh.PdhGetFormattedCounterValue(counter, Pdh.FormatDouble, 0, out var value) == 0 && value.Status is 0 or 1 ? value.Double : null;
}

using System.Windows.Media;

namespace NovaOS.UI.Controls;

// Eigene Liniensymbole auf einem Raster von 24 x 24
public static class IconPaths
{
    private const string Circle = "M12 3.8 A8.2 8.2 0 1 1 11.99 3.8 Z ";
    private const string Globe = Circle + "M3.8 12 H20.2 M12 3.8 C8 8.3 8 15.7 12 20.2 C16 15.7 16 8.3 12 3.8 ";
    private const string Speaker = "M4 9.5 H7.5 L12 5.5 V18.5 L7.5 14.5 H4 Z ";
    private const string Cell = "M3.5 8 H18.5 V16 H3.5 Z M21 10.8 V13.2 ";
    private const string Pin = "M9 4 H15 L14.2 10 L17 13.5 H7 L9.8 10 Z M12 13.5 V20 ";
    private const string Screen = "M3.5 5 H20.5 V19 H3.5 Z ";

    private static readonly Dictionary<string, string> Data = new()
    {
        ["search"] = "M10.5 4 A6.5 6.5 0 1 1 10.49 4 Z M15.3 15.3 L20 20",
        ["settings"] = "M4 7.5 H12.8 M17.2 7.5 H20 M15 5.3 A2.2 2.2 0 1 1 14.99 5.3 Z M4 16.5 H6.8 M11.2 16.5 H20 M9 14.3 A2.2 2.2 0 1 1 8.99 14.3 Z",
        ["power"] = "M12 3.5 V11.5 M7 6.3 A7.7 7.7 0 1 0 17 6.3",
        ["lock"] = "M6 11 H18 V20 H6 Z M8.5 11 V8 A3.5 3.5 0 0 1 15.5 8 V11",
        ["moon"] = "M19.5 14.2 A8 8 0 1 1 9.8 4.5 A6.3 6.3 0 0 0 19.5 14.2 Z",
        ["sun"] = "M12 8 A4 4 0 1 1 11.99 8 Z M12 3 V4.5 M12 19.5 V21 M3 12 H4.5 M19.5 12 H21 M5.6 5.6 L6.7 6.7 M17.3 17.3 L18.4 18.4 M5.6 18.4 L6.7 17.3 M17.3 6.7 L18.4 5.6",
        ["restart"] = "M19 12 A7 7 0 1 1 16.6 6.7 M17 3 V7 H13",
        ["signout"] = "M10 4 H5 V20 H10 M14 8 L18 12 L14 16 M18 12 H9",
        ["user"] = "M12 4 A4 4 0 1 1 11.99 4 Z M4.5 20 C5.2 16.4 8.2 14.8 12 14.8 C15.8 14.8 18.8 16.4 19.5 20",
        ["users"] = "M9 5 A3.4 3.4 0 1 1 8.99 5 Z M2.8 19 C3.3 15.9 5.8 14.6 9 14.6 C12.2 14.6 14.7 15.9 15.2 19 M15.5 5.3 A3.4 3.4 0 0 1 15.5 11.5 M17.5 14.9 C19.6 15.4 20.9 16.8 21.2 19",
        ["folder"] = "M3.5 18.5 V6 H9.5 L11.5 8.5 H20.5 V18.5 Z",
        ["file"] = "M6 3.5 H14 L18.5 8 V20.5 H6 Z M14 3.5 V8 H18.5",
        ["trash"] = "M4.5 6.5 H19.5 M9 6.5 V4 H15 V6.5 M6.5 6.5 L7.5 20 H16.5 L17.5 6.5 M10.3 10.5 V16 M13.7 10.5 V16",
        ["pin"] = Pin,
        ["unpin"] = Pin + "M4.5 4.5 L19.5 19.5",
        ["close"] = "M6.5 6.5 L17.5 17.5 M17.5 6.5 L6.5 17.5",
        ["minimize"] = "M6 12 H18",
        ["maximize"] = "M6.5 6.5 H17.5 V17.5 H6.5 Z",
        ["restore"] = "M9 9 V5.5 H18.5 V15 H15 M5.5 9 H15 V18.5 H5.5 Z",
        ["window"] = Screen + "M3.5 9 H20.5",
        ["wifi"] = "M3.5 9.8 C8.5 5.3 15.5 5.3 20.5 9.8 M6.6 13.2 C9.8 10.4 14.2 10.4 17.4 13.2 M9.6 16.4 C11.1 15.2 12.9 15.2 14.4 16.4 M12 19.4 V19.5",
        ["ethernet"] = "M4.5 5 H19.5 V19 H15.5 V16 H8.5 V19 H4.5 Z M9 5 V9 M12 5 V9 M15 5 V9",
        ["globe"] = Globe,
        ["offline"] = Globe + "M4.5 4.5 L19.5 19.5",
        ["bluetooth"] = "M7 7.5 L17 16.5 L12 20.5 V3.5 L17 7.5 L7 16.5",
        ["battery0"] = Cell,
        ["battery1"] = Cell + "M6.5 10.8 V13.2",
        ["battery2"] = Cell + "M6.5 10.8 V13.2 M9.5 10.8 V13.2",
        ["battery3"] = Cell + "M6.5 10.8 V13.2 M9.5 10.8 V13.2 M12.5 10.8 V13.2 M15.5 10.8 V13.2",
        ["charging"] = "M12.5 3.5 L6.5 13.5 H11.5 L10.5 20.5 L17.5 10 H12.3 Z",
        ["mute"] = Speaker + "M15.5 9.5 L20.5 14.5 M20.5 9.5 L15.5 14.5",
        ["volume"] = Speaker + "M15 9.2 C16.8 10.8 16.8 13.2 15 14.8 M17.8 6.8 C21 9.8 21 14.2 17.8 17.2",
        ["volume-low"] = Speaker + "M15 9.2 C16.8 10.8 16.8 13.2 15 14.8",
        ["right"] = "M9.5 5.5 L16 12 L9.5 18.5",
        ["left"] = "M14.5 5.5 L8 12 L14.5 18.5",
        ["down"] = "M5.5 9.5 L12 16 L18.5 9.5",
        ["up"] = "M5.5 14.5 L12 8 L18.5 14.5",
        ["calendar"] = "M4.5 6 H19.5 V19.5 H4.5 Z M4.5 10.3 H19.5 M8.5 3.5 V7.5 M15.5 3.5 V7.5",
        ["clock"] = Circle + "M12 7.5 V12 L15.3 14",
        ["display"] = "M3.5 5 H20.5 V16 H3.5 Z M12 16 V20 M8 20 H16",
        ["palette"] = "M12 3.5 A8.5 8.5 0 1 0 12 20.5 C14 20.5 14.2 19 13.5 17.8 C12.7 16.3 13.7 14.5 15.5 14.5 H17.5 C19.5 14.5 20.5 13.5 20.5 12 A8.5 8.5 0 0 0 12 3.5 Z M7.5 12 V12.1 M9.5 8 V8.1 M14.5 8 V8.1",
        ["dock"] = Screen + "M7 15.5 H17",
        ["apps"] = "M5 5 H10 V10 H5 Z M14 5 H19 V10 H14 Z M5 14 H10 V19 H5 Z M14 14 H19 V19 H14 Z",
        ["info"] = Circle + "M12 11 V16.3 M12 7.8 V7.9",
        ["backup"] = "M5 12 A7 7 0 1 0 7.4 6.7 M7 3 V7 H11 M12 8.5 V12.3 L14.7 14",
        ["cpu"] = "M7 7 H17 V17 H7 Z M10 3.5 V7 M14 3.5 V7 M10 17 V20.5 M14 17 V20.5 M3.5 10 H7 M3.5 14 H7 M17 10 H20.5 M17 14 H20.5",
        ["memory"] = "M3.5 7.5 H20.5 V16 H3.5 Z M7 10.5 V13 M10.3 10.5 V13 M13.7 10.5 V13 M17 10.5 V13 M6 16 V18.8 M18 16 V18.8",
        ["disk"] = "M4 14 L6.5 5.5 H17.5 L20 14 M4 14 H20 V19 H4 Z M16.5 16.5 V16.6",
        ["plus"] = "M12 5 V19 M5 12 H19",
        ["check"] = "M5 12.5 L10 17.5 L19 7",
        ["calculator"] = "M6 3.5 H18 V20.5 H6 Z M9 7.5 H15 M9 12 V12.1 M12 12 V12.1 M15 12 V12.1 M9 16 V16.1 M12 16 V16.1 M15 16 V16.1",
        ["bell"] = "M6.5 16.5 V11 A5.5 5.5 0 0 1 17.5 11 V16.5 L19 18 H5 Z M10.3 20.5 H13.7",
        ["shield"] = "M12 3.5 L19 6.5 V11.5 C19 16 16.2 19 12 20.5 C7.8 19 5 16 5 11.5 V6.5 Z",
        ["edit"] = "M5 19 L5.8 15 L15.5 5.3 L18.7 8.5 L9 18.2 Z",
        ["external"] = "M13.5 4.5 H19.5 V10.5 M19.5 4.5 L11 13 M10 5.5 H4.5 V19.5 H18.5 V14",
        ["image"] = "M3.5 5 H20.5 V19 H3.5 Z M3.5 16 L9 11 L13 14.5 L16 12 L20.5 16 M15.5 8.5 V8.6",
        ["gamepad"] = "M8 7.5 H16 C19 7.5 20.5 11.5 20.8 15.5 C21 18.5 18.3 18.8 17 16.5 L16 15 H8 L7 16.5 C5.7 18.8 3 18.5 3.2 15.5 C3.5 11.5 5 7.5 8 7.5 Z M8.5 9.8 V13 M6.9 11.4 H10.1 M15 10.3 V10.4 M17 12.3 V12.4",
        ["star"] = "M12 4 L14.1 9.4 L20.1 9.9 L15.5 13.6 L17 19.4 L12 16.2 L7 19.4 L8.5 13.6 L3.9 9.9 L9.9 9.4 Z",
        ["play"] = "M7.5 5 L18.5 12 L7.5 19 Z",
        ["store"] = "M5 8.5 H19 L18 20 H6 Z M9 11 V7.5 C9 3.2 15 3.2 15 7.5 V11",
        ["download"] = "M12 4 V15 M7.5 10.8 L12 15.3 L16.5 10.8 M5 20 H19",
        ["cut"] = "M8.5 8.5 L19 19 M8.5 15.5 L19 5 M6.5 4 A2.5 2.5 0 1 1 6.49 4 Z M6.5 15 A2.5 2.5 0 1 1 6.49 15 Z",
        ["copy"] = "M8.5 8.5 H19 V19.5 H8.5 Z M5 15.5 V4.5 H15.5",
        ["overview"] = "M3.5 5 H12 V11.5 H3.5 Z M14.5 5 H20.5 V11.5 H14.5 Z M3.5 14 H9.5 V19 H3.5 Z M12 14 H20.5 V19 H12 Z",
        ["tile"] = Screen + "M12 5 V19 M3.5 12 H20.5",
        ["monitor-move"] = "M3.5 6 H14 V14.5 H3.5 Z M8.8 14.5 V18.5 M5.8 18.5 H11.8 M16.5 10.3 H21 M18.6 7.8 L21 10.3 L18.6 12.8",
        ["snap-left"] = Zone(0, 0, 0.5, 1),
        ["snap-right"] = Zone(0.5, 0, 1, 1),
        ["snap-top"] = Zone(0, 0, 1, 0.5),
        ["snap-bottom"] = Zone(0, 0.5, 1, 1),
        ["snap-topleft"] = Zone(0, 0, 0.5, 0.5),
        ["snap-topright"] = Zone(0.5, 0, 1, 0.5),
        ["snap-bottomleft"] = Zone(0, 0.5, 0.5, 1),
        ["snap-bottomright"] = Zone(0.5, 0.5, 1, 1),
        ["snap-leftthird"] = Zone(0, 0, 1 / 3.0, 1),
        ["snap-middlethird"] = Zone(1 / 3.0, 0, 2 / 3.0, 1),
        ["snap-rightthird"] = Zone(2 / 3.0, 0, 1, 1),
        ["snap-lefttwothirds"] = Zone(0, 0, 2 / 3.0, 1),
        ["snap-righttwothirds"] = Zone(1 / 3.0, 0, 1, 1),
        ["snap-center"] = Zone(0.2, 0.15, 0.8, 0.85),
        ["snap-maximize"] = Zone(0, 0, 1, 1),
        ["motion"] = "M14.5 7 A5 5 0 1 1 14.49 7 Z M3 8 H9 M3 12 H6.5 M3 16 H9",
    };

    private static readonly Dictionary<string, Geometry> Cache = [];

    // Bildschirm mit markierter Teilfläche
    private static string Zone(double left, double top, double right, double bottom) => FormattableString.Invariant(
        $"M3.5 5.5 H20.5 V18.5 H3.5 Z M{6.2 + 11.6 * left:0.##} {8.2 + 7.6 * top:0.##} H{6.2 + 11.6 * right:0.##} V{8.2 + 7.6 * bottom:0.##} H{6.2 + 11.6 * left:0.##} Z");

    public static IReadOnlyCollection<string> Names => Data.Keys;

    public static Geometry? Find(string? name)
    {
        if (name is null || !Data.TryGetValue(name, out var path))
            return null;
        if (!Cache.TryGetValue(name, out var geometry))
        {
            geometry = Geometry.Parse(path);
            geometry.Freeze();
            Cache[name] = geometry;
        }
        return geometry;
    }
}

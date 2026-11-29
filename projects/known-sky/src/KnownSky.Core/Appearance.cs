using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KnownSky.Core;
public enum AppearanceMode
{
    Dark,
    Light,
    Custom,
    HighContrast
}

public sealed record Preferences
{
    public AppearanceMode Mode { get; init; }
    public string Background { get; init; } = "#151628";
    public string Accent { get; init; } = "#96E5C9";
    public string Highlight { get; init; } = "#E9ABDB";
    public double OrbitSpeed { get; init; } = 1;
    public bool CameraEasing { get; init; } = true;
    public bool BackgroundEffects { get; init; } = true;
    public double WheelFactor { get; init; } = 1.19;
    public double EnterZoom { get; init; } = 1.82;
    public double LeaveZoom { get; init; } = .51;
    public int ReadingSize { get; init; } = 17;
    public bool PlayLaunch { get; init; } = true;
    public LaunchStyle? Launch { get; init; }
    public int GuideEdition { get; init; }
    // -1 is a completed or skipped tour. Non-negative steps resume on the next launch.
    public int TourStep { get; init; }

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };
    public static Preferences Read(string path)
    {
        try
        {
            var p = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path), Json);
            if (p != null && Enum.IsDefined(p.Mode) && (p.Launch == null || Enum.IsDefined(p.Launch.Value)) && Palette.IsHex(p.Background) && Palette.IsHex(p.Accent) && Palette.IsHex(p.Highlight))
                return p with
                {
                    OrbitSpeed = Math.Clamp(p.OrbitSpeed, 0, 2), WheelFactor = Math.Clamp(p.WheelFactor, 1.05, 1.6),
                    EnterZoom = Math.Clamp(p.EnterZoom, 1.3, 3.5), LeaveZoom = Math.Clamp(p.LeaveZoom, .38, .8),
                    ReadingSize = Math.Clamp(p.ReadingSize, 13, 28),
                    TourStep = Math.Clamp(p.TourStep, -1, 7)
                };
        }
        catch (Exception e)when (e is IOException or JsonException or UnauthorizedAccessException)
        {
        }

        return new();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this, Json));
            File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }
}

public static class Palette
{
    private readonly record struct Rgb(int R, int G, int B)
    {
        public static Rgb From(string s) => new(Convert.ToInt32(s.Substring(1, 2), 16), Convert.ToInt32(s.Substring(3, 2), 16), Convert.ToInt32(s.Substring(5, 2), 16));
        public static Rgb Mix(Rgb a, Rgb b, double t) => new((int)Math.Round(a.R + (b.R - a.R) * t), (int)Math.Round(a.G + (b.G - a.G) * t), (int)Math.Round(a.B + (b.B - a.B) * t));
        public string Hex => $"#{R:X2}{G:X2}{B:X2}";
        public double Light => .2126 * Linear(R) + .7152 * Linear(G) + .0722 * Linear(B);

        private static double Linear(int c)
        {
            double v = c / 255d;
            return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4);
        }
    }

    public static bool IsHex(string? s) => s is { Length: 7 } && s[0] == '#' && s.Skip(1).All(Uri.IsHexDigit);
    public static double Contrast(string a, string b) => Ratio(Rgb.From(a), Rgb.From(b));
    private static double Ratio(Rgb a, Rgb b) => (Math.Max(a.Light, b.Light) + .05) / (Math.Min(a.Light, b.Light) + .05);
    public static Dictionary<string, string> Build(Preferences prefs)
    {
        if (prefs.Mode == AppearanceMode.HighContrast)
            return new Dictionary<string, string> {
                ["Page"]="#000000", ["Panel"]="#000000", ["Card"]="#111111", ["FieldSurface"]="#000000",
                ["PopupSurface"]="#000000", ["HoverSurface"]="#193339", ["ActiveSurface"]="#193339",
                ["Edge"]="#EEEEEE", ["PopupEdge"]="#FFFFFF", ["Ink"]="#FFFFFF", ["Soft"]="#FFFFFF",
                ["Quiet"]="#E3E3E3", ["DisabledInk"]="#CACACA", ["Gold"]="#FFE75A", ["Mint"]="#80FFFF", ["OnAccent"]="#000000"
            };
        var page = Rgb.From(prefs.Mode switch
        {
            AppearanceMode.Light => "#E5EDF1",
            AppearanceMode.Dark => "#09131F",
            _ => prefs.Background
        });
        var accent = Rgb.From(prefs.Mode switch
        {
            AppearanceMode.Light => "#126470",
            AppearanceMode.Dark => "#91DEDF",
            _ => prefs.Accent
        });
        var gold = Rgb.From(prefs.Mode switch
        {
            AppearanceMode.Light => "#8B4815",
            AppearanceMode.Dark => "#FFBF7F",
            _ => prefs.Highlight
        });
        var white = new Rgb(255, 255, 255);
        var black = new Rgb(0, 0, 0);
        bool daylight = Ratio(black, page) >= Ratio(white, page);
        var ink = daylight ? black : white;
        var basis = daylight ? white : black;
        var surfaces = new Dictionary<string, Rgb>
        {
            ["Page"] = page
        };
        // Mid-tone custom backgrounds stay on the same side of the contrast boundary.
        Rgb Surface(double amount)
        {
            var raw = Rgb.Mix(page, daylight ? new(88, 116, 130) : new(124, 163, 183), amount);
            for (int i = 0; Ratio(ink, raw) < 4.65 && i < 36; i++)
                raw = Rgb.Mix(raw, basis, .06);
            return raw;
        }

        foreach (var(key, amount)in new (string, double)[]
        {
            ("Panel", .075),
            ("Card", .16),
            ("FieldSurface", .035),
            ("PopupSurface", .105),
            ("HoverSurface", .20),
            ("ActiveSurface", .24)
        }

        )
            surfaces[key] = Surface(amount);
        Rgb Text(Rgb colour)
        {
            for (int i = 0; surfaces.Values.Any(bg => Ratio(colour, bg) < 4.5) && i < 60; i++)
                colour = Rgb.Mix(colour, ink, .10);
            if (surfaces.Values.Any(bg => Ratio(colour, bg) < 4.5))
                return ink;
            return colour;
        }

        var result = surfaces.ToDictionary(x => x.Key, x => x.Value.Hex);
        var accentInk = Text(accent);
        result["Ink"] = Text(Rgb.Mix(ink, page, .07)).Hex;
        result["Soft"] = Text(Rgb.Mix(ink, page, .24)).Hex;
        result["Quiet"] = Text(Rgb.Mix(ink, page, .38)).Hex;
        result["DisabledInk"] = result["Quiet"];
        result["Mint"] = accentInk.Hex;
        result["Gold"] = Text(gold).Hex;
        result["Edge"] = Rgb.Mix(page, ink, .20).Hex;
        result["PopupEdge"] = Rgb.Mix(page, ink, .36).Hex;
        var goldInk = Rgb.From(result["Gold"]);
        result["OnAccent"] = (Ratio(black, goldInk) >= Ratio(white, goldInk) ? black : white).Hex;
        return result;
    }
}

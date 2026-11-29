using System;
using System.Windows;
using System.Windows.Media;
using KnownSky.Core;

namespace KnownSky;
internal static class AppearanceManager
{
    private static string settingsPath = "";
    internal static Preferences Current { get; private set; } = new();
    internal static bool DecorativeSky => Current.BackgroundEffects && Current.Mode != AppearanceMode.HighContrast && !SystemParameters.HighContrast;
    internal static bool Daylight { get; private set; }

    internal static event Action? Changed;
    internal static void UseProfile(string path)
    {
        settingsPath = path;
        Apply(Preferences.Read(path));
    }
    internal static void Apply(Preferences value)
    {
        Current = value;
        var palette = Palette.Build(value);
        if (SystemParameters.HighContrast)
        {
            static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
            foreach (var key in new[] { "Page","Panel","Card","FieldSurface","PopupSurface","HoverSurface","ActiveSurface" })
                palette[key] = Hex(SystemColors.WindowColor);
            foreach (var key in new[] { "Ink","Soft","Quiet","Edge","PopupEdge","Mint" })
                palette[key] = Hex(SystemColors.WindowTextColor);
            palette["DisabledInk"] = Hex(SystemColors.GrayTextColor);
            palette["Gold"] = Hex(SystemColors.HighlightColor);
            palette["OnAccent"] = Hex(SystemColors.HighlightTextColor);
            if (Palette.Contrast(palette["Gold"],palette["Page"]) < 4.5)
            {
                palette["Gold"] = palette["Ink"]; palette["OnAccent"] = palette["Page"];
            }
            if (Palette.Contrast(palette["DisabledInk"],palette["Page"]) < 4.5) palette["DisabledInk"]=palette["Ink"];
        }
        Daylight = Palette.Contrast("#000000", palette["Page"]) >= Palette.Contrast("#FFFFFF", palette["Page"]);
        foreach (var entry in palette)
        {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(entry.Value)!;
            brush.Freeze();
            Application.Current.Resources[entry.Key] = brush;
        }

        foreach (Window window in Application.Current.Windows)
            Chrome.Refresh(window);
        Changed?.Invoke();
    }

    internal static void Save(Preferences value)
    {
        value.Save(settingsPath);
        if (value.OrbitSpeed != Current.OrbitSpeed || value.CameraEasing != Current.CameraEasing || value.BackgroundEffects != Current.BackgroundEffects ||
            value.Mode != Current.Mode || value.Background != Current.Background ||
            value.Accent != Current.Accent || value.Highlight != Current.Highlight) Apply(value);
        else Current = value;
    }
}

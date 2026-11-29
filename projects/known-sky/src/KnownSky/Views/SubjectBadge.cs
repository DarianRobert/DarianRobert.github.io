using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KnownSky.Core;

namespace KnownSky;
internal static class SubjectBadge
{
    internal static readonly string[] Palettes = ["Aurora", "Ember", "Glacier", "Violet", "Solar"];
    internal static readonly string[] Emblems = ["Compass", "Mountain", "Diamond", "Orbit", "Cross"];
    internal static readonly string[] Patterns = ["Bands", "Spots", "Diagonal", "Lattice"];
    private static readonly string[][] Inks = [["#18413F", "#2E7468", "#67CC9B"], ["#512F39", "#A24F49", "#F49768"], ["#223E61", "#40739D", "#88D8F4"], ["#352951", "#725C96", "#CCA4F3"], ["#4B3928", "#937733", "#EECD65"]];
    private static readonly string[][] Symbols = [["..#..", "..##.", "#####", ".##..", "..#.."], ["..#..", ".#.#.", "#...#", "#####", "....."], ["..#..", ".#.#.", "#...#", ".#.#.", "..#.."], [".###.", "#...#", "#..##", "#.#.#", ".###."], [".###.", ".###.", "#####", ".###.", ".###."]];
    private static readonly Dictionary<SubjectArt, BitmapSource> Cache = [];
    internal static Color[] Colours(int palette) => Array.ConvertAll(Inks[palette], value => (Color)ColorConverter.ConvertFromString(value)!);
    internal static BitmapSource Get(SubjectArt art)
    {
        if (Cache.TryGetValue(art, out var saved))
            return saved;
        const int size = 21;
        var pixels = new byte[size * size * 4];
        var colours = Colours(art.Palette);
        void Paint(int x, int y, Color c)
        {
            int k = (y * size + x) * 4;
            pixels[k] = c.B;
            pixels[k + 1] = c.G;
            pixels[k + 2] = c.R;
            pixels[k + 3] = 255;
        }

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int dx = x - 10, dy = y - 10, edge = Math.Max(Math.Abs(dx), Math.Abs(dy)) + Math.Min(Math.Abs(dx), Math.Abs(dy)) / 2;
                if (edge > 11)
                    continue;
                bool pattern = art.Pattern switch
                {
                    0 => y % 5 < 2,
                    1 => (x % 5 == 1 && y % 4 < 2),
                    2 => (x + y) % 6 < 2,
                    _ => x % 5 == 2 || y % 5 == 2
                };
                Paint(x, y, edge >= 10 ? colours[2] : colours[pattern ? 1 : 0]);
            }

        for (int y = 0; y < 5; y++)
            for (int x = 0; x < 5; x++)
                if (Symbols[art.Emblem][y][x] == '#')
                    for (int j = 0; j < 2; j++)
                        for (int i = 0; i < 2; i++)
                            Paint(5 + x * 2 + i, 5 + y * 2 + j, Colors.White);
        var bmp = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, size * 4);
        bmp.Freeze();
        return Cache[art] = bmp;
    }

    internal static string Name(SubjectArt art) => $"{Emblems[art.Emblem]} · {Patterns[art.Pattern]} · {Palettes[art.Palette]}";
}

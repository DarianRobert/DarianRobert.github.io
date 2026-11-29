using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KnownSky.Core;

namespace KnownSky;
internal static class PlanetArt
{
    private const int Frames = 40;
    private static readonly Dictionary<(int Variant, int Palette, int Pattern), BitmapSource[]> Sheets = new();
    internal static void Draw(DrawingContext dc, int variant, double seconds, Rect rect, SubjectArt artwork)
    {
        int id = Math.Abs(variant % 4);
        var key = (id, artwork.Palette, artwork.Pattern);
        if (!Sheets.TryGetValue(key, out var frames))
        {
            var sheet = ColourSurface(UI.Art("surface" + id + ".png"), id, artwork);
            int cell = sheet.PixelWidth / 8;
            frames = new BitmapSource[Frames];
            for (int i = 0; i < Frames; i++)
            {
                var image = new CroppedBitmap(sheet, new Int32Rect(i % 8 * cell, i / 8 * cell, cell, cell));
                image.Freeze();
                frames[i] = image;
            }

            Sheets[key] = frames;
        }

        double phase = seconds * (1.95 + id * .14) % Frames;
        int start = (int)phase;
        dc.DrawImage(frames[start], rect);
        double blend = phase - start;
        if (blend > .015)
        {
            dc.PushOpacity(blend);
            dc.DrawImage(frames[(start + 1) % Frames], rect);
            dc.Pop();
        }
    }

    private static BitmapSource ColourSurface(BitmapSource original, int variant, SubjectArt artwork)
    {
        var input = new FormatConvertedBitmap(original, PixelFormats.Bgra32, null, 0);
        int width = input.PixelWidth, height = input.PixelHeight, cell = width / 8;
        int stride = width * 4;
        var pixels = new byte[stride * height];
        input.CopyPixels(pixels, stride, 0);
        var colours = SubjectBadge.Colours(artwork.Palette);
        double radius = cell * (variant == 2 ? .29 : .405);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = y * stride + x * 4;
                if (pixels[i + 3] == 0) continue;
                double dx = (x % cell + .5 - cell * .5) / radius;
                double dy = (y % cell + .5 - cell * .5) / radius;
                if (dx * dx + dy * dy > 1) continue; // Preserve rings and the transparent sky.
                int frame = (y / cell) * 8 + x / cell;
                double longitude = Math.Atan2(dx, Math.Sqrt(Math.Max(0, 1 - dx * dx - dy * dy))) + frame * Math.Tau / Frames;
                double texture = artwork.Pattern switch
                {
                    0 => Math.Cos(dy * 17) > .45 ? .12 : -.03,
                    1 => Math.Cos(longitude * 5) * Math.Cos(dy * 13) > .55 ? .18 : -.03,
                    2 => Math.Cos(longitude * 6 + dy * 17) > .5 ? .14 : -.03,
                    _ => Math.Cos(longitude * 7) > .8 || Math.Cos(dy * 18) > .8 ? .15 : -.04
                };
                double light = Math.Clamp((.0722 * pixels[i] + .7152 * pixels[i+1] + .2126 * pixels[i+2]) / 255 + texture, 0, 1);
                var from = light < .5 ? colours[0] : colours[1];
                var to = light < .5 ? colours[1] : colours[2];
                double blend = light < .5 ? light * 2 : (light - .5) * 2;
                byte Tint(byte a, byte b, byte originalChannel) => (byte)Math.Clamp((a + (b-a)*blend)*.69 + originalChannel*.31,0,255);
                pixels[i]=Tint(from.B,to.B,pixels[i]); pixels[i+1]=Tint(from.G,to.G,pixels[i+1]); pixels[i+2]=Tint(from.R,to.R,pixels[i+2]);
            }
        var result = BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,stride);
        result.Freeze();
        return result;
    }
}

using System;
using System.Windows;
using System.Windows.Media;

namespace KnownSky;

internal static class RocketArt
{
    internal static void Draw(DrawingContext dc, Point feet, double scale, double progress, double time)
    {
        int engine = progress >= .998 ? 0 : 1 + (int)(time * 8) % 3;
        dc.PushTransform(new TranslateTransform(feet.X, feet.Y));
        dc.PushTransform(new RotateTransform(36.87));
        dc.DrawImage(UI.Art($"ship{engine}.png"), new Rect(-8.5 * scale, -18 * scale, 17 * scale, 27 * scale));
        dc.Pop();
        dc.Pop();
    }
}

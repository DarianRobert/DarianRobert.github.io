using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KnownSky.Core;

namespace KnownSky;
internal static class UI
{
    internal static Brush Brush(string name) => (Brush)Application.Current.FindResource(name);
    internal static FontFamily Font(string name) => (FontFamily)Application.Current.FindResource(name);
    internal static TextBlock Text(string value, double size = 15, string ink = "Ink", bool bold = false)
    {
        var text = new TextBlock
        {
            Text = value,
            FontFamily = Font("Sans"),
            FontSize = size,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap
        };
        text.SetResourceReference(TextBlock.ForegroundProperty, ink);
        return text;
    }

    internal static TextBlock Tag(string text) => new()
    {
        Text = text.ToUpperInvariant(),
        Style = (Style)Application.Current.FindResource("Eyebrow")
    };
    internal static Button Button(string text, Action action, string? style = null, string? help = null)
    {
        var b = new Button
        {
            Content = text,
            ToolTip = help
        };
        if (style != null)
            b.Style = (Style)Application.Current.FindResource(style);
        b.Click += (_, _) => action();
        return b;
    }

    internal static System.Windows.Shapes.Path MenuIcon(string geometry)
    {
        var path = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(geometry),
            StrokeThickness = 1.4,
            StrokeLineJoin = PenLineJoin.Round,
            Width = 15,
            Height = 15,
            Stretch = Stretch.Uniform,
            IsHitTestVisible = false
        };
        path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Mint");
        return path;
    }

    internal static void OpenMenu(ContextMenu menu, Button anchor)
    {
        menu.PlacementTarget = anchor;
        menu.Placement = PlacementMode.Bottom;
        menu.VerticalOffset = 4;
        menu.IsOpen = true;
    }

    internal static Border Rule()
    {
        var line = new Border
        {
            Height = 1,
            Margin = new(0, 16, 0, 16)
        };
        line.SetResourceReference(Border.BackgroundProperty, "Edge");
        return line;
    }

    internal static void Add(Panel p, UIElement item, double bottom = 0)
    {
        if (bottom != 0 && item is FrameworkElement f)
            f.Margin = new(f.Margin.Left, f.Margin.Top, f.Margin.Right, bottom);
        p.Children.Add(item);
    }

    internal static string Glyph(Body b) => b switch
    {
        Body.Galaxy => "◎",
        Body.Star => "✦",
        Body.Planet => "●",
        Body.Moon => "◐",
        _ => "◆"
    };
    internal static BitmapSource Bitmap(string file, int width = 0)
    {
        using var stream = File.OpenRead(file);
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        if (width > 0)
            bmp.DecodePixelWidth = width;
        bmp.StreamSource = stream;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    private static readonly Dictionary<string, BitmapImage> ArtCache = new();
    internal static BitmapImage Art(string filename)
    {
        if (ArtCache.TryGetValue(filename, out var old))
            return old;
        var img = new BitmapImage(new Uri("pack://application:,,,/KnownSky;component/Art/" + filename));
        img.Freeze();
        return ArtCache[filename] = img;
    }

    internal static string Sprite(Body body, int variant)
    {
        int count = body switch
        {
            Body.Planet => 4,
            Body.Star => 3,
            _ => 2
        };
        return body.ToString().ToLowerInvariant() + Math.Abs(variant % count) + ".png";
    }
}

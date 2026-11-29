using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KnownSky.Core;

namespace KnownSky;

public partial class LaunchScreen : UserControl
{
    private readonly Stopwatch clock = new();
    private readonly DispatcherTimer timer;
    private BitmapSource[]? film;
    private LaunchSequence? sequence;
    private Action? finished;
    private int lastFrame = -1;
    private LaunchPresentation mode;
    private bool awaitingFirstActivation;
    private Window? host;

    public LaunchScreen()
    {
        InitializeComponent();
        timer = new DispatcherTimer(DispatcherPriority.Render, Dispatcher) { Interval = TimeSpan.FromMilliseconds(27) };
        timer.Tick += Tick;
        Unloaded += (_, _) => Stop();
    }

    internal void Start(LaunchPresentation presentation, Action complete)
    {
        Stop();
        finished = complete;
        if (presentation == LaunchPresentation.Hidden) { Finish(); return; }
        sequence = new(presentation);
        mode = presentation;
        Film.Opacity = 1;
        host = Window.GetWindow(this);
        awaitingFirstActivation = host?.IsActive != true;
        if (host != null)
        {
            host.Activated += Activated;
            host.Deactivated += Suspend;
        }
        BitmapSource image = UI.Art("launch-still.png");
        if (presentation == LaunchPresentation.Film)
        {
            film ??= LoadFilm();
            image = film[0];
        }
        Film.Source = image;
        lastFrame = 0;
        Sweep.Width = presentation == LaunchPresentation.Still ? 144 : 0;
        SkipButton.Focus();
        clock.Restart();
        timer.Start();
    }

    private static BitmapSource[] LoadFilm()
    {
        var sheet = UI.Art("launch-film.png");
        int width = sheet.PixelWidth / 8, height = sheet.PixelHeight / 6;
        var frames = new BitmapSource[LaunchSequence.Frames];
        for (int i = 0; i < frames.Length; i++)
        {
            var tile = new CroppedBitmap(sheet, new Int32Rect(i % 8 * width, i / 8 * height, width, height));
            tile.Freeze();
            frames[i] = tile;
        }
        return frames;
    }

    private void Activated(object? sender, EventArgs e)
    {
        if (!awaitingFirstActivation) return;
        awaitingFirstActivation = false;
        // A window opened behind Explorer may have already played on a second screen.
        // Give the newly focused window its full flight if the opening has already passed.
        if (sequence is { Fraction: > .2 })
        {
            sequence = new LaunchSequence(mode);
            lastFrame = -1;
            Film.Opacity = 1;
            clock.Restart();
        }
        timer.Start();
    }

    private void Suspend(object? sender, EventArgs e) => sequence?.Tick(clock.Elapsed, false);
    private void Tick(object? sender, EventArgs e)
    {
        if (sequence == null) return;
        bool visible = IsVisible && host != null && host.WindowState != WindowState.Minimized;
        sequence.Tick(clock.Elapsed, visible && (awaitingFirstActivation || host!.IsActive));
        if (sequence.Frame != lastFrame && film != null)
        {
            lastFrame = sequence.Frame;
            Film.Source = film[lastFrame];
        }
        if (mode == LaunchPresentation.Film)
        {
            Sweep.Width = 144 * sequence.Fraction;
            Film.Opacity = 1 - .65 * Math.Clamp((sequence.Fraction - .89) / .11, 0, 1);
        }
        if (sequence.Done)
        {
            if (awaitingFirstActivation) timer.Stop();
            else Finish();
        }
    }

    private void SkipClick(object sender, RoutedEventArgs e) => Finish();
    internal void Finish()
    {
        var callback = finished;
        Stop();
        callback?.Invoke();
    }

    private void Stop()
    {
        finished = null;
        timer.Stop();
        clock.Stop();
        if (host != null)
        {
            host.Activated -= Activated;
            host.Deactivated -= Suspend;
        }
        host = null;
        sequence = null;
    }
}

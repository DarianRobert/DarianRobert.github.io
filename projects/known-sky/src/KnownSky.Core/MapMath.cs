namespace KnownSky.Core;

public readonly record struct Vec(double X, double Y)
{
    public static Vec operator +(Vec a, Vec b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec operator -(Vec a, Vec b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec operator *(Vec a, double s) => new(a.X * s, a.Y * s);
}

public sealed class Camera
{
    public double Zoom { get; private set; } = 1;
    public Vec Offset { get; private set; }
    public double TargetZoom { get; private set; } = 1;
    private Vec targetOffset;
    public bool InTransit => Zoom != TargetZoom || Offset != targetOffset;

    public Vec Screen(Vec world, Vec centre, double fit) => centre + Offset + world * (fit * Zoom);

    public void Fit(bool ease = false)
    {
        TargetZoom = 1;
        targetOffset = default;
        if (!ease)
            Finish();
    }

    // Start the new system at the screen position of the object we just entered or left.
    public void Travel(double startZoom, Vec startOffset, bool ease)
    {
        Zoom = startZoom;
        Offset = startOffset;
        Fit(ease);
    }

    public void Pan(Vec delta)
    {
        Offset += delta;
        TargetZoom = Zoom;
        targetOffset = Offset;
    }

    public void ZoomAt(Vec pointer, Vec centre, double factor, bool ease = false)
    {
        double next = Math.Clamp(TargetZoom * factor, .36, 5);
        // Use the displayed view to anchor this gesture, including when the pointer
        // moves between wheel ticks before a previous zoom has finished.
        targetOffset = pointer - centre - (pointer - centre - Offset) * (next / Zoom);
        TargetZoom = next;
        if (!ease)
            Finish();
    }

    public void AimAt(Vec world, double fit, bool ease)
    {
        targetOffset = world * (-fit * TargetZoom);
        if (!ease) Finish();
    }

    public void Advance(double seconds)
    {
        if (!InTransit || seconds <= 0)
            return;
        double blend = 1 - Math.Exp(-12 * seconds);
        Zoom += (TargetZoom - Zoom) * blend;
        Offset += (targetOffset - Offset) * blend;
        if (Math.Abs(TargetZoom - Zoom) < .0002 && Math.Abs(targetOffset.X - Offset.X) + Math.Abs(targetOffset.Y - Offset.Y) < .13)
            Finish();
    }

    public void Finish()
    {
        Zoom = TargetZoom;
        Offset = targetOffset;
    }
}

public sealed class MapClock
{
    private TimeSpan? last;
    public double Seconds { get; private set; }
    public void Resync() => last = null;

    public void Restore(double seconds)
    {
        Seconds = double.IsFinite(seconds) && seconds >= 0 ? seconds : 0;
        Resync();
    }

    public double Tick(TimeSpan timestamp, bool orbiting, double speed = 1)
    {
        double delta = last is TimeSpan before ? Math.Max(0, (timestamp - before).TotalSeconds) : 0;
        last = timestamp;
        // Discard a system sleep or suspended renderer's first stale timestamp.
        if (delta > .5)
            delta = 0;
        if (orbiting)
            Seconds += delta * speed;
        return delta;
    }
}

public readonly record struct Placement(Vec Position, double Orbit)
{
    public double Phase { get; } = Orbit == 0 ? 0 : OrbitLayout.AngleOf(Position);
}

public static class OrbitLayout
{
    private static readonly int[] Angles = [-52, 164, 35, 224, -8, 113];
    public const double Flattening = .56;
    public const double TiltDegrees = -10;
    private static readonly double CosTilt = Math.Cos(TiltDegrees * Math.PI / 180);
    private static readonly double SinTilt = Math.Sin(TiltDegrees * Math.PI / 180);

    public static Vec Ellipse(double radius, double radians)
    {
        double x = radius * Math.Cos(radians), y = Flattening * radius * Math.Sin(radians);
        return new(x * CosTilt - y * SinTilt, x * SinTilt + y * CosTilt);
    }

    internal static double AngleOf(Vec p) =>
        Math.Atan2((-p.X * SinTilt + p.Y * CosTilt) / Flattening, p.X * CosTilt + p.Y * SinTilt);

    public static Vec Drift(Placement place, double radians) =>
        place.Orbit == 0 || radians == 0 ? place.Position : Ellipse(place.Orbit, place.Phase + radians);

    public static Vec Extents(double radius) => new(
        radius * Math.Sqrt(CosTilt * CosTilt + Flattening * Flattening * SinTilt * SinTilt),
        radius * Math.Sqrt(SinTilt * SinTilt + Flattening * Flattening * CosTilt * CosTilt));

    public static double AngularSpeed(double radius, Body parent)
    {
        if (radius <= 0)
            return 0;
        double speed = parent switch { Body.Galaxy => .080, Body.Star => .117, _ => .18 };
        return speed * Math.Pow(160 / radius, .65);
    }

    public static Placement AtlasTrack(int index, int total)
    {
        int ring = index / 6, first = ring * 6;
        int inRing = Math.Min(6, total - first);
        double radius = 210 + ring * 160;
        double angle = -2.64 + (index - first) * Math.Tau / inRing + ring * .23;
        return new(Ellipse(radius, angle), radius);
    }

    public static Placement Place(int index, int total, bool system)
    {
        if (system && total <= 6)
        {
            double r = 124 + 65 * index;
            return new(Ellipse(r, Angles[index] * Math.PI / 180), r);
        }

        if (!system && total == 1)
            return new(default, 0);
        if (!system && total == 2)
            return new(index == 0 ? new(-145, 36) : new(155, -52), 0);
        if (!system && total <= 6)
        {
            double a = (-80 + 360.0 * index / total) * Math.PI / 180;
            return new(new(208 * Math.Cos(a), 118 * Math.Sin(a)), 0);
        }

        int band = 0, first = 0;
        while (index >= first + (band + 1) * 6)
        {
            first += (band + 1) * 6;
            band++;
        }

        int count = Math.Min(total - first, (band + 1) * 6);
        double radial = 205 + band * 143, angle = -.8 + band * .52 + (index - first) * Math.Tau / count;
        return new(Ellipse(radial, angle), system ? radial : 0);
    }
}

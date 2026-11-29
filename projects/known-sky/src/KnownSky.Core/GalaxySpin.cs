namespace KnownSky.Core;
public readonly record struct DiscTransform(double XX, double XY, double YX, double YY)
{
    public Vec Project(Vec p) => new(XX * p.X + XY * p.Y, YX * p.X + YY * p.Y);
}

public static class GalaxySpin
{
    public static double Tilt(int variant) => (Math.Abs(variant % 2) == 0 ? 13.2 : -18.7) * Math.PI / 180;
    public static double Flattening(int variant) => Math.Abs(variant % 2) == 0 ? .45 : .41;
    public static double Period(int variant) => Math.Abs(variant % 2) == 0 ? 93 : 112;
    // Undo the viewing inclination, turn the spiral in its own plane, and project it back onto the sky.
    public static DiscTransform At(int variant, double seconds)
    {
        double tilt = Tilt(variant), flat = Flattening(variant);
        double u = Math.Cos(tilt), v = Math.Sin(tilt), phase = seconds * Math.Tau / Period(variant);
        double c = Math.Cos(phase), s = Math.Sin(phase);
        return new(c + u * v * s * (1 / flat - flat), -s * (u * u / flat + v * v * flat), s * (v * v / flat + u * u * flat), c - u * v * s * (1 / flat - flat));
    }
}

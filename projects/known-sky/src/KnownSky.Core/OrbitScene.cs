namespace KnownSky.Core;

public enum MapRole { Centre, Primary, Satellite }

public sealed record MapBody(Topic Topic, Body Shape, MapRole Role, int ParentIndex,
    Placement Track, double TrackScale, double Speed, double Diameter)
{
    public double DockRadius => Diameter * (Shape == Body.Planet && Math.Abs(Topic.Variant % 4) == 2 ? .29 : Shape switch { Body.Galaxy => .24, Body.Star => .19, Body.Moon => .375, _ => .405 });
    public double OrbitRadius => Track.Orbit * TrackScale;
    public double VisibleRadius => Diameter * (Shape switch { Body.Star => .23, Body.Galaxy => .41, _ => .42 });
}

// Parents precede their children, so a single pass composes all visible orbits.
public sealed class OrbitScene
{
    public List<MapBody> Bodies { get; } = [];
    public Vec HalfSize { get; private set; }
    public bool HasOrbits { get; private set; }

    public OrbitScene(Atlas atlas, Guid? focus, Constellation? constellation)
    {
        var levels = atlas.Levels.ToDictionary(l => l.Id, l => l.Body);
        var children = atlas.Topics.ToLookup(t => t.ParentId);
        Topic? centre = constellation == null ? atlas.Find(focus) : null;
        if (centre != null)
            Add(centre, MapRole.Centre, -1, default, 1);

        var items = constellation == null ? children[centre?.Id].ToList() : Members(atlas, constellation);
        for (int i = 0; i < items.Count; i++)
        {
            var track = centre == null && constellation == null && items.Count > 1
                ? OrbitLayout.AtlasTrack(i, items.Count)
                : OrbitLayout.Place(i, items.Count, centre != null);
            double primaryScale = centre != null && levels[centre.LevelId] == Body.Galaxy ? 1.25 : 1;
            Add(items[i], MapRole.Primary, centre == null ? -1 : 0, track, primaryScale);
        }

        // Show a few real children at overview scale. Entering a system shows every direct child.
        if (constellation == null && items.Count <= 18)
        {
            int primaryCount = Bodies.Count;
            for (int i = centre == null ? 0 : 1; i < primaryCount; i++)
            {
                var parent = Bodies[i];
                var nested = children[parent.Topic.Id].ToArray();
                for (int j = 0; j < Math.Min(3, nested.Length); j++)
                {
                    var track = OrbitLayout.Place(j, nested.Length, true);
                    double radius = parent.VisibleRadius + 28 + j * 14;
                    Add(nested[j], MapRole.Satellite, i, track, radius / track.Orbit);
                }
            }
        }

        if (centre == null && constellation == null && items.Count <= 12)
        {
            int end = Bodies.Count;
            for (int i = items.Count; i < end; i++)
            {
                var star = Bodies[i];
                if (star.Shape != Body.Star) continue;
                var planets = children[star.Topic.Id].ToArray();
                for (int j = 0; j < Math.Min(2, planets.Length); j++)
                {
                    var track = OrbitLayout.Place(j, planets.Length, true);
                    Add(planets[j], MapRole.Satellite, i, track, (17 + j * 8) / track.Orbit);
                    Bodies[^1] = Bodies[^1] with { Diameter = 11 };
                }
            }
        }
        var reach = new Vec[Bodies.Count];
        double halfW = 284, halfH = 154;
        for (int i = 0; i < Bodies.Count; i++)
        {
            var body = Bodies[i];
            var p = body.Track.Position;
            Vec envelope = body.OrbitRadius > 0 ? OrbitLayout.Extents(body.OrbitRadius) : new(Math.Abs(p.X), Math.Abs(p.Y));
            reach[i] = envelope + (body.ParentIndex < 0 ? default : reach[body.ParentIndex]);
            double pad = body.VisibleRadius + (body.Role == MapRole.Satellite ? 5 : 18);
            halfW = Math.Max(halfW, reach[i].X + pad);
            halfH = Math.Max(halfH, reach[i].Y + pad);
        }
        HalfSize = new(halfW, halfH);

        void Add(Topic topic, MapRole role, int parent, Placement track, double scale)
        {
            Body shape = levels[topic.LevelId];
            double size = role == MapRole.Satellite
                ? shape switch { Body.Galaxy => 42, Body.Star => 42, Body.Planet => topic.Variant % 4 == 2 ? 29 : 21, Body.Moon => 17, _ => 15 }
                : shape switch { Body.Galaxy => 145, Body.Star => 104, Body.Planet => topic.Variant % 4 == 2 ? 82 : 66, Body.Moon => 48, _ => 43 };
            if (role == MapRole.Centre)
                size *= 1.3;
            double speed = parent >= 0 ? OrbitLayout.AngularSpeed(track.Orbit, Bodies[parent].Shape) : track.Orbit > 0 && constellation == null ? .022 : 0;
            Bodies.Add(new(topic, shape, role, parent, track, scale, speed, size));
            HasOrbits |= speed > 0 || (constellation == null && shape is Body.Galaxy or Body.Star or Body.Planet);
        }
    }

    private static List<Topic> Members(Atlas atlas, Constellation constellation)
    {
        var byId = atlas.Topics.ToDictionary(t => t.Id);
        return constellation.Members.Select(id => byId[id]).ToList();
    }

    public void PositionsAt(double seconds, Span<Vec> positions)
    {
        for (int i = 0; i < Bodies.Count; i++)
        {
            var body = Bodies[i];
            var local = OrbitLayout.Drift(body.Track, body.Speed * seconds) * body.TrackScale;
            positions[i] = body.ParentIndex < 0 ? local : positions[body.ParentIndex] + local;
        }
    }
}

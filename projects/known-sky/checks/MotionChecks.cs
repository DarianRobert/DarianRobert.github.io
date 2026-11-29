using System.Text.Json;
using KnownSky.Core;

internal static class MotionChecks
{
    internal static void Run(Action<bool, string> check)
    {
        static bool Near(Vec a, Vec b, double tolerance = 1e-7) =>
            Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < tolerance;
        static Vec[] At(OrbitScene scene, double seconds)
        {
            var points = new Vec[scene.Bodies.Count];
            scene.PositionsAt(seconds, points);
            return points;
        }

        var atlas = Sample.Create();
        var star = atlas.Find(Sample.FirstSystem)!;
        var galaxy = new OrbitScene(atlas, star.ParentId, null);
        var start = At(galaxy, 0);
        var moved = At(galaxy, 7);
        int s = galaxy.Bodies.FindIndex(b => b.Topic.Id == star.Id);
        int p = galaxy.Bodies.FindIndex(b => b.Topic.Id == Sample.FirstPlanet);
        check(galaxy.Bodies[s].ParentIndex == 0 && Near(start[0], moved[0]) && !Near(start[s], moved[s]),
            "A galaxy stays at its centre while its stars orbit");
        check(galaxy.Bodies[p].ParentIndex == s && !Near(start[p] - start[s], moved[p] - moved[s]),
            "A real planet orbits its moving star in the galaxy overview");

        var close = new OrbitScene(atlas, star.Id, null);
        int cp = close.Bodies.FindIndex(b => b.Topic.Id == Sample.FirstPlanet);
        var local = At(close, 7);
        check(Near(moved[p] - moved[s], local[cp] * galaxy.Bodies[p].TrackScale),
            "Opening a star preserves the orbital phase of its planet");
        int moon = close.Bodies.FindIndex(b => b.ParentIndex == cp && b.Shape == Body.Moon);
        check(moon >= 0 && !Near(local[moon] - local[cp], At(close, 0)[moon] - At(close, 0)[cp]),
            "A moon travels around its planet as the planet travels around the star");

        var custom = atlas.Find(Sample.FirstPlanet)!;
        for (int i = 0; i < 24; i++)
            custom = atlas.Add("Layer " + i, custom.Id);
        atlas.Add("A deeper note", custom.Id);
        var deep = new OrbitScene(atlas, custom.Id, null);
        check(deep.HasOrbits && !Near(At(deep, 0)[1], At(deep, 8)[1]),
            "Orbits follow parentage beyond the preset study levels");
        var root = new OrbitScene(atlas, null, null);
        check(root.HasOrbits && root.Bodies.Select((b,i) => b.Role != MapRole.Primary || !Near(At(root, 0)[i], At(root, 8)[i])).All(x => x),
            "Top-level galaxies travel around the atlas centre while their stars move");
        var set = new OrbitScene(atlas, null, atlas.Constellations[0]);
        check(!set.HasOrbits && At(set, 0).SequenceEqual(At(set, 15)),
            "A constellation keeps its named members in a stable arrangement");
        var empty = new OrbitScene(atlas, atlas.Topics.Last().Id, null);
        check(!empty.HasOrbits && empty.Bodies.Count == 1, "A leaf has no orbital frames to schedule");

        for (int i = 0; i < 67; i++)
            atlas.Add("Topic " + i, star.Id);
        var crowded = new OrbitScene(atlas, star.Id, null);
        check(crowded.Bodies.Count(b => b.Role == MapRole.Primary) == atlas.Children(star.Id).Count,
            "Opening a populated system includes every direct child");
        bool fits = true;
        foreach (var scene in new[] { galaxy, close, crowded })
            for (int i = 0; i < 480 && fits; i++)
            {
                var positions = At(scene, .5 * i);
                for (int j = 0; j < positions.Length; j++)
                    fits &= Math.Abs(positions[j].X) + scene.Bodies[j].VisibleRadius <= scene.HalfSize.X &&
                            Math.Abs(positions[j].Y) + scene.Bodies[j].VisibleRadius <= scene.HalfSize.Y;
            }
        check(fits, "Fit encloses bodies and satellites throughout their orbits, including many-sibling systems");

        static MapClock Simulate(int hz)
        {
            var clock = new MapClock();
            for (int i = 0; i <= 8 * hz; i++)
                clock.Tick(TimeSpan.FromSeconds((double)i / hz), true);
            return clock;
        }
        var slow = Simulate(30);
        var fast = Simulate(144);
        check(Near(At(galaxy, slow.Seconds)[p], At(galaxy, fast.Seconds)[p]) && Math.Abs(slow.Seconds - 8) < 1e-8,
            "Thirty and 144 frames per second yield the same orbit after eight seconds");
        double held = fast.Seconds;
        fast.Tick(TimeSpan.FromSeconds(8.1), false);
        fast.Resync();
        fast.Tick(TimeSpan.FromSeconds(600), true);
        fast.Tick(TimeSpan.FromSeconds(600), true);
        check(fast.Seconds == held, "Pausing, switching windows and duplicate rendering events preserve the orbital phase");
        fast.Tick(TimeSpan.FromSeconds(600.1), true);
        fast.Tick(TimeSpan.FromSeconds(800), true);
        check(Math.Abs(fast.Seconds - held - .1) < 1e-7, "Orbit motion resumes from the held position and ignores sleep gaps");

        var reopened = new MapClock();
        reopened.Restore(held);
        reopened.Tick(TimeSpan.FromSeconds(900), false);
        check(reopened.Seconds == held && Near(At(close, reopened.Seconds)[moon], At(close, held)[moon]),
            "A restored clock reproduces the saved positions, including a moving moon");

        var cam = new Camera();
        var centre = new Vec(450, 220);
        var pointer = new Vec(270, 170);
        cam.Pan(new(27, -38));
        var anchor = (pointer - centre - cam.Offset) * (1 / 1.3);
        cam.ZoomAt(pointer, centre, 1.5, true);
        cam.Advance(.035);
        check(cam.Zoom > 1 && cam.Zoom < 1.5 && Near(cam.Screen(anchor, centre, 1.3), pointer),
            "Wheel zoom moves gradually and the cursor anchor holds mid-flight");
        var another = new Vec(530, 280);
        var newAnchor = (another - centre - cam.Offset) * (1 / (1.3 * cam.Zoom));
        cam.ZoomAt(another, centre, 1.3, true);
        cam.Advance(.04);
        check(Math.Abs(cam.TargetZoom - 1.95) < 1e-8 && Near(cam.Screen(newAnchor, centre, 1.3), another),
            "Rapid wheel ticks accumulate and a moved pointer becomes the new anchor");
        var oldPosition = cam.Offset;
        cam.Pan(new(23, 7));
        check(!cam.InTransit && Near(cam.Offset, oldPosition + new Vec(23, 7)), "Dragging interrupts a camera flight at its displayed position");
        cam.Travel(.5, new(190, 70), true);
        cam.Advance(.05);
        bool flying = cam.Zoom > .5 && cam.Zoom < 1 && cam.Offset.X < 190 && cam.Offset.X > 0;
        for (int i = 0; i < 180; i++)
            cam.Advance(1.0 / 60);
        check(flying && cam.Zoom == 1 && cam.Offset == default && !cam.InTransit, "A system transition eases into its fitted view and the camera goes idle");
        cam.Travel(.5, new(190, 70), false);
        check(cam.Zoom == 1 && cam.Offset == default, "Reduced-motion navigation reaches its target immediately");

        var legacy = JsonSerializer.Deserialize<AtlasView>("""{"AnimateOrbits":false,"HideNotes":true}""");
        check(AtlasView.ReadMotion(legacy) == OrbitMode.System && AtlasView.ReadMotion(null) == OrbitMode.System &&
              !AtlasView.MotionEnabled(OrbitMode.System, false) && AtlasView.MotionEnabled(OrbitMode.System, true),
            "New and legacy default workspaces follow Windows animation preferences");
        check(AtlasView.ReadMotion(legacy! with { AnimateOrbits = true }) == OrbitMode.On &&
              AtlasView.ReadMotion(legacy with { AnimateOrbits = true, Motion = OrbitMode.System }) == OrbitMode.System &&
              !AtlasView.MotionEnabled(OrbitMode.Paused, true) && AtlasView.MotionEnabled(OrbitMode.On, false),
            "Legacy enabled motion and explicit system, animate and pause choices remain distinct");
    }
}

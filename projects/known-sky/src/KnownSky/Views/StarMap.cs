using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KnownSky.Core;

namespace KnownSky;

public sealed partial class StarMap : FrameworkElement
{
    private readonly Camera camera = new();
    private readonly MapClock clock = new();
    private readonly Dictionary<Guid, int> indices = [];
    private readonly List<(int From, int To, Pen Pen)> connections = [];
    private readonly List<(int Parent, DrawingGroup Rings)> tracks = [];
    private readonly List<Rect> occupied = [];
    private OrbitScene? scene;
    private Atlas? atlas;
    private Vec[] world = [];
    private Point[] screen = [];
    private Rect[] captions = [];
    private BitmapSource[] sprites = [];
    private FormattedText[] labels = [], activeLabels = [];
    private Guid? selected, hover, pressed, previousClick, focusId, constellationId;
    private Point down, last, pointer;
    private bool tracking, dragged, subscribed, overRocket;
    private int lastPercent = -1;
    private Window? host;
    private DrawingGroup? sky;
    private Size skySize;
    private Pen Orbit = null!, SmallOrbit = null!, GridPen = null!, LinkPen = null!, SetPen = null!, SelectPen = null!, HoverPen = null!;
    private Brush LabelSurface = null!;
    private readonly Dictionary<Guid, RevisionFlight> flights = [];
    private Dictionary<Guid, Coverage> coverage = [];
    private Rect[] rocketHits = [];
    private Guid? pressedRocket;
    public event Action<Guid>? ReviewRequested;
    public event Action<Guid>? Selected;
    public event Action<Guid>? Entered;
    public event Action? Up;
    public event Action<double>? ZoomChanged;
    public bool AnimateOrbits { get; private set; }
    public bool HasOrbits => scene?.HasOrbits == true;
    public double OrbitSeconds => clock.Seconds;
    public void RestoreTime(double seconds)
    {
        clock.Restore(seconds);
        InvalidateVisual();
    }

    private static Pen ThemePen(string key, double opacity, double width, bool dashed = false)
    {
        var paint = UI.Brush(key).Clone();
        paint.Opacity = opacity;
        var pen = new Pen(paint, width);
        if (dashed) pen.DashStyle = new DashStyle(new double[] { 4, 5 }, 0);
        pen.Freeze();
        return pen;
    }

    internal void ThemeChanged()
    {
        var oldSet=SetPen;
        Orbit=ThemePen("Soft",.35,.85); SmallOrbit=ThemePen("Mint",.37,.8);
        GridPen=ThemePen("Soft",.25,.7); LinkPen=ThemePen("Mint",.8,1.1,true);
        SetPen=ThemePen("Gold",.85,1.3,true); SelectPen=ThemePen("Gold",1,1.5); HoverPen=ThemePen("Mint",1,1.2);
        var surface=UI.Brush("Panel").Clone(); surface.Opacity=.91; surface.Freeze(); LabelSurface=surface;
        for (int i=0; i<connections.Count; i++)
        { var (from,to,pen)=connections[i]; connections[i]=(from,to,ReferenceEquals(pen,oldSet)?SetPen:LinkPen); }
        sky=null;
        CacheLabels(); CacheOrbits();
        InvalidateVisual();
    }

    internal Coverage CoverageOf(Guid id) => coverage.GetValueOrDefault(id);

    internal void RefreshRevision(bool ease = true)
    {
        if (atlas == null || scene == null) return;
        coverage = Revision.Summarise(atlas);
        if (System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(this) is MapAutomationPeer peer) peer.RevisionChanged();
        var visible = indices.Keys.ToHashSet();
        foreach (var id in flights.Keys.Where(id => !visible.Contains(id) || coverage[id].Total == 0).ToList()) flights.Remove(id);
        foreach (var id in visible)
        {
            var count = coverage[id];
            if (count.Total == 0) continue;
            if (flights.TryGetValue(id, out var flight)) flight.Aim(count.Fraction, ease && AnimateOrbits && SystemParameters.ClientAreaAnimation);
            else flights[id]=new(count.Fraction);
        }
        UpdateFrames();
        InvalidateVisual();
    }

    public StarMap()
    {
        ThemeChanged();
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        ClipToBounds = true;
        Focusable = true;
        Cursor = Cursors.ScrollAll;
        Loaded += (_, _) =>
        {
            host = Window.GetWindow(this);
            if (host != null)
            {
                host.Activated += HostChanged;
                host.Deactivated += HostChanged;
                host.StateChanged += HostChanged;
            }
            UpdateFrames();
        };
        Unloaded += (_, _) =>
        {
            if (host != null)
            {
                host.Activated -= HostChanged;
                host.Deactivated -= HostChanged;
                host.StateChanged -= HostChanged;
            }
            host = null;
            UpdateFrames();
        };
        IsVisibleChanged += (_, _) => UpdateFrames();
    }

    private void HostChanged(object? sender, EventArgs e) => UpdateFrames();

    public void SetMotion(bool enabled)
    {
        enabled = enabled && AppearanceManager.Current.OrbitSpeed > 0;
        if (AnimateOrbits != enabled)
            clock.Resync();
        AnimateOrbits = enabled;
        if (!enabled) foreach (var flight in flights.Values) flight.Aim(flight.Target, false);
        if (!EaseCamera) { camera.Finish(); cueSeconds=0; }
        UpdateFrames();
        InvalidateVisual();
    }

    private void UpdateFrames()
    {
        bool needFrames = IsLoaded && IsVisible && host is { IsActive: true } && host.WindowState != WindowState.Minimized
            && ((AnimateOrbits && HasOrbits) || camera.InTransit || cueSeconds>0 || flights.Values.Any(f => f.Moving));
        if (needFrames == subscribed)
            return;
        clock.Resync();
        if (needFrames)
            CompositionTarget.Rendering += Frame;
        else
            CompositionTarget.Rendering -= Frame;
        subscribed = needFrames;
    }

    private void Frame(object? sender, EventArgs e)
    {
        double dt = clock.Tick(((RenderingEventArgs)e).RenderingTime, AnimateOrbits && HasOrbits, AppearanceManager.Current.OrbitSpeed);
        if (dt > 0)
        {
            if(cueSeconds>0 && cueTarget is Guid id && indices.TryGetValue(id,out int at))
            {
                cueSeconds=Math.Max(0,cueSeconds-dt);
                scene!.PositionsAt(clock.Seconds,world);
                camera.AimAt(world[at],BaseScale,true);
            }
            camera.Advance(dt);
            foreach (var flight in flights.Values) flight.Advance(dt);
            NotifyZoom();
            InvalidateVisual();
        }
        UpdateFrames();
    }

    private Vec Centre => new(ActualWidth / 2, ActualHeight / 2 - 6);
    private double BaseScale => scene == null ? 1 : Math.Clamp(
        Math.Min((ActualWidth - 32) / (2 * scene.HalfSize.X), (ActualHeight - 48) / (2 * scene.HalfSize.Y)), .01, 1.9);
    private double Scale => BaseScale * camera.Zoom;
    private bool EaseCamera => IsLoaded && IsVisible && ActualWidth > 0 && SystemParameters.ClientAreaAnimation && AppearanceManager.Current.CameraEasing;

    public void Scene(Atlas data, Guid? focus, Guid? pick, Constellation? set, bool reset)
    {
        Guid? shared = null;
        Vec oldPosition = default;
        double oldDiameter = 0;
        bool navigation = reset && ReferenceEquals(data, atlas) && scene != null && (focus != focusId || set?.Id != constellationId);
        if (navigation && scene != null && EaseCamera)
        {
            shared = focus is Guid to && indices.ContainsKey(to) ? to : focusId ?? pick;
            if (shared is Guid id && indices.TryGetValue(id, out int old))
            {
                oldPosition = camera.Screen(world[old], Centre, BaseScale);
                oldDiameter = scene.Bodies[old].Diameter * Scale;
            }
        }

        if (!ReferenceEquals(atlas,data)) flights.Clear();
        atlas = data;
        focusId = focus;
        constellationId = set?.Id;
        selected = pick;
        previousClick = null;
        SetHover(null);
        scene = new(data, focus, set);
        indices.Clear();
        int count = scene.Bodies.Count;
        world = new Vec[count];
        screen = new Point[count];
        captions = new Rect[count];
        rocketHits = new Rect[count];
        Array.Fill(rocketHits, Rect.Empty);
        Array.Fill(captions, Rect.Empty);
        sprites = new BitmapSource[count];
        for (int i = 0; i < count; i++)
        {
            var body = scene.Bodies[i];
            indices[body.Topic.Id] = i;
            sprites[i] = UI.Art(UI.Sprite(body.Shape, body.Topic.Variant));
        }
        RefreshRevision(false);
        PrepareNavigation(set);
        CacheLabels();
        CacheOrbits();
        RefreshConnections();

        scene.PositionsAt(clock.Seconds, world);
        if (reset)
        {
            if (oldDiameter > 0 && shared is Guid sharedId && indices.TryGetValue(sharedId, out int index))
            {
                double start = Math.Clamp(oldDiameter / (scene.Bodies[index].Diameter * BaseScale), .36, 4);
                camera.Travel(start, oldPosition - Centre - world[index] * (BaseScale * start), EaseCamera);
            }
            else if (navigation && EaseCamera)
                camera.Travel(.92, default, true);
            else
                camera.Fit();
        }
        ProjectBodies();
        NotifyZoom();
        UpdateFrames();
        InvalidateVisual();

    }

    private void CacheLabels()
    {
        groupLabels.Clear();
        statusLabels.Clear();
        if (scene == null)
            return;
        int count = scene.Bodies.Count;
        labels = new FormattedText[count];
        activeLabels = new FormattedText[count];
        for (int i = 0; i < count; i++)
        {
            var body = scene.Bodies[i];
            string title = body.Topic.Title;
            if (title.Length > 30)
                title = title[..28] + "…";
            if (routeOrder.TryGetValue(body.Topic.Id,out int stop)) title = stop + ". " + title;
            bool central = body.Role == MapRole.Centre;
            double size = central ? 17 : body.Role == MapRole.Satellite ? 13 : 15;
            labels[i] = Format(title, size, central, UI.Brush("Ink"));
            activeLabels[i] = Format(title, size, central, UI.Brush("Gold"));
        }
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        CacheLabels();
        InvalidateVisual();
    }

    private FormattedText Format(string text, double size, bool bold, Brush ink) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(UI.Font("Sans"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
            size, ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private void CacheOrbits()
    {
        tracks.Clear();
        if (scene == null)
            return;
        foreach (var group in scene.Bodies.Where(b => b.OrbitRadius > 0).GroupBy(b => b.ParentIndex))
        {
            var drawing = new DrawingGroup();
            using (var dc = drawing.Open())
            {
                dc.PushTransform(new RotateTransform(OrbitLayout.TiltDegrees));
                foreach (var body in group.DistinctBy(b => b.OrbitRadius))
                {
                    double radius = body.OrbitRadius;
                    dc.DrawEllipse(null, body.Role == MapRole.Satellite ? SmallOrbit : Orbit, new(0, 0), radius, radius * OrbitLayout.Flattening);
                }
                dc.Pop();
            }
            drawing.Freeze();
            tracks.Add((group.Key, drawing));
        }
    }

    public void Highlight(Guid? id)
    {
        selected = id;
        if (System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(this) is MapAutomationPeer peer) peer.SelectionChanged(id);
        InvalidateVisual();
    }

    public void Fit()
    {
        camera.Fit(EaseCamera);
        CameraChanged();
    }

    internal void Arrive()
    {
        if (!AnimateOrbits || !EaseCamera || scene?.Bodies.Count is not > 0) return;
        camera.Travel(.86, default, true);
        CameraChanged();
    }

    public void StepZoom(double factor) => SetZoom(new(Centre.X, Centre.Y), factor);
    private void SetZoom(Point at, double factor)
    {
        camera.ZoomAt(new(at.X, at.Y), Centre, factor, EaseCamera);
        CameraChanged();
    }

    private void CameraChanged()
    {
        NotifyZoom();
        UpdateFrames();
        InvalidateVisual();
    }

    private void NotifyZoom()
    {
        int percent = (int)Math.Round(camera.Zoom * 100);
        if (lastPercent != percent)
        {
            lastPercent = percent;
            ZoomChanged?.Invoke(camera.Zoom);
        }
    }

    private void ProjectBodies()
    {
        var origin = Centre + camera.Offset;
        double scale = Scale;
        for (int i = 0; i < world.Length; i++)
            screen[i] = new(origin.X + world[i].X * scale, origin.Y + world[i].Y * scale);
    }

    private DrawingGroup BackgroundDrawing(Size size)
    {
        if (sky != null && skySize == size)
            return sky;
        skySize = size;
        sky = new DrawingGroup();
        using (var dc = sky.Open())
        {
            dc.DrawRectangle(UI.Brush("Page"), null, new Rect(size));
            if (!AppearanceManager.DecorativeSky)
            {
                return sky;
            }
            var image = UI.Art("space.jpg");
            double cover = Math.Max(size.Width / image.PixelWidth, size.Height / image.PixelHeight);
            double w = image.PixelWidth * cover, h = image.PixelHeight * cover;
            if (!AppearanceManager.Daylight)
            {
                dc.PushOpacity(AppearanceManager.Current.Mode == AppearanceMode.Dark ? .94 : .37);
                dc.DrawImage(image, new Rect((size.Width-w)/2,(size.Height-h)/2,w,h));
                dc.Pop();
            }
            var speck = UI.Brush("Soft");
            var random = new Random(1977);
            dc.PushOpacity(AppearanceManager.Daylight ? .5 : .23);
            for (int i=0; i<390; i++)
            {
                double r = i % 9 == 0 ? 1.05 : .55;
                dc.DrawEllipse(speck,null,new Point(random.NextDouble()*size.Width, random.NextDouble()*size.Height),r,r);
            }
            dc.Pop();
            for (double x = 33; x < size.Width; x += 106)
                for (double y = 35; y < size.Height; y += 106)
                {
                    dc.DrawLine(GridPen, new(x - 3, y), new(x + 3, y));
                    dc.DrawLine(GridPen, new(x, y - 3), new(x, y + 3));
                }
        }
        sky.Freeze();
        return sky;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var bounds = new Rect(RenderSize);
        if (bounds.Width < 1 || bounds.Height < 1)
            return;
        dc.DrawDrawing(BackgroundDrawing(RenderSize));
        if (scene == null)
            return;
        scene.PositionsAt(clock.Seconds, world);
        ProjectBodies();
        double scale = Scale;
        if (AppearanceManager.DecorativeSky && scene.Bodies.Count > 0 && scene.Bodies[0] is { Role: MapRole.Centre, Shape: Body.Galaxy })
        {
            double size = 550 * scale;
            dc.PushOpacity(.19);
            dc.PushTransform(Disc(scene.Bodies[0],screen[0],clock.Seconds));
            dc.DrawImage(sprites[0], Square(screen[0], size));
            dc.Pop();
            dc.Pop();
        }
        foreach (var (parent, rings) in tracks)
        {
            var at = parent >= 0 ? screen[parent] : new Point(Centre.X + camera.Offset.X, Centre.Y + camera.Offset.Y);
            dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, at.X, at.Y));
            dc.DrawDrawing(rings);
            dc.Pop();
        }
        UpdateGroups();
        foreach (var (a, b, pen) in connections)
            if(!folded.Contains(a) && !folded.Contains(b)) dc.DrawLine(pen, screen[a], screen[b]);

        // Hit testing uses this frame's projected sprites and the last displayed captions.
        if (IsMouseOver && !tracking)
            SetHover(Hit(pointer));
        Array.Fill(rocketHits, Rect.Empty);
        for (int i = 0; i < scene.Bodies.Count; i++)
        {
            var body = scene.Bodies[i];
            if(folded.Contains(i))continue;
            var rect = Square(screen[i], body.Diameter * scale);
            if (!bounds.IntersectsWith(rect))
                continue;
            if (body.Shape == Body.Planet)
                PlanetArt.Draw(dc,body.Topic.Variant,clock.Seconds,rect,subjectArt[body.Topic.Id]);
            else if (body.Shape == Body.Galaxy || body.Shape == Body.Star)
            {
                dc.PushTransform(body.Shape == Body.Galaxy ? Disc(body, screen[i],clock.Seconds) : new RotateTransform(clock.Seconds*3.3%360,screen[i].X,screen[i].Y));
                dc.DrawImage(sprites[i],rect);
                dc.Pop();
            }
            else dc.DrawImage(sprites[i], rect);
            if ((body.Role==MapRole.Centre || body.Topic.ParentId==null || body.Topic.Id==selected) && subjectArt.TryGetValue(body.Topic.Id,out var art))
            {
                double size=Math.Clamp(body.Diameter*scale*.22,13,28);
                dc.DrawImage(SubjectBadge.Get(art),Square(new(screen[i].X-body.VisibleRadius*scale*.76, screen[i].Y-body.VisibleRadius*scale*.65),size));
            }
            if (body.Topic.Id == selected || body.Topic.Id == hover)
                Reticle(dc, screen[i], body.VisibleRadius * scale + 5, body.Topic.Id == selected ? SelectPen : HoverPen);
        }

        for (int i = 0; i < scene.Bodies.Count; i++)
        {
            var body=scene.Bodies[i];
            if (folded.Contains(i) || !flights.TryGetValue(body.Topic.Id,out var flight) ||
                (body.Role==MapRole.Satellite && body.Topic.Id!=selected && body.Diameter*scale<34)) continue;
            double shipScale=Math.Clamp(.88*Math.Sqrt(scale), .58, 1.5);
            Vec offset=RevisionFlight.Foot(flight.Progress,clock.Seconds,body.DockRadius*scale);
            Point feet = new(screen[i].X+offset.X,screen[i].Y+offset.Y);
            Point centre=new(feet.X+4.8*shipScale, feet.Y-6.4*shipScale);
            rocketHits[i]=Square(centre, Math.Max(16,20*shipScale));
            if (bounds.IntersectsWith(rocketHits[i])) RocketArt.Draw(dc,feet,shipScale,flight.Progress,clock.Seconds);
        }
        DrawCue(dc);
        occupied.Clear();
        DrawGroupBadges(dc,bounds);
        Array.Fill(captions, Rect.Empty);
        if (selected is Guid sel && indices.TryGetValue(sel, out int selectedIndex))
            Caption(selectedIndex);
        if (hover is Guid h && indices.TryGetValue(h, out int hoverIndex) && h != selected)
            Caption(hoverIndex);
        int captionBudget = Math.Max(12, (int)(bounds.Width * bounds.Height / 2100));
        for (int i = 0; i < scene.Bodies.Count && occupied.Count < captionBudget; i++)
        {
            var body = scene.Bodies[i];
            if (!folded.Contains(i) && (body.Role != MapRole.Satellite || camera.Zoom>=1.85) && body.Topic.Id != selected && body.Topic.Id != hover &&
                (body.Role == MapRole.Centre || scene.Bodies.Count < 28 || camera.Zoom >= .65))
                Caption(i);
        }
        if (scene.Bodies.Count == 0)
        {
            var hint = Format("Create a galaxy to begin", 22, true, UI.Brush("Soft"));
            dc.DrawText(hint, new((bounds.Width - hint.Width) / 2, (bounds.Height - hint.Height) / 2));
        }

        void Caption(int i)
        {
            var body = scene.Bodies[i];
            var at = screen[i];
            double r = body.VisibleRadius * scale;
            if (folded.Contains(i) || !bounds.Contains(at))
                return;
            var text = selected == body.Topic.Id ? activeLabels[i] : labels[i];
            double width = text.Width + 14, height = text.Height + 3;
            Rect rect = default;
            bool Place(double x, double y)
            {
                rect = new Rect(Math.Clamp(x, 2, Math.Max(2, bounds.Width-width-2)),
                    Math.Clamp(y, 1, Math.Max(1, bounds.Height-height-1)), width, height);
                return !Overlap(rect);
            }
            bool found = Place(at.X-width/2, at.Y+r+7) || Place(at.X-width/2, at.Y-r-height-6) ||
                Place(at.X+r+8, at.Y-height/2) || Place(at.X-r-width-8, at.Y-height/2);
            if (!found && (body.Topic.Id == selected || body.Topic.Id == hover))
            {
                for (double y=2; y+height<=bounds.Height && !found; y+=height+2)
                    found = Place(at.X-width/2,y);
            }
            if (!found && body.Topic.Id!=selected) return;
            occupied.Add(rect);
            captions[i] = rect;
            dc.DrawRoundedRectangle(LabelSurface, null, rect, 4, 4);
            dc.DrawText(text, new(rect.Left + 7, rect.Top + 1));
            if (coverage.TryGetValue(body.Topic.Id, out var status) && status.Total > 0)
            {
                var mark=StatusLabel(status,selected==body.Topic.Id);
                double markX=Math.Clamp(rect.X,1,Math.Max(1,bounds.Width-mark.Width-10));
                double markY=rect.Bottom+mark.Height+5<bounds.Height?rect.Bottom+1:Math.Max(1,rect.Top-mark.Height-4);
                var markRect=new Rect(markX,markY,mark.Width+9,mark.Height+3);
                if (selected != body.Topic.Id && Overlap(markRect)) return;
                dc.DrawRoundedRectangle(LabelSurface,null,markRect,3,3);dc.DrawText(mark,new(markX+4,markY));
                occupied.Add(markRect);
            }
        }
    }

    private bool Overlap(Rect rect)
    {
        foreach (var other in occupied)
            if (other.IntersectsWith(rect))
                return true;
        return false;
    }

    private static MatrixTransform Disc(MapBody body, Point centre, double time)
    {
        var m=GalaxySpin.At(body.Topic.Variant,time);
        return new MatrixTransform(m.XX,m.YX,m.XY,m.YY,
            centre.X-m.XX*centre.X-m.XY*centre.Y, centre.Y-m.YX*centre.X-m.YY*centre.Y);
    }

    private static Rect Square(Point at, double d) => new(at.X - d / 2, at.Y - d / 2, d, d);

    private static void Reticle(DrawingContext dc, Point at, double radius, Pen pen)
    {
        double size = Math.Clamp(radius * .26, 4, 10);
        foreach (int x in Signs)
            foreach (int y in Signs)
            {
                var corner = new Point(at.X + x * radius, at.Y + y * radius);
                dc.DrawLine(pen, corner, new(corner.X - x * size, corner.Y));
                dc.DrawLine(pen, corner, new(corner.X, corner.Y - y * size));
            }
    }
    private static readonly int[] Signs = [-1, 1];

    private Guid? RocketHit(Point at)
    {
        if (scene != null)
            for (int i=rocketHits.Length-1; i>=0; i--)
                if (!rocketHits[i].IsEmpty && rocketHits[i].Contains(at)) return scene.Bodies[i].Topic.Id;
        return null;
    }

    private Guid? Hit(Point at)
    {
        if (scene == null)
            return null;
        if (RocketHit(at) is Guid rocket) return rocket;
        int closest = -1;
        double nearest = double.PositiveInfinity, scale = Scale;
        for (int i = 0; i < screen.Length; i++)
        {
            if (folded.Contains(i))continue;
            if (captions[i].Contains(at))
                return scene.Bodies[i].Topic.Id;
            double radius = Math.Max(scene.Bodies[i].Role == MapRole.Satellite ? 8 : 13, scene.Bodies[i].VisibleRadius * scale + 4);
            double distance = (screen[i] - at).LengthSquared;
            if (distance <= radius * radius && distance < nearest)
            {
                closest = i;
                nearest = distance;
            }
        }
        return closest < 0 ? null : scene.Bodies[closest].Topic.Id;
    }

    private void SetHover(Guid? next)
    {
        bool rocket = next.HasValue && RocketHit(pointer) == next;
        if (hover == next && overRocket == rocket) return;
        if (hover != next) { wheel.Reset(); wheelHint=""; }
        overRocket = rocket;
        hover = next;
        ToolTip = next is Guid id && scene != null && indices.TryGetValue(id, out int index) ? scene.Bodies[index].Topic.Title : null;
        if (rocket && next is Guid target && coverage.TryGetValue(target, out var progress))
            ToolTip = $"Revise · {ToolTip} · {progress.Description} · {progress.Covered}/{progress.Total} covered";
        UpdateHint();
        Cursor = next.HasValue ? Cursors.Hand : Cursors.ScrollAll;
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        pointer = e.GetPosition(this);
        WheelAt(pointer,e.Delta);
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        down = last = pointer = e.GetPosition(this);
        cueSeconds=0; wheel.Reset(); wheelHint="";cueText="";UpdateHint();
        foreach(var (area,members) in groupHits)
            if(area.Contains(down))
            {
                GroupRequested?.Invoke(members); e.Handled=true;return;
            }
        dragged = false;
        pressedRocket = RocketHit(down);
        pressed = Hit(down);
        if (e.ClickCount == 2 && (previousClick ?? pressed) is Guid hit && indices.ContainsKey(hit))
        {
            // Windows recognised a double-click even if the object moved between presses.
            Entered?.Invoke(hit);
            previousClick = pressed = null;
        }
        else
        {
            tracking = true;
            CaptureMouse();
        }
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        pointer = e.GetPosition(this);
        if (tracking && e.LeftButton == MouseButtonState.Pressed)
        {
            if (!dragged && (pointer - down).Length < 4)
                return;
            dragged = true;
            camera.Pan(new(pointer.X - last.X, pointer.Y - last.Y));
            last = pointer;
            Cursor = Cursors.SizeAll;
            CameraChanged();
        }
        else
        {
            SetHover(Hit(pointer));
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!tracking)
            return;
        var clicked = dragged ? null : pressed;
        var review = dragged ? null : pressedRocket;
        pressedRocket = null;
        previousClick = clicked;
        tracking = false;
        ReleaseMouseCapture();
        pointer = e.GetPosition(this);
        Cursor = hover.HasValue ? Cursors.Hand : Cursors.ScrollAll;
        if (review is Guid topicId) ReviewRequested?.Invoke(topicId);
        else if (clicked is Guid id) Selected?.Invoke(id);
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        tracking = false;
        pressed = null;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        SetHover(null);
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.Key)
        {
            case Key.Home: Fit(); break;
            case Key.OemPlus:
            case Key.Add: StepZoom(1.2); break;
            case Key.OemMinus:
            case Key.Subtract: StepZoom(1 / 1.2); break;
            case Key.Back: Up?.Invoke(); break;
            case Key.R:
                if(selected is Guid target) ReviewRequested?.Invoke(target);
                break;
            case Key.Enter:
                if (selected is Guid id)
                    Entered?.Invoke(id);
                break;
            case Key.Left:
            case Key.Right:
                if (scene is { Bodies.Count: > 0 })
                {
                    int i = selected is Guid sel && indices.TryGetValue(sel, out int at) ? at : -1;
                    int count = scene.Bodies.Count;
                    int next = i < 0 ? (e.Key == Key.Right ? 0 : count - 1) : (i + (e.Key == Key.Right ? 1 : -1) + count) % count;
                    ChooseBody(scene.Bodies[next].Topic.Id);
                }
                break;
            default: return;
        }
        e.Handled = true;
    }
}

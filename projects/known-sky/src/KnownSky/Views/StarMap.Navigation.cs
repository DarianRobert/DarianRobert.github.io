using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KnownSky.Core;

namespace KnownSky;
public sealed partial class StarMap
{
    private readonly Dictionary<int, FormattedText> groupLabels = [];
    private readonly Dictionary<(Coverage State, bool Detailed), FormattedText> statusLabels = [];

    private FormattedText StatusLabel(Coverage status, bool detailed)
    {
        var key = (status, detailed);
        if (statusLabels.TryGetValue(key, out var existing)) return existing;
        string caption = status.Landed ? "✓" : status.Covered > 0 ? "↗" : "○";
        if (detailed) caption += $" {status.Description} · {status.Covered}/{status.Total}";
        return statusLabels[key] = Format(caption, 11, true, UI.Brush(status.Landed ? "Mint" : "Gold"));
    }
    private readonly WheelNavigation wheel = new();
    private readonly List<(Rect Area, List<Guid> Members)> groupHits = [];
    private readonly Dictionary<int, List<Guid>> groups = [];
    private readonly HashSet<int> folded = [];
    private readonly Dictionary<Guid, SubjectArt> subjectArt = [];
    private Dictionary<Guid, int> routeOrder = [];
    private HashSet<Guid> hasChildren = [];
    private Guid? cueTarget, cueOther;
    private double cueSeconds;
    private string cueText = "";
    private string hint = "";
    private string wheelHint = "";
    private long previewUntil;
    private int previewDirection;
    private int[] primary = [];
    private (int Size, Guid? Selected) groupState = (-1, null);
    internal event Action<string>? HintChanged;
    internal event Action<IReadOnlyList<Guid>>? GroupRequested;
    internal const string DefaultHint = "Drag to pan · Scroll to zoom · Double-click to explore";
    internal void RefreshConnections()
    {
        connections.Clear();
        if (atlas == null)
            return;
        void Add(Guid from, Guid to, Pen pen)
        {
            if (indices.TryGetValue(from, out int a) && indices.TryGetValue(to, out int b))
                connections.Add((a, b, pen));
        }

        if (cueOther.HasValue && !atlas.Links.Any(l => l.From == cueTarget && l.To == cueOther))
            cueOther = null;
        foreach (var link in atlas.Links)
            Add(link.From, link.To, LinkPen);
        foreach (var c in atlas.Constellations.Where(c => constellationId == null || c.Id == constellationId))
            for (int i = 1; i < c.Members.Count; i++)
                Add(c.Members[i - 1], c.Members[i], SetPen);
        InvalidateVisual();
    }

    private void PrepareNavigation(Constellation? set)
    {
        cueTarget = null;
        cueOther = null;
        cueSeconds = 0;
        cueText = "";
        wheelHint = "";
        wheel.Reset();
        previewUntil = 0;
        groupHits.Clear();
        groups.Clear();
        folded.Clear();
        groupState = (-1, null);
        primary = scene!.Bodies.Select((b, i) => (b, i)).Where(x => x.b.Role == MapRole.Primary).Select(x => x.i).ToArray();
        var children = atlas!.Topics.ToLookup(t => t.ParentId);
        hasChildren = children.Where(g => g.Key.HasValue).Select(g => g.Key!.Value).ToHashSet();
        subjectArt.Clear();
        var todo = new Stack<(Topic Topic, SubjectArt Art)>();
        foreach (var root in children[null ])
            todo.Push((root, SubjectArt.For(root)));
        while (todo.TryPop(out var item))
        {
            if (indices.ContainsKey(item.Topic.Id))
                subjectArt[item.Topic.Id] = item.Art;
            foreach (var child in children[item.Topic.Id])
                todo.Push((child, item.Art));
        }

        routeOrder = set?.Members.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i + 1) ?? [];
        UpdateHint();
        if (UIElementAutomationPeer.FromElement(this)is MapAutomationPeer peer)
            peer.SceneChanged();
    }

    private void UpdateGroups()
    {
        int size = MapDetail.GroupSize(primary.Length, camera.Zoom);
        if (groupState == (size, selected))
            return;
        groupState = (size, selected);
        folded.Clear();
        groups.Clear();
        if (size <= 1 || scene == null)
            return;
        foreach (var chunk in primary.Chunk(size))
        {
            if (chunk.Length < 2)
                continue;
            var members = chunk.Skip(1).Where(i => scene.Bodies[i].Topic.Id != selected).ToList();
            if (members.Count == 0)
                continue;
            groups[chunk[0]] = members.Select(i => scene.Bodies[i].Topic.Id).ToList();
            folded.UnionWith(members);
        }
    }

    private void DrawGroupBadges(DrawingContext dc, Rect bounds)
    {
        groupHits.Clear();
        foreach (var(leader, members)in groups)
        {
            var at = screen[leader];
            if (!bounds.Contains(at))
                continue;
            if (!groupLabels.TryGetValue(members.Count, out var label))
                groupLabels[members.Count] = label = Format("+" + members.Count, 12, true, UI.Brush("Mint"));
            double x = Math.Clamp(at.X + scene!.Bodies[leader].VisibleRadius * Scale + 4, 1, Math.Max(1, bounds.Width - label.Width - 13));
            var rect = new Rect(x, Math.Clamp(at.Y - 9, 1, Math.Max(1, bounds.Height - 21)), label.Width + 12, 20);
            dc.DrawRoundedRectangle(LabelSurface, HoverPen, rect, 4, 4);
            dc.DrawText(label, new(x + 6, rect.Y + 1));
            occupied.Add(rect);
            groupHits.Add((rect, members));
        }
    }

    internal void ActionCue(Guid id, string action, Guid? other = null)
    {
        if (scene == null || !indices.TryGetValue(id, out int i))
            return;
        cueTarget = id;
        cueOther = other;
        cueText = action + " · " + scene.Bodies[i].Topic.Title;
        wheelHint = "";
        cueSeconds = EaseCamera ? 1.4 : 0;
        scene.PositionsAt(clock.Seconds, world);
        camera.AimAt(world[i], BaseScale, EaseCamera);
        UpdateHint();
        CameraChanged();
    }

    private void DrawCue(DrawingContext dc)
    {
        if (cueSeconds <= 0 || cueTarget is not Guid id || !indices.TryGetValue(id, out int i))
            return;
        double t = 1 - cueSeconds / 1.4;
        double radius = scene!.Bodies[i].VisibleRadius * Scale + 8 + 13 * t;
        dc.PushOpacity(Math.Clamp(1 - t, .05, 1));
        dc.DrawEllipse(null, SelectPen, screen[i], radius, radius);
        if (cueOther is Guid other && indices.TryGetValue(other, out int j))
            dc.DrawLine(SelectPen, screen[i], screen[j]);
        dc.Pop();
    }

    internal void Touchdown(Guid id, double before)
    {
        if (coverage.TryGetValue(id, out var progress) && progress.Landed)
        {
            var flight = new RevisionFlight(before);
            flight.Aim(1, EaseCamera);
            flights[id] = flight;
            ActionCue(id, $"✓ Landed · {progress.Covered}/{progress.Total} covered");
        }
    }

    private void UpdateHint()
    {
        string next = wheelHint.Length > 0 ? wheelHint : cueText;
        if (next.Length == 0 && hover is Guid id && id != focusId && hasChildren.Contains(id) && atlas?.Find(id)is Topic topic)
            next = "Scroll in to enter " + topic.Title;
        if (next.Length == 0)
            next = DefaultHint;
        if (next == hint)
            return;
        hint = next;
        HintChanged?.Invoke(next);
    }

    private void WheelAt(Point at, int delta)
    {
        if (delta == 0 || (Math.Sign(delta) == previewDirection && Environment.TickCount64 < previewUntil))
            return;
        var prefs = AppearanceManager.Current;
        double factor = Math.Pow(prefs.WheelFactor, delta / 120d);
        var hit = Hit(at);
        Guid? into = hit is Guid id && id != focusId && hasChildren.Contains(id) ? id : null;
        Guid? outOf = focusId ?? constellationId;
        var action = wheel.Step(delta > 0, camera.TargetZoom * factor, into, outOf, prefs.EnterZoom, prefs.LeaveZoom);
        cueText = "";
        cueSeconds = 0;
        switch (action)
        {
            case WheelAction.Enter:
                Entered?.Invoke(into!.Value);
                return;
            case WheelAction.Leave:
                Up?.Invoke();
                return;
            case WheelAction.PreviewEnter:
                wheelHint = "Next scroll enters " + atlas!.Find(into)!.Title;
                break;
            case WheelAction.PreviewLeave:
                var parent = atlas?.Find(atlas.Find(focusId)?.ParentId);
                wheelHint = "Next scroll returns to " + (parent?.Title ?? "your galaxies");
                break;
            default:
                wheelHint = "";
                SetZoom(at, factor);
                break;
        }

        if (action is WheelAction.PreviewEnter or WheelAction.PreviewLeave)
        {
            previewUntil = Environment.TickCount64 + 180;
            previewDirection = Math.Sign(delta);
        }

        UpdateHint();
        InvalidateVisual();
    }

    internal void ChooseBody(Guid id, bool alwaysCentre = false)
    {
        if (scene == null || !indices.TryGetValue(id, out int i))
            return;
        bool hidden = folded.Contains(i) || !new Rect(RenderSize).Contains(screen[i]);
        Selected?.Invoke(id);
        if (hidden || alwaysCentre)
        {
            scene.PositionsAt(clock.Seconds, world);
            camera.AimAt(world[i], BaseScale, EaseCamera);
            CameraChanged();
        }
    }

    internal int VisibleConnectionCount => connections.Count;
}

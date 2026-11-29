using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using KnownSky.Core;

namespace KnownSky;
public sealed partial class StarMap
{
    protected override AutomationPeer OnCreateAutomationPeer() => new MapAutomationPeer(this);
    internal IEnumerable<Guid> ObjectIds => scene?.Bodies.Select(b => b.Topic.Id) ?? Enumerable.Empty<Guid>();
    internal Guid? SelectedObject => selected;

    internal string ObjectDescription(Guid id)
    {
        if (atlas?.Find(id)is not Topic topic)
            return "";
        var count = CoverageOf(id);
        return $"{topic.Title}, {atlas.LevelOf(topic).Name}, {count.Description}, {count.Covered} of {count.Total} questions covered";
    }

    internal Rect ObjectBounds(Guid id)
    {
        if (!IsLoaded || !IsVisible || scene == null || !indices.TryGetValue(id, out int i) || folded.Contains(i))
            return Rect.Empty;
        var rect = Square(screen[i], Math.Max(14, scene.Bodies[i].VisibleRadius * 2 * Scale));
        rect.Intersect(new Rect(RenderSize));
        if (rect.IsEmpty)
            return Rect.Empty;
        return new Rect(PointToScreen(rect.TopLeft), PointToScreen(rect.BottomRight));
    }

    internal void OpenAccessible(Guid id)
    {
        if (indices.ContainsKey(id))
            Entered?.Invoke(id);
    }

    internal void ReviseAccessible(Guid id)
    {
        if (CoverageOf(id).Total > 0)
            ReviewRequested?.Invoke(id);
    }
}

internal sealed class MapAutomationPeer : FrameworkElementAutomationPeer, ISelectionProvider
{
    private readonly StarMap map;
    private readonly Dictionary<Guid, BodyPeer> items = [];
    internal MapAutomationPeer(StarMap map) : base(map)
    {
        this.map = map;
    }

    protected override string GetClassNameCore() => "StudyMap";
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.List;
    protected override List<AutomationPeer> GetChildrenCore() => map.ObjectIds.Select(id => (AutomationPeer)Item(id)).ToList();
    public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.Selection ? this : base.GetPattern(pattern);
    internal IRawElementProviderSimple Provider => ProviderFromPeer(this);

    private BodyPeer Item(Guid id) => items.TryGetValue(id, out var peer) ? peer : items[id] = new BodyPeer(map, this, id);
    internal void SceneChanged()
    {
        var current = map.ObjectIds.ToHashSet();
        foreach (var old in items.Keys.Where(id => !current.Contains(id)).ToArray())
            items.Remove(old);
        ResetChildrenCache();
        InvalidatePeer();
        if (ListenerExists(AutomationEvents.StructureChanged))
            RaiseAutomationEvent(AutomationEvents.StructureChanged);
    }

    internal void RevisionChanged()
    {
        foreach (var item in items.Values)
            item.RefreshCoverage();
    }

    internal void SelectionChanged(Guid? id)
    {
        if (id is Guid target && ListenerExists(AutomationEvents.SelectionItemPatternOnElementSelected))
            Item(target).RaiseAutomationEvent(AutomationEvents.SelectionItemPatternOnElementSelected);
        if (id is Guid focus && map.IsKeyboardFocused && ListenerExists(AutomationEvents.AutomationFocusChanged))
            Item(focus).RaiseAutomationEvent(AutomationEvents.AutomationFocusChanged);
    }

    public bool CanSelectMultiple => false;
    public bool IsSelectionRequired => false;

    public IRawElementProviderSimple[] GetSelection() => map.SelectedObject is Guid id ? [ProviderFromPeer(Item(id))] : [];
}

// These peers represent drawn bodies. Each keeps the topic id stable while the body moves.
internal sealed class BodyPeer : FrameworkElementAutomationPeer, ISelectionItemProvider, IInvokeProvider, IScrollItemProvider
{
    private readonly StarMap map;
    private readonly MapAutomationPeer parent;
    private readonly Guid id;
    private string lastName;
    internal BodyPeer(StarMap map, MapAutomationPeer parent, Guid id) : base(map)
    {
        this.map = map;
        this.parent = parent;
        this.id = id;
        lastName = map.ObjectDescription(id);
    }

    internal void RefreshCoverage()
    {
        string name = map.ObjectDescription(id);
        if (name == lastName)
            return;
        if (ListenerExists(AutomationEvents.PropertyChanged))
            RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, lastName, name);
        lastName = name;
        ResetChildrenCache();
        InvalidatePeer();
    }

    protected override string GetNameCore() => map.ObjectDescription(id);
    protected override string GetClassNameCore() => "StudyObject";
    protected override string GetAutomationIdCore() => "topic-" + id.ToString("N");
    protected override string GetHelpTextCore() => "Select to read notes. Enter opens the system. R starts revision. The Revise action is available for topics with questions.";
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;
    protected override Rect GetBoundingRectangleCore() => map.ObjectBounds(id);
    protected override Point GetClickablePointCore()
    {
        var rect = GetBoundingRectangleCore();
        return rect.IsEmpty ? new Point(double.NaN, double.NaN) : new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
    }

    protected override bool IsOffscreenCore() => GetBoundingRectangleCore().IsEmpty;
    protected override bool HasKeyboardFocusCore() => map.IsKeyboardFocused && IsSelected;
    protected override bool IsKeyboardFocusableCore() => true;
    protected override void SetFocusCore() => Select();
    protected override List<AutomationPeer> GetChildrenCore()
    {
        var actions = new List<AutomationPeer>
        {
            new BodyActionPeer(map, id, false)
        };
        if (map.CoverageOf(id).Total > 0)
            actions.Add(new BodyActionPeer(map, id, true));
        return actions;
    }

    public override object? GetPattern(PatternInterface pattern) => pattern is PatternInterface.SelectionItem or PatternInterface.Invoke or PatternInterface.ScrollItem ? this : null;
    public IRawElementProviderSimple SelectionContainer => parent.Provider;
    public bool IsSelected => map.SelectedObject == id;

    public void Select()
    {
        map.Focus();
        map.ChooseBody(id, true);
    }

    public void AddToSelection() => Select();
    public void RemoveFromSelection()
    {
    }

    public void Invoke() => Select();
    public void ScrollIntoView() => Select();
}

internal sealed class BodyActionPeer(StarMap map, Guid id, bool review) : FrameworkElementAutomationPeer(map), IInvokeProvider
{
    protected override string GetNameCore() => (review ? "Revise " : "Explore ") + map.ObjectDescription(id);
    protected override string GetAutomationIdCore() => (review ? "revise-" : "explore-") + id.ToString("N");
    protected override string GetClassNameCore() => "MapAction";
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;
    protected override List<AutomationPeer> GetChildrenCore() => [];
    protected override Rect GetBoundingRectangleCore() => map.ObjectBounds(id);
    protected override Point GetClickablePointCore()
    {
        var rect = GetBoundingRectangleCore();
        return rect.IsEmpty ? new Point(double.NaN, double.NaN) : new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
    }

    protected override bool IsOffscreenCore() => GetBoundingRectangleCore().IsEmpty;
    public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.Invoke ? this : null;
    public void Invoke() => map.Dispatcher.BeginInvoke(new Action(() =>
    {
        if (review)
            map.ReviseAccessible(id);
        else
            map.OpenAccessible(id);
    }));
}

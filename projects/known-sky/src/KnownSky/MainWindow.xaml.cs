using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Threading;
using Microsoft.Win32;
using KnownSky.Core;

namespace KnownSky;

public partial class MainWindow : Window
{
    private Atlas atlas = Atlas.CreateEmpty();
    private AtlasStore store = null!;
    private FieldNotes notes = null!;
    private readonly DispatcherTimer saveTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(480)
    };
    private Guid? focus, selected, setId;
    private bool unsaved, notesHidden;
    private OrbitMode orbitMode;
    private double panelWidth = 357;
    private Constellation? Set => atlas.Constellations.Find(s => s.Id == setId);

    public MainWindow(ProfileCatalog catalog)
    {
        profiles = catalog;
        InitializeComponent();
        Chrome.DarkTitle(this);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 14);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 15);
        Map.Selected += id => Select(id);
        Map.Entered += id => OpenSystem(id);
        Map.Up += GoUp;
        Map.ZoomChanged += z => ScaleBtn.Content = z.ToString("P0");
        Map.ReviewRequested += ReviewTopic;
        Map.HintChanged += text => { MapHint.Text=text; MapHint.ToolTip=text; };
        Map.GroupRequested += OpenGroup;
        saveTimer.Tick += (_, _) => Flush();
        Closing += OnClosing;
        PreviewKeyDown += Keys;
        SystemParameters.StaticPropertyChanged += SystemSettingChanged;
        AppearanceManager.Changed += DisplayChanged;
        if (Startup.Presentation(AppearanceManager.Current, SystemParameters.ClientAreaAnimation, false) == LaunchPresentation.Hidden)
        {
            StartupLayer.Visibility = Visibility.Collapsed;
            BusyLayer.Visibility = Visibility.Visible;
        }
        ContentRendered += OnFirstFrame;
        SizeChanged += (_, _) => BrandWord.Visibility = ActualWidth < 880 ? Visibility.Collapsed : Visibility.Visible;
        Closed += (_, _) =>
        {
            closed = true;
            SystemParameters.StaticPropertyChanged -= SystemSettingChanged;
            AppearanceManager.Changed -= DisplayChanged;
            practice?.Dispose();
        };
    }

    private void BindNotes(AtlasStore next)
    {
        if (notes != null)
        {
            ShowMap();
            notes.ChangeStore(next);
            return;
        }
        notes = new FieldNotes(next);
        NotesHost.Content = notes;
        notes.Changed += Dirty;
        notes.Expand += ToggleReader;
        notes.ConnectionsChanged += Map.RefreshConnections;
        notes.MapDetailsChanged += () => Map.RefreshRevision();
        notes.Review += ReviewTopic;
        notes.GetCoverage = Map.CoverageOf;
        notes.Explore += id => OpenSystem(id);
        notes.Locate += Locate;
        notes.AddChild += () => NewTopic(selected);
        notes.EditTopic += EditTopic;
        notes.MoveTopic += MoveTopic;
        notes.DeleteTopic += DeleteTopic;
        notes.LinkTopic += LinkTopic;
    }

    private void Refresh(bool reset)
    {
        var c = Set;
        var f = atlas.Find(focus);
        if (!focus.HasValue || f == null)
            focus = null;
        if (atlas.Find(selected) == null)
            selected = null;
        string route;
        if (c != null)
        {
            route = "Atlas   /   Constellations";
            MapTitle.Text = c.Name;
        }
        else if (f != null)
        {
            var chain = atlas.PathTo(f).SkipLast(1).Select(x => x.Title).ToList();
            route = chain.Count == 0 ? "Atlas" : "Atlas   /   " + string.Join("   /   ", chain);
            MapTitle.Text = f.Title;
        }
        else
        {
            route = practice == null && activeEntry.Id != Guid.Empty ? activeEntry.Name : "Study atlas";
            MapTitle.Text = "Your galaxies";
        }

        PathLabel.Text = route.ToUpperInvariant();
        PathLabel.ToolTip = route;
        UpBtn.Visibility = focus.HasValue || c != null ? Visibility.Visible : Visibility.Collapsed;
        AddMapBtn.Content = c == null ? "+ " + atlas.NextLevel(focus).Name : "Edit constellation";
        Map.Scene(atlas, focus, selected, c, reset);
        UpdateRoute();
        OrbitToggle.Visibility = Map.HasOrbits ? Visibility.Visible : Visibility.Collapsed;
        AtlasBtn.Tag = c == null ? "Active" : null;
        SetsBtn.Tag = c != null ? "Active" : null;
        notes.Show(atlas, atlas.Find(selected));
        int n = c?.Members.Count ?? atlas.Children(focus).Count;
        ShelfButton.Visibility = practice == null ? Visibility.Visible : Visibility.Collapsed;
        CountLabel.Text = $"{(practice == null ? activeProfile?.Name : "Practice atlas")}   /   {n} {(n == 1 ? "object" : "objects")} in view   /   {atlas.Topics.Count} in atlas";
    }

    private void Select(Guid id)
    {
        if (atlas.Find(id) is not Topic node)
            return;
        selected = id;
        Map.Highlight(id);
        UpdateRoute();
        notes.Show(atlas, node);
        if (notesHidden)
            ToggleNotes();
    }

    private void OpenSystem(Guid id)
    {
        ShowMap();
        if (atlas.Find(id) == null)
            return;
        setId = null;
        focus = id;
        selected = id;
        Refresh(true);
    }

    private void Locate(Guid id)
    {
        ShowMap();
        if (atlas.Find(id) is not Topic node)
            return;
        setId = null;
        focus = node.ParentId;
        selected = id;
        Refresh(true);
        if (notesHidden)
            ToggleNotes();
    }

    private void Root()
    {
        ShowMap();
        setId = null;
        focus = null;
        selected = atlas.Children(null).FirstOrDefault()?.Id;
        Refresh(true);
    }

    private void GoUp()
    {
        if (setId.HasValue)
        {
            Root();
            return;
        }

        if (atlas.Find(focus) is not Topic f)
            return;
        selected = f.Id;
        focus = f.ParentId;
        Refresh(true);
    }

    private void Dirty()
    {
        unsaved = true;
        SaveLabel.SetResourceReference(TextBlock.ForegroundProperty, "Soft");
        SaveLabel.Text = "Saving…";
        saveTimer.Stop();
        saveTimer.Start();
    }

    private bool Flush()
    {
        saveTimer.Stop();
        if (!unsaved)
            return true;
        try
        {
            atlas.LastView = ViewState();
            store.Save(atlas);
            unsaved = false;
            SaveLabel.Text = practice == null ? "Saved on this device" : "Practice atlas · temporary";
            SaveLabel.ToolTip = "All changes are saved locally.";
            SaveLabel.SetResourceReference(TextBlock.ForegroundProperty, "Mint");
            return true;
        }
        catch (Exception ex)
        {
            SaveLabel.Text = "Save failed · Ctrl+S to retry";
            SaveLabel.SetResourceReference(TextBlock.ForegroundProperty, "Gold");
            SaveLabel.ToolTip = ex.Message;
            return false;
        }
    }

    private AtlasView ViewState() => new(focus, selected, setId, Map.AnimateOrbits, notesHidden) { Motion = orbitMode, OrbitSeconds = Map.OrbitSeconds };

    private void SystemSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast)) AppearanceManager.Apply(AppearanceManager.Current);
        if (e.PropertyName == nameof(SystemParameters.ClientAreaAnimation))
            ApplyMotion();
    }

    private void ApplyMotion()
    {
        bool enabled = AtlasView.MotionEnabled(orbitMode, SystemParameters.ClientAreaAnimation);
        Map.SetMotion(enabled);
        enabled = Map.AnimateOrbits;
        MotionText.Text = enabled ? "Pause orbits" : "Resume orbits";
        MotionGlyph.Data = Geometry.Parse(enabled
            ? "M 0,0 H 2.4 V 10 H 0 Z M 5.5,0 H 8 V 10 H 5.5 Z"
            : "M 1,0 L 9,5 L 1,10 Z");
        OrbitToggle.ToolTip = enabled ? "Pause orbital motion at the current positions" : "Resume orbital motion from here";
        AutomationProperties.SetName(OrbitToggle, MotionText.Text);
    }

    private void ChooseMotion(OrbitMode mode)
    {
        if (mode==OrbitMode.On && AppearanceManager.Current.OrbitSpeed==0)
        {
            try { AppearanceManager.Save(AppearanceManager.Current with { OrbitSpeed=1 }); }
            catch(Exception ex) { Sheet.Notice(this,ex.Message); return; }
        }
        orbitMode = mode;
        ApplyMotion();
        Dirty();
    }

    private void MotionClick(object sender, RoutedEventArgs e) => ChooseMotion(Map.AnimateOrbits ? OrbitMode.Paused : OrbitMode.On);
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (activeProfile == null) return;
        if (atlas.LastView != ViewState())
            unsaved = true;
        if (!Flush() && !Sheet.Confirm(this, "The latest changes could not be saved. Close and lose those changes?", "Save failed", "Close anyway"))
            e.Cancel = true;
    }

    private void NewTopic(Guid? parent)
    {
        var d = new TopicSheet(this, atlas, parent);
        if (d.ShowDialog() != true)
            return;
        var t = atlas.Add(d.TopicTitle, parent, d.ChosenLevel.Id, d.Variant);
        t.Art = d.Artwork;
        Dirty();
        Locate(t.Id);
        Map.ActionCue(t.Id, "Created");
        notes.Edit();
    }

    private void ReviewTopic(Guid id)
    {
        var topic=atlas.Find(id);
        if (topic==null || Map.CoverageOf(id).Total==0) return;
        var before=Map.CoverageOf(id);
        Select(id);
        new RecallSession(this,atlas,topic,() => { Dirty(); Flush(); }).ShowDialog();
        Map.RefreshRevision();
        if (!before.Landed && Map.CoverageOf(id).Landed)
        {
            ShowMap();
            if (!Map.ObjectIds.Contains(id)) Locate(id);
            Map.Touchdown(id,before.Fraction);
        }
        notes.Show(atlas,topic);
    }

    private void EditTopic()
    {
        if (atlas.Find(selected) is not Topic t)
            return;
        var d = new TopicSheet(this, atlas, t.ParentId, t);
        if (d.ShowDialog() != true)
            return;
        if (d.Artwork != null) t.Art = d.Artwork;
        t.Title = d.TopicTitle;
        t.LevelId = d.ChosenLevel.Id;
        t.Variant = d.Variant;
        Dirty();
        Refresh(false);
    }

    private void MoveTopic()
    {
        if (atlas.Find(selected) is not Topic t)
            return;
        var branch = atlas.Branch(t.Id);
        var pick = new TopicPicker(this, atlas, "Move “" + t.Title + "”", "Move here", atlas.Topics.Where(n => !branch.Contains(n.Id)), true);
        if (pick.ShowDialog() != true)
            return;
        atlas.Move(t.Id, pick.Picked);
        Dirty();
        Locate(t.Id);
        Map.ActionCue(t.Id, "Moved to " + (atlas.Find(t.ParentId)?.Title ?? "atlas"));
    }

    private void DeleteTopic()
    {
        if (atlas.Find(selected) is not Topic t)
            return;
        int count = atlas.Branch(t.Id).Count;
        if (!Sheet.Confirm(this, $"Delete “{t.Title}” and its branch ({count} total)? Their notes and links will be removed.", "Delete branch", "Delete branch"))
            return;
        atlas.DeleteBranch(t.Id);
        setId = null;
        focus = t.ParentId;
        selected = t.ParentId ?? atlas.Children(null).FirstOrDefault()?.Id;
        Dirty();
        Refresh(true);
    }

    private void LinkTopic()
    {
        if (atlas.Find(selected) is not Topic t)
            return;
        var d = new TopicPicker(this, atlas, "Connect to a topic", "Choose topic", atlas.Topics.Where(n => n.Id != t.Id));
        if (d.ShowDialog() != true || d.Picked is not Guid to)
            return;
        var label = new NameSheet(this, "Label the connection", t.Title + "  →  " + atlas.Find(to)!.Title, "Related to", "Connect");
        if (label.ShowDialog() != true)
            return;
        atlas.Link(t.Id, to, label.Value);
        Dirty();
        Refresh(false);
        ShowMap();
        Map.ActionCue(t.Id, "Linked to " + atlas.Find(to)!.Title, to);
    }

    private void FindTopic()
    {
        var d = new TopicPicker(this, atlas, "Find a topic", "Open topic", atlas.Topics);
        if (d.ShowDialog() == true && d.Picked.HasValue)
        {
            Locate(d.Picked.Value);
            Map.ActionCue(d.Picked.Value, "Found");
        }
    }

    private void Levels()
    {
        var d = new LevelSheet(this, atlas);
        if (d.ShowDialog() != true)
            return;
        atlas.Levels = d.Result;
        Dirty();
        Refresh(false);
    }

    private void EditSet(Constellation? c)
    {
        if (atlas.Topics.Count < 2)
        {
            Sheet.Notice(this, "Create at least two topics to make a constellation.");
            return;
        }

        var d = new ConstellationEditor(this, atlas, c);
        if (d.ShowDialog() != true)
            return;
        if (c == null)
        {
            c = new();
            atlas.Constellations.Add(c);
        }

        c.Name = d.SetName;
        c.Members = d.Members;
        Dirty();
        OpenSet(c);
    }

    private void OpenSet(Constellation c)
    {
        ShowMap();
        setId = c.Id;
        focus = null;
        selected = c.Members[0];
        Refresh(true);
    }

    private void Backup()
    {
        var d = new SaveFileDialog
        {
            Title = "Export atlas with images",
            Filter = AtlasSaveFilter,
            FileName = "Study_atlas_" + DateTime.Now.ToString("yyyy-MM-dd"),
            DefaultExt = AtlasExtension
        };
        if (d.ShowDialog(this) != true)
            return;
        try
        {
            atlas.LastView = ViewState();
            store.Export(d.FileName, atlas);
            Sheet.Notice(this, "Backup saved, including all images in your notes.");
        }
        catch (Exception ex)
        {
            Sheet.Notice(this, ex.Message);
        }
    }

    private void Restore()
    {
        var d = new OpenFileDialog
        {
            Title = "Restore an atlas",
            Filter = AtlasOpenFilter
        };
        if (d.ShowDialog(this) != true)
            return;
        if (!Sheet.Confirm(this, "Replace the open atlas with this backup? To keep both atlases, use My atlases → Import file.", "Restore atlas", "Restore"))
            return;
        if (!Flush())
        {
            Sheet.Notice(this, "Save the current atlas before restoring a backup.");
            return;
        }

        try
        {
            var restored = store.Import(d.FileName);
            atlas = restored;
            RestoreView();
            SaveLabel.Text = "Backup restored";
        }
        catch (Exception ex)
        {
            Sheet.Notice(this, "Could not restore this backup. " + ex.Message);
        }
    }

    private void ToggleNotes()
    {
        notesHidden = !notesHidden;
        if (notesHidden)
        {
            if (NotesColumn.ActualWidth >= 270) panelWidth = NotesColumn.ActualWidth;
            NotesColumn.MinWidth = 0;
            NotesColumn.Width = new GridLength(0);
            NotesHost.Visibility = Visibility.Collapsed;
            Splitter.Visibility = Visibility.Collapsed;
        }
        else
        {
            NotesColumn.MinWidth = 270;
            NotesColumn.Width = new GridLength(Math.Clamp(panelWidth, 270, Math.Min(630, Math.Max(270, ActualWidth - 310))));
            NotesHost.Visibility = Visibility.Visible;
            Splitter.Visibility = Visibility.Visible;
        }

        ToggleNotesBtn.Content = notesHidden ? "Show notes" : "Hide notes";
    }

    private static void Item(ContextMenu menu, string title, Action action, string? symbol = null)
    {
        var i = new MenuItem
        {
            Header = title,
            Icon = symbol == null ? null : UI.MenuIcon(symbol)
        };
        Transitions.MenuAction(i, menu, action);
        menu.Items.Add(i);
    }

    private void WorkspaceClick(object sender, RoutedEventArgs e)
    {
        var m = new ContextMenu();
        if (practice == null)
        {
            Item(m, "My atlases…", () => _ = BrowseAtlases());
            Item(m, "Import shared atlas…", () => _ = PickImport());
            Item(m, "Share this atlas…", () => _ = ShareCurrent());
            m.Items.Add(new Separator());
        }
        Item(m, "New top-level topic…", () => NewTopic(null), "M 7,1 V 13 M 1,7 H 13");
        Item(m, "Customise study levels…", Levels, "M 1,3 H 13 M 1,7 H 10 M 1,11 H 7");
        Item(m, "Exam or interview planner…", StudyPlanner);
        Item(m, "Map motion and zoom…", MapSettings);
        Item(m, "Keyboard shortcuts…", Shortcuts);
        Item(m, "Appearance…", () => new AppearanceSheet(this).ShowDialog(), "M 7,1 A 6,6 0 1 0 7,13 A 6,6 0 0 0 7,1 M 7,1 V 13");
        Item(m, practice == null ? "Open example atlas" : "Return to my atlas", () => { if (practice == null) StartPractice(-1); else EndPractice(); });
        Item(m, "First-flight tutorial…", ShowWelcome);
        Item(m, "Replay launch animation", ReplayLaunch);
        var motion = new MenuItem { Header = "Orbit motion", Icon = UI.MenuIcon("M 1,8 C 1,2 14,0 14,6 C 14,12 1,14 1,8 Z") };
        foreach (var (label, mode) in new[] { ("Follow Windows", OrbitMode.System), ("Animate", OrbitMode.On), ("Pause", OrbitMode.Paused) })
        {
            var option = new MenuItem { Header = label, IsCheckable = true, IsChecked = orbitMode == mode };
            option.Click += (_, _) => ChooseMotion(mode);
            motion.Items.Add(option);
        }
        m.Items.Add(motion);
        m.Items.Add(new Separator());
        Item(m, "Export atlas with images…", Backup, "M 7,9 V 1 M 3,5 L 7,1 L 11,5 M 1,9 V 13 H 13 V 9");
        Item(m, "Restore atlas…", Restore, "M 7,1 V 9 M 3,5 L 7,9 L 11,5 M 1,10 V 13 H 13 V 10");
        UI.OpenMenu(m, (Button)sender);
    }

    private void SetsClick(object sender, RoutedEventArgs e)
    {
        var m = new ContextMenu();
        foreach (var c in atlas.Constellations)
        {
            var set = c;
            Item(m, set.Name, () => OpenSet(set));
        }

        if (atlas.Constellations.Count > 0)
            m.Items.Add(new Separator());
        Item(m, "New constellation…", () => EditSet(null));
        if (Set is Constellation cur)
        {
            Item(m, "Edit this constellation…", () => EditSet(cur));
            Item(m, "Delete this constellation…", () =>
            {
                if (Sheet.Confirm(this, "Delete “" + cur.Name + "”? Its topics will stay in the atlas.", "Delete constellation", "Delete"))
                {
                    atlas.Constellations.Remove(cur);
                    Dirty();
                    Root();
                }
            });
        }

        UI.OpenMenu(m, (Button)sender);
    }

    private void Keys(object sender, KeyEventArgs e)
    {
        if (StartupLayer.Visibility == Visibility.Visible && e.Key == Key.Escape)
        { StartupLayer.Finish(); e.Handled = true; return; }
        if (StartupLayer.Visibility == Visibility.Visible || BusyLayer.Visibility == Visibility.Visible) return;
        if (Hub.Visibility == Visibility.Visible)
        {
            if (e.Key == Key.Escape && ProfilesPane.IsVisible && activeProfile != null)
            {
                ReturnFromProfiles();
                e.Handled = true;
            }
            return;
        }
        if (e.Key == Key.F1) { Shortcuts(); e.Handled=true; return; }
        if (e.Key == Key.F6) { ShowMap(); Map.Focus(); e.Handled=true; return; }
        if (e.Key == Key.F11 && selected.HasValue) { ToggleReader(); e.Handled=true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Alt && e.SystemKey is Key.PageUp or Key.PageDown && Set!=null)
        { StepRoute(e.SystemKey==Key.PageUp?-1:1); e.Handled=true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.K)
        {
            FindTopic();
            e.Handled = true;
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.S)
        {
            if (!Flush())
                Sheet.Notice(this, SaveLabel.ToolTip?.ToString() ?? "Could not save.");
            e.Handled = true;
        }
        else if (Keyboard.Modifiers == ModifierKeys.Alt && (e.SystemKey == Key.Left || e.Key == Key.Left))
        {
            GoUp();
            e.Handled = true;
        }
    }

    private void AtlasClick(object s, RoutedEventArgs e) => Root();
    private void FindClick(object s, RoutedEventArgs e) => FindTopic();
    private void AddMapClick(object s, RoutedEventArgs e)
    {
        if (Set is Constellation c)
            EditSet(c);
        else
            NewTopic(focus);
    }

    private void UpClick(object s, RoutedEventArgs e) => GoUp();
    private void ZoomInClick(object s, RoutedEventArgs e) => Map.StepZoom(1.22);
    private void ZoomOutClick(object s, RoutedEventArgs e) => Map.StepZoom(1 / 1.22);
    private void FitClick(object s, RoutedEventArgs e) => Map.Fit();
    private void ToggleNotesClick(object s, RoutedEventArgs e) => ToggleNotes();
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnownSky.Core;

namespace KnownSky;
public partial class MainWindow
{
    private bool readerOpen;
    private void ShowMap()
    {
        if (readerOpen)
            ToggleReader();
    }

    private void ToggleReader()
    {
        if ((!readerOpen && selected == null) || notes == null)
            return;
        if (notesHidden)
            ToggleNotes();
        if (!readerOpen && NotesColumn.ActualWidth >= 270)
            panelWidth = NotesColumn.ActualWidth;
        readerOpen = !readerOpen;
        MapPane.Visibility = Splitter.Visibility = readerOpen ? Visibility.Collapsed : Visibility.Visible;
        MapColumn.MinWidth = readerOpen ? 0 : 290;
        MapColumn.Width = readerOpen ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        SplitColumn.Width = new GridLength(readerOpen ? 0 : 5);
        NotesColumn.MaxWidth = readerOpen ? double.PositiveInfinity : 630;
        NotesColumn.Width = readerOpen ? new GridLength(1, GridUnitType.Star) : new GridLength(Math.Clamp(panelWidth, 270, 630));
        notes.SetWide(readerOpen);
    }

    private void DisplayChanged()
    {
        Map.ThemeChanged();
        ApplyMotion();
    }

    private void MapSettings() => new MapSettingsSheet(this).ShowDialog();
    private void StudyPlanner()
    {
        var planner = new PlannerSheet(this, atlas);
        if (planner.ShowDialog() != true)
            return;
        atlas.Plans = planner.Plans;
        Dirty();
        Flush();
        if (planner.OpenTopic is Guid target)
        {
            Locate(target);
            Map.ActionCue(target, "Planned session");
            if (planner.Review)
                ReviewTopic(target);
        }
    }

    private void Shortcuts()
    {
        var sheet = new ShortcutSheet(this);
        sheet.ShowDialog();
    }

    private void UpdateRoute()
    {
        var route = Set;
        RouteBar.Visibility = route == null ? Visibility.Collapsed : Visibility.Visible;
        if (route == null)
            return;
        int i = selected.HasValue ? route.Members.IndexOf(selected.Value) : -1;
        RouteLabel.Text = i < 0 ? $"{route.Members.Count} stops" : $"Stop {i + 1} of {route.Members.Count}";
        RoutePrev.IsEnabled = i > 0;
        RouteNext.IsEnabled = i < route.Members.Count - 1;
    }

    private void StepRoute(int step)
    {
        if (Set is not Constellation route)
            return;
        int i = selected.HasValue ? route.Members.IndexOf(selected.Value) : -1;
        int next = i + step;
        if (next < 0 || next >= route.Members.Count)
            return;
        Map.ChooseBody(route.Members[next], true);
    }

    private void PreviousStop(object sender, RoutedEventArgs e) => StepRoute(-1);
    private void NextStop(object sender, RoutedEventArgs e) => StepRoute(1);
    private void OpenGroup(IReadOnlyList<Guid> members)
    {
        var ids = members.ToHashSet();
        var chooser = new TopicPicker(this, atlas, $"{members.Count} grouped objects", "Show on map", atlas.Topics.Where(t => ids.Contains(t.Id)));
        if (chooser.ShowDialog() == true && chooser.Picked is Guid id)
        {
            Map.ChooseBody(id, true);
            Map.ActionCue(id, "Selected");
        }
    }
}

internal sealed class ShortcutSheet : Sheet
{
    internal ShortcutSheet(Window owner) : base(owner, "Keyboard shortcuts", 505, 535)
    {
        foreach (var(keys, action)in new (string, string)[]
        {
            ("F6", "Focus the map"),
            ("← / →", "Select the previous or next map object"),
            ("Enter", "Explore the selected object's system"),
            ("R", "Revise the selected object on the map"),
            ("Backspace / Alt + Left", "Go to the parent system"),
            ("Home", "Fit the map"),
            ("+ / −", "Zoom the map"),
            ("Alt + Page Up / Down", "Previous or next constellation stop"),
            ("F11", "Expand notes or return to the map"),
            ("Ctrl + K", "Find a topic"),
            ("Ctrl + S", "Save this atlas"),
            ("F1", "Open this shortcut reference"),
            ("Tab / Shift + Tab", "Move between controls")
        }

        )
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(155) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            var key = UI.Text(keys, 14, "Mint", true);
            var text = UI.Text(action, 15);
            Grid.SetColumn(text, 1);
            row.Children.Add(key);
            row.Children.Add(text);
            UI.Add(BodyPanel, row, 7);
        }

        var close = UI.Button("Close", Accept, "Accent");
        close.IsDefault = true;
        Actions.Children.Add(close);
    }
}

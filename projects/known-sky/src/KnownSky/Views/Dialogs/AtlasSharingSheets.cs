using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KnownSky.Core;

namespace KnownSky;

internal enum ShelfAction { Open, Import, Handbook, Share }

internal sealed class AtlasShelf : Sheet
{
    internal ShelfAction Choice { get; private set; }
    internal Guid Picked { get; private set; }

    internal AtlasShelf(Window owner, IReadOnlyList<AtlasEntry> entries, Guid current, string pilot)
        : base(owner, "My atlases", 530, 480)
    {
        UI.Add(BodyPanel, UI.Tag(pilot), 8);
        var list = new ListBox { MaxHeight = 205, MinHeight = 70 };
        AutomationProperties.SetName(list, "Atlases in this profile");
        foreach (var entry in entries)
        {
            var column = new StackPanel();
            column.Children.Add(UI.Text(entry.Name, 17, "Ink", true));
            var detail = entry.Id == current ? "Currently open" : entry.Id == Guid.Empty ? "Original atlas" : entry.Details.Author;
            if (detail.Length > 0) column.Children.Add(UI.Text(detail, 13, "Quiet"));
            var item = new ListBoxItem { Tag = entry.Id, Content = column };
            AutomationProperties.SetName(item, entry.Name);
            list.Items.Add(item);
            if (entry.Id == current) item.IsSelected = true;
        }
        UI.Add(BodyPanel, list, 12);
        var actions = new WrapPanel();
        void Option(string caption, ShelfAction action)
        {
            var button = UI.Button(caption, () => { Choice = action; Accept(); }, "Ghost");
            button.Margin = new(0, 0, 6, 6);
            actions.Children.Add(button);
        }
        Option("Import file…", ShelfAction.Import);
        Option("Share open atlas…", ShelfAction.Share);
        Option("Import handbook example", ShelfAction.Handbook);
        UI.Add(BodyPanel, actions);
        void Open()
        {
            if (list.SelectedItem is ListBoxItem { Tag: Guid id }) { Picked = id; Choice = ShelfAction.Open; Accept(); }
        }
        list.MouseDoubleClick += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject s && ItemsControl.ContainerFromElement(list, s) is ListBoxItem)
            { e.Handled = true; Open(); }
        };
        Footer("Open atlas", Open);
        Loaded += (_, _) => { list.ScrollIntoView(list.SelectedItem); list.Focus(); };
    }
}

internal sealed class ShareAtlasSheet : Sheet
{
    internal ShareDetails? Details { get; private set; }

    internal ShareAtlasSheet(Window owner, ShareDetails initial) : base(owner, "Share this atlas", 530, 452)
    {
        var name = new TextBox { Text = initial.Title, MaxLength = 96 };
        var author = new TextBox { Text = initial.Author, MaxLength = 80 };
        var description = new TextBox { Text = initial.Description, MaxLength = 360, TextWrapping = TextWrapping.Wrap };
        Field("Atlas title", name);
        Field("Author (optional)", author);
        Field("Description (optional)", description);
        UI.Add(BodyPanel, UI.Text("The file includes your notes, images, connections and questions. Each learner starts with fresh revision progress.", 14, "Soft"));
        Footer("Choose file location…", () =>
        {
            var details = new ShareDetails(1, name.Text.Trim(), author.Text.Trim(), description.Text.Trim());
            try { details.Validate(); Details = details; Accept(); }
            catch (System.IO.InvalidDataException e) { Error.Text = e.Message; }
        });
        Loaded += (_, _) => { name.Focus(); name.SelectAll(); };
    }
}

internal sealed class ImportAtlasSheet : Sheet
{
    internal ImportAtlasSheet(Window owner, AtlasCollection.PendingImport pending, string profile)
        : base(owner, "Import shared atlas", 520, 456)
    {
        var header = new DockPanel();
        var art = new Image { Source = UI.Art("galaxy0.png"), Width = 55, Height = 48, Margin = new(0, 0, 12, 0) };
        RenderOptions.SetBitmapScalingMode(art, BitmapScalingMode.NearestNeighbor);
        DockPanel.SetDock(art, Dock.Left);
        header.Children.Add(art);
        header.Children.Add(UI.Text(pending.Details.Title, 22, "Ink", true));
        UI.Add(BodyPanel, header, 7);
        if (pending.Details.Author.Length > 0) UI.Add(BodyPanel, UI.Text("By " + pending.Details.Author, 15, "Mint"), 6);
        if (pending.Details.Description.Length > 0) UI.Add(BodyPanel, UI.Text(pending.Details.Description, 15, "Soft"), 8);
        UI.Add(BodyPanel, UI.Rule());
        UI.Add(BodyPanel, UI.Text($"{pending.Atlas.Topics.Count} topics   ·   {pending.ImageCount} images   ·   {pending.QuestionCount} revision questions", 16, "Ink", true), 9);
        UI.Add(BodyPanel, UI.Text($"Add an editable copy to {profile}. You can switch atlases at any time. Your revision rockets start fresh.", 15, "Soft"));
        Footer("Add and open", Accept);
    }
}

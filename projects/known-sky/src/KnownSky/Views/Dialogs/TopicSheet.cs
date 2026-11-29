using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using KnownSky.Core;

namespace KnownSky;

internal sealed class TopicSheet : Sheet
{
    private readonly TextBox title;
    private readonly ComboBox level = new()
    {
        MinHeight = 32,
        DisplayMemberPath = "Name"
    };
    private readonly ComboBox variant = new()
    {
        MinHeight = 32,
        ItemsSource = new[]
        {
            "I",
            "II",
            "III",
            "IV"
        }
    };
    internal string TopicTitle => title.Text.Trim();
    internal Level ChosenLevel => (Level)level.SelectedItem;
    internal int Variant => variant.SelectedIndex;
    internal SubjectArt? Artwork { get; private set; }

    internal TopicSheet(Window owner, Atlas atlas, Guid? parent, Topic? editing = null) : base(owner, editing == null ? "Create a topic" : "Edit topic", 460, 430)
    {
        var parentName = atlas.Find(parent)?.Title ?? "Atlas";
        UI.Add(BodyPanel, UI.Text("In " + parentName, 14, "Quiet"), 13);
        title = new()
        {
            Text = editing?.Title ?? ""
        };
        Field("Name", title);
        level.ItemsSource = atlas.Levels;
        level.SelectedItem = editing == null ? atlas.NextLevel(parent) : atlas.LevelOf(editing);
        Field("Study level", level);
        var preview = new Image
        {
            Width = 58,
            Height = 56,
            Margin = new(12, 0, 0, 0)
        };
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal
        };
        variant.Width = 100;
        variant.VerticalAlignment = VerticalAlignment.Center;
        variant.SelectedIndex = editing == null ? Random.Shared.Next(4) : Math.Abs(editing.Variant % 4);
        row.Children.Add(variant);
        row.Children.Add(preview);
        Field("Appearance", row);
        void Update()
        {
            if (level.SelectedItem is Level l && variant.SelectedIndex >= 0)
                preview.Source = UI.Art(UI.Sprite(l.Body, variant.SelectedIndex));
        }

        level.SelectionChanged += (_, _) => Update();
        variant.SelectionChanged += (_, _) => Update();
        Update();
        if (parent == null)
        {
            var initial = SubjectArt.For(editing ?? new Topic());
            var colour = new ComboBox { ItemsSource=SubjectBadge.Palettes, SelectedIndex=initial.Palette };
            var emblem = new ComboBox { ItemsSource=SubjectBadge.Emblems, SelectedIndex=initial.Emblem };
            var pattern = new ComboBox { ItemsSource=SubjectBadge.Patterns, SelectedIndex=initial.Pattern };
            var controls = new WrapPanel();
            var badge = new Image { Width=36, Height=36, Margin=new(6,0,0,0) };
            RenderOptions.SetBitmapScalingMode(badge, BitmapScalingMode.NearestNeighbor);
            foreach (var (caption, control) in new[] { ("Palette",colour), ("Emblem",emblem), ("Surface pattern",pattern) })
            {
                System.Windows.Automation.AutomationProperties.SetName(control,caption);
                control.ToolTip=caption; control.Margin=new(0,2,4,2); controls.Children.Add(control);
                control.SelectionChanged+=(_,_)=>ShowArt();
            }
            controls.Children.Add(badge);
            Field("Subject colours, emblem and surface",controls);
            void ShowArt() { Artwork=new(colour.SelectedIndex,emblem.SelectedIndex,pattern.SelectedIndex);badge.Source=SubjectBadge.Get(Artwork); }
            ShowArt();
            Height=Math.Min(560,SystemParameters.WorkArea.Height-20);
        }
        Footer(editing == null ? "Create" : "Save", () =>
        {
            if (TopicTitle.Length == 0)
                Error.Text = "Give the topic a name.";
            else
                Accept();
        });
        Loaded += (_, _) =>
        {
            title.Focus();
            title.SelectAll();
        };
    }
}

using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using KnownSky.Core;

namespace KnownSky;

internal sealed class ProfileEditor : Sheet
{
    internal StudyProfile? Result { get; private set; }
    internal ProfileEditor(Window owner, ProfileCatalog catalog, StudyProfile? profile)
        : base(owner, profile == null ? "Create a profile" : "Edit profile", 465, 375)
    {
        var name = new TextBox { Text = profile?.Name ?? "", MaxLength = 40 };
        AutomationProperties.SetAutomationId(name, "ProfileNameField");
        AutomationProperties.SetName(name, "Profile name");
        Field("Profile name", name);
        var patches = new ComboBox { SelectedIndex = -1 };
        foreach (var patch in Enum.GetValues<MissionPatch>())
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = new Image { Source = UI.Art($"patch{(int)patch}.png"), Width = 28, Height = 28, Margin = new(0, 0, 10, 0) };
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.NearestNeighbor);
            row.Children.Add(icon);
            var label = UI.Text(patch.ToString());
            label.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(label);
            var item = new ComboBoxItem { Content = row };
            AutomationProperties.SetName(item, patch.ToString());
            patches.Items.Add(item);
        }
        patches.SelectedIndex = (int)(profile?.Patch ?? (MissionPatch)(catalog.Profiles.Count % 4));
        Field("Mission patch", patches);
        Footer(profile == null ? "Create profile" : "Save changes", () =>
        {
            try
            {
                var patch = (MissionPatch)patches.SelectedIndex;
                Result = profile == null ? catalog.Create(name.Text, patch) : catalog.Edit(profile.Id, name.Text, patch);
                Accept();
            }
            catch (Exception ex) { Error.Text = ex.Message; }
        });
        Loaded += (_, _) => { name.Focus(); name.SelectAll(); };
    }
}

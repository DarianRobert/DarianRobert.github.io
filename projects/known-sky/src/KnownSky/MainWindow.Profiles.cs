using System;
using System.Threading.Tasks;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KnownSky.Core;

namespace KnownSky;

public partial class MainWindow
{
    private readonly ProfileCatalog profiles;
    private StudyProfile? activeProfile;
    private bool openingProfile, closed, returnToWelcome;

    private void OnFirstFrame(object? sender, EventArgs args)
    {
        ContentRendered -= OnFirstFrame;
        PlayLaunch(replay: false, () =>
        {
            if (profiles.Profiles.Count > 1) ShowProfiles(false);
            else _ = ActivateProfile(profiles.Active.Id);
        });
    }

    private void PlayLaunch(bool replay, Action next)
    {
        var mode = Startup.Presentation(AppearanceManager.Current, SystemParameters.ClientAreaAnimation, replay);
        if (mode == LaunchPresentation.Hidden)
        {
            StartupLayer.Visibility = Visibility.Collapsed;
            next();
            return;
        }
        StartupLayer.Visibility = Visibility.Visible;
        StartupLayer.Start(mode, () =>
        {
            StartupLayer.Visibility = Visibility.Collapsed;
            if (!closed) next();
        });
    }

    private void ReplayLaunch()
    {
        bool fromWelcome = Hub.IsVisible && WelcomePane.IsVisible;
        AtlasSurface.Visibility = Hub.Visibility = Visibility.Collapsed;
        PlayLaunch(true, () => { if (fromWelcome) ShowWelcome(); else ShowAtlas(); });
    }

    private void ReplayLaunchClick(object s, RoutedEventArgs e) => ReplayLaunch();
    private void GuideTopClick(object s, RoutedEventArgs e) => ShowWelcome();
    private void ProfilesClick(object s, RoutedEventArgs e) => ShowProfiles(WelcomePane.IsVisible);
    private void ReturnProfileClick(object s, RoutedEventArgs e) => ReturnFromProfiles();

    private void ShowHub(FrameworkElement page)
    {
        AtlasSurface.Visibility = Visibility.Collapsed;
        BusyLayer.Visibility = Visibility.Collapsed;
        Hub.Visibility = Visibility.Visible;
        WelcomePane.Visibility = page == WelcomePane ? Visibility.Visible : Visibility.Collapsed;
        ProfilesPane.Visibility = page == ProfilesPane ? Visibility.Visible : Visibility.Collapsed;
        HubError.Text = "";
        Transitions.Enter(page, .19, 5);
    }

    private void ShowWelcome()
    {
        if (activeProfile == null) return;
        ShowHub(WelcomePane);
        WelcomePilot.Text = activeProfile.Name;
        var prefs = AppearanceManager.Current;
        int step = FirstFlight.ResumeAt(prefs);
        bool resume = prefs.TourStep >= 0 && (prefs.GuideEdition >= FirstFlight.Edition || step > 0);
        BeginTour.Content = resume ? "Resume tutorial" : "Start tutorial";
        WelcomeBody.Text = resume
            ? $"Continue at stop {step + 1} of {FirstFlight.Stops.Count}, “{FirstFlight.Stops[step].Title}”. You’ll practise in a separate example atlas."
            : "Fly through a galaxy, add a diagram and land a revision rocket. Eight short stops use a separate practice atlas.";
        BeginTour.Focus();
    }

    private void ShowAtlas()
    {
        BusyLayer.Visibility = Hub.Visibility = Visibility.Collapsed;
        AtlasSurface.Visibility = Visibility.Visible;
        // The atlas has a visible base state even when Windows disables transitions.
        AtlasSurface.Opacity = 1;
        Transitions.Enter(AtlasSurface, .24, 5);
        Map.Focus();
    }

    private void BeginTourClick(object s, RoutedEventArgs e) => StartPractice(FirstFlight.ResumeAt(AppearanceManager.Current));
    private void OpenPersonalClick(object s, RoutedEventArgs e)
    {
        if (practice != null) EndPractice();
        RememberStep(-1);
        ShowAtlas();
    }

    private void ShowProfiles(bool backToWelcome)
    {
        returnToWelcome = backToWelcome;
        ShowHub(ProfilesPane);
        RenderProfiles(activeProfile?.Id ?? profiles.Active.Id);
        ReturnProfile.Visibility = activeProfile == null ? Visibility.Collapsed : Visibility.Visible;
        CrewList.Focus();
    }

    private void RenderProfiles(Guid selectedId)
    {
        CrewList.Items.Clear();
        foreach (var profile in profiles.Profiles)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var patch = new Image { Source = UI.Art($"patch{(int)profile.Patch}.png"), Width = 28, Height = 28, Margin = new(1, 0, 12, 0) };
            RenderOptions.SetBitmapScalingMode(patch, BitmapScalingMode.NearestNeighbor);
            row.Children.Add(patch);
            var name = UI.Text(profile.Name, 17, "Ink", true);
            name.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(name);
            var item = new ListBoxItem { Content = row, Tag = profile.Id, Padding = new(7, 4, 7, 4) };
            AutomationProperties.SetName(item, profile.Name);
            CrewList.Items.Add(item);
            if (profile.Id == selectedId) item.IsSelected = true;
        }
        if (CrewList.SelectedIndex < 0) CrewList.SelectedIndex = 0;
        CrewList.ScrollIntoView(CrewList.SelectedItem);
    }

    private Guid? PickedId => CrewList.SelectedItem is ListBoxItem { Tag: Guid id } ? id : null;
    private void ProfileSelectionChanged(object s, SelectionChangedEventArgs e)
    {
        if (UseProfile != null) UseProfile.IsEnabled = EditProfile.IsEnabled = PickedId.HasValue;
    }

    private async void UseProfileClick(object s, RoutedEventArgs e)
    {
        if (PickedId is Guid id) await ActivateProfile(id);
    }

    private async void ProfileDoubleClick(object s, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(CrewList, source) is ListBoxItem { Tag: Guid id })
        {
            e.Handled = true;
            await ActivateProfile(id);
        }
    }

    private async void ProfileListKeys(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && PickedId is Guid id) { e.Handled = true; await ActivateProfile(id); }
    }

    private async void CreateProfileClick(object s, RoutedEventArgs e)
    {
        var editor = new ProfileEditor(this, profiles, null);
        if (editor.ShowDialog() == true && editor.Result is StudyProfile profile)
        {
            RenderProfiles(profile.Id);
            await ActivateProfile(profile.Id);
        }
    }

    private void EditProfileClick(object s, RoutedEventArgs e)
    {
        if (PickedId is not Guid id) return;
        var editor = new ProfileEditor(this, profiles, profiles.Find(id));
        if (editor.ShowDialog() != true || editor.Result is not StudyProfile edited) return;
        if (activeProfile?.Id == edited.Id)
        {
            activeProfile = edited;
            UpdateProfileHeading();
            Refresh(false);
        }
        RenderProfiles(edited.Id);
    }

    private void ReturnFromProfiles()
    {
        if (returnToWelcome) ShowWelcome();
        else if (activeProfile != null) ShowAtlas();
    }

    private bool SavePersonalView()
    {
        if (activeProfile == null || practice != null) return true;
        if (atlas.LastView != ViewState()) unsaved = true;
        return Flush();
    }

    private async Task ActivateProfile(Guid id)
    {
        if (openingProfile || closed) return;
        if (activeProfile?.Id == id) { ReturnFromProfiles(); return; }
        if (!SavePersonalView())
        {
            HubError.Text = "Your current atlas could not be saved. Return to it and use Ctrl+S to retry.";
            return;
        }
        openingProfile = true;
        AtlasSurface.Visibility = Hub.Visibility = Visibility.Collapsed;
        BusyLayer.Visibility = Visibility.Visible;
        try
        {
            var next = await Task.Run(() => profiles.OpenWorkspace(id));
            if (closed) return;
            // Commit the selection only after the target manifest and its images have opened successfully.
            profiles.Select(id);
            saveTimer.Stop();
            unsaved = false;
            var oldPractice = practice;
            practice = null;
            personalAtlas = null;
            personalStore = null;
            personalView = null;
            guideStep = -1;
            GuideBand.Visibility = Visibility.Collapsed;
            activeProfile = next.Profile;
            activeEntry = next.Entry;
            atlas = next.Atlas;
            store = next.Store;
            BindNotes(store);
            oldPractice?.Dispose();
            AppearanceManager.UseProfile(next.PreferencesPath);
            UpdateProfileHeading();
            RestoreView();
            SaveLabel.Text = "Saved on this device";
            SaveLabel.ToolTip = $"Saved in {activeProfile.Name}.";
            if (FirstFlight.ShouldOffer(AppearanceManager.Current)) ShowWelcome();
            else ShowAtlas();
            if ((next.Notice ?? store.RecoveryNotice) is string notice) Sheet.Notice(this, notice);
        }
        catch (Exception ex)
        {
            if (closed) return;
            ShowProfiles(activeProfile != null && returnToWelcome);
            HubError.Text = "Could not open that profile. " + ex.Message;
        }
        finally
        {
            openingProfile = false;
            BusyLayer.Visibility = Visibility.Collapsed;
        }
    }

    private void RestoreView(OrbitMode? inheritedMotion = null)
    {
        ShowMap();
        var last = atlas.LastView;
        if (last != null)
        {
            focus = atlas.Find(last.Focus)?.Id;
            selected = atlas.Find(last.Selected)?.Id;
            setId = atlas.Constellations.Find(c => c.Id == last.Constellation)?.Id;
        }
        else
        {
            focus = activeEntry.Id == Guid.Empty ? atlas.Find(Sample.FirstSystem)?.Id : null;
            selected = (focus.HasValue ? atlas.Find(Sample.FirstPlanet)?.Id : null) ?? focus ?? atlas.Children(null).FirstOrDefault()?.Id;
            setId = null;
        }
        orbitMode = last == null && inheritedMotion.HasValue ? inheritedMotion.Value : AtlasView.ReadMotion(last);
        Map.RestoreTime(last?.OrbitSeconds ?? 0);
        ApplyMotion();
        if (notesHidden != (last?.HideNotes == true)) ToggleNotes();
        Refresh(true);
    }

    private void UpdateProfileHeading()
    {
        if (activeProfile == null) return;
        Title = $"Known Sky 1.5.1 — {activeProfile.Name}" + (activeEntry.Id == Guid.Empty ? "" : " · " + activeEntry.Name);
        ActivePatch.Source = UI.Art($"patch{(int)activeProfile.Patch}.png");
        ProfilesTop.ToolTip = $"Current profile: {activeProfile.Name}. Choose, create or edit profiles.";
    }
}

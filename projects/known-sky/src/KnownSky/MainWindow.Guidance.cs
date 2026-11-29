using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KnownSky.Core;

namespace KnownSky;
public partial class MainWindow
{
    private PracticeWorkspace? practice;
    private Atlas? personalAtlas;
    private AtlasStore? personalStore;
    private AtlasView? personalView;
    private int guideStep = -1;
    private void RememberStep(int step)
    {
        try
        {
            AppearanceManager.Save(FirstFlight.AtStep(AppearanceManager.Current, step));
        }
        catch (Exception ex)
        {
            SaveLabel.Text = "Preferences could not be saved";
            SaveLabel.ToolTip = ex.Message;
        }
    }

    private void StartPractice(int step)
    {
        if (practice == null)
        {
            if (atlas.LastView != ViewState())
                unsaved = true;
            if (!Flush())
            {
                Sheet.Notice(this, "Save your current changes before opening the example atlas.");
                return;
            }

            try
            {
                practice = new PracticeWorkspace(App.ExampleDiagram());
            }
            catch (Exception ex)
            {
                Sheet.Notice(this, "Could not open the example atlas. " + ex.Message);
                return;
            }

            personalAtlas = atlas;
            personalStore = store;
            personalView = ViewState();
            atlas = practice.Atlas;
            store = practice.Store;
            notes.ChangeStore(store);
            Map.RestoreTime(0);
            if (notesHidden)
                ToggleNotes();
        }

        SaveLabel.Text = "Practice atlas · temporary";
        guideStep = step;
        ShowAtlas();
        if (step >= 0)
            ShowStop(step);
        else
        {
            Root();
            ShowPracticeBanner();
        }
    }

    private void ShowPracticeBanner()
    {
        GuideBand.Visibility = Visibility.Visible;
        GuideKicker.Text = "EXAMPLE ATLAS";
        TourTicks.Visibility = Visibility.Collapsed;
        GuideTitle.Text = "Practice workspace";
        GuideBody.Text = "Explore, edit and test a landing. Export to keep your practice edits.";
        GuideAction.Content = "Start guide";
        GuideBack.Visibility = GuideNext.Visibility = Visibility.Collapsed;
        GuideExit.Content = "My atlas";
    }

    private void EndPractice(bool finishedGuide = false)
    {
        if (practice == null || personalStore == null || personalAtlas == null || personalView == null)
            return;
        saveTimer.Stop();
        unsaved = false;
        var finished = practice;
        practice = null;
        store = personalStore;
        atlas = personalAtlas;
        notes.ChangeStore(store);
        focus = personalView.Focus;
        selected = personalView.Selected;
        setId = personalView.Constellation;
        orbitMode = AtlasView.ReadMotion(personalView);
        ApplyMotion();
        Map.RestoreTime(personalView.OrbitSeconds);
        if (notesHidden != personalView.HideNotes)
            ToggleNotes();
        personalStore = null;
        personalAtlas = null;
        personalView = null;
        guideStep = -1;
        if (finishedGuide) RememberStep(-1);
        GuideBand.Visibility = Visibility.Collapsed;
        SaveLabel.Text = "Saved on this device";
        SaveLabel.ToolTip = "All changes are saved locally.";
        Refresh(true);
        finished.Dispose();
        Transitions.Enter(AtlasSurface, .22, 3);
    }

    private Topic? Named(string title) => atlas.Topics.FirstOrDefault(t => t.Title == title);
    private void ShowStop(int step)
    {
        guideStep = Math.Clamp(step, 0, FirstFlight.Stops.Count - 1);
        var guide = FirstFlight.Stops[guideStep];
        GuideBand.Visibility = Visibility.Visible;
        GuideKicker.Text = $"TUTORIAL   /   {guideStep + 1:D2} OF {FirstFlight.Stops.Count:D2}";
        TourTicks.Visibility = Visibility.Visible;
        TourTicks.Children.Clear();
        for (int i = 0; i < FirstFlight.Stops.Count; i++)
        {
            var tick = new Border { Margin = new(1, 0, 1, 0) };
            tick.SetResourceReference(Border.BackgroundProperty, i == guideStep ? "Gold" : i < guideStep ? "Mint" : "Edge");
            TourTicks.Children.Add(tick);
        }
        GuideTitle.Text = guide.Title;
        GuideBody.Text = guide.Instructions;
        GuideAction.Content = guide.Action;
        GuideBack.Visibility = GuideNext.Visibility = Visibility.Visible;
        GuideBack.IsEnabled = guideStep > 0;
        GuideNext.Content = guideStep == FirstFlight.Stops.Count - 1 ? "Finish" : "Next";
        GuideExit.Content = "Pause tutorial";
        RememberStep(guideStep);
        if (notesHidden)
            ToggleNotes();
        switch (guideStep)
        {
            case 0:
                Root();
                break;
            case 1:
                if (Named("Machine Learning")is Topic galaxy)
                    OpenSystem(galaxy.Id);
                break;
            case 2:
            case 3:
                if (atlas.Find(Sample.FirstPlanet) != null)
                    Locate(Sample.FirstPlanet);
                else
                    Root();
                break;
            case 4:
                if (atlas.Constellations.Count > 0)
                    OpenSet(atlas.Constellations[0]);
                else
                    Root();
                break;
            case 5:
                if (Named("Trace a list access")is Topic trace)
                    Locate(trace.Id);
                break;
            case 6:
            case 7:
                Root();
                break;
        }

        Transitions.Enter(GuideCopy, .19, 4);
        GuideAction.Focus();
    }

    private void GuideActionClick(object sender, RoutedEventArgs e)
    {
        switch (guideStep)
        {
            case -1:
                ShowStop(0);
                break;
            case 0:
                if (Named("Machine Learning")is Topic galaxy)
                    OpenSystem(galaxy.Id);
                break;
            case 1:
                OpenSystem(Sample.FirstSystem);
                break;
            case 2:
                Locate(Sample.FirstPlanet);
                if (atlas.Find(Sample.FirstPlanet) != null)
                    notes.Edit();
                break;
            case 3:
                ReviewTopic(Sample.FirstPlanet);
                break;
            case 4:
                if (Named("Naïve Bayes")is Topic bayes)
                    Locate(bayes.Id);
                break;
            case 5:
                Levels();
                break;
            case 6:
                new AppearanceSheet(this).ShowDialog();
                break;
            case 7:
                Backup();
                break;
        }
    }

    private void GuideNextClick(object s, RoutedEventArgs e)
    {
        if (guideStep + 1 >= FirstFlight.Stops.Count)
            EndPractice(true);
        else
            ShowStop(guideStep + 1);
    }

    private void GuideBackClick(object s, RoutedEventArgs e) => ShowStop(guideStep - 1);
    private void GuideExitClick(object s, RoutedEventArgs e) => EndPractice();
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using KnownSky.Core;

namespace KnownSky;
internal sealed class PlannerSheet : Sheet
{
    private readonly Atlas atlas;
    private readonly ComboBox assessments = new()
    {
        DisplayMemberPath = nameof(StudyPlan.Name)
    };
    private readonly ListBox sessions = new()
    {
        MinHeight = 100,
        MaxHeight = 235
    };
    private readonly TextBlock summary = UI.Text("", 15, "Soft");
    private readonly TextBox moveDate = new();
    private readonly StackPanel schedule = new();
    internal List<StudyPlan> Plans { get; }
    internal Guid? OpenTopic { get; private set; }
    internal bool Review { get; private set; }
    private StudyPlan? Current => assessments.SelectedItem as StudyPlan;
    private StudySession? SelectedSession => (sessions.SelectedItem as ListBoxItem)?.Tag as StudySession;
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    internal static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    internal static DateOnly Date(string s) => DateOnly.TryParseExact(s.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : throw new ArgumentException("Enter the date as YYYY-MM-DD.");
    internal PlannerSheet(Window owner, Atlas atlas) : base(owner, "Exam or interview planner", 635, 670)
    {
        this.atlas = atlas;
        Plans = atlas.Plans.Select(p => p.Copy()).ToList();
        Field("Assessment", assessments);
        var newPlan = UI.Button("New assessment…", () =>
        {
            var create = new NewPlanSheet(this, atlas);
            if (create.ShowDialog() == true && create.Result is StudyPlan created)
            {
                Plans.Add(created);
                Reload(created);
            }
        });
        UI.Add(BodyPanel, newPlan, 9);
        UI.Add(BodyPanel, summary, 10);
        UI.Add(BodyPanel, schedule);
        AutomationProperties.SetName(sessions, "Study and revision sessions");
        UI.Add(schedule, sessions, 9);
        var tools = new WrapPanel();
        void ActionButton(string caption, Action action)
        {
            var b = UI.Button(caption, action, "Ghost");
            b.Margin = new(0, 0, 5, 4);
            tools.Children.Add(b);
        }

        ActionButton("Open session", () =>
        {
            if (SelectedSession is not StudySession item)
                return;
            OpenTopic = item.TopicId;
            Review = item.Revision && Revision.Queue(atlas, item.TopicId).Count > 0;
            Accept();
        });
        ActionButton("Toggle complete", () =>
        {
            if (SelectedSession is StudySession item)
            {
                item.Done = !item.Done;
                Draw(item);
            }
        });
        ActionButton("Reschedule unfinished from today", () =>
        {
            if (Current is not StudyPlan p)
                return;
            try
            {
                p.Reschedule(Today);
                Draw();
            }
            catch (ArgumentException ex)
            {
                Error.Text = ex.Message;
            }
        });
        UI.Add(schedule, tools, 8);
        UI.Add(schedule, UI.Text("Move the selected session and redistribute its remaining work", 14, "Soft", true), 5);
        var row = new WrapPanel();
        moveDate.Width = 135;
        moveDate.ToolTip = "YYYY-MM-DD";
        AutomationProperties.SetName(moveDate, "New session date, YYYY-MM-DD");
        row.Children.Add(moveDate);
        row.Children.Add(UI.Button("Move session", () =>
        {
            if (Current is not StudyPlan p || SelectedSession is not StudySession session)
                return;
            try
            {
                p.Reschedule(Date(moveDate.Text), session);
                Draw(session);
            }
            catch (ArgumentException ex)
            {
                Error.Text = ex.Message;
            }
        }));
        UI.Add(schedule, row);
        sessions.SelectionChanged += (_, _) =>
        {
            if (SelectedSession is StudySession s)
                moveDate.Text = Iso(s.Day);
        };
        assessments.SelectionChanged += (_, _) => Draw();
        Reload(Plans.FirstOrDefault());
        Footer("Save plan", Accept);
    }

    private void Reload(StudyPlan? plan)
    {
        assessments.ItemsSource = null;
        assessments.ItemsSource = Plans;
        assessments.SelectedItem = plan;
        Draw();
    }

    private void Draw(StudySession? select = null)
    {
        Error.Text = "";
        sessions.Items.Clear();
        var plan = Current;
        schedule.Visibility = plan == null ? Visibility.Collapsed : Visibility.Visible;
        if (plan == null)
        {
            summary.Text = "Choose a date and the topics you want to cover. Each topic gets a study session and a revision session.";
            return;
        }

        summary.Text = $"{plan.Assessment:dddd, d MMMM yyyy} · {plan.Sessions.Count(s => s.Done)} of {plan.Sessions.Count} complete";
        foreach (var session in plan.Sessions.OrderBy(s => s.Day))
        {
            string state = session.Done ? "✓ Done" : session.Day < Today ? "↻ Missed" : session.Day == Today ? "◷ Due today" : "○ Planned";
            string action = session.Revision ? "Revise" : "Study";
            string description = $"{session.Day:ddd, d MMM}  ·  {action}  ·  {atlas.Find(session.TopicId)?.Title}  ·  {state}";
            var item = new ListBoxItem
            {
                Content = UI.Text(description, 15),
                Tag = session
            };
            AutomationProperties.SetName(item, description);
            sessions.Items.Add(item);
            if (session == select)
                item.IsSelected = true;
        }

        if (sessions.SelectedIndex < 0 && sessions.Items.Count > 0)
            sessions.SelectedIndex = 0;
        if (sessions.SelectedItem != null)
            sessions.ScrollIntoView(sessions.SelectedItem);
    }
}

internal sealed class NewPlanSheet : Sheet
{
    internal StudyPlan? Result { get; private set; }

    internal NewPlanSheet(Window owner, Atlas atlas) : base(owner, "Plan an assessment", 580, 670)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var title = new TextBox();
        Field("Exam or interview name", title);
        var due = new TextBox
        {
            Text = PlannerSheet.Iso(today.AddDays(14))
        };
        Field("Assessment date (YYYY-MM-DD)", due);
        var days = new WrapPanel();
        var weekdays = new List<(DayOfWeek Day, CheckBox Check)>();
        foreach (var day in new[]
        {
            DayOfWeek.Monday,
            DayOfWeek.Tuesday,
            DayOfWeek.Wednesday,
            DayOfWeek.Thursday,
            DayOfWeek.Friday,
            DayOfWeek.Saturday,
            DayOfWeek.Sunday
        }

        )
        {
            var check = new CheckBox
            {
                Content = day.ToString()[..3],
                IsChecked = day != DayOfWeek.Sunday && day != DayOfWeek.Saturday,
                Margin = new(0, 0, 8, 5)
            };
            AutomationProperties.SetName(check, day.ToString());
            days.Children.Add(check);
            weekdays.Add((day, check));
        }

        Field("Available study days", days);
        var filter = new TextBox();
        Field("Find topics to include", filter);
        var picked = new HashSet<Guid>();
        var topics = new StackPanel();
        var count = UI.Text("", 13, "Mint");
        UI.Add(BodyPanel, count, 5);
        UI.Add(BodyPanel, new ScrollViewer { Content = topics, MaxHeight = 210, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var names = atlas.Topics.Select(t => (Topic: t, Path: string.Join(" › ", atlas.PathTo(t).Select(a => a.Title)))).ToList();
        void Count() => count.Text = $"{picked.Count} topics selected";
        void Display()
        {
            topics.Children.Clear();
            foreach (var item in names.Where(x => x.Path.Contains(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                var check = new CheckBox
                {
                    Content = UI.Text(item.Path, 14),
                    IsChecked = picked.Contains(item.Topic.Id),
                    Margin = new(0, 1, 0, 3)
                };
                AutomationProperties.SetName(check, item.Path);
                check.Click += (_, _) =>
                {
                    if (check.IsChecked == true)
                        picked.Add(item.Topic.Id);
                    else
                        picked.Remove(item.Topic.Id);
                    Count();
                };
                topics.Children.Add(check);
            }

            Count();
        }

        Display();
        filter.TextChanged += (_, _) => Display();
        Footer("Build schedule", () =>
        {
            try
            {
                int available = weekdays.Where(d => d.Check.IsChecked == true).Sum(d => 1 << (int)d.Day);
                Result = StudyPlan.Create(title.Text, today, PlannerSheet.Date(due.Text), available, atlas.Topics.Where(t => picked.Contains(t.Id)).Select(t => t.Id));
                Accept();
            }
            catch (ArgumentException ex)
            {
                Error.Text = ex.Message;
            }
        });
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnownSky.Core;

namespace KnownSky;
internal sealed class RecallSession : Sheet
{
    private readonly List<(Topic Topic, RecallCard Card)> queue;
    private readonly string destination;
    private readonly Action changed;
    private readonly int total;
    private int index, covered;
    private string response = "";
    internal RecallSession(Window owner, Atlas atlas, Topic root, Action changed) : base(owner, "Revision flight", 520, 430)
    {
        this.changed = changed;
        destination = root.Title;
        var all = Revision.Queue(atlas, root.Id);
        total = all.Count;
        covered = all.Count(x => x.Card.Rating == RecallRating.Confident);
        queue = covered == total ? all : all.Where(x => x.Card.Rating != RecallRating.Confident).ToList();
        Draw(false);
    }

    private void Draw(bool revealed)
    {
        BodyPanel.Children.Clear();
        Actions.Children.Clear();
        UI.Add(BodyPanel, UI.Tag($"{destination}   /   {covered} of {total} covered"), 10);
        if (index >= queue.Count)
        {
            UI.Add(BodyPanel, UI.Text(covered == total && total > 0 ? "Cleared for landing" : "Flight logged", 25, "Ink", true), 10);
            string message = covered == total && total > 0 ? "Every question in this branch is covered. Return to the atlas to see your rocket touch down." : $"You covered {covered} of {total} questions. Questions that need practice will lead your next flight.";
            UI.Add(BodyPanel, UI.Text(message, 17, "Soft"));
            var finish = UI.Button("Return to atlas", Accept, "Accent");
            finish.IsDefault = true;
            Actions.Children.Add(finish);
            return;
        }

        var(topic, card) = queue[index];
        UI.Add(BodyPanel, UI.Text($"{topic.Title}   ·   Question {index + 1} of {queue.Count}", 14, "Quiet"), 7);
        UI.Add(BodyPanel, UI.Text(card.Question, 23, "Ink", true), 16);
        var close = UI.Button("Return to atlas", () => DialogResult = false, "Ghost");
        close.IsCancel = true;
        Actions.Children.Add(close);
        if (!revealed && card.Format != QuestionFormat.Recall)
        {
            var check = UI.Button("Check answer", () => Draw(true), "Accent");
            check.IsDefault = true;
            check.IsEnabled = false;
            if (card.Format == QuestionFormat.Cloze)
            {
                var input = new TextBox { MinWidth = 120 };
                System.Windows.Automation.AutomationProperties.SetName(input, "Missing answer");
                input.TextChanged += (_, _) => { response = input.Text; check.IsEnabled = !string.IsNullOrWhiteSpace(response); };
                UI.Add(BodyPanel, input, 8);
                input.Focus();
            }
            else
            {
                var choices = new ListBox { ItemsSource = card.Choices };
                System.Windows.Automation.AutomationProperties.SetName(choices, "Answer choices");
                choices.SelectionChanged += (_, _) => { response = choices.SelectedItem as string ?? ""; check.IsEnabled = choices.SelectedIndex >= 0; };
                UI.Add(BodyPanel, choices, 8);
                choices.Focus();
            }
            Actions.Children.Add(check);
        }
        else if (!revealed)
        {
            var reveal = UI.Button("Reveal answer", () => Draw(true), "Accent");
            reveal.IsDefault = true;
            Actions.Children.Add(reveal);
            reveal.Focus();
        }
        else
        {
            UI.Add(BodyPanel, UI.Rule());
            if (card.Format != QuestionFormat.Recall)
                UI.Add(BodyPanel, UI.Text((card.Matches(response) ? "✓ Correct" : "↻ Needs practice") + " · Your answer: " + response, 16, "Ink", true), 6);
            UI.Add(BodyPanel, UI.Text(card.Answer, 18, "Soft"), 8);
            if (!string.IsNullOrWhiteSpace(card.Explanation)) UI.Add(BodyPanel, UI.Text(card.Explanation, 16, "Soft"), 10);
            if (card.Format != QuestionFormat.Recall)
            {
                var next = UI.Button("Log answer and continue", () => Rate(card.Matches(response) ? RecallRating.Confident : RecallRating.NeedsPractice), "Accent");
                next.IsDefault = true;
                Actions.Children.Add(next);
                next.Focus();
                return;
            }
            Actions.Children.Add(UI.Button("Needs practice", () => Rate(RecallRating.NeedsPractice)));
            Actions.Children.Add(UI.Button("I knew it", () => Rate(RecallRating.Confident), "Accent"));
        }

        void Rate(RecallRating rating)
        {
            if (card.Rating == RecallRating.Confident)
                covered--;
            card.Rating = rating;
            if (rating == RecallRating.Confident)
                covered++;
            changed();
            index++;
            response = "";
            Draw(false);
        }
    }
}

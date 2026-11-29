using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnownSky.Core;

namespace KnownSky;
internal sealed class CardEditor : Sheet
{
    internal RecallCard Result { get; private set; } = new();

    internal CardEditor(Window owner, RecallCard? current) : base(owner, "Revision question", 550, 650)
    {
        var format = new ComboBox
        {
            ItemsSource = new[]
            {
                "Recall",
                "Fill in the blank",
                "Multiple choice"
            },
            SelectedIndex = (int)(current?.Format ?? QuestionFormat.Recall)
        };
        var question = Box(current?.Question, 54);
        var answer = Box(current?.Answer, 46);
        var choices = Box(string.Join(Environment.NewLine, current?.Choices ?? []), 74);
        var explanation = Box(current?.Explanation, 54);
        var guidance = UI.Text("", 14, "Quiet");
        Field("Question type", format);
        UI.Add(BodyPanel, guidance, 8);
        Field("Question", question);
        var choicesPanel = new StackPanel();
        UI.Add(choicesPanel, UI.Text("Choices, one per line", 13, "Soft", true), 4);
        UI.Add(choicesPanel, choices, 10);
        UI.Add(BodyPanel, choicesPanel);
        Field("Answer", answer);
        Field("Explanation to show afterwards (optional)", explanation);
        void Update()
        {
            choicesPanel.Visibility = format.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
            guidance.Text = format.SelectedIndex switch
            {
                1 => "Use ___ for the missing answer. Example: A ___ JOIN keeps every row from the left table.",
                2 => "Enter one correct answer exactly as it appears in the choices. Example: Which HTTP status means Created?",
                _ => "Write a prompt and the answer you would like to recall."
            };
        }

        Update();
        format.SelectionChanged += (_, _) => Update();
        Footer("Save question", () =>
        {
            Result = new RecallCard
            {
                Format = (QuestionFormat)format.SelectedIndex,
                Question = question.Text.Trim(),
                Answer = answer.Text.Trim(),
                Explanation = explanation.Text.Trim(),
                Choices = format.SelectedIndex == 2 ? choices.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList() : []
            };
            Error.Text = QuestionRules.Error(Result) ?? "";
            if (Error.Text.Length == 0)
                Accept();
        });
        Loaded += (_, _) => question.Focus();
    }

    private static TextBox Box(string? text, double height) => new()
    {
        Text = text ?? "",
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        MinHeight = height
    };
}

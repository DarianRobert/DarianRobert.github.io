using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace KnownSky;
public static class Transitions
{
    public static readonly DependencyProperty HighlightedProperty = DependencyProperty.RegisterAttached("Highlighted", typeof(bool), typeof(Transitions), new PropertyMetadata(false, HoverChanged));
    public static bool GetHighlighted(DependencyObject target) => (bool)target.GetValue(HighlightedProperty);
    public static void SetHighlighted(DependencyObject target, bool value) => target.SetValue(HighlightedProperty, value);
    private static void HoverChanged(DependencyObject target, DependencyPropertyChangedEventArgs change)
    {
        if (target is UIElement wash)
            Fade(wash, (bool)change.NewValue ? 1 : 0, .12);
    }

    internal static void Enter(FrameworkElement element, double seconds = .20, double distance = 7)
    {
        if (!SystemParameters.ClientAreaAnimation)
            return;
        var offset = new TranslateTransform();
        element.RenderTransform = offset;
        element.BeginAnimation(UIElement.OpacityProperty, Ease(0, 1, seconds));
        offset.BeginAnimation(TranslateTransform.YProperty, Ease(distance, 0, seconds));
    }

    internal static void Fade(UIElement element, double to, double seconds, Action? completed = null)
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            element.Opacity = to;
            completed?.Invoke();
            return;
        }

        var fade = Ease(element.Opacity, to, seconds);
        element.Opacity = to;
        if (completed != null)
            fade.Completed += (_, _) => completed();
        element.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private static DoubleAnimation Ease(double from, double to, double seconds) => new(from, to, TimeSpan.FromSeconds(seconds))
    {
        EasingFunction = new CubicEase
        {
            EasingMode = EasingMode.EaseOut
        },
        FillBehavior = FillBehavior.Stop
    };
    internal static void Opened(object sender, RoutedEventArgs args)
    {
        if (sender is ContextMenu menu && menu.Template.FindName("PopupFrameRoot", menu)is FrameworkElement frame)
            Enter(frame, .16, -5);
    }

    internal static void MenuAction(MenuItem item, ContextMenu menu, Action action)
    {
        item.StaysOpenOnClick = true;
        item.Click += (_, _) =>
        {
            if (menu.Tag is true)
                return;
            menu.Tag = true;
            if (SystemParameters.ClientAreaAnimation && menu.Template.FindName("PopupFrameRoot", menu)is FrameworkElement frame)
                Fade(frame, 0, .085, Finish);
            else
                Finish();
            void Finish()
            {
                menu.IsOpen = false;
                action();
            }
        };
    }
}

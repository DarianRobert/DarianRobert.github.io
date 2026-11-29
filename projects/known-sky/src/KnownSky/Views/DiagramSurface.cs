using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KnownSky.Core;

namespace KnownSky;
internal sealed class DiagramSurface : FrameworkElement
{
    private static readonly Brush[] Colours = [Brushes.OrangeRed, Brushes.DodgerBlue, Brushes.Gold, Brushes.MediumSeaGreen];
    private readonly BitmapSource image;
    private readonly List<DiagramMark> marks;
    private List<Vec>? stroke;
    internal DiagramTool? Tool { get; set; }
    internal int Colour { get; set; }
    internal string Label { get; set; } = "";
    internal bool LayersVisible { get; set; } = true;

    internal event Action? Edited;
    internal DiagramSurface(BitmapSource bitmap, List<DiagramMark> marks)
    {
        image = bitmap;
        this.marks = marks;
        Focusable = false;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var area = new Rect(RenderSize);
        if (area.Width <= 0 || area.Height <= 0)
            return;
        dc.DrawImage(image, area);
        if (!LayersVisible)
            return;
        dc.PushClip(new RectangleGeometry(area));
        foreach (var mark in marks)
            DrawMark(dc, mark);
        if (stroke is { Count: > 1 } && Tool is DiagramTool mode)
            DrawMark(dc, new(mode, stroke, Label, Colour));
        dc.Pop();
    }

    private void DrawMark(DrawingContext dc, DiagramMark mark)
    {
        Point Scale(Vec p) => new(p.X * ActualWidth, p.Y * ActualHeight);
        var first = Scale(mark.Points[0]);
        var last = Scale(mark.Points[^1]);
        double unit = Math.Max(.5, Math.Min(ActualWidth, ActualHeight) / 110);
        var brush = Colours[mark.Colour];
        var pen = new Pen(brush, Math.Max(.9, unit * .72))
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        switch (mark.Tool)
        {
            case DiagramTool.Highlight:
                var rect = new Rect(first, last);
                dc.PushOpacity(.29);
                dc.DrawRectangle(brush, null, rect);
                dc.Pop();
                dc.DrawRectangle(null, new Pen(brush, unit * .45), rect);
                break;
            case DiagramTool.Label:
                var label = new FormattedText(mark.Label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(UI.Font("Sans"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), Math.Max(5, unit * 3.6), Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                label.MaxTextWidth = Math.Max(1, ActualWidth - unit * 2);
                var origin = new Point(Math.Clamp(first.X, 0, Math.Max(0, ActualWidth - label.Width - unit * 2)), Math.Clamp(first.Y, 0, Math.Max(0, ActualHeight - label.Height - unit)));
                dc.DrawRectangle(Brushes.Black, new Pen(brush, unit * .4), new Rect(origin, new Size(label.Width + unit * 2, label.Height + unit)));
                dc.DrawText(label, new(origin.X + unit, origin.Y + unit * .5));
                break;
            case DiagramTool.Pen:
                var path = new StreamGeometry();
                using (var context = path.Open())
                {
                    context.BeginFigure(first, false, false);
                    for (int i = 1; i < mark.Points.Count; i++)
                        context.LineTo(Scale(mark.Points[i]), true, true);
                }

                dc.DrawGeometry(null, pen, path);
                break;
            case DiagramTool.Arrow:
                dc.DrawLine(pen, first, last);
                Vector along = first - last;
                if (along.Length < .01)
                    break;
                double head = Math.Min(along.Length * .5, unit * 4);
                along.Normalize();
                Vector side = new(-along.Y, along.X);
                dc.DrawLine(pen, last, last + (along + side * .52) * head);
                dc.DrawLine(pen, last, last + (along - side * .52) * head);
                break;
        }
    }

    private Vec At(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        return new(Math.Clamp(p.X / Math.Max(1, ActualWidth), 0, 1), Math.Clamp(p.Y / Math.Max(1, ActualHeight), 0, 1));
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (!LayersVisible || Tool == null)
            return;
        if (Tool == DiagramTool.Label)
        {
            if (string.IsNullOrWhiteSpace(Label))
                return;
            marks.Add(new(DiagramTool.Label, [At(e)], Label.Trim(), Colour));
            Edited?.Invoke();
            InvalidateVisual();
        }
        else
        {
            stroke = [At(e), At(e)];
            CaptureMouse();
        }

        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (stroke == null)
            return;
        var point = At(e);
        if (Tool == DiagramTool.Pen && stroke.Count < 8192)
        {
            if (point != stroke[^1])
                stroke.Add(point);
        }
        else
            stroke[^1] = point;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (stroke == null || Tool == null)
            return;
        stroke[^1] = At(e);
        if (stroke.Exists(p => p != stroke[0]))
        {
            marks.Add(new(Tool.Value, stroke, "", Colour));
            Edited?.Invoke();
        }

        stroke = null;
        ReleaseMouseCapture();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        stroke = null;
        InvalidateVisual();
    }
}

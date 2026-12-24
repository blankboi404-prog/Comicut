using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace ComicCut.Desktop;

// Keep tool descriptions inside the topmost capture window.
public sealed class HoverHelp
{
    private readonly Canvas canvas;
    private readonly Border bubble;
    private readonly StackPanel content = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private Button? target;
    private string title = "", description = "";
    public HoverHelp(Canvas canvas)
    {
        this.canvas = canvas;
        bubble = Visuals.Card(content, 9, 10);
        bubble.IsHitTestVisible = false; bubble.Visibility = Visibility.Collapsed;
        bubble.MaxWidth = 250; Panel.SetZIndex(bubble, 100); canvas.Children.Add(bubble);
        timer.Tick += (_, _) => Show();
        canvas.Unloaded += (_, _) => Hide();
    }
    public void Attach(Button button, string name, string detail)
    {
        button.ToolTip = null;
        AutomationProperties.SetName(button, name);
        AutomationProperties.SetHelpText(button, detail);
        button.MouseEnter += (_, _) =>
        {
            Hide(); target = button; title = name; description = detail; timer.Start();
        };
        button.MouseLeave += (_, _) => Hide();
        button.Click += (_, _) => Hide();
    }
    private void Hide()
    {
        timer.Stop(); bubble.Visibility = Visibility.Collapsed; target = null;
    }
    private void Show()
    {
        timer.Stop();
        if (target is null || !target.IsMouseOver || !target.IsVisible) return;
        content.Children.Clear();
        var heading = Visuals.Text(title, 13); heading.FontWeight = FontWeights.SemiBold;
        content.Children.Add(heading);
        var text = Visuals.Text(description, 12, true); text.Margin = new Thickness(0, 3, 0, 0);
        content.Children.Add(text);
        bubble.Visibility = Visibility.Visible; bubble.Measure(new Size(250, double.PositiveInfinity));
        var at = target.TranslatePoint(new Point(0, target.ActualHeight), canvas);
        double x = Math.Clamp(at.X, 4, Math.Max(4, canvas.ActualWidth - bubble.DesiredSize.Width - 4));
        double y = at.Y + 6;
        if (y + bubble.DesiredSize.Height > canvas.ActualHeight - 4)
            y = Math.Max(4, at.Y - target.ActualHeight - bubble.DesiredSize.Height - 6);
        Canvas.SetLeft(bubble, x); Canvas.SetTop(bubble, y);
    }
}

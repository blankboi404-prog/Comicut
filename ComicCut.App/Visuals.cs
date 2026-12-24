using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Data;

namespace ComicCut.Desktop;

public static class Visuals
{
    private static readonly System.Collections.Generic.Dictionary<string, string> Icons = new()
    {
        ["capture"] = "M3,8 L3,4 8,4 M16,4 L21,4 21,8 M21,16 L21,20 16,20 M8,20 L3,20 3,16 M9,12 L15,12 M12,9 L12,15",
        ["open"] = "M3,18 L3,6 10,6 12,9 21,9 19,19 3,19 Z",
        ["history"] = "M4,11 A8,8 0 1 1 7,18 M4,6 L4,11 9,11 M12,7 L12,12 16,14",
        ["settings"] = "M12,3 L14,6 18,5 19,9 22,12 19,15 18,19 14,18 12,21 9,18 5,19 4,15 2,12 5,9 6,5 10,6 Z M9,12 A3,3 0 1 0 15,12 A3,3 0 1 0 9,12",
        ["undo"] = "M9,5 L4,10 9,15 M4,10 L14,10 Q21,10 20,19",
        ["redo"] = "M15,5 L20,10 15,15 M20,10 L10,10 Q3,10 4,19",
        ["background"] = "M12,3 Q5,11 5,15 A7,7 0 0 0 19,15 Q19,11 12,3 Z M8,15 Q8,18 11,18",
        ["copy"] = "M8,7 L8,3 20,3 20,16 16,16 M4,7 L16,7 16,21 4,21 Z",
        ["save"] = "M4,3 L17,3 21,7 21,21 3,21 3,3 Z M7,3 L7,10 16,10 16,3 M7,21 L7,14 17,14 17,21",
        ["close"] = "M6,6 L18,18 M18,6 L6,18",
        ["polygon"] = "M4,7 L13,3 21,9 18,20 6,19 Z",
        ["rect"] = "M3,5 L21,5 21,19 3,19 Z",
        ["free"] = "M3,18 Q5,3 9,9 T15,14 Q19,20 21,5",
        ["min"] = "M5,13 L19,13",
        ["check"] = "M4,12 L10,18 20,6",
        ["info"] = "M12,3 A9,9 0 1 1 12,21 A9,9 0 1 1 12,3 M12,11 L12,17 M12,7 L12,8"
    };
    public static FrameworkElement Icon(string name, double size = 20)
    {
        var path = new Path { Data = System.Windows.Media.Geometry.Parse(Icons[name]), StrokeThickness = 1.7,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round, Stretch = Stretch.Uniform, Width = size, Height = size };
        path.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1) });
        return path;
    }
    public static Button Action(string label, string icon, Action action, bool iconOnly = false)
    {
        var stack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(Icon(icon));
        if (!iconOnly)
        {
            var text = new TextBlock { Text = label, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };
            text.SetBinding(TextBlock.ForegroundProperty, new Binding("Foreground") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1) });
            stack.Children.Add(text);
        }
        var button = new Button { Content = stack, ToolTip = label, Padding = iconOnly ? new Thickness(10) : new Thickness(15, 10, 15, 10) };
        button.Click += (_, _) => action();
        return button;
    }
    public static TextBlock Text(string text, double size = 14, bool muted = false)
    {
        var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
        t.SetResourceReference(TextBlock.ForegroundProperty, muted ? "Muted" : "Text"); return t;
    }
    public static Border Card(UIElement child, double radius = 12, double padding = 16)
    {
        var b = new Border { Child = child, CornerRadius = new CornerRadius(radius), Padding = new Thickness(padding), BorderThickness = new Thickness(1) };
        b.SetResourceReference(Border.BackgroundProperty, "Panel"); b.SetResourceReference(Border.BorderBrushProperty, "Line"); return b;
    }
    public static void Theme(string theme)
    {
        bool light = theme == "Light";
        var colors = light
            ? new[] { "#F5F4FA", "#FFFFFF", "#242238", "#64657A", "#7052D5", "#DCD9E8" }
            : new[] { "#171A23", "#222633", "#F0F1F7", "#A4AABD", "#A58AFF", "#363B4B" };
        string[] keys = ["Surface", "Panel", "Text", "Muted", "Accent", "Line"];
        for (int i = 0; i < keys.Length; i++)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i])); brush.Freeze();
            Application.Current.Resources[keys[i]] = brush;
        }
    }
}

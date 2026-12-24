using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace ComicCut.Desktop;

public sealed class BackgroundWindow : StudioWindow
{
    public string Value { get; private set; }
    public int PaddingValue { get; private set; }
    private readonly TextBox hex = new(), padding = new();
    public BackgroundWindow(string value, int pad) : base("Background and padding", 390, 330)
    {
        Value = value; PaddingValue = pad; hex.Text = value; padding.Text = pad.ToString();
        var stack = new StackPanel { Margin = new Thickness(18, 0, 18, 16) };
        var title = Visuals.Text("Output background", 22); title.FontWeight = FontWeights.SemiBold; stack.Children.Add(title);
        var swatches = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 8) };
        foreach (var (label, color) in new[] { ("Transparent", "#00000000"), ("Black", "#FF000000"), ("White", "#FFFFFFFF") })
        {
            var button = new Button { Content = label, Padding = new Thickness(9, 7, 9, 7), Margin = new Thickness(0, 0, 5, 0) };
            button.Click += (_, _) => hex.Text = color; swatches.Children.Add(button);
        }
        stack.Children.Add(swatches);
        var row = new DockPanel();
        var custom = new Button { Content = "Pick color…", Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(8, 5, 8, 5) };
        custom.Click += (_, _) =>
        {
            using var picker = new Forms.ColorDialog { FullOpen = true };
            if (picker.ShowDialog() == Forms.DialogResult.OK) hex.Text = "#FF" + picker.Color.R.ToString("X2") + picker.Color.G.ToString("X2") + picker.Color.B.ToString("X2");
        };
        DockPanel.SetDock(custom, Dock.Right); row.Children.Add(custom); row.Children.Add(hex); stack.Children.Add(row);
        var labelPad = Visuals.Text("Padding (pixels)", 13, true); labelPad.Margin = new Thickness(0, 12, 0, 4); stack.Children.Add(labelPad); stack.Children.Add(padding);
        var save = Visuals.Action("Apply", "check", () =>
        {
            try
            {
                _ = ColorsUtil.Parse(hex.Text);
                if (!int.TryParse(padding.Text, out int n) || n < 0 || n > 4096) throw new Exception("Padding must be between 0 and 4096.");
                Value = hex.Text; PaddingValue = n; DialogResult = true;
            }
            catch (Exception e) { ComicCut.App.Error(e); }
        });
        save.Margin = new Thickness(0, 14, 0, 0); stack.Children.Add(save); Layout.Children.Add(stack);
    }
}

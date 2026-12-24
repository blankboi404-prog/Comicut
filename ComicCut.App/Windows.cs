using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace ComicCut.Desktop;

public class StudioWindow : Window
{
    protected readonly DockPanel Layout = new();
    protected StudioWindow(string title, double width, double height)
    {
        Title = title; Width = width; Height = height; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SetResourceReference(BackgroundProperty, "Surface"); SetResourceReference(ForegroundProperty, "Text");
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
        var frame = new Border { BorderThickness = new Thickness(1), Child = Layout };
        frame.SetResourceReference(Border.BackgroundProperty, "Surface");
        frame.SetResourceReference(Border.BorderBrushProperty, "Line"); Content = frame;
        var bar = new DockPanel { Height = 44, LastChildFill = true, Margin = new Thickness(16, 0, 8, 0) };
        DockPanel.SetDock(bar, Dock.Top);
        var close = Visuals.Action("Close", "close", Close, true);
        close.Padding = new Thickness(7); DockPanel.SetDock(close, Dock.Right); bar.Children.Add(close);
        var caption = Visuals.Text(title, 13, true); caption.VerticalAlignment = VerticalAlignment.Center; bar.Children.Add(caption);
        bar.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 1) DragMove(); };
        Layout.Children.Add(bar);
    }
}

public sealed class HomeWindow : StudioWindow
{
    private readonly ComicCut.App app;
    private readonly StackPanel recent = new();
    public HomeWindow(ComicCut.App app) : base("ComicCut · Studio", 590, 465)
    {
        this.app = app;
        var body = new StackPanel { Margin = new Thickness(24, 5, 24, 20) };
        var hero = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 22) };
        var logo = new Image { Source = new BitmapImage(new Uri("pack://application:,,,/ComicCut;component/Assets/ComicCut.png")), Width = 66, Height = 66, Margin = new Thickness(0, 0, 15, 0) };
        hero.Children.Add(logo);
        var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var brand = Visuals.Text("ComicCut", 30); brand.FontWeight = FontWeights.SemiBold; title.Children.Add(brand);
        title.Children.Add(Visuals.Text("Comic capture studio", 14, true)); hero.Children.Add(title); body.Children.Add(hero);
        var primary = Visuals.Action("Capture screen     ·     " + app.Prefs.Shortcut, "capture", app.Capture);
        primary.HorizontalAlignment = HorizontalAlignment.Stretch; primary.Padding = new Thickness(16, 13, 16, 13);
        primary.SetResourceReference(Button.BackgroundProperty, "Accent");
        primary.Foreground = new SolidColorBrush(Color.FromRgb(25, 19, 43));
        primary.Margin = new Thickness(0, 0, 0, 9); body.Children.Add(primary);
        var actions = new Grid();
        for (int i = 0; i < 3; i++) actions.ColumnDefinitions.Add(new ColumnDefinition());
        var buttons = new[] { Visuals.Action("Open image", "open", Open), Visuals.Action("History", "history", History), Visuals.Action("Settings", "settings", Settings) };
        for (int i = 0; i < 3; i++) { buttons[i].Margin = new Thickness(i == 0 ? 0 : 5, 0, i == 2 ? 0 : 5, 0); Grid.SetColumn(buttons[i], i); actions.Children.Add(buttons[i]); }
        body.Children.Add(actions);
        var label = Visuals.Text("RECENT FILES", 11, true); label.FontWeight = FontWeights.SemiBold; label.Margin = new Thickness(0, 25, 0, 8); body.Children.Add(label);
        body.Children.Add(recent);
        var about = Visuals.Action("About ComicCut", "info", () => new AboutWindow { Owner = this }.ShowDialog());
        about.HorizontalAlignment = HorizontalAlignment.Left; about.Padding = new Thickness(8, 4, 8, 4);
        about.Margin = new Thickness(0, 12, 0, 0); body.Children.Add(about);
        Layout.Children.Add(body);
        IsVisibleChanged += (_, _) => { if (IsVisible) RefreshRecent(); };
    }
    private void RefreshRecent()
    {
        recent.Children.Clear();
        var files = app.Prefs.Recent.Where(File.Exists).Take(2).ToList();
        if (files.Count == 0) recent.Children.Add(Visuals.Text("Your opened images and projects will appear here.", 13, true));
        foreach (string file in files)
        {
            var button = new Button { Content = Path.GetFileName(file), ToolTip = file, HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 2) };
            button.Click += (_, _) => app.OpenImage(file); recent.Children.Add(button);
        }
    }
    private void Open()
    {
        var dialog = new OpenFileDialog { Filter = "Images and ComicCut projects|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.webp;*.comiccut|All files|*.*" };
        if (dialog.ShowDialog() == true) app.OpenImage(dialog.FileName);
    }
    private void History() { new HistoryWindow(app) { Owner = this }.ShowDialog(); }
    private void Settings() { new SettingsWindow(app) { Owner = this }.ShowDialog(); }
}

public sealed class SettingsWindow : StudioWindow
{
    private readonly ComicCut.App app;
    private readonly ComboBox theme = new(), grid = new();
    private readonly TextBox shortcut = new(), folder = new(), filename = new(), padding = new(), zoom = new();
    private readonly CheckBox visible = new(), magnetic = new(), align = new(), orthogonal = new(), startup = new();
    public SettingsWindow(ComicCut.App app) : base("Settings", 510, 640)
    {
        this.app = app;
        var p = app.Prefs;
        var stack = new StackPanel { Margin = new Thickness(20, 0, 20, 18) };
        var header = Visuals.Text("Studio settings", 24); header.FontWeight = FontWeights.SemiBold; stack.Children.Add(header);
        theme.ItemsSource = new[] { "Dark", "Light" }; theme.SelectedItem = p.Theme;
        grid.ItemsSource = new[] { 1, 2, 4, 8, 16 }; grid.SelectedItem = p.Grid;
        shortcut.Text = p.Shortcut; folder.Text = p.SaveFolder; filename.Text = p.Filename; padding.Text = p.Padding.ToString(); zoom.Text = p.Zoom.ToString();
        visible.Content = "Show pixel grid"; visible.IsChecked = p.ShowGrid;
        magnetic.Content = "Snap to corners and edges"; magnetic.IsChecked = p.Magnetic;
        align.Content = "Smart alignment guides"; align.IsChecked = p.Align;
        orthogonal.Content = "Keep polygon edges horizontal or vertical"; orthogonal.IsChecked = p.Orthogonal;
        startup.Content = "Start with Windows"; startup.IsChecked = p.Startup;
        Field(stack, "Theme", theme); Field(stack, "Capture shortcut", shortcut);
        Field(stack, "Snap grid (pixels)", grid);
        foreach (var c in new[] { visible, magnetic, align, orthogonal, startup })
        { c.Foreground = (Brush)Application.Current.Resources["Text"]; c.Margin = new Thickness(0, 4, 0, 4); stack.Children.Add(c); }
        Field(stack, "Magnifier zoom (2–32×)", zoom);
        Field(stack, "Save folder", folder); Field(stack, "Filename template", filename); Field(stack, "Padding (pixels)", padding);
        var save = Visuals.Action("Save settings", "check", Save); save.Margin = new Thickness(0, 12, 0, 0); stack.Children.Add(save);
        Layout.Children.Add(new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
    }
    private static void Field(StackPanel stack, string label, Control control)
    {
        var t = Visuals.Text(label, 12, true); t.Margin = new Thickness(0, 10, 0, 4); stack.Children.Add(t);
        control.MinHeight = 28; stack.Children.Add(control);
    }
    private void Save()
    {
        try
        {
            _ = ComicCut.App.ParseShortcut(shortcut.Text);
            if (!int.TryParse(padding.Text, out int pad) || pad < 0 || pad > 4096) throw new Exception("Padding must be between 0 and 4096.");
            if (!int.TryParse(zoom.Text, out int z) || z < 2 || z > 32) throw new Exception("Magnifier zoom must be between 2 and 32.");
            if (string.IsNullOrWhiteSpace(folder.Text) || string.IsNullOrWhiteSpace(filename.Text)) throw new Exception("Enter a save folder and filename template.");
            if (!app.SetShortcut(shortcut.Text)) throw new Exception("That shortcut is already in use. Choose another.");
            var p = app.Prefs;
            p.Theme = (string)theme.SelectedItem; p.Shortcut = shortcut.Text; p.Grid = (int)grid.SelectedItem;
            p.ShowGrid = visible.IsChecked == true; p.Magnetic = magnetic.IsChecked == true; p.Align = align.IsChecked == true;
            p.Orthogonal = orthogonal.IsChecked == true;
            p.SaveFolder = folder.Text; p.Filename = filename.Text; p.Padding = pad; p.Zoom = z;
            app.SetStartup(startup.IsChecked == true); p.Startup = startup.IsChecked == true;
            app.SavePreferences(); Close();
        }
        catch (Exception e) { ComicCut.App.Error(e); }
    }
}

public sealed class AboutWindow : StudioWindow
{
    public AboutWindow() : base("About", 390, 235)
    {
        var stack = new StackPanel { Margin = new Thickness(20, 3, 20, 16) };
        var title = Visuals.Text("ComicCut", 28); title.FontWeight = FontWeights.SemiBold; stack.Children.Add(title);
        stack.Children.Add(Visuals.Text("Version 1.0.2  ·  Comic capture studio", 14, true));
        var privacy = Visuals.Text("Images and projects are processed and stored locally.", 13, true);
        privacy.Margin = new Thickness(0, 18, 0, 0); stack.Children.Add(privacy);
        Layout.Children.Add(stack);
    }
}

public sealed class HistoryWindow : StudioWindow
{
    private readonly ComicCut.App app;
    private readonly TextBox search = new() { MinHeight = 30 };
    private readonly StackPanel list = new();
    public HistoryWindow(ComicCut.App app) : base("Capture history", 560, 520)
    {
        this.app = app;
        var panel = new DockPanel { Margin = new Thickness(20, 0, 20, 18) };
        var header = Visuals.Text("Capture history", 24); header.FontWeight = FontWeights.SemiBold;
        header.Margin = new Thickness(0, 0, 0, 12); DockPanel.SetDock(header, Dock.Top); panel.Children.Add(header);
        search.ToolTip = "Search by name or date"; search.Margin = new Thickness(0, 0, 0, 12);
        DockPanel.SetDock(search, Dock.Top); panel.Children.Add(search);
        panel.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Layout.Children.Add(panel); search.TextChanged += (_, _) => Refresh(); Refresh();
    }
    private void Refresh()
    {
        list.Children.Clear();
        var entries = app.Store.ReadHistory().Where(x => (x.Name + " " + x.Created.ToString("g")).Contains(search.Text, StringComparison.OrdinalIgnoreCase)).ToList();
        if (entries.Count == 0) list.Children.Add(Visuals.Text("No matching captures.", 14, true));
        foreach (var entry in entries)
        {
            var row = new DockPanel { LastChildFill = true };
            var thumb = new Image { Width = 72, Height = 54, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 12, 0) };
            try
            {
                var bmp = new BitmapImage(); bmp.BeginInit(); bmp.UriSource = new Uri(app.Store.HistoryPath(entry.Id));
                bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.DecodePixelWidth = 144; bmp.EndInit(); thumb.Source = bmp;
            }
            catch (Exception) { }
            DockPanel.SetDock(thumb, Dock.Left); row.Children.Add(thumb);
            var delete = Visuals.Action("Delete capture", "close", () =>
            {
                if (MessageBox.Show("Delete this history entry?", "ComicCut", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                { app.Store.DeleteHistory(entry.Id); Refresh(); }
            }, true);
            DockPanel.SetDock(delete, Dock.Right); row.Children.Add(delete);
            var open = new Button { Content = entry.Name + "\n" + entry.Created.ToString("g") + "  ·  " + entry.Width + " × " + entry.Height, Margin = new Thickness(0, 0, 8, 0) };
            open.Click += (_, _) => app.OpenImage(app.Store.HistoryPath(entry.Id)); row.Children.Add(open);
            var card = Visuals.Card(row, 10, 8); card.Margin = new Thickness(0, 0, 0, 8); list.Children.Add(card);
        }
    }
}

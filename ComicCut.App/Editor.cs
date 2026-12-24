using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using ComicCut.Core;
using Microsoft.Win32;
using Drawing = System.Drawing;
using Geometry = ComicCut.Core.Geometry;

namespace ComicCut.Desktop;

public enum SelectionMode { Polygon, Rectangle, Freehand }

public sealed class EditorSession
{
    public ComicCut.App App { get; }
    public Raster Image { get; }
    public BitmapSource Bitmap { get; }
    public Selection Selection { get; } = new();
    public SelectionMode Mode { get; set; } = SelectionMode.Polygon;
    public string Background { get; set; }
    public int Padding { get; set; }
    public int Zoom { get; set; }
    public int ActiveVertex { get; set; } = -1;
    public Drawing.Rectangle? ScreenBounds { get; private set; }
    public readonly List<EditorWindow> Windows = new();
    public PointD Cursor { get; set; }
    public bool CursorVisible { get; set; }
    public bool Dragging { get; set; }
    public bool Drawing { get; set; }
    public PointD Anchor { get; set; }
    private Action? onClose;
    private bool closing;
    public EditorSession(ComicCut.App app, Raster image)
    {
        App = app; Image = image; Bitmap = Images.Bitmap(image);
        Background = app.Prefs.Background; Padding = app.Prefs.Padding; Zoom = Math.Clamp(app.Prefs.Zoom, 2, 32);
    }
    public void Restore(ProjectData data)
    {
        Selection.Load(data.Points.Select(p => Geometry.Clamp(p, Image.Width, Image.Height)));
        Background = data.Background; Padding = Math.Clamp(data.Padding, 0, 4096);
    }
    public void OpenScreen(Drawing.Rectangle bounds, Drawing.Rectangle[] screens, Action done)
    {
        ScreenBounds = bounds; onClose = done;
        foreach (var screen in screens)
        {
            var window = new EditorWindow(this, screen); Windows.Add(window); window.Show();
        }
        var cursor = System.Windows.Forms.Cursor.Position;
        var active = Windows.FirstOrDefault(w => w.Screen?.Contains(cursor) == true) ?? Windows[0];
        active.Activate(); active.FocusSurface();
    }
    public void OpenDocument()
    {
        var window = new EditorWindow(this, null); Windows.Add(window); window.Show(); window.FocusSurface();
    }
    public void Refresh()
    {
        foreach (var w in Windows) w.Refresh();
    }
    public void Close()
    {
        if (closing) return;
        closing = true;
        App.Prefs.Zoom = Zoom;
        try { App.SavePreferences(); } catch (Exception e) { ComicCut.App.Error(e); }
        foreach (var w in Windows.ToArray()) w.Close();
        Windows.Clear(); onClose?.Invoke();
    }
    public bool IsClosing => closing;
    public void WindowClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!closing)
        {
            e.Cancel = true;
            System.Windows.Application.Current.Dispatcher.BeginInvoke(Close);
        }
    }
    public PointD Snap(PointD p, double tolerance, int exclude = -1)
    {
        var prefs = App.Prefs;
        var q = Geometry.Snap(p, prefs.Grid, Selection.Points, tolerance, exclude, prefs.Magnetic, prefs.Align);
        return Geometry.Clamp(new(Math.Round(q.X), Math.Round(q.Y)), Image.Width, Image.Height);
    }
    public PointD Place(PointD p, double tolerance, bool shift)
    {
        var q = Snap(p, tolerance);
        if (Selection.Points.Count == 0 || !(App.Prefs.Orthogonal || shift)) return q;
        var anchor = Selection.Points[^1];
        // Choose the axis from the pointer before magnetic snapping.
        var axis = Geometry.ConstrainAxis(anchor, p);
        return new(axis.X == anchor.X ? anchor.X : q.X, axis.Y == anchor.Y ? anchor.Y : q.Y);
    }
    public void Finish()
    {
        if (Selection.Points.Count < 3) return;
        if (!Selection.Closed)
        {
            Selection.Checkpoint();
            if (App.Prefs.Orthogonal && Mode == SelectionMode.Polygon)
            {
                var first = Selection.Points[0]; var last = Selection.Points[^1];
                if (first.X != last.X && first.Y != last.Y)
                    Selection.Points.Add(new(first.X, last.Y));
            }
            Selection.Closed = true;
        }
        Refresh();
    }
    public Raster Result()
    {
        if (!Selection.Closed) throw new InvalidOperationException("Close the selection first.");
        return Image.Crop(Selection.Points, Padding, ColorsUtil.Parse(Background));
    }
    public void Copy()
    {
        try { var result = Result(); Images.Copy(result); App.Store.AddHistory(result, "Clipboard " + DateTime.Now.ToString("g")); Close(); }
        catch (Exception e) { ComicCut.App.Error(e); }
    }
    private string SuggestedName()
    {
        var now = DateTime.Now;
        string name = App.Prefs.Filename.Replace("{date}", now.ToString("yyyy-MM-dd")).Replace("{time}", now.ToString("HHmmss")).Replace("{width}", Geometry.Bounds(Selection.Points, Image.Width, Image.Height).Width.ToString()).Replace("{height}", Geometry.Bounds(Selection.Points, Image.Width, Image.Height).Height.ToString());
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return string.IsNullOrWhiteSpace(name) ? "ComicCut" : name;
    }
    public void Save(bool dialog, bool project = false)
    {
        try
        {
            var result = Result();
            string path;
            if (dialog)
            {
                var picker = new SaveFileDialog { Filter = "PNG image|*.png|JPEG image|*.jpg|WebP lossless|*.webp|Editable project|*.comiccut", FilterIndex = project ? 4 : 1, FileName = SuggestedName(), InitialDirectory = Directory.Exists(App.Prefs.SaveFolder) ? App.Prefs.SaveFolder : null, AddExtension = true };
                var owner = Windows.FirstOrDefault(w => w.IsActive) ?? Windows.FirstOrDefault();
                if ((owner is null ? picker.ShowDialog() : picker.ShowDialog(owner)) != true) return;
                path = picker.FileName;
            }
            else
            {
                Directory.CreateDirectory(App.Prefs.SaveFolder);
                path = Path.Combine(App.Prefs.SaveFolder, SuggestedName() + ".png");
                for (int n = 2; File.Exists(path); n++) path = Path.Combine(App.Prefs.SaveFolder, SuggestedName() + "_" + n + ".png");
            }
            string extension = Path.GetExtension(path).ToUpperInvariant();
            if (extension == ".COMICCUT")
            {
                var owner = Windows.FirstOrDefault(w => w.IsActive) ?? Windows.FirstOrDefault();
                const string warning = "Editable projects include the entire original image, including areas outside the selection. Save this project?";
                var answer = owner is null
                    ? MessageBox.Show(warning, "Save editable project", MessageBoxButton.YesNo, MessageBoxImage.Question)
                    : MessageBox.Show(owner, warning, "Save editable project", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;
            }
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                if (extension == ".COMICCUT") LocalStore.SaveProject(temp, Image, new(Selection.Points.ToList(), Background, Padding));
                else using (var file = File.Create(temp)) Images.Write(file, result, extension.TrimStart('.'));
                File.Move(temp, path, true);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            App.RememberFile(path); App.Store.AddHistory(result, Path.GetFileName(path)); Close();
        }
        catch (Exception e) { ComicCut.App.Error(e); }
    }
    public void EditBackground(Window owner)
    {
        var dialog = new BackgroundWindow(Background, Padding) { Owner = owner, Topmost = ScreenBounds != null };
        if (dialog.ShowDialog() == true) { Background = dialog.Value; Padding = dialog.PaddingValue; Refresh(); }
    }
    public void Key(KeyEventArgs e, Window owner)
    {
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control), shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if (e.Key == System.Windows.Input.Key.Escape) { Close(); e.Handled = true; return; }
        if (ctrl)
        {
            switch (e.Key)
            {
                case System.Windows.Input.Key.Z: if (shift) Selection.Redo(); else Selection.Undo(); break;
                case System.Windows.Input.Key.Y: Selection.Redo(); break;
                case System.Windows.Input.Key.C when Selection.Closed: Copy(); e.Handled = true; return;
                case System.Windows.Input.Key.S when Selection.Closed: Save(shift); e.Handled = true; return;
                default: return;
            }
        }
        else switch (e.Key)
        {
            case System.Windows.Input.Key.Enter: Finish(); break;
            case System.Windows.Input.Key.D1: Mode = SelectionMode.Polygon; break;
            case System.Windows.Input.Key.D2: Mode = SelectionMode.Rectangle; break;
            case System.Windows.Input.Key.D3: Mode = SelectionMode.Freehand; break;
            case System.Windows.Input.Key.Delete or System.Windows.Input.Key.Back:
                if (ActiveVertex >= 0 && ActiveVertex < Selection.Points.Count)
                {
                    Selection.Checkpoint(); Selection.Points.RemoveAt(ActiveVertex); ActiveVertex = -1;
                    if (Selection.Points.Count < 3) Selection.Closed = false;
                }
                break;
            case System.Windows.Input.Key.Left or System.Windows.Input.Key.Right or System.Windows.Input.Key.Up or System.Windows.Input.Key.Down:
                if (Selection.Points.Count == 0) return;
                int dx = e.Key == System.Windows.Input.Key.Left ? -1 : e.Key == System.Windows.Input.Key.Right ? 1 : 0;
                int dy = e.Key == System.Windows.Input.Key.Up ? -1 : e.Key == System.Windows.Input.Key.Down ? 1 : 0;
                Selection.Checkpoint();
                if (ActiveVertex >= 0 && ActiveVertex < Selection.Points.Count && Selection.Closed &&
                    App.Prefs.Orthogonal && Geometry.IsOrthogonal(Selection.Points))
                {
                    var target = Geometry.Clamp(Selection.Points[ActiveVertex].Offset(dx, dy), Image.Width, Image.Height);
                    var moved = Geometry.MoveOrthogonalVertex(Selection.Points, ActiveVertex, target);
                    for (int i = 0; i < moved.Length; i++) Selection.Points[i] = moved[i];
                }
                else for (int i = 0; i < Selection.Points.Count; i++)
                    if (ActiveVertex < 0 || ActiveVertex == i)
                        Selection.Points[i] = Geometry.Clamp(Selection.Points[i].Offset(dx, dy), Image.Width, Image.Height);
                break;
            default: return;
        }
        e.Handled = true; Refresh();
    }
}

public sealed class EditorWindow : Window
{
    private readonly EditorSession session;
    public Drawing.Rectangle? Screen { get; }
    public EditorSurface Surface { get; }
    private readonly Canvas chrome = new() { IsHitTestVisible = true };
    private readonly Border modes, toolbar;
    private readonly Dictionary<SelectionMode, Button> modeButtons = new();
    public EditorWindow(EditorSession session, Drawing.Rectangle? screen)
    {
        this.session = session; Screen = screen;
        Title = "ComicCut · Crop studio"; WindowStartupLocation = WindowStartupLocation.Manual;
        if (screen != null)
        {
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; Topmost = true; ShowInTaskbar = false;
            Left = screen.Value.Left; Top = screen.Value.Top; Width = screen.Value.Width; Height = screen.Value.Height;
            SourceInitialized += (_, _) =>
            {
                var r = screen.Value;
                Native.SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(-1), r.X, r.Y, r.Width, r.Height, 0x0010);
            };
        }
        else
        {
            Width = 1040; Height = 740; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SetResourceReference(BackgroundProperty, "Surface"); SetResourceReference(ForegroundProperty, "Text");
            MinWidth = 500; MinHeight = 350;
        }
        var root = new Grid { Background = Brushes.Black };
        Surface = new EditorSurface(session, this); root.Children.Add(Surface); root.Children.Add(chrome); Content = root;
        // The canvas itself must not intercept pointer events outside its children.
        chrome.Background = null;
        var help = new HoverHelp(chrome);
        var modeStack = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var item in new[] { (SelectionMode.Polygon, "polygon", "Polygon (1)"), (SelectionMode.Rectangle, "rect", "Rectangle (2)"), (SelectionMode.Freehand, "free", "Freehand (3)") })
        {
            var mode = item.Item1;
            var b = Visuals.Action(item.Item3, item.Item2, () => { session.Mode = mode; session.Refresh(); FocusSurface(); }, true);
            help.Attach(b, item.Item3, mode switch
            {
                SelectionMode.Polygon => "Click corners to draw straight edges. Hold Shift to align an edge horizontally or vertically.",
                SelectionMode.Rectangle => "Drag to select a rectangular area.",
                _ => "Drag to draw freely. Hold Shift while dragging to draw a straight line."
            });
            b.Padding = new Thickness(7); b.Margin = new Thickness(2); modeStack.Children.Add(b); modeButtons[mode] = b;
        }
        modes = Visuals.Card(modeStack, 11, 3); chrome.Children.Add(modes);
        var tools = new StackPanel { Orientation = Orientation.Horizontal };
        void Tool(string label, string icon, Action action)
        {
            var b = Visuals.Action(label, icon, () => { action(); FocusSurface(); }, true);
            var (name, detail) = icon switch
            {
                "undo" => ("Undo", "Reverse the last selection edit. Ctrl+Z"),
                "redo" => ("Redo", "Restore the last undone edit. Ctrl+Y"),
                "background" => ("Background", "Choose the output background and padding."),
                "copy" => ("Copy", "Copy the selected image to the clipboard. Ctrl+C"),
                _ => ("Cancel", "Close the capture without exporting. Esc")
            };
            help.Attach(b, name, detail);
            b.Padding = new Thickness(7); b.Margin = new Thickness(2); tools.Children.Add(b);
        }
        Tool("Undo (Ctrl+Z)", "undo", () => { session.Selection.Undo(); session.ActiveVertex = -1; session.Refresh(); });
        Tool("Redo (Ctrl+Y)", "redo", () => { session.Selection.Redo(); session.Refresh(); });
        Tool("Background and padding", "background", () => session.EditBackground(this));
        Tool("Copy (Ctrl+C)", "copy", session.Copy);
        var save = Visuals.Action("Quick Save (Ctrl+S) · right-click for Save As", "save", () => { session.Save(false); FocusSurface(); }, true);
        help.Attach(save, "Save", "Save a PNG with Ctrl+S. Right-click for Save As and project options.");
        save.Padding = new Thickness(7); save.Margin = new Thickness(2);
        var menu = new ContextMenu();
        var saveAs = new MenuItem { Header = "Save As…", InputGestureText = "Ctrl+Shift+S" };
        saveAs.Click += (_, _) => session.Save(true); menu.Items.Add(saveAs);
        var project = new MenuItem { Header = "Save editable project…" };
        project.Click += (_, _) => session.Save(true, true); menu.Items.Add(project);
        save.ContextMenu = menu; tools.Children.Add(save);
        Tool("Cancel (Esc)", "close", session.Close);
        toolbar = Visuals.Card(tools, 11, 3); chrome.Children.Add(toolbar);
        SizeChanged += (_, _) => PositionChrome();
        Surface.SizeChanged += (_, _) => PositionChrome();
        PreviewKeyDown += (_, e) => { if (e.Key is Key.LeftShift or Key.RightShift) Surface.InvalidateVisual(); session.Key(e, this); };
        PreviewKeyUp += (_, e) => { if (e.Key is Key.LeftShift or Key.RightShift) Surface.InvalidateVisual(); };
        Closing += (_, e) => session.WindowClosing(e);
        Loaded += (_, _) => Refresh();
    }
    public void FocusSurface() { Surface.Focus(); Keyboard.Focus(Surface); }
    public void Refresh()
    {
        Surface.InvalidateVisual();
        foreach (var (mode, b) in modeButtons)
        {
            if (session.Mode == mode) b.SetResourceReference(BorderBrushProperty, "Accent");
            else b.SetResourceReference(BorderBrushProperty, "Line");
        }
        PositionChrome();
    }
    private void PositionChrome()
    {
        if (modes is null || toolbar is null) return;
        modes.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(modes, Math.Max(0, (Surface.ActualWidth - modes.DesiredSize.Width) / 2)); Canvas.SetTop(modes, 12);
        toolbar.Visibility = session.Selection.Closed ? Visibility.Visible : Visibility.Collapsed;
        if (!session.Selection.Closed) return;
        toolbar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var b = Geometry.Bounds(session.Selection.Points, session.Image.Width, session.Image.Height);
        var p = Surface.ModelToView(new PointD(b.X + b.Width, b.Y + b.Height));
        double x = Math.Clamp(p.X - toolbar.DesiredSize.Width, 4, Math.Max(4, Surface.ActualWidth - toolbar.DesiredSize.Width - 4));
        double y = p.Y + 8;
        if (y + toolbar.DesiredSize.Height > Surface.ActualHeight - 4)
        {
            var top = Surface.ModelToView(new PointD(b.X, b.Y));
            y = Math.Max(4, top.Y - toolbar.DesiredSize.Height - 8);
        }
        bool onThis = Screen is null || (p.X >= 0 && p.X <= Surface.ActualWidth && p.Y >= 0 && p.Y <= Surface.ActualHeight);
        toolbar.Visibility = onThis ? Visibility.Visible : Visibility.Collapsed;
        Canvas.SetLeft(toolbar, x); Canvas.SetTop(toolbar, y);
    }
}

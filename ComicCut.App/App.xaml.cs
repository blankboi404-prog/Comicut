using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using ComicCut.Desktop;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;
using Microsoft.Win32;

namespace ComicCut;

public partial class App : Application
{
    public LocalStore Store { get; private set; } = null!;
    public Preferences Prefs { get; private set; } = null!;
    public HomeWindow Home { get; private set; } = null!;
    public IScreenCapture ScreenCapture { get; set; } = new WindowsScreenCapture();
    internal void InitializeTestState(string root)
    { Store = new LocalStore(root); Prefs = Store.LoadPreferences(); }
    private Forms.NotifyIcon? tray;
    private HwndSource? source;
    private bool capturing;
    private uint modifiers, key;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--verify-runtime")) { Shutdown(0); return; }
        DispatcherUnhandledException += (_, args) => { Error(args.Exception); args.Handled = true; };
        Store = new(); Prefs = Store.LoadPreferences(); Visuals.Theme(Prefs.Theme);
        Home = new HomeWindow(this); MainWindow = Home;
        Home.SourceInitialized += (_, _) =>
        {
            source = (HwndSource)PresentationSource.FromVisual(Home);
            source.AddHook(WndProc);
            if (!SetShortcut(Prefs.Shortcut)) Home.Dispatcher.BeginInvoke(() => Error(new Exception("The capture shortcut is in use. Choose another in Settings.")));
        };
        Home.Closing += (_, args) => { args.Cancel = true; Home.Hide(); };
        Home.Show();
        if (e.Args.Contains("--tray")) Home.Hide();
        tray = new Forms.NotifyIcon { Icon = Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? Drawing.SystemIcons.Application, Text = "ComicCut", Visible = true };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open ComicCut", null, (_, _) => Dispatcher.Invoke(ShowHome));
        menu.Items.Add("Capture", null, (_, _) => Dispatcher.Invoke(Capture));
        menu.Items.Add("Exit", null, (_, _) => Dispatcher.Invoke(ExitApp));
        tray.ContextMenuStrip = menu; tray.DoubleClick += (_, _) => Dispatcher.Invoke(ShowHome);
    }
    public void ShowHome() { Home.Show(); if (Home.WindowState == WindowState.Minimized) Home.WindowState = WindowState.Normal; Home.Activate(); }
    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
    { if (msg == 0x0312 && w.ToInt32() == 1) { handled = true; Dispatcher.BeginInvoke(Capture); } return IntPtr.Zero; }
    public static (uint Mod, uint Key) ParseShortcut(string text)
    {
        var parts = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) throw new FormatException("Use a modifier and a key, such as Ctrl+Shift+F8.");
        uint mod = 0x4000; // MOD_NOREPEAT
        foreach (string p in parts[..^1])
            mod |= p.ToUpperInvariant() switch { "CTRL" => 2u, "SHIFT" => 4u, "ALT" => 1u, "WIN" => 8u, _ => throw new FormatException("Unknown shortcut modifier.") };
        if (!Enum.TryParse<Key>(parts[^1], true, out var k) || k == Key.None || k is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
            throw new FormatException("Choose a valid key, such as F8.");
        return (mod, (uint)KeyInterop.VirtualKeyFromKey(k));
    }
    public bool SetShortcut(string shortcut)
    {
        var next = ParseShortcut(shortcut);
        if (source is null) return false;
        if (modifiers != 0) Native.UnregisterHotKey(source.Handle, 1);
        if (Native.RegisterHotKey(source.Handle, 1, next.Mod, next.Key))
        { modifiers = next.Mod; key = next.Key; return true; }
        if (modifiers != 0) Native.RegisterHotKey(source.Handle, 1, modifiers, key);
        return false;
    }
    public void Capture()
    {
        if (capturing) return;
        capturing = true;
        try
        {
            Home.Hide(); Native.DwmFlush();
            var shot = ScreenCapture.Capture();
            var session = new EditorSession(this, shot.Image);
            session.OpenScreen(shot.Bounds, shot.Screens, () => { capturing = false; });
        }
        catch (Exception e) { capturing = false; ShowHome(); Error(e); }
    }
    public void OpenImage(string path)
    {
        try
        {
            if (path.EndsWith(".comiccut", StringComparison.OrdinalIgnoreCase))
            {
                var project = LocalStore.OpenProject(path);
                var editor = new EditorSession(this, project.Image);
                editor.Restore(project.Data); editor.OpenDocument();
            }
            else { var editor = new EditorSession(this, Images.Read(path)); editor.OpenDocument(); }
            RememberFile(path); Store.SavePreferences(Prefs);
        }
        catch (Exception e) { Error(e); }
    }
    public void SavePreferences()
    {
        Store.SavePreferences(Prefs); Visuals.Theme(Prefs.Theme);
    }
    public void RememberFile(string path)
    {
        Prefs.Recent.Remove(path); Prefs.Recent.Insert(0, path);
        Prefs.Recent = Prefs.Recent.Take(12).ToList();
    }
    public void SetStartup(bool enabled)
    {
        using var run = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        string launcher = Path.Combine(AppContext.BaseDirectory, "ComicCutLauncher.exe");
        string executable = File.Exists(launcher) ? launcher : Environment.ProcessPath!;
        if (enabled) run.SetValue("ComicCut", "\"" + executable + "\" --tray");
        else run.DeleteValue("ComicCut", false);
    }
    public static void Error(Exception e)
    {
        var owner = Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible);
        if (owner is null) MessageBox.Show(e.Message, "ComicCut", MessageBoxButton.OK, MessageBoxImage.Warning);
        else MessageBox.Show(owner, e.Message, "ComicCut", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
    private void ExitApp()
    {
        if (source is not null) Native.UnregisterHotKey(source.Handle, 1);
        if (tray is not null) { tray.Visible = false; tray.Dispose(); }
        Shutdown();
    }
}

using ComicCut.Core;
using System.IO;
using ComicCut.Desktop;
using System.Windows.Media.Imaging;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Geometry = ComicCut.Core.Geometry;

internal static class Program
{
    private static int passed, failed;
    private static void Test(string name, Action test)
    {
        try { test(); Console.WriteLine("PASS " + name); passed++; }
        catch (Exception e) { Console.WriteLine("FAIL " + name + ": " + e); failed++; }
    }
    private static void Check(bool condition, string message = "Assertion failed")
    { if (!condition) throw new Exception(message); }
    [STAThread]
    private static int Main(string[] args)
    {
        Test("Concave polygon and bounds", () =>
        {
            PointD[] p = [new(0,0), new(6,0), new(6,2), new(4,2), new(4,4), new(6,4), new(6,6), new(0,6)];
            Check(Geometry.Contains(p, 1, 3)); Check(!Geometry.Contains(p, 5, 3));
            Check(Geometry.Bounds(p, 10, 10) == (0, 0, 6, 6));
            Check(Geometry.Project(new(3, 5), new(0, 0), new(6, 0)) == new PointD(3, 0));
        });
        Test("Grid, magnetic edges and alignment", () =>
        {
            Check(Geometry.Snap(new(6, 11), 4, [], 0, magnetic: false) == new PointD(8, 12));
            PointD[] p = [new(0,0), new(20,0), new(20,20), new(0,20)];
            Check(Geometry.Snap(new(9, 2), 1, p, 3) == new PointD(9, 0));
            Check(Geometry.Snap(new(2, 1), 1, p, 3) == new PointD(0, 0));
            Check(Geometry.Snap(new(1, 1), 1, p, 2, 0, false, false) == new PointD(1, 1));
            Check(Geometry.Snap(new(1, 9), 1, p, 2, -1, false, true).X == 0);
        });
        Test("Horizontal and vertical constraints", () =>
        {
            Check(Geometry.ConstrainAxis(new(10, 10), new(30, 13)) == new PointD(30, 10));
            Check(Geometry.ConstrainAxis(new(10, 10), new(12, 35)) == new PointD(10, 35));
            PointD[] rectangle = [new(0,0), new(6,0), new(6,6), new(0,6)];
            var moved = Geometry.MoveOrthogonalVertex(rectangle, 1, new(8,2));
            Check(Geometry.IsOrthogonal(moved));
            Check(moved.SequenceEqual(new PointD[] { new(0,2), new(8,2), new(8,6), new(0,6) }));
        });
        Test("Shift draws a straight freehand segment", () =>
        {
            var stroke = new FreehandStroke();
            var points = new List<PointD> { new(0, 0) };
            stroke.Append(points, new(3, 4), false, 1);
            stroke.Append(points, new(10, 7), true, 1);
            stroke.Append(points, new(20, 12), true, 1);
            Check(points.SequenceEqual(new PointD[] { new(0,0), new(3,4), new(20,12) }));
            stroke.Append(points, new(22, 16), false, 1);
            Check(points.Count == 4);
        });
        Test("Selection undo and redo", () =>
        {
            var s = new Selection(); s.Load([new(0,0),new(4,0),new(4,4)]);
            s.Checkpoint(); s.Points.RemoveAt(1); s.Closed = false;
            s.Undo(); Check(s.Closed && s.Points.Count == 3);
            s.Redo(); Check(!s.Closed && s.Points.Count == 2);
        });
        Test("DPI and negative monitor coordinates", () =>
        {
            foreach (double dpi in new[] { 1.0, 1.25, 1.5, 2.0 })
            {
                var view = Viewport.Screen(dpi, dpi, -1920, -200, 0, 0);
                var p = new PointD(2010, 310);
                Check(view.ToImage(view.ToView(p)).Distance(p) < 0.00001);
                Check(Math.Abs(view.ToView(p).X * dpi - 90) < 0.00001);
            }
            var fit = Viewport.Fit(800, 600, 1600, 900);
            Check(fit.ToImage(fit.ToView(new(123, 456))).Distance(new(123, 456)) < 0.00001);
        });
        var pixels = new byte[6 * 6 * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        { pixels[i] = (byte)(i / 4); pixels[i + 1] = 100; pixels[i + 2] = 210; pixels[i + 3] = 255; }
        var image = new Raster(6, 6, pixels);
        PointD[] polygon = [new(0,0),new(6,0),new(6,2),new(4,2),new(4,4),new(6,4),new(6,6),new(0,6)];
        Test("Crop preserves pixels and transparent concavity", () =>
        {
            var crop = image.Crop(polygon, 1, 0);
            Check(crop.Width == 8 && crop.Height == 8);
            Check(crop.Pixels[(1 * 8 + 1) * 4 + 3] == 255);
            Check(crop.Pixels[(3 * 8 + 6) * 4 + 3] == 0);
            Check(crop.Pixels[(2 * 8 + 2) * 4] == pixels[(1 * 6 + 1) * 4]);
            var white = image.Crop(polygon, 0, 0xffffffff);
            Check(white.Pixels[(2 * 6 + 5) * 4] == 255);
        });
        Test("PNG round trip", () =>
        {
            using var stream = new MemoryStream(); Images.Write(stream, image.Crop(polygon, 0, 0), "PNG"); stream.Position = 0;
            var read = Images.Read(stream); Check(read.Pixels.SequenceEqual(image.Crop(polygon, 0, 0).Pixels));
        });
        Test("JPEG encoding", () =>
        {
            using var stream = new MemoryStream(); Images.Write(stream, image, "JPEG"); stream.Position = 0;
            var read = Images.Read(stream); Check(read.Width == 6 && read.Height == 6);
        });
        Test("WebP container and size", () =>
        {
            using var stream = new MemoryStream(); WebP.Write(stream, image.Crop(polygon, 0, 0));
            var bytes = stream.ToArray();
            Check(System.Text.Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF");
            Check(BitConverter.ToInt32(bytes, 4) == bytes.Length - 8);
            Check(System.Text.Encoding.ASCII.GetString(bytes, 8, 8) == "WEBPVP8L");
            Check(bytes[20] == 0x2f);
            File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "webp-fixture.webp"), bytes);
        });
        Test("WebP decode when Windows codec is available", () =>
        {
            using var stream = new MemoryStream(); var expected = image.Crop(polygon, 0, 0);
            WebP.Write(stream, expected); stream.Position = 0;
            try
            {
                var read = Images.Read(stream);
                Check(read.Pixels.SequenceEqual(expected.Pixels), "Decoded pixels differ");
            }
            catch (NotSupportedException) { Console.WriteLine("SKIP Windows WebP decoder unavailable"); }
        });
        Test("Settings and project persistence", () =>
        {
            string root = Path.Combine(AppContext.BaseDirectory, "TestData", Guid.NewGuid().ToString("N"));
            var store = new LocalStore(root);
            var prefs = new Preferences { Theme = "Light", Grid = 8, Zoom = 16, Filename = "test" };
            store.SavePreferences(prefs); var restored = new LocalStore(root).LoadPreferences();
            Check(restored.Theme == "Light" && restored.Grid == 8 && restored.Zoom == 16);
            string path = Path.Combine(root, "sample.comiccut");
            LocalStore.SaveProject(path, image, new(polygon.ToList(), "#00000000", 2));
            var project = LocalStore.OpenProject(path);
            Check(project.Data.Points.SequenceEqual(polygon) && project.Image.Pixels.SequenceEqual(pixels));
            store.AddHistory(image, "sample"); Check(store.ReadHistory().Count == 1);
            store.DeleteHistory(store.ReadHistory()[0].Id); Check(store.ReadHistory().Count == 0);
        });
        Test("Shortcut parsing", () =>
        {
            var (mod, key) = ComicCut.App.ParseShortcut("Ctrl+Shift+F8");
            Check((mod & 6) == 6 && key == 0x77);
        });
        if (args.Contains("--desktop"))
        {
            Test("Windows screen capture", () =>
            {
                var (shot, bounds, screens) = Native.Capture();
                Check(screens.Length > 0 && shot.Width == bounds.Width && shot.Height == bounds.Height);
                Check(shot.Pixels.Where((_, i) => i % 4 == 3).Any(a => a == 255));
            });
            Test("Windows hotkey registration", () =>
            {
                Check(Native.RegisterHotKey(IntPtr.Zero, 42, 0x4000 | 7, 0x7A), "Shortcut unavailable, Win32 error " + System.Runtime.InteropServices.Marshal.GetLastWin32Error());
                Check(Native.UnregisterHotKey(IntPtr.Zero, 42));
            });
            Test("WPF keyboard editing and surface rendering", () =>
            {
                var app = new ComicCut.App(); app.InitializeComponent();
                app.InitializeTestState(Path.Combine(AppContext.BaseDirectory, "UiTestData"));
                var session = new EditorSession(app, image);
                var window = new EditorWindow(session, null);
                using var source = new HwndSource(new HwndSourceParameters("ComicCut test input") { WindowStyle = 0, Width = 1, Height = 1 });
                void KeyPress(Key key)
                {
                    var e = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
                    session.Key(e, window); Check(e.Handled, "Key was not handled");
                }
                session.Selection.Load(polygon, false);
                KeyPress(Key.Enter); Check(session.Selection.Closed);
                session.ActiveVertex = 1; KeyPress(Key.Left);
                Check(session.Selection.Points[1] == new PointD(5, 0));
                KeyPress(Key.Delete); Check(session.Selection.Points.Count == 7);
                KeyPress(Key.D2); Check(session.Mode == SelectionMode.Rectangle);
                app.Prefs.Orthogonal = true;
                var constrained = new EditorSession(app, image);
                constrained.Selection.Load([new(0,0),new(5,0),new(5,5)], false);
                Check(constrained.Place(new(2, 4), 0, true).Y == 5);
                constrained.Finish();
                Check(constrained.Selection.Points.Count == 4 && Geometry.IsOrthogonal(constrained.Selection.Points));
                app.Prefs.Orthogonal = false;
                session.Cursor = new(2, 2); session.CursorVisible = true;
                var surface = window.Surface;
                surface.Measure(new Size(640, 480)); surface.Arrange(new Rect(0, 0, 640, 480));
                var render = new RenderTargetBitmap(640, 480, 96, 96, PixelFormats.Pbgra32);
                render.Render(surface);
                Check(render.PixelWidth == 640 && render.PixelHeight == 480);
                if (args.Contains("--render"))
                {
                    var home = new HomeWindow(app);
                    var content = (FrameworkElement)home.Content;
                    content.Measure(new Size(590, 435)); content.Arrange(new Rect(0, 0, 590, 435)); content.UpdateLayout();
                    var preview = new RenderTargetBitmap(590, 435, 96, 96, PixelFormats.Pbgra32);
                    preview.Render(content);
                    var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(preview));
                    using var file = File.Create(Path.Combine(AppContext.BaseDirectory, "home-preview.png")); encoder.Save(file);
                    byte[] pattern = new byte[900 * 600 * 4];
                    for (int y = 0; y < 600; y++) for (int x = 0; x < 900; x++)
                    {
                        int i = (y * 900 + x) * 4;
                        pattern[i] = (byte)(100 + (x / 40 % 2) * 28);
                        pattern[i + 1] = (byte)(130 + (y / 40 % 2) * 28);
                        pattern[i + 2] = 170; pattern[i + 3] = 255;
                    }
                    var sample = new EditorSession(app, new Raster(900, 600, pattern));
                    sample.Selection.Load([new(100,100),new(700,100),new(700,250),new(560,250),new(560,400),new(700,400),new(700,500),new(100,500)]);
                    sample.Cursor = new(450, 180); sample.CursorVisible = true;
                    var editor = new EditorWindow(sample, null);
                    var editorContent = (FrameworkElement)editor.Content;
                    editorContent.Measure(new Size(900, 600)); editorContent.Arrange(new Rect(0, 0, 900, 600)); editorContent.UpdateLayout();
                    var frame = new RenderTargetBitmap(900, 600, 96, 96, PixelFormats.Pbgra32); frame.Render(editorContent);
                    var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(frame));
                    using var editorFile = File.Create(Path.Combine(AppContext.BaseDirectory, "editor-preview.png")); png.Save(editorFile);
                }
                app.Shutdown();
            });
        }
        Console.WriteLine($"{passed} passed, {failed} failed"); return failed == 0 ? 0 : 1;
    }
}

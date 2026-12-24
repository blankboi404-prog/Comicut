using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ComicCut.Core;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace ComicCut.Desktop;

public sealed class Preferences
{
    public string Theme { get; set; } = "Dark";
    public string Shortcut { get; set; } = "Ctrl+Shift+F8";
    public int Grid { get; set; } = 1;
    public bool ShowGrid { get; set; }
    public bool Magnetic { get; set; } = true;
    public bool Align { get; set; } = true;
    public bool Orthogonal { get; set; }
    public int Zoom { get; set; } = 8;
    public string Background { get; set; } = "#00000000";
    public int Padding { get; set; }
    public string SaveFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ComicCut");
    public string Filename { get; set; } = "ComicCut_{date}_{time}";
    public bool Startup { get; set; }
    public List<string> Recent { get; set; } = new();
}
public sealed record HistoryEntry(string Id, DateTime Created, string Name, int Width, int Height);
public sealed record ProjectData(List<PointD> Points, string Background, int Padding);

public sealed class LocalStore
{
    public string Root { get; }
    public string HistoryFolder => Path.Combine(Root, "History");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    public LocalStore(string? root = null)
    {
        Root = root ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ComicCut");
#if DEBUG
        if (root is null) Root = Path.Combine(AppContext.BaseDirectory, "DevData");
#endif
        Directory.CreateDirectory(HistoryFolder);
    }
    public Preferences LoadPreferences()
    {
        try { return JsonSerializer.Deserialize<Preferences>(File.ReadAllText(Path.Combine(Root, "settings.json"))) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }
    private static void WriteJson<T>(string path, T value)
    {
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Json));
        File.Move(temp, path, true);
    }
    public void SavePreferences(Preferences prefs) => WriteJson(Path.Combine(Root, "settings.json"), prefs);
    public List<HistoryEntry> ReadHistory()
    {
        var result = new List<HistoryEntry>();
        foreach (string file in Directory.EnumerateFiles(HistoryFolder, "*.json"))
            try { if (JsonSerializer.Deserialize<HistoryEntry>(File.ReadAllText(file)) is { } entry) result.Add(entry); }
            catch (Exception e) when (e is IOException or JsonException) { }
        return result.OrderByDescending(x => x.Created).ToList();
    }
    public void AddHistory(Raster raster, string name)
    {
        string id = Guid.NewGuid().ToString("N");
        string png = Path.Combine(HistoryFolder, id + ".png");
        using (var file = File.Create(png)) Images.Write(file, raster, "PNG");
        WriteJson(Path.Combine(HistoryFolder, id + ".json"), new HistoryEntry(id, DateTime.Now, name, raster.Width, raster.Height));
    }
    public string HistoryPath(string id) => Path.Combine(HistoryFolder, id + ".png");
    public void DeleteHistory(string id)
    {
        File.Delete(HistoryPath(id)); File.Delete(Path.Combine(HistoryFolder, id + ".json"));
    }
    public static void SaveProject(string path, Raster image, ProjectData data)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using (var buffer = new MemoryStream())
        {
            Images.Write(buffer, image, "PNG"); buffer.Position = 0;
            using var stream = zip.CreateEntry("image.png").Open(); buffer.CopyTo(stream);
        }
        using var json = zip.CreateEntry("selection.json").Open();
        JsonSerializer.Serialize(json, data, Json);
    }
    public static (Raster Image, ProjectData Data) OpenProject(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        using var image = (zip.GetEntry("image.png") ?? throw new InvalidDataException("Project image is missing.")).Open();
        using var json = (zip.GetEntry("selection.json") ?? throw new InvalidDataException("Project selection is missing.")).Open();
        return (Images.Read(image), JsonSerializer.Deserialize<ProjectData>(json) ?? throw new InvalidDataException("Invalid selection."));
    }
}

public static class Images
{
    private static readonly Dictionary<string, IImageExporter> Exporters = new(StringComparer.OrdinalIgnoreCase);
    static Images()
    {
        RegisterExporter(new BitmapExporter("PNG"));
        RegisterExporter(new BitmapExporter("JPEG"));
        RegisterExporter(new WebPExporter());
    }
    // Register additional formats during application startup.
    public static void RegisterExporter(IImageExporter exporter)
    {
        foreach (string extension in exporter.Formats) Exporters[extension] = exporter;
    }
    public static BitmapSource Bitmap(Raster raster)
    {
        raster.Validate();
        var bmp = BitmapSource.Create(raster.Width, raster.Height, 96, 96, PixelFormats.Bgra32, null, raster.Pixels, raster.Width * 4);
        bmp.Freeze(); return bmp;
    }
    public static Raster Read(Stream stream)
    {
        if (!stream.CanSeek)
        {
            using var buffer = new MemoryStream(); stream.CopyTo(buffer); buffer.Position = 0;
            return Read(buffer);
        }
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var source = new FormatConvertedBitmap(decoder.Frames[0], PixelFormats.Bgra32, null, 0);
        int w = source.PixelWidth, h = source.PixelHeight;
        byte[] pixels = new byte[checked(w * h * 4)];
        source.CopyPixels(pixels, w * 4, 0);
        return new(w, h, pixels);
    }
    public static Raster Read(string path) { using var stream = File.OpenRead(path); return Read(stream); }
    public static void Write(Stream stream, Raster raster, string format)
    {
        if (!Exporters.TryGetValue(format, out var exporter))
            throw new ArgumentException("Choose PNG, JPEG, or WebP for image export.");
        exporter.Write(stream, raster);
    }
    internal static void WriteBitmap(Stream stream, Raster raster, bool jpeg)
    {
        BitmapEncoder encoder;
        if (jpeg)
        {
            encoder = new JpegBitmapEncoder { QualityLevel = 95 };
            byte[] flat = (byte[])raster.Pixels.Clone();
            for (int i = 0; i < flat.Length; i += 4)
            {
                int a = flat[i + 3];
                for (int k = 0; k < 3; k++) flat[i + k] = (byte)((flat[i + k] * a + 255 * (255 - a) + 127) / 255);
                flat[i + 3] = 255;
            }
            raster = new(raster.Width, raster.Height, flat);
        }
        else encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Bitmap(raster))); encoder.Save(stream);
    }
    public static void Copy(Raster raster)
    {
        var data = new DataObject();
        using var png = new MemoryStream();
        Write(png, raster, "PNG"); png.Position = 0;
        data.SetData("PNG", png); data.SetData(DataFormats.Bitmap, Bitmap(raster));
        Clipboard.SetDataObject(data, true);
    }
}

public interface IImageExporter
{
    IReadOnlyList<string> Formats { get; }
    void Write(Stream destination, Raster raster);
}
internal sealed class BitmapExporter(string format) : IImageExporter
{
    public IReadOnlyList<string> Formats => format == "JPEG" ? ["JPEG", "JPG"] : ["PNG"];
    public void Write(Stream destination, Raster raster) => Images.WriteBitmap(destination, raster, format == "JPEG");
}
internal sealed class WebPExporter : IImageExporter
{
    public IReadOnlyList<string> Formats => ["WEBP"];
    public void Write(Stream destination, Raster raster) => WebP.Write(destination, raster);
}

public interface IScreenCapture
{
    (Raster Image, Drawing.Rectangle Bounds, Drawing.Rectangle[] Screens) Capture();
}
public sealed class WindowsScreenCapture : IScreenCapture
{
    public (Raster Image, Drawing.Rectangle Bounds, Drawing.Rectangle[] Screens) Capture() => Native.Capture();
}

public static class Native
{
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    public static (Raster Image, Drawing.Rectangle Bounds, Drawing.Rectangle[] Screens) Capture()
    {
        var screens = Forms.Screen.AllScreens.Select(s => s.Bounds).ToArray();
        var bounds = screens.Aggregate(Drawing.Rectangle.Union);
        using var bitmap = new Drawing.Bitmap(bounds.Width, bounds.Height, Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var graphics = Drawing.Graphics.FromImage(bitmap))
            foreach (var screen in screens)
                graphics.CopyFromScreen(screen.Location, new Drawing.Point(screen.X - bounds.X, screen.Y - bounds.Y), screen.Size, Drawing.CopyPixelOperation.SourceCopy);
        var rect = new Drawing.Rectangle(0, 0, bounds.Width, bounds.Height);
        var locked = bitmap.LockBits(rect, Drawing.Imaging.ImageLockMode.ReadOnly, Drawing.Imaging.PixelFormat.Format32bppArgb);
        byte[] pixels = new byte[checked(bounds.Width * bounds.Height * 4)];
        try
        {
            for (int y = 0; y < bounds.Height; y++)
                Marshal.Copy(IntPtr.Add(locked.Scan0, y * locked.Stride), pixels, y * bounds.Width * 4, bounds.Width * 4);
        }
        finally { bitmap.UnlockBits(locked); }
        // GDI screen copies do not reliably populate alpha.
        foreach (var screen in screens)
            for (int y = screen.Top - bounds.Top; y < screen.Bottom - bounds.Top; y++)
                for (int x = screen.Left - bounds.Left; x < screen.Right - bounds.Left; x++)
                    pixels[(y * bounds.Width + x) * 4 + 3] = 255;
        return (new Raster(bounds.Width, bounds.Height, pixels), bounds, screens);
    }
}

public static class ColorsUtil
{
    public static uint Parse(string color)
    {
        var c = (Color)ColorConverter.ConvertFromString(color);
        return ((uint)c.A << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
    }
}

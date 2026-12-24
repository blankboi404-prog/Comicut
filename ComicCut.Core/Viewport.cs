namespace ComicCut.Core;

// Maps image pixels to a WPF viewport's device-independent coordinates.
public readonly record struct Viewport(double Scale, double X, double Y)
{
    public PointD ToView(PointD p) => new(p.X * Scale + X, p.Y * Scale + Y);
    public PointD ToImage(PointD p) => new((p.X - X) / Scale, (p.Y - Y) / Scale);
    public static Viewport Screen(double dpiX, double dpiY, double imageOriginX, double imageOriginY,
        double windowOriginX, double windowOriginY)
    {
        if (dpiX <= 0 || dpiY <= 0) throw new ArgumentOutOfRangeException(nameof(dpiX));
        // Windows monitors use equal X/Y scale. Reject unexpected anisotropic scaling.
        if (Math.Abs(dpiX - dpiY) > 0.001) throw new ArgumentException("Unequal DPI scales.");
        return new(1 / dpiX, (imageOriginX - windowOriginX) / dpiX, (imageOriginY - windowOriginY) / dpiY);
    }
    public static Viewport Fit(double viewWidth, double viewHeight, int width, int height)
    {
        double scale = Math.Max(0.001, Math.Min((viewWidth - 32) / width, (viewHeight - 80) / height));
        return new(scale, (viewWidth - width * scale) / 2, (viewHeight - height * scale) / 2 + 20);
    }
}

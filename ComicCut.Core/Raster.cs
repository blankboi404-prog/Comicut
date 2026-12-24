namespace ComicCut.Core;

// Straight-alpha BGRA pixels, one row after another.
public sealed record Raster(int Width, int Height, byte[] Pixels)
{
    public void Validate()
    {
        if (Width <= 0 || Height <= 0 || Pixels.LongLength != (long)Width * Height * 4)
            throw new ArgumentException("Invalid raster dimensions.");
    }
    public Raster Crop(IReadOnlyList<PointD> polygon, int padding, uint backgroundArgb)
    {
        Validate();
        if (polygon.Count < 3 || padding < 0 || padding > 4096)
            throw new ArgumentException("A closed polygon and valid padding are required.");
        var b = Geometry.Bounds(polygon, Width, Height);
        if (b.Width == 0 || b.Height == 0) throw new ArgumentException("Selection has no area.");
        int w = checked(b.Width + padding * 2), h = checked(b.Height + padding * 2);
        byte[] output = new byte[checked(w * h * 4)];
        byte blue = (byte)backgroundArgb, green = (byte)(backgroundArgb >> 8),
            red = (byte)(backgroundArgb >> 16), alpha = (byte)(backgroundArgb >> 24);
        for (int i = 0; i < output.Length; i += 4)
        { output[i] = blue; output[i + 1] = green; output[i + 2] = red; output[i + 3] = alpha; }
        for (int y = 0; y < b.Height; y++)
        {
            // Intersect each scanline at pixel centers. Even-odd fill supports concave polygons.
            double sy = b.Y + y + 0.5;
            var intersections = new List<double>();
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                var a = polygon[i]; var c = polygon[j];
                if ((a.Y > sy) != (c.Y > sy))
                    intersections.Add(a.X + (sy - a.Y) * (c.X - a.X) / (c.Y - a.Y));
            }
            intersections.Sort();
            for (int k = 0; k + 1 < intersections.Count; k += 2)
            {
                int left = Math.Max(b.X, (int)Math.Ceiling(intersections[k] - 0.5));
                int right = Math.Min(b.X + b.Width, (int)Math.Ceiling(intersections[k + 1] - 0.5));
                if (right <= left) continue;
                int src = ((b.Y + y) * Width + left) * 4;
                int dst = ((y + padding) * w + left - b.X + padding) * 4;
                if (alpha == 0) Array.Copy(Pixels, src, output, dst, (right - left) * 4);
                else for (int x = left; x < right; x++, src += 4, dst += 4)
                {
                    int sa = Pixels[src + 3], oa = sa * 255 + alpha * (255 - sa);
                    for (int ch = 0; ch < 3; ch++)
                        output[dst + ch] = oa == 0 ? (byte)0 : (byte)((Pixels[src + ch] * sa * 255 + output[dst + ch] * alpha * (255 - sa) + oa / 2) / oa);
                    output[dst + 3] = (byte)((oa + 127) / 255);
                }
            }
        }
        return new(w, h, output);
    }
}

// A deliberately simple, lossless VP8L encoder. Fixed-length literal trees keep
// the implementation dependency-free. It favors fidelity over compression ratio.
public static class WebP
{
    private sealed class Bits
    {
        private readonly MemoryStream stream = new();
        private uint pending;
        private int count;
        public void Put(uint value, int n)
        {
            pending |= (value & ((1u << n) - 1)) << count;
            count += n;
            while (count >= 8) { stream.WriteByte((byte)pending); pending >>= 8; count -= 8; }
        }
        public byte[] Finish() { if (count > 0) stream.WriteByte((byte)pending); return stream.ToArray(); }
    }
    private static void LiteralTree(Bits bits, bool green)
    {
        bits.Put(0, 1); // normal code lengths
        bits.Put(8, 4); // 12 code-length entries
        int[] order = [17, 18, 0, 1, 2, 3, 4, 5, 16, 6, 7, 8];
        foreach (int symbol in order) bits.Put(symbol is 0 or 8 ? 1u : 0u, 3);
        bits.Put(0, 1); // full alphabet
        for (int i = 0; i < (green ? 280 : 256); i++)
            bits.Put(i < 256 ? 1u : 0u, 1); // code-length symbols 8 and 0
    }
    private static uint Reverse(byte b)
    {
        uint v = b;
        v = ((v & 0x55) << 1) | ((v >> 1) & 0x55);
        v = ((v & 0x33) << 2) | ((v >> 2) & 0x33);
        return ((v & 0x0f) << 4) | ((v >> 4) & 0x0f);
    }
    private static void Single(Bits bits, byte symbol)
    { bits.Put(1, 1); bits.Put(0, 1); bits.Put(1, 1); bits.Put(symbol, 8); }
    public static void Write(Stream destination, Raster raster)
    {
        raster.Validate();
        if (raster.Width > 16384 || raster.Height > 16384)
            throw new ArgumentException("WebP supports up to 16384 pixels per side.");
        bool opaque = true;
        for (int i = 3; i < raster.Pixels.Length; i += 4) if (raster.Pixels[i] != 255) { opaque = false; break; }
        var bits = new Bits();
        bits.Put((uint)(raster.Width - 1), 14); bits.Put((uint)(raster.Height - 1), 14);
        bits.Put(opaque ? 0u : 1u, 1); bits.Put(0, 3);
        bits.Put(0, 1); // no transforms
        bits.Put(0, 1); // no color cache
        bits.Put(0, 1); // one prefix group
        LiteralTree(bits, true); LiteralTree(bits, false); LiteralTree(bits, false);
        if (opaque) Single(bits, 255); else LiteralTree(bits, false);
        Single(bits, 0); // unused distance tree
        for (int i = 0; i < raster.Pixels.Length; i += 4)
        {
            bits.Put(Reverse(raster.Pixels[i + 1]), 8);
            bits.Put(Reverse(raster.Pixels[i + 2]), 8);
            bits.Put(Reverse(raster.Pixels[i]), 8);
            if (!opaque) bits.Put(Reverse(raster.Pixels[i + 3]), 8);
        }
        byte[] data = bits.Finish();
        using var writer = new BinaryWriter(destination, System.Text.Encoding.ASCII, true);
        writer.Write("RIFF"u8); writer.Write(checked(13 + data.Length + ((data.Length + 1) & 1)));
        writer.Write("WEBPVP8L"u8); writer.Write(data.Length + 1); writer.Write((byte)0x2f);
        writer.Write(data);
        if (((data.Length + 1) & 1) != 0) writer.Write((byte)0);
    }
}

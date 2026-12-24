namespace ComicCut.Core;

public readonly record struct PointD(double X, double Y)
{
    public double Distance(PointD other) => Math.Sqrt(Math.Pow(X - other.X, 2) + Math.Pow(Y - other.Y, 2));
    public PointD Offset(double x, double y) => new(X + x, Y + y);
}

public static class Geometry
{
    public static PointD ConstrainAxis(PointD anchor, PointD point) =>
        Math.Abs(point.X - anchor.X) >= Math.Abs(point.Y - anchor.Y)
            ? new(point.X, anchor.Y) : new(anchor.X, point.Y);

    public static bool IsOrthogonal(IReadOnlyList<PointD> points)
    {
        if (points.Count < 3) return false;
        for (int i = 0; i < points.Count; i++)
        {
            var a = points[i]; var b = points[(i + 1) % points.Count];
            if (a.X != b.X && a.Y != b.Y) return false;
        }
        return true;
    }

    // Move the connected horizontal and vertical runs with the corner.
    public static PointD[] MoveOrthogonalVertex(IReadOnlyList<PointD> original, int index, PointD destination)
    {
        var result = original.ToArray();
        if (index < 0 || index >= result.Length) throw new ArgumentOutOfRangeException(nameof(index));
        var anchor = original[index];
        result[index] = destination;
        foreach (int direction in new[] { -1, 1 })
        {
            bool sameX = true, sameY = true;
            for (int step = 1; step < result.Length && (sameX || sameY); step++)
            {
                int i = (index + direction * step + result.Length) % result.Length;
                sameX &= original[i].X == anchor.X;
                sameY &= original[i].Y == anchor.Y;
                var p = result[i];
                result[i] = new(sameX ? destination.X : p.X, sameY ? destination.Y : p.Y);
            }
        }
        return result;
    }
    public static PointD Clamp(PointD p, int width, int height) =>
        new(Math.Clamp(p.X, 0, width), Math.Clamp(p.Y, 0, height));
    public static PointD Project(PointD p, PointD a, PointD b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, d = dx * dx + dy * dy;
        double t = d == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / d, 0, 1);
        return new(a.X + t * dx, a.Y + t * dy);
    }
    public static bool Contains(IReadOnlyList<PointD> points, double x, double y)
    {
        bool inside = false;
        for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
        {
            var a = points[i]; var b = points[j];
            if ((a.Y > y) != (b.Y > y) && x < (b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }
        return inside;
    }
    public static PointD Snap(PointD p, int grid, IReadOnlyList<PointD> points, double tolerance,
        int exclude = -1, bool magnetic = true, bool align = true)
    {
        grid = Math.Max(1, grid);
        var result = new PointD(Math.Round(p.X / grid) * grid, Math.Round(p.Y / grid) * grid);
        double best = tolerance;
        PointD? target = null;
        for (int i = 0; magnetic && i < points.Count; i++)
        {
            if (i == exclude) continue;
            double distance = p.Distance(points[i]);
            if (distance <= best) { best = distance; target = points[i]; }
        }
        if (magnetic && target is null && points.Count > 2)
        {
            for (int i = 0; i < points.Count; i++)
            {
                int next = (i + 1) % points.Count;
                if (i == exclude || next == exclude) continue;
                var q = Project(p, points[i], points[next]);
                double distance = p.Distance(q);
                if (distance < best) { best = distance; target = q; }
            }
        }
        if (target is { } t) return t;
        if (align)
        {
            double x = result.X, y = result.Y, dx = tolerance, dy = tolerance;
            for (int i = 0; i < points.Count; i++)
            {
                if (i == exclude) continue;
                var q = points[i];
                if (Math.Abs(p.X - q.X) < dx) { dx = Math.Abs(p.X - q.X); x = q.X; }
                if (Math.Abs(p.Y - q.Y) < dy) { dy = Math.Abs(p.Y - q.Y); y = q.Y; }
            }
            result = new(x, y);
        }
        return result;
    }
    public static (int X, int Y, int Width, int Height) Bounds(IReadOnlyList<PointD> p, int width, int height)
    {
        if (p.Count == 0) return (0, 0, 0, 0);
        int x = Math.Clamp((int)Math.Floor(p.Min(q => q.X)), 0, width);
        int y = Math.Clamp((int)Math.Floor(p.Min(q => q.Y)), 0, height);
        int r = Math.Clamp((int)Math.Ceiling(p.Max(q => q.X)), x, width);
        int b = Math.Clamp((int)Math.Ceiling(p.Max(q => q.Y)), y, height);
        return (x, y, r - x, b - y);
    }
}

public sealed class Selection
{
    private readonly Stack<PointD[]> undo = new(), redo = new();
    public List<PointD> Points { get; private set; } = new();
    public bool Closed { get; set; }
    private readonly record struct Snapshot(PointD[] Points, bool Closed);
    private readonly Stack<Snapshot> past = new(), future = new();
    public void Checkpoint() { past.Push(new(Points.ToArray(), Closed)); future.Clear(); }
    public void Undo() { if (past.Count == 0) return; future.Push(new(Points.ToArray(), Closed)); Restore(past.Pop()); }
    public void Redo() { if (future.Count == 0) return; past.Push(new(Points.ToArray(), Closed)); Restore(future.Pop()); }
    private void Restore(Snapshot s) { Points = s.Points.ToList(); Closed = s.Closed; }
    public void Load(IEnumerable<PointD> points, bool closed = true)
    { Checkpoint(); Points = points.ToList(); Closed = closed && Points.Count >= 3; }
}
